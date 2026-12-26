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
    public string Reason="", LastResult="",Mode="strategic",Waiting="";
    public bool IsOrder, CapitalHeld;
    public int[] Path=[];
    public List<ArmyFront> Fronts=[];
    public int NextSignal=-1;
    [JsonIgnore] public bool Active=>Goal!=0;
    [JsonIgnore] public bool Advancing=>Active && Launched>=0;
    [JsonIgnore] public string Stage=>!Active?"待命":Advancing?"集中突击":Preparation<1?"积蓄物资":"等待战机";
}

public readonly record struct OffensiveFuel(int Divisions,double DailyGround,int Days)
{
    public double Assembly=>DailyGround*.075*Days;
    public double Drive=>DailyGround*.22*Days;
    public string Summary=>$"{Divisions} 师 · 每 {Days} 天集结最多 {Assembly:0.0} 油，突击 {Drive:0.0} 油";
}

public sealed partial class Simulation
{
    // The army already pays for ordinary travel, air and patrols each day.
    // Only land formations assigned to this theatre call extra fuel trains.
    // A national priority may also stock an unassigned local reserve. There
    // is only one such objective, even when its staging area faces two foes.
    public static OffensiveFuel OperationFuel(Country side,string rival,Offensive op)
    {
        if(!op.Active || op.Staging<=0)return new(0,0,Pulse);
        bool local=op.IsOrder && op.Goal==side.Priority;
        int divisions=0;
        double ground=0;
        foreach(var u in side.Armies)
        {
            if(u.Afloat || u.Retreat!=null)continue;
            if(u.Theatre!=rival && (!local || u.Theatre!="" ||
                u.At!=op.Staging && !Map[op.Staging].Adjacent.Contains(u.At)))continue;
            ground+=GroundUse(side,u,out _,out _);
            divisions+=u.Divisions;
        }
        return new(divisions,ground,Pulse);
    }

    public sealed record Objective(int At,string Name,double Score,double Distance,string Reason)
    {
        public int Axis { get; init; }
        public int[] Path { get; init; }=[];
        public double Transport { get; init; }
        public double Readiness { get; init; }
        public string Mode { get; init; }="strategic";
    }

    public IEnumerable<Objective> Objectives(Country a,Country b)
    {
        var line=ContactLine(a,b);
        return line.Count==0?[]:RankWaypoints(a,b,line).Concat(RankObjectives(a,b,line))
            .OrderByDescending(x=>x.Score).DistinctBy(x=>x.At);
    }

    private IEnumerable<Objective> RankObjectives(Country a,Country b,List<Edge> edges)
    {
        double risk=OilRisk(a);
        foreach(int i in Lands(b.Tag))
        {
            var place=Map[i];
            var raw=Accessible(i);
            var transit=Passing(i);
            if(place.Value<4 && transit.Oil+raw.Oil<8 && transit.Coal+raw.Coal<16)continue;
            double km=edges.Where(e=>Connected(e.To,i)).Select(e=>Distance(e.From,i)).DefaultIfEmpty(double.PositiveInfinity).Min();
            if(km>SupplyReach(a)*.85)continue;
            double oil=transit.Oil+raw.Oil*.64;
            double industry=transit.Steel+raw.Steel*.55;
            double rubber=transit.Rubber+raw.Rubber*.6;
            double coal=transit.Coal+raw.Coal*.48;
            if(oil+industry*.4+rubber+coal*.27<4 || !Ready("detour/"+a.Tag+"/"+i,360))continue;
            double rail=R(i).Rail;
            double weight=place.Value*.88+(place.Flags.Contains('i')?4:0)+(place.River?1:0)+rail*.23;
            double fuel=Math.Sqrt(oil)*(.85+3.8*risk);
            double steel=Math.Sqrt(industry)*(.4+.32*(1-a.SteelSupply));
            double latex=Math.Sqrt(rubber)*(.47+.7*(1-a.RubberSupply));
            double energy=Math.Sqrt(coal)*(.23+.62*(1-a.CoalSupply));
            double penalty=Obstacle(a,b,i)*.65+km/170+R(i).Damage*3;
            double score=weight+fuel+steel+latex+energy-penalty;
            string motive=fuel>=Math.Max(steel,latex)?"油料":steel>latex?"钢材":"橡胶";
            double throughput=fuel>=Math.Max(steel,latex)?transit.Oil:steel>latex?transit.Steel:transit.Rubber;
            if(energy>Math.Max(fuel,Math.Max(steel,latex))){motive="煤炭";throughput=transit.Coal;}
            string purpose=throughput>1?$"日转运{motive} {throughput:0.0} 单位":motive+"产地";
            if(place.Tag==a.Tag){score+=6;purpose="收复本土"+purpose;}
            yield return new Objective(i,place.Name,Math.Round(score,2),Math.Round(km),
                $"{purpose}，距现有战线约 {km:0} 千米，战略价值 {place.Value}");
        }
    }

    private void Finish(Offensive plan,Country c,string result)
    {
        S.Timers["detour/"+c.Tag+"/"+plan.Goal]=D;
        bool limited=plan.Mode is "advance" or "recover";
        plan.NextReview=D+(limited?(R(plan.Goal).Control==c.Tag?8:42):144);
        plan.Goal=plan.Staging=0;plan.Path=[];
        plan.LastResult=result;plan.Waiting="";
        plan.Setbacks=0;plan.CapitalHeld=false;
    }

    // A theatre's paper strength cannot start a drive. Count formed
    // columns on the line and along the two shoulders of the staging area.
    // A corps already committed to this drive can sustain it, but cannot
    // double as a reserve for a new operation.
    private (Dictionary<int,int> Present,List<Army> Columns,int Need) Muster(Country side,Country enemy,List<Edge> edges,Offensive op)
    {
        var line=edges.Select(e=>e.From).ToHashSet();
        var present=new Dictionary<int,int>();
        var columns=new List<Army>();
        int assigned=0;
        foreach(var u in side.Armies)
        {
            if(u.Theatre!=enemy.Tag || u.Afloat || u.Retreat!=null)continue;
            assigned+=u.Divisions;
            if(!line.Contains(u.At) || InTransit(u) || u.Regrouping(D) || u.RestUntil>D ||
                Posted(u,D) || Pinned(u.At) || !FreshColumn(u))continue;
            if(u.Order!="auto" && !(op.IsOrder && u.Executing && u.Order is "attack" or "front" or "plan"))continue;
            if(InAction(u.Id) && (!op.Advancing || !S.Battles.Any(e=>e.Attacker==side.Tag &&
                e.Defender==enemy.Tag && e.Attacking(u.Id))))continue;
            present[u.At]=present.GetValueOrDefault(u.At)+u.Divisions;
            if(u.Order=="auto")columns.Add(u);
        }
        return (present,columns,Math.Clamp((int)Math.Ceiling(Math.Sqrt(assigned)*.53),1,8));
    }

    private static int FormedAt(Dictionary<int,int> present,int at)
    {
        int strength=present.GetValueOrDefault(at);
        foreach(int near in Map[at].Adjacent)strength+=present.GetValueOrDefault(near);
        return strength;
    }

    // Preserve the attack echelon through this review cycle. Otherwise
    // automatic fire support can exhaust the assembly area on side actions.
    // The troops remain available to defend their post and respond to a
    // neighbouring attack. The order expires before the next review.
    private void HoldAssembly(Country side,Country enemy,Offensive op,List<Army> columns,int need)
    {
        if(!AI(side) || op.Preparation<.4 || side.Posture=="hold" || side.VictoryLoss>.19)return;
        int at=op.Staging;
        foreach(var u in columns.Where(u=>u.At==at || Map[at].Adjacent.Contains(u.At))
            .OrderByDescending(u=>u.At==at).ThenByDescending(Mobile).ThenByDescending(u=>FieldWeight(side,u)))
        {
            if(InAction(u.Id) || !PostUnit(side,u,enemy.Tag,u.At,"reserve",Pulse-1))continue;
            need-=u.Divisions;
            if(need<=0)break;
        }
        bool here=columns.Any(u=>u.At==at);
        if(need>0 || !here)FillAssembly(side,enemy,op,need,here);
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
            var target=ordered==0?ProposeOperation(w,a,b,edges,relative):null;
            if(goal==0 && target==null)return;
            if(target!=null)goal=target.At;
            string note=target?.Reason??"玩家指定的主攻方向";
            plan.Mode=target?.Mode??"ordered";
            plan.Goal=goal;plan.Started=D;plan.Launched=-1;plan.IsOrder=ordered!=0;
            plan.Preparation=target?.Readiness*.89??0;
            plan.Path=target?.Path??[];
            plan.Staging=target?.Axis??0;plan.FuelCost=0;plan.Reason=note;plan.Setbacks=0;
            plan.DistanceKm=plan.Staging==0?edges.Min(e=>Distance(e.From,goal)):Distance(plan.Staging,goal);
            plan.ProgressKm=0;
            w.Milestones.TryAdd("prepare/"+At(goal),D);
        }
        bool limited=plan.Mode is "advance" or "recover";
        var (present,columns,need)=Muster(a,b,edges,plan);
        if(plan.Path.Length>0)need=Math.Min(need,BaseWidth(plan.Path[0])/18+2);
        // Prefer a road already occupied by the spearhead. Changing the
        // assembly field every time a distant patrol moves ahead would
        // separate the follow-on columns from the objective.
        if(plan.Staging==0 || !edges.Any(e=>e.From==plan.Staging) || plan.Advancing ||
            plan.Path.Any(i=>Controller(i)!=b) || plan.Preparation>=1 && !present.ContainsKey(plan.Staging))
        {
            int anchor=plan.Staging;
            foreach(int reached in plan.Path)
            {
                if(!HostileBase(a,b,reached))break;
                anchor=reached;
            }
            double Price(int field)
            {
                double army=present.ContainsKey(field)?0:128;
                army+=105*(1-Limit(FormedAt(present,field)/(double)need));
                double gain=anchor>0?Math.Max(0,Distance(anchor,plan.Goal)-Distance(field,plan.Goal)):0;
                double turn=anchor>0?Math.Min(305,.87*Math.Max(0,Distance(field,anchor)-gain)):0;
                if(field==anchor && anchor!=plan.Staging)turn-=68;
                double works=double.PositiveInfinity;
                foreach(int tile in Map[field].Adjacent)
                    if(Controller(tile)==b)works=Math.Min(works,BreachCost(field,tile));
                return Distance(field,plan.Goal)+works+185*(1-SupplyAt(a,field))+army+turn;
            }
            int staging=edges.Where(e=>Connected(e.To,plan.Goal)).Select(e=>e.From).Distinct().MinByOrDefault(Price);
            if(staging==0){Finish(plan,a,"通往目标的陆路已经中断");return;}
            if(staging!=plan.Staging || plan.Path.Length==0 || plan.Path.Any(i=>Controller(i)!=b))
            {
                TraceAxis(b,staging,double.PositiveInfinity,plan.Goal);
                plan.Path=AxisPath(staging,plan.Goal);
                if(plan.Path.Length==0)
                {
                    // The same landmass can contain disconnected pockets.
                    // Search the target's actual component, then select a
                    // border there. Never cross a neutral to sustain a plan.
                    TraceAxis(b,plan.Goal,double.PositiveInfinity);
                    staging=edges.Where(e=>double.IsFinite(_roadDistance[e.To]))
                        .Select(e=>e.From).Distinct().MinByOrDefault(Price);
                    if(staging==0){Finish(plan,a,"目标已与本战区隔绝");return;}
                    TraceAxis(b,staging,double.PositiveInfinity,plan.Goal);
                    plan.Path=AxisPath(staging,plan.Goal);
                    if(plan.Path.Length==0){Finish(plan,a,"无法接近目标");return;}
                }
            }
            plan.Staging=staging;
        }
        double remaining=Distance(plan.Staging,plan.Goal);
        plan.ProgressKm=Math.Max(plan.ProgressKm,plan.DistanceKm-remaining);
        if(!plan.IsOrder && (D-plan.Started>(limited?182:430) || remaining>plan.DistanceKm+(limited?180:420) ||
           remaining>SupplyReach(a) || a.VictoryLoss>(plan.Mode=="recover"?.36:.18) || relative<.45))
        {
            Finish(plan,a,"战线或兵力发生变化，撤销计划");
            return;
        }
        double supply=CanSupply(a,plan.Staging)?SupplyAt(a,plan.Staging):0;
        int ready=FormedAt(present,plan.Staging);
        string shortage=ready<need?$"主攻地段可战 {ready}/{need} 师，等待后续部队":
            !present.ContainsKey(plan.Staging)?"集结地尚无可战突击部队":"";
        if(plan.Advancing)
        {
            double reserve=FuelReadiness(a);
            if(D-plan.Launched>(limited?91:170) || reserve<.21 || relative<.51 || a.VictoryLoss>.25 || plan.Setbacks>=11)
            {
                Finish(plan,a,"进攻储备不足或本土告急");
                return;
            }
            if(ready<Math.Max(1,need/2) || supply<.29 || a.Posture=="hold")
            {
                plan.Launched=-1;plan.Preparation=.8;
                plan.Waiting=a.Posture=="hold"?"全军固守":
                    supply<.29?$"集结地到货 {supply:P0}，暂停推进":shortage;
                if(supply>=.35)HoldAssembly(a,b,plan,columns,need);
                return;
            }
            if(AI(a) && supply>=.44 && (ready<need || !present.ContainsKey(plan.Staging)))
                FillAssembly(a,b,plan,need-ready,present.ContainsKey(plan.Staging));
            double amount=Math.Min(a.Fuel,OperationFuel(a,b.Tag,plan).Drive);
            a.Fuel-=amount;plan.FuelCost+=amount;
            return;
        }
        double days=limited?20+plan.DistanceKm*.071+Math.Sqrt(a.Divisions)*.6:
            52+Math.Min(86,plan.DistanceKm*.079)+Math.Sqrt(a.Divisions)*1.3;
        double work=Limit((.63+.37*a.Readiness)*(.62+.38*supply)*
            (.75+.25*a.Planning)*FuelReadiness(a),.1,1);
        if(a.Has("operations"))work*=1.17;
        if(plan.Preparation<1)
        {
            // Freight bottlenecks limit the rate of stockpiling. A paper
            // plan with no connection to the rear consumes no extra fuel.
            work*=Limit(supply/.55);
            plan.Preparation=Limit(plan.Preparation+Pulse*work/days);
            double spend=Math.Min(a.Fuel,OperationFuel(a,b.Tag,plan).Assembly*Limit(supply/.55));
            a.Fuel-=spend;plan.FuelCost+=spend;
        }
        plan.Waiting=a.Posture=="hold"?"全军固守":
            supply<.35?$"集结地到货 {supply:P0}，至少需 35%":
            plan.Preparation<1?"正在集中物资":
            shortage!=""?shortage:
            relative<.73?$"战区兵力比 {relative:0.00}，至少需 0.73":
            FuelReadiness(a)<.54?$"油料保障 {FuelReadiness(a):P0}，至少需 54%":
            WeatherFactor(a,plan.Staging)<.88?$"集结地{Weather(plan.Staging)}，道路通行不利":"";
        if(plan.Waiting!="")
        {
            if(supply>=.35 && relative>=.67)HoldAssembly(a,b,plan,columns,need);
            return;
        }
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
                objective=op.Active?At(op.Goal):"",staging=op.Active?At(op.Staging):"",fuel=OperationFuel(c,w.Other(c.Tag),op),plan=op};
        }
    }
}
