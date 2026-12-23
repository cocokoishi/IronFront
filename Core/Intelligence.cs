using static IronFront.Core.Catalog;

namespace IronFront.Core;

public readonly record struct StrengthBand(int Low,int High)
{
    public double Estimate=>(Low+High)*.5;
    public string Display=>Low==High?Low.ToString("N0"):$"{Low:N0}–{High:N0}";
}

public sealed record ForceEstimate(string Observer,string Subject,bool Shared,double Confidence,
    int Adjacent,int Visible,int Photos,StrengthBand Divisions,StrengthBand Mills,
    StrengthBand Airframes,StrengthBand Fleet,string Evidence);

public sealed partial class Simulation
{
    // Visual contact and dated reconnaissance are deliberately distinct.
    // Seeing a column two days ago cannot reveal its present destination.
    public bool InSight(Country observer,Country subject,int tile)
    {
        if(Allies(observer,subject))return true;
        foreach(int neighbor in Map[tile].Adjacent)if(_holder[neighbor]==observer)return true;
        foreach(var unit in observer.Armies)if(!unit.Afloat && Distance(unit.At,tile)<200)return true;
        return false;
    }

    private static StrengthBand Observation(int number,int minimum,int scale,double confidence,bool shared)
    {
        if(shared)return new(number,number);
        int width=Math.Max(1,(int)Math.Ceiling((1-confidence)*Math.Max(scale,number*.66)));
        int split=Math.Max(1,(int)Math.Pow(10,Math.Floor(Math.Log10(width))));
        width=((width+split-1)/split)*split;
        int low=number/width*width;
        return new(Math.Max(minimum,low),low+width-1);
    }

    public ForceEstimate Intelligence(Country observer,Country subject,bool reveal=false)
    {
        bool shared=reveal || Allies(observer,subject);
        int seen=0,n=0;
        foreach(var a in subject.Armies)
            if(shared || !a.Afloat && InSight(observer,subject,a.At)){seen+=a.Divisions;n++;}
        int adjacent=Border(observer,subject).Select(x=>x.From).Distinct().Count();
        bool trade=S.Agreements.Any(r=>r.Matches(observer.Tag,subject.Tag) && r.Kind is "trade" or "aid");
        bool attach=Agreement(observer.Tag,subject.Tag,"access") || Agreement(observer.Tag,subject.Tag,"pact");
        int photos=observer.Reports.Count(r=>r.Target==subject.Tag && r.Quality>=.32 && D-r.Day<=8);
        double confidence=shared?1:Limit(.22+(observer.Has("radio")?.06:0)+(observer.Has("radar")?.04:0)+
            (trade?.09:0)+(attach?.11:0)+(adjacent>0?.11:0)+(subject.Def.GreatPower?.065:0)+
            Math.Min(.23,seen*.008)+Math.Min(.19,photos*.053),.20,.91);
        string evidence=shared?(observer==subject?"本国军籍":Allies(observer,subject)?"盟军通报":"公开局势"):
            string.Join("、",new[]{adjacent>0?"边境观察":"公开报道",trade?"贸易往来":"",attach?"外交协定":"",
                n>0?$"目视 {n} 支部队":"",photos>0?$"近期航报 {photos} 份":""}.Where(x=>x!=""));
        return new(observer.Tag,subject.Tag,shared,confidence,adjacent,seen,photos,
            Observation(subject.Divisions,seen,5,confidence,shared),
            Observation(subject.Mills,0,5,confidence,shared),
            Observation((int)ReadyPlanes(subject),0,100,confidence,shared),
            Observation((int)subject.Ships,0,6,confidence,shared),evidence);
    }

    // Use the centre of a band in cabinet deliberations. The target's exact
    // organization, staff assignments and equipment deficits are not inputs.
    private double EstimatedPower(Country observer,Country target)
    {
        if(!target.Active)return 0;
        var report=Intelligence(observer,target);
        if(report.Shared)return Potential(target);
        double mobilized=target.AtWar?.88:.77;
        return report.Divisions.Estimate*mobilized+report.Mills.Estimate*.48+
            report.Airframes.Estimate/190+report.Fleet.Estimate*.04;
    }
}

public sealed record PatrolSighting(int At,int Day,int Divisions,int Mobile,int Rail,int Fort);
public sealed record PhotoReport(int Day,int Wing,int Home,int At,string Target,int Radius,string Weather,
    double Aircraft,double Lost,double Quality,PatrolSighting[] Positions);

public sealed partial class Simulation
{
    public PatrolSighting? LastSighting(Country viewer,int tile)
    {
        for(int i=viewer.Reports.Count-1;i>=0;i--)
        {
            var report=viewer.Reports[i];
            if(D-report.Day>14)break;
            foreach(var seen in report.Positions)if(seen.At==tile)return seen;
        }
        return null;
    }
}
