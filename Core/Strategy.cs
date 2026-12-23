using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed record Interest(string Actor,string Target,string Kind,double Priority,double Cost,string Motive);
public sealed record Assessment(string Target,double Value,double Confidence,double Preparation,string Reason)
{
    public StrategicCost? Forecast { get; init; }
    internal FlankingStudy? Detour { get; init; }
}

public sealed partial class Simulation
{
    public static readonly Interest[] Interests=Rows("Interests").Select(r=>new Interest(r[0],r[1],r[2],int.Parse(r[3]),int.Parse(r[4]),r[5])).ToArray();
    private static readonly Dictionary<string,Interest[]> Goals=Interests.GroupBy(x=>x.Actor).ToDictionary(g=>g.Key,g=>g.ToArray());

    public double Potential(Country c)
    {
        if(!c.Active)return 0;
        double army=c.Fielded/14000*(.54+c.Readiness*.46)*(.61+c.Training*.56);
        return army+c.Mills*.48+ReadyPlanes(c)/190+c.Ships*.04;
    }

    public Assessment Evaluate(Country a,Interest aim)=>WeighInterest(a,aim);
    public Assessment[] Assess(Country c)=>NationalInterests(c).Select(g=>Evaluate(c,g))
        .OrderByDescending(a=>a.Value).ToArray();

    private void Consider(Country c)
    {
        if(EasternPriority(c))return;
        var options=NationalInterests(c);
        if(options.Length==0)
        {
            c.Aim="";c.Pressure=0;
            c.Plan=c.AtWar?"保卫枢纽":c.RubberSupply<.8 || c.SteelSupply<.8?"寻求贸易":"保持国内发展";
            c.PlanReason=c.AtWar?$"前线补给 {c.Supply:P0}，后备人力 {c.Reserves:N0}":
                $"稳定度 {c.Stability:0}，可调民用工厂 {CivilCapacity(c):0.0}，优先保障国内需求";
            return;
        }
        Interest? best=null; Assessment? choice=null;
        foreach(var goal in options)
        {
            var evaluation=Evaluate(c,goal);
            if(evaluation.Value<38)
            {
                // Parliamentary and diplomatic work lapses gradually if a
                // government loses the means or mandate to pursue it.
                string idle=c.Tag+"/"+goal.Target;
                if(S.Pressures.TryGetValue(idle,out double amount))
                {
                    if(amount<=3)S.Pressures.Remove(idle);
                    else S.Pressures[idle]=amount-3;
                }
                continue;
            }
            double priority=evaluation.Value+(c.Aim==goal.Target?9:0);
            if(best==null || priority>choice!.Value+(c.Aim==best.Target?9:0))
            {
                best=goal; choice=evaluation;
            }
        }
        if(best==null)
        {
            c.Aim=""; c.Pressure=0;
            c.Plan=c.AtWar?"调整战区部署":"维持现状";
            c.PlanReason=c.AtWar?"正面交战与军需优先":"现有目标均未超过战争的风险成本";
            return;
        }
        string key=c.Tag+"/"+best.Target;
        var b=C(best.Target);
        c.Aim=b.Tag;
        c.Plan=best.Motive;
        c.PlanReason=choice!.Detour?.Summary??choice.Forecast?.Brief??choice.Reason;
        double daily=(.37+.42*c.Readiness+.18*c.Stability/100+.16*choice.Confidence)*Range(.87,1.11);
        if(c.AtWar && best.Kind is "oil" or "depth")daily*=.96;
        if(c.AtWar && D-c.LastFall<50 && best.Kind=="depth")daily*=.43;
        if(c.Power<15 || c.Supply<.6)daily*=.48;
        double invested=S.Pressures.GetValueOrDefault(key);
        double total=invested;
        if(invested<best.Cost && c.Power>=.5)
        {
            c.Power-=.5;
            total=Math.Min(best.Cost,invested+daily*7);
        }
        S.Pressures[key]=total;
        c.Pressure=Limit(total/best.Cost);
        if(invested<best.Cost*.81 && c.Pressure>=.81)
        {
            Report(best.Kind is "union" or "coerce" or "security" or "protector"?"claim":"crisis",c.Tag,b.Tag,b.Capital,
                $"争端焦点为{best.Motive}。");
            b.Readiness=Limit(b.Readiness+.025);
            c.Trust[b.Tag]=Math.Min(-30,c.Opinion(b.Tag));
            b.Trust[c.Tag]=Math.Min(-40,b.Opinion(c.Tag));
        }
        if(total<best.Cost)return;
        bool political=best.Kind is "union" or "coerce" or "security" or "protector";
        if(!political && choice.Forecast is {SailingKm:0})
        {
            var study=StudyCampaign(c,b);
            bool major=best.Kind is "depth" or "bypass";
            int needed=Math.Min(study.Needed,choice.Forecast.Required);
            if(choice.Detour is {} detour && FlankReadiness(c,detour,needed) is { Length:>0 } delay)
            {
                c.PlanReason=delay+"。"+detour.Summary;
                return;
            }
            if(major && !study.Available || study.Staging==0 || study.Ready<needed || study.Delivery<.41 ||
                study.ReserveDays<Math.Min(22,study.Horizon*.36))
            {
                c.PlanReason=(study.Wait==""?"等待第一阶段集结完成":study.Wait)+
                    (study.Staging==0?"":$"。{At(study.Staging)}方向已到 {study.Ready}/{needed} 师");
                // Once the political work is complete, the army can wait
                // for a logistical window without repeating all the work.
                S.Pressures[key]=best.Cost;
                return;
            }
        }
        if(AwaitEasternReply(c,b))return;
        if(ReviewRegionalDemand(c,b,best,choice))return;
        S.Pressures.Remove(key);
        c.Cooldown[b.Tag]=D+200;
        c.Pressure=0;
        if(political)
        {
            double support=Active.Where(x=>x.Guarantees.Contains(b.Tag) && x!=c).Sum(x=>EstimatedPower(c,x)*.52);
            double resistance=(EstimatedPower(c,b)+support)*(.56+b.Support/120+b.Stability/202);
            double advantage=Potential(c)/Math.Max(1,resistance);
            double barrier=best.Kind switch {"union"=>1.1,"coerce"=>1.45,_=>2};
            if(AI(b) && advantage>barrier)
            {
                // A government with intact defenses can concede disputed
                // border districts before losing control of the whole state.
                var disputed=Lands(b.Tag).Where(i=>Map[i].Flags.Contains('f') &&
                    Map[i].Adjacent.Any(j=>R(j).Control==c.Tag)).ToArray();
                if(best.Kind=="coerce" && disputed.Length>0 && b.Stability>35 && !b.Decisions.Contains("concession"))
                {
                    foreach(int at in disputed)Transfer(at,c.Tag,true);
                    b.Decisions.Add("concession");
                    b.Stability-=14;
                    b.Support+=9;
                    S.Tension=Limit(S.Tension+5,0,100);
                    c.Cooldown[b.Tag]=D+35;
                    S.Pressures[key]=best.Cost*.63;
                    Report("diplomacy",c.Tag,b.Tag,disputed[0],
                        $"为避免立即开战，{b.Name}让出了{string.Join("、",disputed.Select(At))}等边境设防区。失去工事后，剩余领土更难防守。",severity:3);
                    return;
                }
                Annex(c,b,"union");
                return;
            }
            if(!AI(b) && S.Player==b.Tag)
            {
                AddIncident(b,"ultimatum",b.Capital,c.Tag);return;
            }
            Report("refuse",c.Tag,b.Tag);
            if(advantage<.93)return;
        }
        // Only the chosen dispute can trigger an offensive. Any other
        // belligerent must have its own decision or a defence commitment.
        OpenWar(c,b,best.Motive,true);
        if(best.Kind=="buffer" && Conflict(c.Tag,b.Tag) is {} borderWar)borderWar.Type="limited";
        if(choice.Detour is {} flank && Conflict(c.Tag,b.Tag) is {} opened &&
            Conflict(c.Tag,flank.Against) is {} main)
        {
            opened.Milestones.TryAdd("diversion/"+c.Tag,D);
            main.Milestones.TryAdd("bypass/"+c.Tag,D);
        }
    }

    public Result Embargo(Country source,Country target)
    {
        var proposal=Consider(source,target,"embargo");
        if(!proposal.Available)return Result.No(proposal.Constraint);
        source.Power-=proposal.Cost;target.Embargoed=true;
        source.Decisions.Add("embargo/"+target.Tag);
        target.Trust[source.Tag]=-80;
        Report("embargo",source.Tag,target.Tag,note:$"{source.Name}暂停向{target.Name}供应石油，后者将面临重新安排燃料来源的压力。");
        S.Tension=Limit(S.Tension+5,0,100);
        return Result.Yes("禁运措施生效");
    }
    partial void ForeignAffairs()
    {
        ReviewEasternPoland();
        if(D%7!=0)return;
        S.Tension=Limit(S.Tension-(Fighting.Any()?.003:.035),0,100);
        var spain=C("SPR");
        if(spain.Active && !C("SPA").Exists && !spain.Decisions.Contains("civil") && !spain.AtWar)
        {
            S.Polarization=Limit(S.Polarization+(52-spain.Stability)*.214,0,100);
            if(S.Polarization>=99)SpanishSplit(spain);
        }
        if(!S.GlobalAI)return;
        Balance();
        foreach(var c in Active.ToArray())
            if(c.Active && AI(c))Consider(c);
        AlertBorders();
    }

    private void SpanishSplit(Country c)
    {
        var rebel=C("SPA");
        rebel.Capital=rebel.OriginalCapital=Find("布尔戈斯");
        rebel.Exists=true; rebel.Defeated=false;
        c.Decisions.Add("civil");
        rebel.Population=c.Population*.42; c.Population*=.58;
        rebel.Reserves=c.Reserves*.44; c.Reserves*=.56;
        rebel.DraftBalance=c.DraftBalance*.42;c.DraftBalance*=.58;
        rebel.DraftBatch=c.DraftBatch*.42;c.DraftBatch*=.58;
        rebel.Reporting=c.Reporting*.42;c.Reporting*=.58;
        rebel.Guns=c.Guns*.46; c.Guns*=.54;
        rebel.Ships=c.Ships*.38;c.Ships*=.62;
        rebel.Aircraft=c.Aircraft*.41;c.Aircraft*=.59;
        rebel.Crews=c.Crews*.41;c.Crews*=.59;
        rebel.Tanks=c.Tanks*.42;c.Tanks*=.58;
        rebel.Trucks=c.Trucks*.42;c.Trucks*=.58;
        rebel.Yards=c.Yards*.48;c.Yards*=.52;
        rebel.Stability=58;rebel.Support=75;rebel.Readiness=.69;
        rebel.Fuel+=620;
        foreach(int i in Lands(c.Tag).ToArray())
        {
            var p=Map[i];
            if(p.Name is "布尔戈斯" or "萨拉戈萨" or "拉科鲁尼亚" or "塞维利亚" or "得土安" or "格拉纳达" or "帕尔马" ||
                (p.Longitude< -4 && p.Latitude>40) || p.Latitude<35.5)
                Transfer(i,rebel.Tag,true);
        }
        foreach(var a in c.Armies.Where(u=>!u.Withdrawing(D)).Take(Math.Max(1,c.Armies.Count/2)).ToArray())
        {
            c.Armies.Remove(a);
            a.At=rebel.Capital;
            ResetOrder(a);PlaceUnderCommand(rebel,a);rebel.Armies.Add(a);
        }
        foreach(var a in c.Armies)if(!a.Withdrawing(D) && R(a.At).Control!=c.Tag)a.At=c.Capital;
        UpdateIndustry(c);UpdateIndustry(rebel);
        Report("civil","SPA","SPR",rebel.Capital);
        OpenWar(rebel,c,"西班牙内战",false,true);
    }
}

