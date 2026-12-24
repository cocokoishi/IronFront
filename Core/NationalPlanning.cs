using static IronFront.Core.Catalog;

namespace IronFront.Core;

internal sealed record FlankingStudy(string Against,int From,int Entrance,int Beyond,int Kilometres,
    double Frontal,double Burden,double Advantage)
{
    internal string Summary=>$"通向{Name(Against)}的侧翼方案，从{Map[From].Name}经{Map[Entrance].Name}抵近{Map[Beyond].Name}。"+
        $"通道折合 {Kilometres} 公里，正面阻力 {Frontal:0.00}，迂回代价 {Burden:0.00}";
}

public sealed record StrategicCost(int Ready,int Uncommitted,int Required,StrengthBand Defender,
    int ExistingFronts,int DefencePartners,double PartnerCost,double OtherCosts,
    int FuelDays,double FreeConvoys,int Origin,int Destination,int SailingKm,int AssemblyKm,int RequiredConvoys,
    int OpeningDays,int Deployed,int Strained)
{
    public int Assembled { get; init; }
    public double FieldPreparation { get; init; }
    internal string StagingNote=>FieldPreparation>0?$"出发阵地已到 {Assembled} 师，完成集结工作 {FieldPreparation:P0}。":"";
    internal string Brief=>$"可战 {Ready} 师，预计需 {Required} 师。对方约 {Defender.Display} 师，{DefencePartners} 个潜在参战方。"+StagingNote;
    public string Summary=>$"可战 {Ready} 师，未被牵制 {Uncommitted} 师，预计需 {Required} 师。"+
        $"对方约 {Defender.Display} 师，{DefencePartners} 个潜在参战方。"+
        $"本土接敌 {ExistingFronts} 线，战区已投入 {Deployed} 师，整补困难 {Strained} 师。"+
        StagingNote+$"预计燃料可用{(FuelDays>=365?"一年以上":FuelDays+" 天")}"+
        (SailingKm>0?$"，海上集结 {AssemblyKm:N0} 公里，登陆航程 {SailingKm:N0} 公里，"+
            $"首阶段需约 {OpeningDays} 天，空闲运输船约 {FreeConvoys:0} 艘，至少需 {RequiredConvoys} 艘":"")+
        $"。同盟风险 {PartnerCost:0.#}，其他代价 {OtherCosts:0.#}";
}

public sealed partial class Simulation
{
    // Political ambitions are inputs. Newly lost home districts can also
    // give a government with no initial claim a concrete territorial issue.
    private Interest[] NationalInterests(Country c)
    {
        var claims=Goals.GetValueOrDefault(c.Tag,[]);
        if(!c.Active || c.Overlord!="" || !Origins.TryGetValue(c.Tag,out var home))return claims;
        List<Interest>? recovery=null;
        IEnumerable<int> districts=home;
        if(S.CoreOverrides.Count>0)
            districts=home.Concat(S.CoreOverrides.Keys.Where(i=>Map[i].Tag!=c.Tag && IsCore(c.Tag,i)));
        foreach(int id in districts)
        {
            var holder=_holder[id];
            if(holder==c || !holder.Active || R(id).Owner==c.Tag || !Map[id].IsHub || !IsCore(c.Tag,id) ||
                !MayFight(c,holder) || claims.Any(g=>g.Target==holder.Tag) ||
                recovery?.Any(g=>g.Target==holder.Tag)==true)continue;
            (recovery??=[]).Add(new(c.Tag,holder.Tag,"recovery",61,177,$"争取恢复对{At(id)}及周边地区的控制"));
        }
        AlternativeFlanks(c,claims,ref recovery);
        return recovery==null?claims:[..claims,..recovery];
    }

    // An intercontinental colonial contact or one coastal road into an
    // enclave cannot sustain an offensive against a continental great power.
    private bool ContinentalFront(Country actor,Country enemy,int need)
    {
        if(!Connected(actor.Capital,actor.OriginalCapital) || !Connected(enemy.Capital,enemy.OriginalCapital))return false;
        int frontage=Math.Clamp((int)Math.Ceiling(need/7.0),2,7);
        var fields=new HashSet<int>();
        foreach(var e in Border(actor,enemy))
        {
            if(!Connected(actor.Capital,e.From) || !Connected(enemy.Capital,e.To) ||
                R(e.From).Damage>.68 || R(e.From).Rail==0 || R(e.From).Resistance>58)continue;
            fields.Add(e.From);
            if(fields.Count>=frontage && fields.Any(i=>Distance(i,e.From)>=Math.Min(225,28*frontage)))return true;
        }
        return false;
    }

    private (int ready,int free,int deployed,int strained) StrategicReserve(Country c)
    {
        int ready=0,free=0,deployed=0,strained=0;
        foreach(var u in c.Armies)
        {
            bool engaged=c.Hostile(u.Theatre) && (InTransit(u) || Map[u.At].Adjacent.Any(i=>c.Hostile(_holder[i].Tag)));
            if(engaged || c.Hostile(u.Theatre) && !Connected(c.Capital,u.At))
            {
                deployed+=u.Divisions;
                if(!u.Afloat && (u.Withdrawing(D) || u.Strength<.5 || u.Org<.27 ||
                    u.Stocks<.7 && u.Issued<.55))strained+=u.Divisions;
            }
            if(u.Afloat || u.Withdrawing(D) || u.RestUntil>D || u.Strength<.52 || u.Org<.43 ||
                u.Usable<.56 || u.Supply<.43 || u.Stocks<.5 && u.Issued<.4)continue;
            ready+=u.Divisions;
            if(u.Order!="auto" || u.FieldPlan!=0 || Posted(u,D) && !AtDisposal(u) || u.Host!="" || InAction(u.Id) || Pinned(u.At))continue;
            if(!engaged)free+=u.Divisions;
        }
        return (ready,free,deployed,strained);
    }

    private bool RegionalAlarm(Country side,Country neighbour)
    {
        foreach(var power in S.Countries.Values)
        {
            if(!power.Active || power==side || power==neighbour || Allies(power,side))continue;
            if(!Contact(power,neighbour) &&
                !Border(side,power).Any(e=>Distance(e.From,neighbour.Capital)<1650))continue;
            if(power.Captures>=2 || power.AtWar && power.Def.GreatPower && power.Opinion(side.Tag)<0 &&
                Fighting.Any(w=>w.A==power.Tag && w.Type is "land" or "sea" &&
                    w.Trigger>0 && Distance(w.Trigger,neighbour.Capital)<2300))return true;
        }
        return false;
    }

    // A speck of shared colonial frontier does not put a neutral
    // country's European roads on the approach to the enemy capital.
    private IEnumerable<Edge> HomeBorder(Country a,Country b)=>Border(a,b).Where(e=>
        Connected(e.From,a.Capital) && Connected(e.To,b.Capital));

    private bool FlankingRoute(Country side,Country neighbour)
    {
        if(!side.AtWar || !HomeBorder(side,neighbour).Any())return false;
        foreach(string tag in side.Rivals)
        {
            var enemy=C(tag);
            if(enemy==neighbour || enemy.VictoryLoss>.25 || !HomeBorder(side,enemy).Any() ||
                !HomeBorder(neighbour,enemy).Any())continue;
            var war=Conflict(side.Tag,tag);
            // The diversion cannot itself authorize another violation
            // of neutrality. An army gets one detour around this front.
            if(war==null || war.Milestones.ContainsKey("diversion/"+side.Tag) ||
                war.Milestones.ContainsKey("bypass/"+side.Tag))continue;
            return true;
        }
        return false;
    }

    private void AlternativeFlanks(Country side,Interest[] goals,ref List<Interest>? alternatives)
    {
        if(!side.AtWar || !goals.Any(g=>g.Kind=="bypass") || side.VictoryLoss>.12)return;
        // Strategic willingness is scenario data, possible transit states
        // come from today's map. A prior claim keeps its own political price.
        foreach(var state in Active)
        {
            if(state.AtWar || state.Def.GreatPower || !MayFight(side,state) || state.Overlord!="" ||
                side.Guarantees.Contains(state.Tag) || !Contact(side,state) ||
                goals.Any(g=>g.Target==state.Tag) || alternatives?.Any(g=>g.Target==state.Tag)==true ||
                !FlankingRoute(side,state))continue;
            (alternatives??=[]).Add(new(side.Tag,state.Tag,"bypass",105,172,
                $"评估经{state.Name}绕过邻国防线的侧翼通路"));
        }
    }

    private double EstimatedApproach(Country side,Country enemy,int from,int to)
    {
        if(InSight(side,enemy,to))return ApproachObstacle(side,enemy,from,to);
        // A third-country frontier has not necessarily been observed.
        // Use the last photograph or the map's initial fortification level.
        int known=LastSighting(side,to)?.Fort??InitialFortLevel(to);
        return Obstacle(side,enemy,to,known)*BridgeCost(side,from,to);
    }

    private readonly record struct RoadAccess(int Origin,int Enter,double Entry,double Cost);

    // Explore the public road geography of a single neutral landmass.
    // These are possible routes after a successful attack. We must not
    // read private rail upgrades or grant the attacker peacetime access.
    private Dictionary<int,RoadAccess> ProspectiveRoads(Country actor,Country via)
    {
        var roads=new Dictionary<int,RoadAccess>();
        var queue=new PriorityQueue<int,double>();
        foreach(var e in HomeBorder(actor,via))
        {
            double obstacle=ApproachObstacle(actor,via,e.From,e.To);
            double km=Math.Max(20,Distance(e.From,e.To))*Map[e.To].Difficulty;
            double price=km+Math.Max(0,obstacle-1)*130;
            if(roads.TryGetValue(e.To,out var old) && old.Cost+(old.Entry-1)*130<=price)continue;
            roads[e.To]=new(e.From,e.To,obstacle,km);queue.Enqueue(e.To,price);
        }
        while(queue.TryDequeue(out int at,out double price))
        {
            var current=roads[at];
            if(price>current.Cost+(current.Entry-1)*130+.0001)continue;
            foreach(int next in Map[at].Adjacent)
            {
                if(Controller(next)!=via)continue;
                double km=current.Cost+Math.Max(24,Distance(at,next))*Math.Pow(Map[next].Difficulty,1.6);
                if(km>530)continue;
                double cost=km+(current.Entry-1)*130;
                if(roads.TryGetValue(next,out var old) && old.Cost+(old.Entry-1)*130<=cost)continue;
                roads[next]=current with{Cost=km};queue.Enqueue(next,cost);
            }
        }
        return roads;
    }

    private FlankingStudy? FlankStudy(Country side,Country via)
    {
        if(!FlankingRoute(side,via) || side.Guarantees.Contains(via.Tag))return null;
        var routes=ProspectiveRoads(side,via);
        if(routes.Count==0)return null;
        double opponent=Math.Min(.48,EstimatedPower(side,via)/Math.Max(1,Potential(side))*.27);
        FlankingStudy? best=null;
        foreach(string tag in side.Rivals)
        {
            var enemy=C(tag);var war=Conflict(side.Tag,tag);
            if(enemy==via || enemy.VictoryLoss>.25 || war==null ||
                war.Milestones.ContainsKey("diversion/"+side.Tag) ||
                war.Milestones.ContainsKey("bypass/"+side.Tag))continue;
            var direct=HomeBorder(side,enemy).GroupBy(e=>e.To).ToDictionary(g=>g.Key,
                g=>g.Min(e=>ApproachObstacle(side,enemy,e.From,e.To)));
            if(direct.Count==0)continue;
            var exits=HomeBorder(via,enemy).Where(e=>routes.ContainsKey(e.From)).ToArray();
            if(exits.Length==0)continue;
            // A single narrow gap matters, but it cannot deploy an entire
            // army. Include the difficulty of supporting approaches.
            double frontal=direct.Values.Min()*.28+direct.Values.Average()*.72;
            double shortest=direct.Keys.Min(i=>Distance(i,enemy.Capital));
            int avenues=exits.Select(e=>e.To).Distinct().Count();
            double delay=war.Repulses>=2 && D-war.LastAdvance>=40?.17:0;
            foreach(var e in exits)
            {
                var road=routes[e.From];
                double end=EstimatedApproach(side,enemy,e.From,e.To);
                if(direct.TryGetValue(e.To,out double familiar) && familiar<=end*1.1)continue;
                double extra=Math.Max(0,road.Cost+Distance(e.To,enemy.Capital)-shortest);
                double burden=end+Math.Max(0,road.Entry-1)*.62+extra/1060+opponent+
                    .13/avenues+Math.Max(0,.63-SupplyAt(side,road.Origin))*.76;
                double advantage=frontal+delay-burden;
                if(best!=null && advantage<=best.Advantage)continue;
                best=new(tag,road.Origin,road.Enter,e.To,(int)Math.Round(road.Cost),frontal,burden,advantage);
            }
        }
        return best;
    }

    private bool AvailableToAdvance(Country side,Army unit)=>unit.Order=="auto" && unit.FieldPlan==0 &&
        unit.Host=="" && !Posted(unit,D) && !unit.Withdrawing(D) && unit.RestUntil<=D && !InTransit(unit) &&
        unit.Strength>=.48 && unit.Org>=.47 && unit.Usable>=.65 && unit.Supply>=.38 &&
        !InAction(unit.Id) && !Pinned(unit.At) && (!side.Hostile(unit.Theatre) ||
            !Map[unit.At].Adjacent.Any(i=>side.Hostile(R(i).Control)));

    private string FlankReadiness(Country side,FlankingStudy route,int needed)
    {
        int local=0;
        foreach(var unit in side.Armies)
        {
            if(!AvailableToAdvance(side,unit) || Distance(unit.At,route.From)>215)continue;
            local+=unit.Divisions;
        }
        return local<needed?$"{At(route.From)}通道可调 {local}/{needed} 师，等待侧翼集结":"";
    }


    private readonly record struct NavalAccess(int From,int To,int Distance,int Assembly,int Required);

    private NavalAccess NavalOption(Country side,Country goal,Country[] defenders,int divisions,double available)
    {
        if(!S.InvasionAI || side.Ships<9 || side.Convoys<12 || side.SeaAccess<.22 ||
            side.SeaMission=="reserve" && !FuelStandby(side))return default;
        int home=HomeTerminal(side);
        if(home==0)return default;
        int closed=ClosedLanes(side),mask=closed;
        for(int i=0;i<Oceans.Gates.Length;i++)
        {
            var host=Controller(Oceans.Gates[i]);
            if(host==goal || defenders.Contains(host))mask|=1<<i;
        }
        var prospect=Shipping(mask);
        var open=Shipping(0);
        double Voyage(int from,int to)=>prospect.Voyage(from,to,open);
        double best=double.PositiveInfinity,range=AmphibiousRange(side);
        double capacity=ConvoyCapacity(side)/side.Convoys;
        NavalAccess result=default;
        foreach(int origin in Harbors(side))
        {
            if(R(origin).Port==0 || Pinned(origin))continue;
            double staging=Connected(side.Capital,origin)?0:Voyage(home,origin);
            if(!double.IsFinite(staging))continue;
            foreach(int target in Harbors(goal))
            {
                if(Distance(origin,target)>range || R(target).Port==0)continue;
                double km=Voyage(origin,target);
                if(km>range)continue;
                // The first lift returns after the landing. Before departing,
                // make sure a subsequent supply run can also reach the target
                // if a hostile government shuts a strait.
                double supply=Voyage(home,target);
                if(!double.IsFinite(supply))continue;
                int needed=(int)Math.Ceiling(Math.Max(2*divisions,divisions*.79*VoyageCycles(supply)/capacity));
                double price=km+staging*.28+Distance(origin,side.Capital)*.08-R(origin).Port*15-
                    Math.Min(500,Deposits[target].Oil*26+Deposits[target].Rubber*12);
                if(needed>available)price+=10000;
                if(price>=best)continue;
                best=price;result=new(origin,target,(int)Math.Ceiling(km),(int)Math.Ceiling(staging),needed);
            }
        }
        return result;
    }

    private Assessment WeighInterest(Country a,Interest aim)
    {
        var b=C(aim.Target);
        string kind=aim.Kind;
        double invested=S.Pressures.GetValueOrDefault(a.Tag+"/"+b.Tag)/Math.Max(1,aim.Cost);
        Assessment Stop(string why)=>new(b.Tag,0,0,invested,why);
        if(a==b || !a.Active || !b.Active)return Stop("当事方已失去独立行动能力");
        if(Allies(a,b))return Stop("同盟或附属关系阻止冲突");
        if(a.Hostile(b.Tag))return Stop("已进入交战状态");
        if(kind=="depth" && (RulingParty(a)!=2 || a.Guarantees.Contains(b.Tag) || a.Opinion(b.Tag)>35))
            return Stop("现任政府没有发动意识形态扩张战争的意愿");
        bool bound=!MayFight(a,b);
        int expires=bound?StudyUnderPact(a,b,aim):0;
        if(bound && expires==0)return Stop("有效条约仍在约束行动");
        if(a.Overlord!="" && a.Autonomy<75)return Stop("尚无独立对外开战的权限");
        if(a.Cooldown.GetValueOrDefault(b.Tag)>D)return Stop("上一轮行动后尚在整顿");
        if(RegionalConstraint(a,b,aim) is {Length:>0} reservation)return Stop(reservation);

        bool diplomatic=kind is "union" or "coerce" or "security" or "protector";
        bool access=Contact(a,b) || StagingFront(a,b) || Active.Any(x=>x.Overlord==a.Tag && Contact(x,b));
        bool maritime=!access && kind is "ore" or "oil" or "protector" or "rival" or "recovery";
        var partners=DefensePartners(a,b).ToArray();
        bool planning=kind=="depth" && (bound || invested<StudyLimit);
        int fronts=kind=="depth"?ContinentalThreats(a):
            a.Rivals.Count(tag=>Border(a,C(tag)).Any(e=>Connected(a.Capital,e.From)));
        var estimate=Intelligence(a,b);
        var (ready,free,deployed,strained)=StrategicReserve(a);
        int need=Math.Max(1,(int)Math.Ceiling(Math.Min(a.Divisions*.44,
            Math.Max(3,estimate.Divisions.Estimate*(diplomatic?.24:kind=="depth"?.59:maritime?.34:.48)))));
        if(maritime)need=Math.Min(need,10);
        double ours=Potential(a),theirs=Math.Max(.8,EstimatedPower(a,b));
        double promised=0;
        foreach(var ally in partners)
        {
            double influence=Contact(a,ally)?.74:StaffEstimate(a,ally).Fleet.Estimate>18?.34:.13;
            promised+=EstimatedPower(a,ally)*influence;
        }
        double ratio=ours/theirs;
        double strength=Limit(.35+Math.Log(Math.Max(.05,ratio)+1)*.58,.16,1.4);
        int fuel=(int)CampaignFuel(a,b).days;
        double lift=maritime?Math.Max(0,a.Convoys-MilitaryConvoys(a)):0;
        var passage=maritime?NavalOption(a,b,partners,need,lift):default;
        int opening=0;
        if(passage.From!=0)
        {
            // An optimistic loading schedule is already a lower bound.
            // A fleet may then have to wait for weather or adequate cover.
            double work=LandingWork(a,b,IsOverseas(b,passage.To),passage.Distance);
            double assembly=(passage.Assembly+passage.Distance)/355d;
            opening=(int)Math.Ceiling(assembly+work/(LandingLogistics(a)*1.15)+(a.AtWar?28:14));
            if(diplomatic)opening=Math.Min(opening,30);
        }
        var flank=kind=="bypass"?FlankStudy(a,b):null;
        bool incident=kind is "bypass" or "revenge" or "recovery" or "flank";
        double exposure=incident?Math.Max(0,fronts-1)*19:fronts*24;
        double commitment=Math.Min(54,32*promised/Math.Max(1,ours))*(RulingParty(a)==2?.78:1);
        double strain=a.Fatigue*.32+a.VictoryLoss*74+Math.Max(0,.75-a.Supply)*34+
            Math.Max(0,need-free)*.55;
        double cost=Math.Max(0,a.Opinion(b.Tag))*.23+strain+exposure+
            12*strained/(double)Math.Max(need,deployed);
        var forecast=new StrategicCost(ready,free,need,estimate.Divisions,fronts,partners.Length,
            commitment,cost,fuel,lift,passage.From,passage.To,passage.Distance,passage.Assembly,passage.Required,
            opening,deployed,strained);
        if(!diplomatic && !bound && !maritime && invested>=.28)
            forecast=AccountForAssembly(a,b,forecast);
        string why="";
        if(a.VictoryLoss>.12 || a.Stability<26 || a.Fatigue>62)why="本土防卫与休整优先";
        else if(!access && !maritime)why="没有可用的陆上通道";
        else if(maritime && OutstandingExpedition(a) is {} ongoing && !HomelandAtStake(a,b))
            why=$"对{ongoing.Name}的行动仍需登陆部队和护航舰队";
        else if(ready<need || a.Supply<.46)why="可战兵力或日常到货不足";
        else if(a.AtWar && kind!="bypass" && (free<need*(planning?.42:1) || fronts>=2 || a.Fatigue>43 || a.Supply<.56))
            why="既有战事牵制预备队，无法再开战线";
        else if(a.AtWar && !incident && kind!="oil" && strained>=Math.Max(need,deployed*.33))
            why="现有战区整补困难，暂缓新行动";
        else if(maritime && (passage.From==0 || lift<passage.Required || fuel<12 ||
            a.Fuel<ShipFuel(need*2,passage.Distance)+(passage.Assembly>0?ShipFuel(need*2,passage.Assembly):0)))
            why="缺少可达的登陆基地、油料或空闲运输船";
        else if(maritime && fuel<Math.Min(365,opening))why="现有燃料和可靠进口不足以完成集结、航渡与首批作战";
        else if(kind is "coerce" or "union" && (fronts>0 || ratio<1.2))why="施压力度不足";
        else if(kind=="corridor" && (a.Readiness<.72 || ratio<1.15 || fronts!=0 ||
            a.Support<44 || a.Captures==0 && S.Tension<23))why="重整军备或外交准备尚未完成";
        else if(kind=="depth" && !ContinentalFront(a,b,need))why="缺乏连通两国本土、能承载主力的宽正面";
        else if(kind=="depth" && (fronts>0 || a.Readiness<.75 || ratio<(planning?.41:.45) || a.Mills<Math.Max(10,need*.28) ||
            a.Fuel<300 && a.Trucks<a.Divisions*14))why="主力集中、工业准备或侧翼安全不足";
        else if(kind=="bypass" && flank==null)why="没有连通两国本土、能够打开新侧翼的陆路";
        else if(kind=="bypass" && flank!.Advantage<.072)why="正面推进的代价低于另开战场的风险";
        else if(kind=="bypass" && (fronts>=3 || a.Supply<.59 || a.Fatigue>39 ||
            strained>=Math.Max(need,deployed*.36)))why="原有战线已无力掩护迂回行动";
        else if(kind=="strait" && (fronts>0 || !Oceans.Gates.Any(i=>Controller(i)==b) ||
            !a.Rivals.Any(t=>StaffEstimate(a,C(t)).Fleet.Estimate>=20)))why="没有需要争夺海峡的海上威胁";
        else if(kind=="ore" && (fronts>0 || a.SteelSupply>.85 && a.Blockade<.19))why="原料和航运状况不足以冒险";
        else if(kind=="flank" && (fronts>0 || !Active.Any(x=>x!=a && Allies(x,a) && x.AtWar &&
            Contact(x,b) && x.VictoryLoss>.03)))why="没有受威胁的共同侧翼";
        else if(kind=="protector" && (a.AtWar || S.Tension<16 || ratio<1.4))why="外交条件尚未成熟";
        else if(kind=="rival" && (S.Tension<42 || ratio<1.25 || fronts!=0 || a.Support<42))
            why="缺乏优势兵力或国内支持";
        else if(kind=="expansion" && (a.AtWar || a.Readiness<.62 || ReadyPlanes(a)<Math.Max(120,need*15)))
            why="陆空准备不足";
        else if(kind=="oil" && (OilRisk(a)<.22 || !OilPressure(a) && (fuel>=45 || a.FuelFulfilled>=.82)))
            why="进口或库存仍能支撑生产，争夺产地的收益不足";
        else if(kind=="frontier" && (a.AtWar || ratio<1.4 || b.VictoryLoss<.4))why="漫长边境不适合开辟第二战场";
        else if(kind=="buffer" && (a.Decisions.Contains("buffer/"+b.Tag) || S.Tension<43 || a.AtWar ||
            ratio<2 || !RegionalAlarm(a,b)))why="安全缓冲收益不足";
        else if(kind=="security" && (S.Tension<43 || a.AtWar || ratio<4 || !RegionalAlarm(a,b)))why="边境安全尚未改变";
        else if(kind=="revenge" && !(Origins[a.Tag].Any(i=>Controller(i)==b) ||
            b.Rivals.Any(t=>Allies(a,C(t)) && Contact(C(t),b) && C(t).VictoryLoss<.15)))
            why="没有实际失地或可以协同的战线";
        else if(kind is "revenge" or "recovery" && ratio<.81 &&
            !b.Rivals.Any(t=>Contact(C(t),b) && EstimatedPower(a,C(t))>theirs*.35))
            why="对方主力尚未被牵制";
        else if(kind=="revision" && (a.AtWar || ratio<1.75 || a.Opinion(b.Tag)>-35 || S.Tension>78))
            why="和平解决成本更低";

        double priority=aim.Priority+18*(strength-1)-cost-commitment;
        if(flank!=null)priority+=Math.Min(15,flank.Advantage*13);
        if(kind=="depth")priority+=OilRisk(a)*13;
        if(kind=="oil")priority+=OilRisk(a)*18;
        if(kind=="coerce" && access)priority+=4;
        double confidence=Limit(strength*.62+a.Readiness*.2+estimate.Confidence*.11-(cost+commitment)*.004,.05,.98);
        var status=bound?$"互不侵犯条约有效至 {Format(expires)}，仅限参谋研究。":"";
        return new Assessment(b.Tag,why==""?Math.Max(0,priority):0,confidence,Limit(invested+forecast.FieldPreparation),
            status+(why==""?aim.Motive:why)+"。"+(flank==null?"":flank.Summary+"。")+forecast.Summary)
            {Forecast=forecast,Detour=flank};
    }
}
