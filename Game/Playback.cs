using Godot;
using IronFront.Core;
namespace IronFront.Game;

public partial class IronFront
{
    private readonly CampaignRunner _clock=new();
    private Task? _autosaving;
    private bool _synchronous;
    private int _lastAutomatic=-1;
    private int _lastDisplayHour=-1,_lastDisplayRevision=-1;
    private double _lastDisplay;
    private long _previousClock;
    private ClockPolicy Rules()=>new(
        Battles:_stopAttack && !_paused && !Recording && !Has("continuous") && Player!=null && S.Exercise==null,
        Headlines:_stopMajor && Player!=null && S.Exercise==null,
        Autosave:_autoSave && S.Exercise==null && !Has("no-save") && !Recording,
        SeenChoice:_issue,SeenEnding:_pausedDay);

    // Inputs always apply to the very hour the player can see. Older work
    // can finish its current hour but can never replace an edited world.
    private void InterruptPlayback()
    {
        _clock.Interrupt();
        _ticks=0;_previousClock=0;
        _rateStarted=0;
    }

    private void PlayClock(double delta)
    {
        long current=System.Diagnostics.Stopwatch.GetTimestamp();
        if(_previousClock!=0 && !Recording)
            delta=Math.Min(.4,System.Diagnostics.Stopwatch.GetElapsedTime(_previousClock,current).TotalSeconds);
        _previousClock=current;
        if(_clock.Ready)
        {
            try
            {
                if(_clock.Receive(Game,out var result))
                {
                    _ticks=Math.Max(0,_ticks-result.Hours);
                    FinishBatch(result);
                    if(_paused || _modal!="" || _screen!=Screen.Campaign)return;
                }
            }
            catch(Exception ex)
            {
                // Keep the visible campaign usable even on a worker failure.
                GD.PushError(ex.ToString());
                _paused=_synchronous=true;_ticks=0;
                Notify("后台推演已暂停，继续游戏时将使用单线程。",true);
                return;
            }
        }
        int rate=Rates[_clockSpeed];
        _ticks=Math.Min(_ticks+Math.Min(delta,.28)*(Recording?24*_captureRate:rate),Math.Max(2,rate*.45));
        if(_ticks<1 || _clock.Busy)return;
        if(Recording || _synchronous)
        {
            int n=Math.Min(576,(int)_ticks);
            _ticks-=n;JumpHours(n);
            return;
        }
        // Avoid losing a frame to large four-day operation and monthly
        // account pulses. Publish sooner on faster machines.
        int budget=(int)Math.Clamp(delta*880,32,_map.Software?320:120);
        _clock.Start(Game,Rules(),Math.Min(240,(int)_ticks),budget);
    }

    // The hour label has its own canvas item. Do not lay out hundreds of
    // hit targets and all city labels for a tick that changes only time.
    private void PresentTurn(bool urgent)
    {
        double since=_now-_lastDisplay;
        bool reset=_paused || _modal!="" || Recording || Has("capture") || Has("smoke");
        bool full=reset || urgent || _lastDisplayHour<0 || Game.TotalHours<_lastDisplayHour ||
            (since>=(_map.Software?.32:.085) && (S.Day!=_lastDisplayHour/24 ||
            _lastDisplayRevision!=S.Revision || _panel!="" || _team.Count>0 || S.Battles.Count>0));
        if(full)
        {
            _lastDisplayHour=Game.TotalHours;_lastDisplayRevision=S.Revision;_lastDisplay=_now;
            RequestRedraw();
        }
        else
        {
            if(SeparateClock)_civilTime.QueueRedraw();
            if(since>=(_map.Software?.16:.065))MapChanged();
        }
    }

    private void Jump(int days)=>JumpHours(24*days);
    private void SingleHour()
    {
        _paused=true;
        JumpHours(1);
    }
    private void JumpHours(int hours)
    {
        if(!Recording && !_synchronous)InterruptPlayback();
        FinishBatch(Rules().Run(Game,hours));
    }
    private void FinishBatch(ClockResult result)
    {
        AfterTurn(result.Contact!=0);
        if(result.Interrupted)_ticks=0;
        if(result.Contact==0)return;
        _paused=true;
        if(_modal!="")return;
        _returnAfterContact=_panel=="army"?_team.ToArray():[];
        BattleView(result.Contact);_tab=4;
        Notify("已接敌，选择战术或按空格继续。");
    }

    private void AutomaticSave()
    {
        if(!Rules().Autosave || S.Day==0 || S.Hour!=0 || S.Day%90!=0 || S.Day==_lastAutomatic)return;
        _lastAutomatic=S.Day;
        string path=_desk.PathFor("autosave");
        var frozen=Game.Fork();
        var prior=_autosaving;
        _autosaving=Task.Run(async ()=>
        {
            if(prior!=null)await prior.ConfigureAwait(false);
            frozen.Save(path);
        });
    }

    private void CheckSave(bool closing=false)
    {
        if(_autosaving==null || !closing && !_autosaving.IsCompleted)return;
        try{_autosaving.GetAwaiter().GetResult();}
        catch(Exception ex)
        {
            GD.PushError(ex.ToString());
            if(!closing)Notify("自动存档失败，战局仍在内存中。请检查磁盘。",true);
        }
        _autosaving=null;
    }
}
