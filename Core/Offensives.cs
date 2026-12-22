using System.Text.Json.Serialization;
using static IronFront.Core.Catalog;

namespace IronFront.Core;

// A theatre can concentrate on one operational objective at a time.
// The commander trades a narrower frontage and exposed flanks for a short
// period of local superiority. Preparations, stocks and exhaustion persist.
public sealed class Offensive
{
    public int Goal, Staging, LastFailure, Setbacks, NextReview, Started=-1, Launched=-1;
    public double Preparation, FuelCost, ProgressKm, DistanceKm;
    public string Reason="", LastResult="";
    public bool IsOrder, CapitalHeld;
    [JsonIgnore] public bool Active=>Goal!=0;
    [JsonIgnore] public bool Advancing=>Active && Launched>=0;
    [JsonIgnore] public string Stage=>!Active?"待命":Advancing?"集中突击":Preparation<1?"积蓄物资":"等待战机";
}

public sealed partial class Simulation
{
    public sealed record Objective(int At,string Name,double Score,double Distance,string Reason);

    public IEnumerable<Objective> Objectives(Country a,Country b)
    {
        var line=ContactLine(a,b);
        return line.Count==0?[]:RankObjectives(a,b,line).OrderByDescending(x=>x.Score);
    }

    private IEnumerable<Objective> RankObjectives(Country a,Country b,List<Edge> edges)
    {
        double risk=OilRisk(a);
        foreach(int i in Lands(b.Tag))
        {
            var place=Map[i];
            var raw=Accessible(i);
            var transit=Passing(i);
            if(place.Value<4 && transit.Oil+raw.Oil<8)continue;
            double km=edges.Min(e=>Distance(e.From,i));
            if(km>SupplyReach(a)*.85)continue;
            double oil=transit.Oil+raw.Oil*.64;
            double industry=transit.Steel+raw.Steel*.55;
            double rubber=transit.Rubber+raw.Rubber*.6;
            if(oil+industry*.4+rubber<4 || !Ready("detour/"+a.Tag+"/"+i,360))continue;
            double rail=R(i).Rail;
            double weight=place.Value*.88+(place.Flags.Contains('i')?4:0)+(place.River?1:0)+rail*.23;
            double fuel=Math.Sqrt(oil)*(.85+3.8*risk);
            double steel=Math.Sqrt(industry)*(.4+.32*(1-a.SteelSupply));
            double latex=Math.Sqrt(rubber)*(.47+.7*(1-a.RubberSupply));
            double penalty=Obstacle(a,b,i)*.65+km/170+R(i).Damage*3;
            double score=weight+fuel+steel+latex-penalty;
            string motive=fuel>=Math.Max(steel,latex)?"油料":steel>latex?"钢材":"橡胶";
            double throughput=fuel>=Math.Max(steel,latex)?transit.Oil:steel>latex?transit.Steel:transit.Rubber;
            string purpose=throughput>1?$"日转运{motive} {throughput:0.0} 单位":motive+"产地";
            if(place.Tag==a.Tag){score+=6;purpose="收复本土"+purpose;}
            yield return new Objective(i,place.Name,Math.Round(score,2),Math.Round(km),
                $"{purpose}，距现有战线约 {km:0} 千米，战略价值 {place.Value}");
        }
    }

    private void Finish(Offensive plan,Country c,string result)
    {
        S.Timers["detour/"+c.Tag+"/"+plan.Goal]=D;
        plan.NextReview=D+144;
        plan.Goal=plan.Staging=0;
        plan.LastResult=result;
        plan.Setbacks=0;plan.CapitalHeld=false;
    }

    private void Direction(War w,Country a,Country b,List<Edge> edges,double relative)
    {
        var plan=w.For(a.Tag);
        if(edges.Count==0)
        {
            if(plan.Active)Finish(plan,a,"陆上接触已经中断");
            return;
        }
        int ordered=a.Priority>0 && R(a.Priority).Control==b.Tag?a.Priority:0;
        if(plan.Active && (R(plan.Goal).Control!=b.Tag || plan.IsOrder && plan.Goal!=ordered ||
            !plan.IsOrder && (!AI(a) || ordered!=0)))
        {
            bool taken=R(plan.Goal).Control==a.Tag;
            Finish(plan,a,taken?"预定目标已控制":"更改指挥方针");
        }
        if(!plan.Active)
        {
            int goal=ordered;
            string note="玩家指定的主攻方向";
            if(goal==0)
            {
                // A costly failed offensive invites a review of alternative
                // industrial and transport targets, regardless of geography.
                if(!AI(a) || !plan.CapitalHeld || plan.NextReview>D || a.VictoryLoss>.1 ||
                    a.Divisions<45 || relative<.68 || a.Consumption<8)return;
                plan.NextReview=D+32;
                var choice=RankObjectives(a,b,edges).Where(o=>o.At!=b.Capital).MaxBy(o=>o.Score);
                if(choice==null || choice.Score<12)return;
                goal=choice.At;
                note="首都方向受阻，"+choice.Reason;
            }
            plan.Goal=goal;plan.Started=D;plan.Launched=-1;plan.IsOrder=ordered!=0;
            plan.Preparation=0;plan.FuelCost=0;plan.Reason=note;plan.Setbacks=0;
            plan.DistanceKm=edges.Min(e=>Distance(e.From,goal));
            plan.ProgressKm=0;
            w.Milestones.TryAdd("prepare/"+At(goal),D);
        }
        plan.Staging=edges.MinBy(e=>Distance(e.From,plan.Goal)+185*(1-SupplyAt(a,e.From))).From;
        double remaining=Distance(plan.Staging,plan.Goal);
        plan.ProgressKm=Math.Max(plan.ProgressKm,plan.DistanceKm-remaining);
        if(!plan.IsOrder && (D-plan.Started>430 || remaining>plan.DistanceKm+420 ||
           remaining>SupplyReach(a) || a.VictoryLoss>.18 || relative<.45))
        {
            Finish(plan,a,"战线或兵力发生变化，撤销计划");
            return;
        }
        if(plan.Advancing)
        {
            double reserve=FuelReadiness(a);
            if(D-plan.Launched>170 || reserve<.21 || relative<.51 || a.VictoryLoss>.25 || plan.Setbacks>=11)
            {
                Finish(plan,a,"进攻储备不足或本土告急");
                return;
            }
            double amount=Math.Min(a.Fuel,a.Consumption*.22*Pulse);
            a.Fuel-=amount;plan.FuelCost+=amount;
            return;
        }
        double supply=SupplyAt(a,plan.Staging);
        double days=52+Math.Min(86,plan.DistanceKm*.079)+Math.Sqrt(a.Divisions)*1.3;
        double work=Limit((.63+.37*a.Readiness)*(.62+.38*supply)*
            (.75+.25*a.Planning)*FuelReadiness(a),.1,1);
        if(a.Has("operations"))work*=1.17;
        if(plan.Preparation<1)
        {
            plan.Preparation=Limit(plan.Preparation+Pulse*work/days);
            double spend=Math.Min(a.Fuel,a.Consumption*.075*Pulse);
            a.Fuel-=spend;plan.FuelCost+=spend;
        }
        if(plan.Preparation<1 || a.Posture=="hold" || supply<.35 || relative<.73 || FuelReadiness(a)<.54 ||
            WeatherFactor(a,plan.Staging)<.88)return;
        plan.Launched=D;plan.Setbacks=0;
        w.Milestones.TryAdd("drive/"+At(plan.Goal),D);
        if(a.Def.GreatPower || a.Tag==S.Player)
            Report("redirect",a.Tag,b.Tag,plan.Goal,$"{plan.Reason}。集结地为{At(plan.Staging)}，准备耗时 {D-plan.Started} 天。");
    }

    private static double Sector(Offensive op,int place)
    {
        if(!op.Advancing || op.Staging==0)return 0;
        double gain=Distance(op.Staging,op.Goal)-Distance(place,op.Goal);
        double cross=Math.Max(0,Distance(place,op.Staging)-Math.Max(0,gain));
        return Limit(1-Math.Max(0,-gain)/360-cross/640);
    }

    public IEnumerable<object> OperationsOf(Country c)
    {
        foreach(var w in Fighting.Where(w=>w.Involves(c.Tag)))
        {
            var op=w.For(c.Tag);
            yield return new {war=w.Id, enemy=w.Other(c.Tag), stage=op.Stage,
                objective=op.Active?At(op.Goal):"",staging=op.Active?At(op.Staging):"",plan=op};
        }
    }
}
