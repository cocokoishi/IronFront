using static IronFront.Core.Catalog;
namespace IronFront.Core;

// A note is part of the saved campaign. Neither an invitation nor a political
// signature schedules a later war. Each consequent step has to qualify anew.
public enum NoteStatus { Draft, Sent, Signed, Declined, Withdrawn, Lapsed }
public sealed class DiplomaticNote
{
    public string Key="",Context="",Outcome="";
    public int Opened,Sent=-1,Due,Closed=-1,At,Notice;
    public int OpenedHour,SentHour,DueHour,ClosedHour;
    [System.Text.Json.Serialization.JsonIgnore] public int DueAt=>Due*24+DueHour;
    public int[] Parcels=[];
    public NoteStatus State;
    [System.Text.Json.Serialization.JsonIgnore] public bool Pending=>State is NoteStatus.Draft or NoteStatus.Sent;
}
public sealed record Negotiation(string Key,string From,string To,int Cost,int Delay,int Reply,
    string Title,string Text,string Sign,string Refuse)
{
    public bool Internal=>From==To;
    public bool Includes(string tag)=>From==tag || To==tag;
}
public sealed record ConferenceView(Negotiation Terms,string Block,string Evidence,int At,int[] Parcels,DiplomaticNote? Note)
{
    public bool PublicOnly { get; init; }
    public string Id=>Note is {Pending:false} record?Terms.Key+"/"+record.Opened:Terms.Key;
    public bool Available=>!PublicOnly && Block.Length==0 && Note==null;
    public string State=>Note?.State switch
    {
        NoteStatus.Signed=>"已通过",NoteStatus.Declined=>"已拒绝",NoteStatus.Withdrawn=>"已撤回",
        NoteStatus.Lapsed=>"已失效",NoteStatus.Sent=>"等待答复",NoteStatus.Draft=>"等待授权",
        _=>PublicOnly?"未公开":Available?"可提议":"条件未齐"
    };
}

public sealed partial class Simulation
{
    public static readonly Dictionary<string,Negotiation> Negotiations=Rows("Negotiations")
        .Select(r=>new Negotiation(r[0],r[1],r[2],int.Parse(r[3]),int.Parse(r[4]),int.Parse(r[5]),r[6],r[7],r[8],r[9]))
        .ToDictionary(x=>x.Key,StringComparer.OrdinalIgnoreCase);
    private DiplomaticNote? Note(string key)=>S.Notes.FindLast(n=>n.Key==key);
    public bool Signed(string key)=>Note(key)?.State==NoteStatus.Signed;
    private void FileAway(DiplomaticNote note)
    {
        if(note.Pending || !S.Notes.Remove(note))return;
        S.PriorNotes.Add(note);
        S.Timers.Remove("note/"+note.Key);
        S.Revision++;
    }
    private bool Declined(string key)=>Note(key)?.State==NoteStatus.Declined;
    private bool Settled(string key)=>Note(key)?.State is NoteStatus.Signed or NoteStatus.Declined;
    private bool OnTable(string key)=>Note(key)?.Pending==true;
    private bool Discussing(string side)=>S.Notes.Any(n=>n.Pending && Negotiations[n.Key].Includes(side));
    private bool Held(string side,int at)=>C(side).Active && Controller(at).Tag==side;
    private bool Held(string side,string city)=>Held(side,Find(city));

    public ConferenceView Conference(string key)
    {
        var t=Negotiations[key];
        var a=C(t.From);var b=C(t.To);
        var file=Note(t.Key);
        if(file!=null && !file.Pending)return new(t,file.Outcome,file.Context,file.At,file.Parcels,file);
        var conditions=Situation(t);
        string block=!a.Active || !b.Active?"当事政府已经停止运作":
            S.Exercise!=null?"独立演习期间暂停外交谈判":conditions.Block;
        if(block=="" && file==null && (Discussing(a.Tag) || Discussing(b.Tag)))block="外交代表正在处理另一份照会";
        if(block=="" && file?.State!=NoteStatus.Sent && a.Power<t.Cost)block=$"{a.Name}还需 {Math.Ceiling(t.Cost-a.Power)} 政治点";
        return new(t,block,conditions.Evidence,conditions.At,conditions.Tiles,file);
    }

    public IEnumerable<ConferenceView> Conferences(string tag="",bool closed=false)
    {
        foreach(var t in Negotiations.Values)
            if((tag=="" || t.Includes(tag)) && (Note(t.Key) is {Pending:false})==closed)yield return Conference(t.Key);
    }

    private readonly record struct NegotiatingPosition(string Block,string Evidence,int At,int[] Tiles,bool AwaitMuster=false);
    private static string ParcelText(int[] land)
    {
        if(land.Length==0)return "";
        var names=land.Select(i=>Map[i].Hub).Distinct().Take(3).Select(i=>Map[i].Name);
        return "涉及"+string.Join("、",names)+$"附近共 {land.Length} 格。";
    }

    private Result ValidNote(DiplomaticNote n)
    {
        if(!n.Pending)return Result.No("议案已经关闭");
        var view=Conference(n.Key);
        if(view.Block!="")return Result.No(view.Block);
        if(n.At!=view.At || !n.Parcels.SequenceEqual(view.Parcels))return Result.No("谈判地区的控制权已经改变，原议案失效");
        return Result.Yes(view.Evidence);
    }

    public Result Propose(string key)
    {
        if(!Negotiations.TryGetValue(key,out var t))return Result.No("请用 talks 列出有效议题");
        if(S.Player!=t.From)return Result.No("只有"+Name(t.From)+"可以发起这项议案");
        var v=Conference(t.Key);
        if(v.Note is {State:NoteStatus.Draft,Notice:>0} draft)
            return Decide(draft.Notice,"a");
        if(!v.Available)return Result.No(v.Note!=null?"该议案"+v.State:v.Block);
        var n=OpenFile(v);
        // Internal issues also need an explicit vote, even if opened from the CLI.
        if(t.Internal){InviteCabinet(t,n);return Result.Yes("已提交内阁，议题 #"+n.Notice);}
        return Submit(t,n);
    }

    private DiplomaticNote OpenFile(ConferenceView v)
    {
        var n=new DiplomaticNote{Key=v.Terms.Key,Opened=D,OpenedHour=Hour,Due=D+14,DueHour=Hour,At=v.At,Parcels=v.Parcels,Context=v.Evidence};
        S.Notes.Add(n);
        return n;
    }

    private Result Submit(Negotiation t,DiplomaticNote n)
    {
        var valid=ValidNote(n);
        if(!valid.Ok)return valid;
        C(t.From).Power-=t.Cost;
        n.Sent=D;n.SentHour=Hour;n.State=NoteStatus.Sent;n.Due=D+t.Reply;n.DueHour=Hour;n.Notice=0;
        n.Context=valid.Message;
        Report("dispatch",t.From,t.To,n.At,t.Text+ParcelText(n.Parcels),t.Title,2);
        if(S.Player==t.To && !AI(C(t.To)))InviteCabinet(t,n);
        return Result.Yes($"已向{Name(t.To)}提交「{t.Title}」，支出 {t.Cost} 政治点");
    }

    private void InviteCabinet(Negotiation t,DiplomaticNote n)
    {
        bool receiver=n.State==NoteStatus.Sent;
        string side=receiver?t.To:t.From;
        if(side!=S.Player || n.Notice!=0 || !C(side).Active)return;
        var q=new Incident{Tag=side,Key="negotiation",Brief=t.Key,At=n.At,Other=t.Internal?"":receiver?t.From:t.To,
            Requester=t.From,Expire=n.Due,ExpireHour=n.DueHour};
        var d=ReviewNote(q).Decision;
        var notice=Report("cabinetnote",side,q.Other,n.At,d.Body+" 答复期限为 "+Format(q.Expire,q.ExpireHour)+"。",d.Title,2);
        q.Id=n.Notice=notice.Id;
        S.Choices.Add(q);
    }

    private ChoiceReview ReviewNote(Incident q)
    {
        var t=Negotiations[q.Brief];var n=Note(t.Key)!;
        bool proposing=n.State==NoteStatus.Draft && !t.Internal;
        var valid=ValidNote(n);
        var (yes,reason)=proposing?Initiative(t):Response(t);
        string context=SharesGround(C(t.From))?(valid.Ok?valid.Message:n.Context):"";
        var terms=new Dilemma(t.Title,t.Text+context,
            proposing?$"发出照会 · 政治点 −{t.Cost}":t.Sign,proposing?"撤回提议":t.Refuse,"b");
        return new(terms,yes && valid.Ok?"a":"b",valid.Ok?reason:valid.Message,valid.Ok?"":valid.Message,"",
            proposing?"对方仍可以拒绝。"+t.Sign:AcceptanceEffect(t,n),proposing?"停止本轮交涉，保留政治点。":RefusalEffect(t));
    }

    private Result AnswerNote(Incident q,bool agree)
    {
        if(!Negotiations.TryGetValue(q.Brief,out var t) || Note(t.Key) is not {Pending:true} n || n.Notice!=q.Id)
            return Result.No("这项交涉已结束");
        if(!ValidNote(n).Ok)
        {
            if(agree)return Result.No("条件已改变");
            return Lapse(n,"谈判条件已改变");
        }
        if(n.State==NoteStatus.Draft && !t.Internal)
        {
            if(agree)return Submit(t,n);
            FinishNote(n,NoteStatus.Withdrawn,"提议方决定暂缓交涉");
            return Result.Yes(n.Outcome);
        }
        return Conclude(n,agree);
    }

    private void FinishNote(DiplomaticNote n,NoteStatus state,string reason)
    {
        n.State=state;n.Closed=D;n.ClosedHour=Hour;n.Outcome=reason;
        if(n.Notice!=0)S.Choices.RemoveAll(q=>q.Id==n.Notice);
        n.Notice=0;
    }
    private Result Lapse(DiplomaticNote n,string why)
    {
        var t=Negotiations[n.Key];
        FinishNote(n,NoteStatus.Lapsed,why);
        if(n.Sent>=0 || t.Includes(S.Player))Report("lapsed",t.From,t.Internal?"":t.To,n.At,why,t.Title);
        return Result.Yes(why);
    }

    private Result Conclude(DiplomaticNote n,bool yes)
    {
        var t=Negotiations[n.Key];
        var valid=ValidNote(n);
        if(!valid.Ok)return Lapse(n,valid.Message);
        if(yes && t.Internal)C(t.From).Power-=t.Cost;
        string choice=yes?t.Sign:t.Refuse;
        FinishNote(n,yes?NoteStatus.Signed:NoteStatus.Declined,choice);
        Perform(t,n,yes);
        S.Revision++;
        return Result.Yes(t.Title+" · "+choice);
    }

    private static int AnswerTime(DiplomaticNote n,Negotiation terms)=>
        (n.Sent>=0?n.Sent*24+n.SentHour:n.Opened*24+n.OpenedHour)+Math.Max(1,terms.Reply*12);

    // A daily review can cancel a proposal when its premises disappear.
    // Between reviews wake only on delivery, a scheduled reply or expiry.
    private bool MailDue()
    {
        foreach(var n in S.Notes)
        {
            if(!n.Pending || n.Notice>0)continue;
            var t=Negotiations[n.Key];
            if(n.DueAt==TotalHours || AnswerTime(n,t)==TotalHours ||
                (n.Sent>=0?n.Sent*24+n.SentHour:n.Opened*24+n.OpenedHour)+1==TotalHours)return true;
        }
        return false;
    }

    private void ReviewNotes()
    {
        if(S.Exercise!=null)return;
        if(Note("armistice") is {State:NoteStatus.Lapsed} old && RenewFrenchRequest(old))FileAway(old);
        foreach(var n in S.Notes.Where(n=>n.Pending).ToArray())
        {
            var t=Negotiations[n.Key];
            var valid=ValidNote(n);
            if(!valid.Ok)
            {
                // A changing muster is neither a refusal nor a territorial
                // settlement. A private staff draft can go back for revision.
                // A submitted bill stays voteable (or explicitly rejectable)
                // until its announced deadline. No vote is ever overwritten.
                if(t.Internal && Situation(t).AwaitMuster && n.At==Situation(t).At)
                {
                    if(n.Notice>0 || TotalHours<n.DueAt)continue;
                    if(AI(C(t.From)))
                    {
                        S.Notes.Remove(n);S.Timers["note/"+t.Key]=D;
                        continue;
                    }
                }
                Lapse(n,valid.Message);continue;
            }
            if(n.Notice>0 && S.Choices.All(q=>q.Id!=n.Notice))n.Notice=0;
            var c=C(n.State==NoteStatus.Sent?t.To:t.From);
            if(n.Notice>0)continue;
            if(!AI(c))
            {
                if(c==Player && TotalHours<=n.DueAt)InviteCabinet(t,n);
                else if(TotalHours>n.DueAt)Lapse(n,"授权期限已过");
                continue;
            }
            if(n.State==NoteStatus.Draft && !t.Internal)
            {
                if(Initiative(t).Yes)Submit(t,n);
                else FinishNote(n,NoteStatus.Withdrawn,"提议方终止交涉");
            }
            else if(TotalHours>=AnswerTime(n,t))Conclude(n,Response(t).Yes);
        }
    }

    private void RegionalSession()
    {
        if(S.Exercise!=null)return;
        if(D%7==0){NorthernDeployment();RestoreAthens();}
        ReviewSinoJapanese();
        ReviewNile();
        ReviewIndochina();
    }

    private void DiplomaticSession()
    {
        if(S.Exercise!=null || !S.GlobalAI)return;
        foreach(var t in Negotiations.Values)
        {
            if(Note(t.Key)!=null || !C(t.From).Active || !C(t.To).Active)continue;
            var v=Conference(t.Key);
            string timer="note/"+t.Key;
            if(!v.Available)
            {
                // A conference can keep its place in the queue while diplomats
                // finish another note. Strategic changes reset preparation.
                if(S.Timers.ContainsKey(timer) && Situation(t).Block!="")S.Timers.Remove(timer);
                continue;
            }
            if(!S.Timers.TryGetValue(timer,out int since))S.Timers[timer]=since=D;
            if(D-since<t.Delay)continue;
            var actor=C(t.From);
            if(actor!=Player && !AI(actor) || AI(actor) && !Initiative(t).Yes)continue;
            var file=OpenFile(v);
            if(!AI(actor))InviteCabinet(t,file);
            else if(!t.Internal)Submit(t,file);
        }
        RegionalOperations();
    }
}
