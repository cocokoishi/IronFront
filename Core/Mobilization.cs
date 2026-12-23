using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed record LawOption(bool Draft,int Level,string Name,int Cost,string Restriction,double Stability,
    double Civil,double Military,double Reserves,double Pending,double OverQuota,double Intake,int Days)
{
    public bool Available=>Restriction=="";
}

public sealed record ManpowerReport(string Tag,double Population,double Serving,double Training,double Needed,
    double Reserves,double Losses,double Ordered,double Pending,double OverQuota,double Today,
    double Intake,int Days,double Maturing,double Balance30)
{
    public string Summary=>$"现役 {Serving:N0}   训练中 {Training:N0}   可用 {Reserves:N0}   缺员 {Needed:N0}\n"+
        $"待报到 {Pending:N0}   超额在役 {OverQuota:N0}   今日报到 {Today:N0}   "+
        (Days>0?$"约 {Days} 天完成":"无待执行的征召");
}

public sealed partial class Simulation
{
    // The signed balance represents either uncalled cohorts or people kept
    // on duty above a newly reduced quota. Raising a law must settle that
    // liability before it can make a single new recruit available.
    private static void ReleasePersonnel(Country c,double amount)
    {
        if(c.DraftBalance<0 && amount>0)
        {
            double discharged=Math.Min(-c.DraftBalance,amount);
            c.DraftBalance+=discharged;
            amount-=discharged;
        }
        c.Reserves+=amount;
    }

    private static double IntakeLimit(Country c,double stability)
    {
        double admin=(.49+.0037*stability+.0023*c.Support)*(.62+.38*c.IndustryHealth);
        double districts=Limit(1-c.VictoryLoss*.84,.22,1);
        double staffing=admin*districts;
        return Math.Max(8,Math.Floor(c.Population*(c.AtWar?.000215:.000136)*staffing));
    }

    private static int CallDays(double amount,double rate)=>
        (int)Math.Min(1000000,Math.Ceiling(Math.Max(0,amount-.00001)/rate));

    public ManpowerReport Personnel(Country c)
    {
        double rate=IntakeLimit(c,c.Stability);
        double pending=Math.Max(0,c.DraftBalance),debt=Math.Max(0,-c.DraftBalance);
        double daily=c.Population*.000023*c.DraftFraction;
        double shortage=Missing(c.Armies).Men;
        double trained=c.Recruits.Sum(r=>(r.Design?.Men??Army.Size(r.Kind))*r.Count);
        double returning=c.Home.Wards.Where(t=>t.Due<=D+30).Sum(t=>t.People);
        double incoming=Math.Min(pending,rate*30)+Math.Max(0,daily*30+returning-debt);
        return new(c.Tag,c.Population,c.Fielded,trained,shortage,c.Reserves,c.Losses,c.DraftBatch,pending,
            debt,c.Reporting,rate,CallDays(pending,rate),daily,c.Reserves+incoming-shortage);
    }

    public LawOption Bill(Country c,bool draft,int level)
    {
        var names=draft?DraftNames:EconomyNames;
        if(level<0 || level>=names.Length)throw new ArgumentOutOfRangeException(nameof(level));
        int current=draft?c.Conscription:c.Economy;
        int diff=level-current;
        int cost=diff==0?0:35+15*Math.Abs(diff);
        string blocked=diff==0?"现行法令":!c.Active?"无法独立签署法令":
            diff>0 && level>=4 && !c.AtWar && !S.FreeDiplomacy?"需要处于战争中":
            diff>0 && level>=3 && !c.AtWar && c.Support<65 && !S.FreeDiplomacy?"需要战争支持度 65 或处于战争中":
            c.Power<cost?$"需要 {cost} 政治点":"";
        double balance=c.DraftBalance;
        double available=c.Reserves;
        if(draft && diff!=0)
        {
            balance+=(DraftRates[level]-DraftRates[current])*c.Population;
            if(balance<0)
            {
                double released=Math.Min(available,-balance);
                available-=released;balance+=released;
            }
            if(Math.Abs(balance)<.00001)balance=0;
        }
        double stable=diff==0?c.Stability:Limit(c.Stability-(draft?2.3:1.7)*diff,5,98);
        int economy=draft?c.Economy:level;
        int levy=draft?level:c.Conscription;
        double intake=IntakeLimit(c,stable);
        return new(draft,level,names[level],cost,blocked,stable,CivilRate(c,economy,levy,stable),
            MillRate(c,economy,levy,stable),available,Math.Max(0,balance),Math.Max(0,-balance),
            intake,CallDays(balance,intake));
    }

    public LawOption[] LawOptions(Country c)=>DraftNames.Select((_,i)=>Bill(c,true,i))
        .Concat(EconomyNames.Select((_,i)=>Bill(c,false,i))).ToArray();

    private void Enroll(Country c)
    {
        ReleasePersonnel(c,c.Population*.000023*c.DraftFraction);
        c.Reporting=0;
        if(c.DraftBalance<=0)return;
        c.Reporting=Math.Min(c.DraftBalance,IntakeLimit(c,c.Stability));
        c.Reserves+=c.Reporting;c.DraftBalance-=c.Reporting;
        if(c.DraftBalance<=.00001)
        {
            c.DraftBalance=0;
            if(c.Tag==S.Player && c.DraftBatch>=1000)
                Report("muster",c.Tag,at:c.GovernmentAt,note:$"本批已报到 {c.DraftBatch:N0} 人。训练队列和在役补员将继续占用后备人员。");
            c.DraftBatch=0;
        }
    }
}
