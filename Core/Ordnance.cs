using System.Text.Json.Serialization;
using static IronFront.Core.Catalog;

namespace IronFront.Core;

// One load is the ammunition an ordinary infantry division would expend in
// one full day of combat. Magazines store loads per division, not a percentage.
// Dividing a formation therefore divides the inventory without minting shells.
public sealed class AmmunitionDepot
{
    public bool Automatic=true;
    public int Share=4;
    public double Stock,Produced,Issued,Requested,Expended,Tempo,Current;
}

public sealed partial class Army
{
    public double Magazine,LastIssue;
    [JsonIgnore] public double DailyRounds=>Design is { } plan?
        Math.Max(.38,plan.Infantry*.09+plan.Artillery*.285+plan.Armor*.21+plan.Motor*.116+plan.Marine*.115):
        Type switch {"militia"=>.57,"motor"=>1.14,"armor"=>1.72,"marines"=>1.08,_=>1};
    [JsonIgnore] public double FireDays=>Magazine/DailyRounds;
    [JsonIgnore] public double Carried=>Magazine*Divisions;
}

public sealed record OrdnanceReport(string Tag,bool Automatic,int Share,int Suggested,double Stock,
    double Daily,double Sent,double Used,double Average,double Carried,double FullDay,int Short,int Total,
    double Output,double ExpectedSteel,int ProposedShare,double Balance,int Horizon)
{
    [JsonIgnore] public string Summary=>$"{Tag}   军工占比 {Share}%   建议 {Suggested}%   中央库存 {Stock:N1} 份\n"+
        $"过去一天入库 {Daily:N1}    发往部队 {Sent:N1}    实际开火 {Used:N1}\n"+
        $"随军 {Carried:N1}    全军齐射一天 {FullDay:N1}    不足一天 {Short} / {Total} 师";
}

public sealed partial class Simulation
{
    public const double Magazines=4;
    public const int AmmunitionLimit=60;
    private static void InitialMagazines(Country side)
    {
        double full=0;
        foreach(var army in side.Armies)
        {
            double daily=army.DailyRounds;
            army.Magazine=Magazines*daily;
            army.LastIssue=0;full+=daily*army.Divisions;
        }
        side.Ordnance=new(){Stock=full*(3.8+side.Readiness*3.6)};
    }

    private static double ShellRate(Country side,double rate,int share,double steel)=>
        rate*share*.01*(.24+.76*steel)*(side.Has("tooling")?2.75:2.4);

    // The same procurement officer is available to a human and the AI.
    // Keep a rolling reserve for new attacks. Do not build the stockpile
    // indefinitely once the troops and the arsenal both have enough.
    public static int SuggestAmmo(Country c)
    {
        var depot=c.Ordnance;
        if(c.Mills<=0)return 0;
        double full=0,carried=0;
        foreach(var a in c.Armies)
        {
            full+=a.DailyRounds*a.Divisions;carried+=a.Carried;
        }
        if(full<=0)return 0;
        double pace=Math.Max(depot.Tempo,full*(c.AtWar?.066:.002));
        double target=c.AtWar?Math.Max(70*pace,full*8):full*(c.Def.Expansionist?10:7);
        double relief=Math.Max(0,full*Magazines-carried);
        double gap=target+relief-depot.Stock;
        if(gap<=0 && pace<full*.01)return 0;
        double demand=Math.Max(0,pace+gap/(c.AtWar?53:165));
        double perPoint=ShellRate(c,MillRate(c),1,c.SteelSupply);
        int reserve=depot.Stock<pace*7?46:36;
        return Math.Clamp((int)Math.Ceiling(demand/Math.Max(.0001,perPoint)),0,c.AtWar?reserve:14);
    }

    public static OrdnanceReport Munitions(Country c,int? proposal=null)
    {
        var store=c.Ordnance;
        int share=proposal??store.Share;
        double rate=MillRate(c);
        double day=ShellRate(c,rate,share,c.SteelSupply);
        double need=SteelNeed(c,rate,c.Production,share);
        double full=0,issued=0;
        int below=0;
        foreach(var a in c.Armies)
        {
            issued+=a.Carried;
            full+=a.DailyRounds*a.Divisions;
            if(a.FireDays<1)below+=a.Divisions;
        }
        double drain=store.Tempo-day;
        int days=drain<=.0001?-1:(int)Math.Min(1000000,Math.Floor(store.Stock/drain));
        return new(c.Tag,store.Automatic,store.Share,SuggestAmmo(c),store.Stock,store.Produced,store.Issued,
            store.Expended,store.Tempo,issued,full,below,c.Divisions,day,need,share,-drain,days);
    }

    public Result AmmunitionPolicy(Country c,int? percent)
    {
        if(!c.Active || percent is <0 or >AmmunitionLimit)return Result.No("炮弹与枪弹占军工产能的 0 至 60%");
        var store=c.Ordnance;
        store.Automatic=percent==null;
        store.Share=percent??SuggestAmmo(c);
        return Result.Yes((store.Automatic?"恢复自动调配":"已调整弹药生产")+$"   占军工 {store.Share}%");
    }

    private void OpenDepot(Country c)
    {
        var o=c.Ordnance;
        o.Tempo=.916*o.Tempo+.084*o.Expended;
        if(c.AtWar && o.Issued+.01<o.Requested*.65 && (c.Tag==S.Player || c.Def.GreatPower) &&
            Mark("ammunition/"+c.Tag,90))
            Report("shell_gap",c.Tag,note:$"各部队昨日申请 {o.Requested:N1} 份，实际发出 {o.Issued:N1} 份。");
        if(o.Automatic && (D%35==0 || c.WarDays==1 || c.AtWar && D%7==0))
            o.Share=SuggestAmmo(c);
        o.Requested=o.Produced=o.Issued=0;
        o.Expended=o.Current;o.Current=0;
    }

    private static double IssueLimit(Army a)
    {
        if(a.Afloat || a.Retreat!=null || a.Distance>=39999 || a.Issued<=0)return 0;
        double space=Math.Max(0,Magazines*a.DailyRounds-a.Magazine);
        return Math.Min(space,1.42*a.DailyRounds*a.Request*a.Issued);
    }

    private static void LoadMagazines(Country c)
    {
        var depot=c.Ordnance;
        // Cargo amounts are bounded by the tonnage already assigned to
        // each formation. No second train or priority from iteration order.
        foreach(var army in c.Armies)
        {
            army.LastIssue=IssueLimit(army);
            depot.Requested+=army.LastIssue*army.Divisions;
        }
        if(depot.Requested<=0)return;
        double share=Math.Min(1,depot.Stock/depot.Requested);
        foreach(var army in c.Armies)
        {
            army.LastIssue*=share;
            army.Magazine+=army.LastIssue;
        }
        depot.Issued=depot.Requested*share;
        depot.Stock=Math.Max(0,depot.Stock-depot.Issued);
    }

    private double Volley(Engagement e,Army a,Contingent t,bool attack,BattleWing side)
    {
        var instruction=e.Direction(attack?e.Attacker:e.Defender,D,Hour);
        double tempo=instruction?.Code switch
        {
            "barrage"=>1.58,"riposte"=>1.26,"flank"=>1.1,"probe"=>.61,"elastic"=>.72,_=>1
        };
        double rate=tempo*(attack?1.03:.86)*(.25+.75*a.Strength);
        t.RequestedRounds=a.DailyRounds*t.Committed*rate;
        double available=Math.Min(a.Carried,t.RequestedRounds);
        side.RequestedRounds+=t.RequestedRounds;
        side.AvailableRounds+=available;
        t.Loaded=available;
        return t.RequestedRounds>0?available/t.RequestedRounds:1;
    }

    // Only a defended exchange actually fires the quoted rounds. A preview,
    // march into an empty field, or passage in reserve never spends them.
    private void OpenFire(Engagement e,double share,FireReturn live)
    {
        foreach(var t in e.Troops)
        {
            if(t.Committed==0 || t.Left>=0)continue;
            var owner=C(t.Tag);
            var unit=owner.Armies.Find(a=>a.Id==t.Unit);
            if(unit==null || unit.At!=t.At || unit.Retreat!=null)continue;
            if(t.Role=="defend")live.NeedB+=t.RequestedRounds*share;else live.NeedA+=t.RequestedRounds*share;
            if(t.Loaded<=0)continue;
            double amount=Math.Min(unit.Carried,t.Loaded*share);
            unit.Magazine=Math.Max(0,unit.Magazine-amount/unit.Divisions);
            t.Expended+=amount;
            if(Hour==0)owner.Ordnance.Expended+=amount;
            else owner.Ordnance.Current+=amount;
            if(t.Role=="defend")live.SpentB+=amount;else live.SpentA+=amount;
        }
    }
}
