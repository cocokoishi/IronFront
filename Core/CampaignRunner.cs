using System.Diagnostics;

namespace IronFront.Core;

/// <summary>Pause rules shared by a single step and real-time playback.</summary>
public readonly record struct ClockPolicy(bool Battles=false,bool Headlines=false,bool Autosave=false,
    int SeenChoice=0,int SeenEnding=-1)
{
    public static bool Bulletin(Notice n,string tag)=>tag!="" && (n.Severity>=4 ||
        n.Severity>=3 && (n.Actor==tag || n.Other==tag));

    public ClockResult Run(Simulation game,int hours,int budgetMs=0,CancellationToken token=default)
    {
        var state=game.S;
        var player=game.Player;
        int seen=state.NextNotice,attack=0,battle=state.NextBattle;
        bool stop=false,save=false;
        long start=Stopwatch.GetTimestamp();
        var policy=this;
        int advanced=game.AdvanceHours(hours,g=>
        {
            if(token.IsCancellationRequested)return true;
            save=policy.Autosave && g.Hour==0 && g.D>0 && g.D%90==0;
            stop=state.EndDay>policy.SeenEnding || (player?.DefeatedDay??-1)>policy.SeenEnding;
            if(!stop && state.Choices.Count>0)
                foreach(var choice in state.Choices)
                    if(choice.Id>policy.SeenChoice && choice.Tag==state.Player){stop=true;break;}
            if(policy.Battles && player!=null && state.NextBattle!=battle)
            {
                foreach(var e in state.Battles)
                {
                    if(e.Id<battle || e.Attacker!=player.Tag)continue;
                    var lead=player.Armies.Find(u=>u.Id==e.Lead);
                    if(lead?.Order is not ("attack" or "land"))continue;
                    attack=e.Id;stop=true;break;
                }
                battle=state.NextBattle;
            }
            if(policy.Headlines && player!=null && state.NextNotice!=seen)
            {
                for(int i=state.News.Count-1;i>=0 && state.News[i].Id>=seen;i--)
                {
                    var n=state.News[i];
                    if(Bulletin(n,player.Tag))
                    {stop=true;break;}
                }
                seen=state.NextNotice;
            }
            // Never split a simulation hour. Only the number of completed
            // hours returned to the display depends on the wall clock.
            return stop || save || budgetMs>0 && Stopwatch.GetElapsedTime(start).TotalMilliseconds>=budgetMs;
        });
        return new(advanced,attack,save,stop || state.Exercise?.Finished==true);
    }
}

public readonly record struct ClockResult(int Hours,int Contact,bool Autosave,bool Interrupted);

/// <summary>
/// One writer works on an isolated fork. All methods are called by the UI
/// thread. Results become visible only at a completed hour and only if no
/// intervening order, pause or load superseded the snapshot.
/// </summary>
public sealed class CampaignRunner
{
    public static void Prepare()=>CampaignMirror.Prepare();

    private Simulation? _origin,_worker;
    private Task<ClockResult>? _pending;
    private CancellationTokenSource? _cancel;
    private bool _resync;
    public bool Busy=>_pending!=null;
    public bool Ready=>_pending?.IsCompleted==true;

    public void Interrupt()
    {
        _cancel?.Cancel();
        _resync=true;
    }

    public void Stop()
    {
        Interrupt();
        if(_pending!=null)
        {
            try{_pending.GetAwaiter().GetResult();}
            finally{_pending=null;_cancel!.Dispose();_cancel=null;}
        }
        _worker=_origin=null;
    }

    public void Start(Simulation origin,ClockPolicy policy,int hours,int budgetMs)
    {
        if(_pending!=null)throw new InvalidOperationException("还有未接收的推演结果");
        if(_worker==null || !ReferenceEquals(_origin,origin))
        {
            _worker=origin.Fork();
            _origin=origin;
        }
        else if(_resync)_worker.PublishFrom(origin);
        _resync=false;
        _cancel=new();
        var token=_cancel.Token;
        var sim=_worker;
        _pending=Task.Run(()=>policy.Run(sim,hours,budgetMs,token));
    }

    public bool Receive(Simulation destination,out ClockResult result)
    {
        result=default;
        if(_pending is not {IsCompleted:true} job)return false;
        _pending=null;
        bool discard=_cancel!.IsCancellationRequested || !ReferenceEquals(destination,_origin);
        _cancel.Dispose();_cancel=null;
        try
        {
            var outcome=job.GetAwaiter().GetResult();
            if(discard){_resync=true;return false;}
            destination.PublishFrom(_worker!);
            result=outcome;
            return true;
        }
        catch
        {
            _worker=null;
            throw;
        }
    }
}
