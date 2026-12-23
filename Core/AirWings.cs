using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed class AirWing
{
    public int Id,Home,Size,Target,Ready;
    public string Mission="reserve";
    public double Sorties,Losses;
    public bool StaffRecon;
}
public readonly record struct FlightGroup(int Wing,int Home,int Target,string Mission,double Planes,int Range,int Ready);
public readonly record struct AirBase(int At,int Capacity,int Assigned,double Ready);
public readonly record struct LocalAir(double Aircraft,double Power,double Support,double Bombers);

public sealed partial class Simulation
{
    public static readonly string[] AirOrders=["support","superiority","bomb","reserve","recon"];
    public static int Reach(Country c,string order)=>order switch
    {
        "bomb"=>c.Has("bomber")?1710:1040,
        "recon"=>c.Has("bomber")?1275:840,
        "support"=>c.Has("closeair")?735:615,
        "superiority"=>c.Has("jets")?1060:c.Has("fighter")?920:785,
        _=>0
    };

    public int RunwayCapacity(Country c,int site)
    {
        if(site<1 || site>=Map.Length || Controller(site)!=c)return 0;
        var r=R(site);
        return Math.Max(0,(int)Math.Floor(r.Airfield*215*(1-.82*r.Damage)*
            (r.Owner==c.Tag?1:Limit(.25+(D-r.LastChange)/100.0))));
    }

    public int AvailableRoom(Country c,int site,int moving=0)=>Math.Max(0,RunwayCapacity(c,site)-
        c.Wings.Where(w=>w.Home==site && w.Id!=moving).Sum(w=>w.Size));

    public Result DeployWing(Country c,int site,int count,string mission,int target=0)
    {
        if(!AirOrders.Contains(mission))return Result.No("无效空中任务");
        if(count<10 || count>1000 || c.Wings.Count>=48)return Result.No("每联队 10 至 1000 架，最多 48 支独立联队");
        if(AvailableRoom(c,site)<count)return Result.No("机场不属己方或可用机位不足");
        if(c.Wings.Sum(w=>w.Size)+count>Math.Min(c.Aircraft,c.Crews))
            return Result.No("没有足够未分配的飞机或受训机组");
        if(!ValidSortie(c,site,target,mission))return Result.No("目标超出这项任务的作战半径");
        var group=new AirWing{Id=c.NextWing++,Home=site,Target=mission=="reserve"?0:target,
            Size=count,Mission=mission,Ready=D+2};
        c.Wings.Add(group);ResetAir(c);
        return Result.Yes($"第 {group.Id} 航空联队驻扎{At(site)}，{Format(group.Ready)} 就绪");
    }

    private static bool ValidSortie(Country c,int site,int target,string mission)=>
        target==0 || mission!="reserve" && target>0 && target<Map.Length && Distance(site,target)<=Reach(c,mission);

    public Result TaskWing(Country c,int number,string mission,int target=0)
    {
        var wing=c.Wings.Find(w=>w.Id==number);
        if(wing==null || !AirOrders.Contains(mission))return Result.No("联队或任务不存在");
        if(!ValidSortie(c,wing.Home,target,mission))return Result.No("请先转场，目标超过 "+Reach(c,mission)+" 千米的作战半径");
        wing.Mission=mission;wing.Target=target;wing.StaffRecon=false;ResetAir(c);
        return Result.Yes($"第 {number} 航空联队 · "+(target==0?mission=="reserve"?"停飞待命":"基地周边自动选区":At(target)));
    }
    public Result RebaseWing(Country c,int number,int site)
    {
        var wing=c.Wings.Find(w=>w.Id==number);
        if(wing==null)return Result.No("联队不存在");
        if(wing.Home==site || RunwayCapacity(c,site)==0 || AvailableRoom(c,site,number)<wing.Size)
            return Result.No("请选择有足够空位的另一座己方机场");
        double distance=Distance(wing.Home,site);
        if(distance>2200)return Result.No("超过 2200 千米的转场航程，请寻找中途机场");
        double fuel=wing.Size*distance*.00026;
        if(c.Fuel<fuel)return Result.No($"转场需要 {fuel:0} 燃料");
        c.Fuel-=fuel;wing.Ready=Math.Max(wing.Ready,D)+1+(int)Math.Ceiling(distance/650);
        wing.Home=site;wing.Target=0;wing.StaffRecon=false;ResetAir(c);
        return Result.Yes($"第 {number} 航空联队转往{At(site)} · {Format(wing.Ready)} 重新就绪");
    }
    public Result StandDownWing(Country c,int number)
    {
        if(c.Wings.RemoveAll(w=>w.Id==number)==0)return Result.No("联队不存在");
        ResetAir(c);return Result.Yes("已撤销独立联队，现有飞机和机组交回统一调度");
    }

    // Rebuild purely derived station allocations from the country, map and
    // day. Reading a battle forecast must never spend planes or advance time.
    private sealed class Allocation
    {
        public int Day=-1,Revision=-1,Target;
        public string Mission="";
        public double Ready,Decks;
        public readonly List<FlightGroup> Groups=[];
        public readonly Dictionary<int,int> Free=[];
    }
    private readonly Dictionary<string,Allocation> _allocations=[];
    private void ResetAir(Country c)
    {
        if(_allocations.TryGetValue(c.Tag,out var data))data.Day=-1;
    }

    private Allocation SortiePlan(Country c)
    {
        if(!_allocations.TryGetValue(c.Tag,out var plan))_allocations[c.Tag]=plan=new();
        double total=ReadyPlanes(c);
        if(plan.Day==D && plan.Revision==S.Revision && plan.Ready==total &&
            plan.Mission==c.AirMission && plan.Target==c.AirTarget)return plan;
        plan.Day=D;plan.Revision=S.Revision;plan.Ready=total;plan.Mission=c.AirMission;plan.Target=c.AirTarget;
        plan.Groups.Clear();plan.Free.Clear();plan.Decks=0;
        double free=total;
        double space=0;
        foreach(int id in Lands(c.Tag))
        {
            if(R(id).Airfield<=0)continue;
            int capacity=RunwayCapacity(c,id);
            space+=capacity;plan.Free[id]=capacity;
        }
        foreach(var wing in c.Wings)
        {
            int occupied=Math.Min(wing.Size,plan.Free.GetValueOrDefault(wing.Home));
            plan.Free[wing.Home]=plan.Free.GetValueOrDefault(wing.Home)-occupied;
            space-=occupied;
            // Under-strength or displaced squadrons do not turn into another
            // active automatic squadron elsewhere in the country.
            double count=Math.Min(free,occupied);
            free=Math.Max(0,free-wing.Size);
            plan.Groups.Add(new FlightGroup(wing.Id,wing.Home,wing.Target,wing.Mission,count,Reach(c,wing.Mission),wing.Ready));
        }
        if(free<.01 || c.AirMission=="reserve")return plan;
        double decks=c.Has("carrier")?c.Ships*3.1:0;
        double fill=Limit(free/Math.Max(1,space+decks));
        plan.Decks=decks*fill;
        foreach(var pair in plan.Free)
        {
            if(pair.Value==0)continue;
            plan.Groups.Add(new FlightGroup(0,pair.Key,c.AirTarget,c.AirMission,fill*pair.Value,Reach(c,c.AirMission),0));
        }
        return plan;
    }

    public IReadOnlyList<FlightGroup> AirGroups(Country c)=>SortiePlan(c).Groups;
    public IEnumerable<AirBase> AirBases(Country c)
    {
        var plan=SortiePlan(c);
        foreach(var pair in plan.Free)
        {
            int slots=RunwayCapacity(c,pair.Key);
            if(slots<=0)continue;
            yield return new AirBase(pair.Key,slots,slots-pair.Value,plan.Groups
                .Where(g=>g.Home==pair.Key && g.Ready<=D && g.Mission!="reserve").Sum(g=>g.Planes));
        }
    }
    private void RecoverWings(Country c)
    {
        if(c.Wings.Count==0)return;
        foreach(var wing in c.Wings.ToArray())
        {
            if(Controller(wing.Home)==c && R(wing.Home).Airfield>0)continue;
            int airfield=Lands(c.Tag).Where(i=>R(i).Airfield>0 && Distance(wing.Home,i)<1200 && AvailableRoom(c,i,wing.Id)>=wing.Size)
                .MinByOrDefault(i=>Distance(wing.Home,i));
            int place=wing.Home;wing.Ready=D+5;wing.Target=0;
            if(airfield>0)wing.Home=airfield;
            else c.Wings.Remove(wing);
            Report("displacedwing",c.Tag,at:place,note:airfield>0?$"第 {wing.Id} 航空联队撤往{At(airfield)}。":
                $"第 {wing.Id} 航空联队撤销独立编制，人员和物资回到全国储备。");
            ResetAir(c);
        }
    }

    private double ReachFactor(FlightGroup group,int target)
    {
        if(group.Planes<.1 || group.Ready>D || group.Range==0)return 0;
        double km=Distance(group.Home,target);
        if(km>group.Range)return 0;
        double priority=1;
        if(group.Target>0)
        {
            double separation=Distance(group.Target,target);
            if(group.Wing>0 && separation>220)return 0;
            priority=separation>420?.42:separation>220?.65:1;
        }
        return priority*(1-.48*Math.Pow(km/group.Range,2));
    }

    public LocalAir AirCover(Country c,int tile)
    {
        if(tile<=0 || tile>=Map.Length || ReadyPlanes(c)<.1 || FuelReadiness(c,3)<.12)return default;
        var plan=SortiePlan(c);
        double aircraft=0,power=0,support=0,bombers=0;
        foreach(var group in plan.Groups)
        {
            if(group.Mission=="recon")continue;
            double weight=ReachFactor(group,tile);
            if(weight<=0)continue;
            // A base serving several live contacts must divide its sorties.
            // A prospective target counts as one more contact in a preview.
            int contacts=1;
            foreach(var battle in S.Battles)
            {
                if(battle.To==tile || !battle.Involves(c.Tag))continue;
                if(ReachFactor(group,battle.To)>0)contacts++;
            }
            double used=group.Planes*weight/contacts;
            aircraft+=used;
            power+=used*(group.Mission=="superiority"?1.28:group.Mission=="bomb"?.27:.87);
            if(group.Mission=="support")support+=used;
            if(group.Mission=="bomb")bombers+=used;
        }
        if(plan.Decks>.1 && c.SeaMission!="reserve")
        {
            int zone=Oceans.Harbor[tile];
            if(zone<0 && Map[tile].Coastal)zone=Oceans.Nearest(Map[tile].Longitude,Map[tile].Latitude).Id;
            if(zone>=0 && zone<c.FleetShare.Length)
            {
                int sorties=1;
                foreach(var e in S.Battles)
                    if(e.To!=tile && e.Involves(c.Tag) && Oceans.Harbor[e.To]==zone)sorties++;
                double deck=plan.Decks*c.FleetShare[zone]/sorties;
                power+=deck;aircraft+=deck;
                if(c.AirMission=="support")support+=deck;
            }
        }
        double weather=Weather(tile) switch {"严寒"=>.76,"季风"=>.64,"泥泞"=>.86,"暴雪"=>.48,_=>1};
        double readiness=(.28+.72*FuelReadiness(c,6))*weather;
        double tech=(c.Has("fighter")?1.2:1)*(c.Has("interceptor")?1.22:1)*(c.Has("jets")?1.35:1)*(c.Has("aviation")?1.12:1);
        return new LocalAir(aircraft*readiness,power*tech*readiness,support*readiness,bombers*readiness);
    }

    private static double SupportFactor(Country c,LocalAir air,double advantage)
    {
        double share=air.Support/Math.Max(1,air.Aircraft);
        return 1+Math.Max(0,advantage)*(.075+share*(c.Has("closeair")?.2:.11));
    }

    private void AirOperations()
    {
        foreach(var c in Active)
        {
            if(!c.AtWar || ReadyPlanes(c)<10 || FuelReadiness(c,3)<.12)continue;
            if(AI(c) && c.AirTarget==0 && Ready("aviation/"+c.Tag,36))
            {
                S.Timers["aviation/"+c.Tag]=D;
                bool fight=c.Rivals.Any(t=>Contact(c,C(t)));
                double enemies=c.Rivals.Max(t=>ReadyPlanes(C(t)));
                bool raid=c.Has("bomber") && (ReadyPlanes(c)>enemies*1.25 || !fight);
                c.AirMission=raid && (!fight || c.Blockade<.2 && c.VictoryLoss<.07 && D/36%3==0)?"bomb":
                    ReadyPlanes(c)<enemies*.68?"superiority":"support";
            }
            var detachment=SortiePlan(c);
            foreach(var wing in c.Wings)
                if(wing.Ready<=D && wing.Mission is not ("reserve" or "recon"))
                    wing.Sorties+=detachment.Groups.Find(g=>g.Wing==wing.Id).Planes;
            // Every group strikes at most one target per operational cycle.
            foreach(var wing in c.Wings)
            {
                if(wing.Ready>D || wing.Mission!="bomb")continue;
                var group=SortiePlan(c).Groups.Find(g=>g.Wing==wing.Id);
                int objective=BombTarget(c,group);
                if(objective>0)Raid(c,C(R(objective).Control),group,objective,wing);
            }
            if(c.AirMission=="bomb")
            {
                // Pick a small set of targets and aggregate attacking groups
                // by destination to avoid one combat per individual aircraft.
                var selected=new List<(FlightGroup group,int tile)>();
                foreach(var group in SortiePlan(c).Groups)
                {
                    if(group.Wing!=0 || group.Planes<5)continue;
                    int tile=BombTarget(c,group);
                    if(tile>0)selected.Add((group,tile));
                }
                foreach(var set in selected.GroupBy(e=>e.tile))
                {
                    var group=set.MaxBy(e=>e.group.Planes).group;
                    double count=set.Sum(e=>e.group.Planes*ReachFactor(e.group,e.tile));
                    Raid(c,Controller(set.Key),group,set.Key,null,count);
                }
            }
            if(c.AirMission!="reserve" || c.Wings.Any(w=>w.Mission is "support" or "superiority"))AirCombat(c);
        }
    }

    private int BombTarget(Country c,FlightGroup group)
    {
        if(group.Target>0)
            return c.Hostile(R(group.Target).Control) && ReachFactor(group,group.Target)>0?group.Target:0;
        int pick=0;double best=0;
        foreach(string tag in c.Rivals)
        {
            var other=C(tag);
            foreach(int i in HomeObjectives(other))
            {
                var site=Map[i];var r=R(i);
                double value=site.Value+(site.Flags.Contains('i')?6:0)+r.Arsenal*3+r.Industry+r.Airfield+r.Rail*.5+
                    (i==other.Capital?5:0);
                double score=value*ReachFactor(group,i)*(1-r.Damage)/(1+.22*r.Flak);
                if(score>best){best=score;pick=i;}
            }
        }
        return pick;
    }
    private IEnumerable<int> HomeObjectives(Country c)
    {
        foreach(int i in Origins[c.Tag])
            if(Map[i].IsHub && Map[i].Value>=3 && Controller(i)==c)yield return i;
    }

    private void Raid(Country c,Country enemy,FlightGroup group,int target,AirWing? wing,double amount=-1)
    {
        double ready=amount<0?group.Planes*ReachFactor(group,target):amount;
        ready*=FuelReadiness(c,3);
        if(ready<2)return;
        var r=R(target);
        double defense=AirCover(enemy,target).Power;
        double aa=r.Flak+r.Radar*(enemy.Has("radar")?1.8:1);
        double ratio=defense/Math.Max(1,defense+ready);
        double lost=Math.Min(ready,ready*(.006+.051*ratio+aa*.002)*Range(.6,1.33));
        double intercept=Math.Min(defense,Math.Min(ready,defense)*Range(.001,.009));
        AirLoss(c,lost,false);AirLoss(enemy,intercept,true);
        if(wing!=null)wing.Losses+=lost;
        double damage=Limit((ready-lost)/2800,0,.24)*(1-.81*ratio)*(c.Has("bomber")?1.4:1)*
            (enemy.Has("dispersion")?.6:1)/(1+.22*aa);
        damage=Math.Min(1-r.Damage,damage);
        r.Damage+=damage;
        if(r.Airfield>0)ResetAir(enemy);
        S.Strikes.Add(new Strike {At=target,From=group.Home,Wing=group.Wing,Day=D,Side=c.Tag,Target=enemy.Tag,Kind="bomb",
            Damage=damage,Attack=ready,Defense=defense,Lost=lost,Intercepted=intercept});
        if(damage>.045 && Mark("bomb/"+enemy.Tag,107))Report("bomb",c.Tag,enemy.Tag,target,$"设施受损 {r.Damage:P0}，本次损失 {lost:0} 架飞机。");
    }

    private void AirCombat(Country c)
    {
        foreach(var battle in S.Battles)
        {
            if(battle.Attacker!=c.Tag)continue;
            var other=C(battle.Defender);
            double ours=AirCover(c,battle.To).Power;
            double theirs=AirCover(other,battle.To).Power;
            if(ours<5)continue;
            double common=Math.Min(ours,theirs);
            double lostA=Math.Min(ours,common*Range(.01,.035)+R(battle.To).Flak*.68);
            double lostB=Math.Min(theirs,common*Range(.01,.031)/(1+R(battle.To).Flak*.05));
            AirLoss(c,lostA,false);AirLoss(other,lostB,true);
            if(lostA+lostB>2)
                S.Strikes.Add(new Strike{At=battle.To,Day=D,Side=c.Tag,Target=other.Tag,Kind="intercept",Attack=ours,
                    Defense=theirs,Lost=lostA,Intercepted=lostB});
            if(lostA+lostB>28 && Mark("air/"+battle.War,168))
                Report("air",c.Tag,other.Tag,battle.To,$"两军合计损失 {lostA+lostB:0} 架飞机。");
        }
    }
}

public sealed partial class Desk
{
    private Reply AirDesk(string verb)
    {
        if(verb=="wing")
        {
            switch(Key(1))
            {
                case "create":
                    return Game.DeployWing(Me,Loc(2),Number(3,10,1000),One(4,Simulation.AirOrders),Arg(5)==""?0:Loc(5));
                case "task":
                    return Game.TaskWing(Me,Number(2,1),One(3,Simulation.AirOrders),Arg(4)==""?0:Loc(4));
                case "rebase":return Game.RebaseWing(Me,Number(2,1),Loc(3));
                case "disband":return Game.StandDownWing(Me,Number(2,1));
                default:return Reply.No("wing create 地块 数量 任务 [目标] / task 联队号 任务 [目标] / rebase 联队号 新机场 / disband 联队号");
            }
        }
        if(verb=="aircover")
        {
            var site=Loc(1);
            var c=NationAt(2,Game.Player);
            var cover=Game.AirCover(c,site);
            return Reply.Yes($"{c.Name} · {Map[site].Name}   可投入 {cover.Aircraft:0} 架   当地空中力量 {cover.Power:0}   支援 {cover.Support:0}   轰炸 {cover.Bombers:0}",cover);
        }
        var side=NationAt(1,Game.Player);
        if(verb=="airbases")
        {
            var bases=Game.AirBases(side).OrderByDescending(p=>p.Capacity).ToList();
            return Reply.Yes(bases.Count==0?"没有可用机场":string.Join("\n",bases.Select(b=>
                $"{Map[b.At].Name}   独立联队机位 {b.Assigned}/{b.Capacity}    可用 {b.Ready:0} 架")),bases);
        }
        if(verb=="sorties")
        {
            var raids=S.Strikes.Where(t=>t.Side==side.Tag || t.Target==side.Tag).Reverse().ToList();
            return Reply.Yes(raids.Count==0?"近期没有空战报告":string.Join("\n",raids.Select(r=>
                $"{Format(r.Day)}   {r.Side} → {r.Target}    {Map[r.At].Name}    {r.Kind}   双方损失 {r.Lost:0} / {r.Intercepted:0} 架    设施损害 {r.Damage:P1}")),raids);
        }
        var groups=Game.AirGroups(side).Where(g=>g.Wing>0).ToList();
        return Reply.Yes(groups.Count==0?"没有独立联队":string.Join("\n",groups.Select(g=>
            $"#{g.Wing}  {Map[g.Home].Name}   {g.Mission}   {(g.Target>0?Map[g.Target].Name:"本地")}   {g.Planes:0} 架   "+(g.Ready>S.Day?Format(g.Ready)+" 就绪":"已部署"))),
            new{orders=side.Wings,groups,automatic=Game.AirGroups(side).Where(g=>g.Wing==0)});
    }
}
