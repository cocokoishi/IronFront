using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed class InvasionLanding
{
    public int From,To,Unit,Review;
    public double Preparation,Required;
    public string Status="";
}

public sealed record LandingReport(int Unit,string Against,int From,int To,int ReadyDay,
    double Preparation,int RequiredConvoys,double Security,int Hazard,string Status,bool Manual)
{
    public BeachObservation Coast { get; init; }
}

public sealed partial class Simulation
{
    private const string PreparingLanding="筹备运输船和掩护舰队";

    private static double LandingLogistics(Country side)=>
        (.36+Math.Min(1.06,side.Convoys/290))*side.SeaAccess*(side.Has("landing")?1.25:.61);

    private static double LandingWork(Country side,Country enemy,bool remote,double km)
    {
        bool serious=enemy.Def.GreatPower;
        double baseCost=serious?(remote?315:1140):115;
        double work=baseCost*(.89+Math.Min(.45,km/11800));
        if(serious && enemy.Rivals.Count<=1)work*=1.22;
        if(!serious && side.Doctrine=="制海")work*=.72;
        return work;
    }

    // Only vessels covering the weakest leg of the real passage can open a
    // route. Reserve fleets in port cannot be counted as a covering force.
    public (double control,int zone) SeaControl(Country side,int from,int to)=>RouteControl(side,from,to,0);

    // A planning preview can move a fraction of our own fleet off its
    // current stations. Actual launches always use the deployed share.
    private (double control,int zone) RouteControl(Country side,int from,int to,double transfer)
    {
        int entry=Oceans.Harbor[from],exit=Oceans.Harbor[to];
        if(entry<0 || exit<0 || side.SeaMission=="reserve")return (0,-1);
        var route=SeaRoute(side,entry,exit);
        if(route.Length==0)return (0,-1);
        double load=transfer>0?route.Sum(z=>EscortNeed(side,z)):0;
        double worst=1;int zone=-1;
        foreach(int water in route)
        {
            double cover=LocalPower(side,water)*(1-transfer),threat=0;
            if(transfer>0)cover+=FleetPower(side)*transfer*EscortNeed(side,water)/load;
            foreach(string tag in side.Rivals)
            {
                var other=C(tag);
                threat+=LocalPower(other,water);
            }
            foreach(var ally in Active)
                if(ally!=side && Allies(side,ally) && ally.Hostile(R(to).Control) && ally.SeaMission!="reserve")
                    cover+=LocalPower(ally,water)*.53;
            double share=cover/(cover+threat+.35);
            if(share<worst){worst=share;zone=water;}
        }
        return (worst,zone);
    }

    private string LandingCheck(Country side,Army u,int from,int to,double security)
    {
        if(!side.Hostile(R(to).Control) || !HostileBase(side,Controller(to),from) ||
            R(from).Port==0 || R(to).Port==0)return "港口不可用";
        if(u.At!=from || u.To!=0)return "向出发港集结";
        if(InAction(u.Id))return "已接敌";
        if(Pinned(from) || Pinned(to))return "港口正在交战";
        if(side.Ships<5 || side.Convoys<AssaultHulls(u))return "缺少舰艇或运输船";
        if(!CanPush(u,D) || u.Org<.35)return "部队整补";
        if(side.Fuel<20 || side.SeaAccess<.15)return "缺乏油料或航线受阻";
        if(SailingKm(side,from,to)>AmphibiousRange(side))return "超出支援航程";
        if(side.Fuel<ShipFuel(AssaultHulls(u),SailingKm(side,from,to)))return "航渡燃油不足";
        if(security<.50)return "航路制海不足";
        return "";
    }

    public IEnumerable<LandingReport> Crossings(Country c)
    {
        foreach(var u in c.Armies)
        {
            if(u.Order!="land" || u.Objective==0 || u.Withdrawing(D))continue;
            var (security,weak)=SeaControl(c,u.At,u.Objective);
            string why=u.Convoy is {Beach.Length:>0}?$"航渡中 · {Format(u.Arrive)} 抵达":u.BeachLift>0?"抢滩中":LandingCheck(c,u,u.At,u.Objective,security);
            yield return new LandingReport(u.Id,u.Theatre,u.At,u.Objective,u.ReadyDay,
                Limit(1-(u.ReadyDay-D)/(double)Math.Max(1,u.ReadyDay-u.PlanDay)),
                AssaultHulls(u),security,weak,why!=""?why:u.ReadyDay>D?"装载准备":"等待出发",true)
                {Coast=ObserveBeach(c,u.Objective)};
        }
        foreach(var w in Fighting)
        {
            if(!w.Involves(c.Tag))continue;
            var p=w.Crossing(c.Tag);
            if(p.To<=0 || p.From<=0 || p.Required<=0)continue;
            var (security,weak)=SeaControl(c,p.From,p.To);
            var u=c.Armies.Find(x=>x.Id==p.Unit);
            var coast=ObserveBeach(c,p.To);
            string status=u?.Convoy is {Beach.Length:>0}?$"航渡中 · {Format(u.Arrive)} 抵达":u is {BeachLift:>0}?"抢滩中":p.Status==PreparingLanding?"筹备 · "+coast.Summary:p.Status;
            yield return new LandingReport(p.Unit,w.Other(c.Tag),p.From,p.To,-1,
                Limit(p.Preparation/p.Required),u==null?0:AssaultHulls(u),security,weak,status,false)
                {Coast=coast};
        }
    }

    private void PlayerLanding(Country side,Army u)
    {
        if(u.To!=0 || u.Withdrawing(D) || u.ReadyDay>D || InAction(u.Id))return;
        int target=u.Objective;
        if(target==0 || R(target).Control!=u.Theatre || !side.Hostile(u.Theatre))
        {ResetOrder(u);u.Order="hold";return;}
        var route=SeaControl(side,u.At,target);
        if(LandingCheck(side,u,u.At,target,route.control)!="")return;
        StartCrossing(Conflict(side.Tag,u.Theatre)!,side,Controller(target),u,u.At,target);
    }

    private void StartCrossing(War w,Country side,Country enemy,Army u,int port,int target)
    {
        SailAssault(side,enemy,u,port,target);
    }

    private void EndCrossing(War w,Country side,Engagement e,bool captured)
    {
        var plan=w.Crossing(side.Tag);
        if(plan.Unit!=e.Lead || plan.To!=e.To)return;
        if(!captured)S.Timers["landing-failed/"+side.Tag+"/"+e.To]=D;
        if(side.Armies.Find(u=>u.Id==plan.Unit) is {} unit && unit.Duty=="landing")CancelPost(unit);
        plan.Preparation*=captured?.19:.37;
        plan.Status=captured?"桥头堡已建立":"登陆受阻";
        plan.Unit=plan.From=plan.To=0;
        plan.Review=D+(captured?32:60);
    }

    private void NavalFront(War w,Country a,Country b,bool land=false)
    {
        if(!S.InvasionAI || S.Battles.Any(e=>e.War==w.Id && e.Landing))return;
        foreach(var side in new[]{a,b})
        {
            var enemy=side==a?b:a;
            var p=w.Crossing(side.Tag);
            if(side.Armies.Any(u=>u.Convoy?.Beach==enemy.Tag ||
                u.BeachLift>0 && u.Theatre==enemy.Tag))continue;
            if(land && side.Doctrine!="制海")continue;
            if(!AI(side) && !side.Decisions.Contains("delegate") ||
                side.SeaMission=="reserve" || side.Ships<9 || side.Convoys<12 || side.Fuel<50 ||
                side.Divisions<5 || side.VictoryLoss>.13 || side.SeaAccess<.21 ||
                side.Armies.Any(u=>u.Order=="land" && u.Theatre==enemy.Tag))
            {
                p.Status="本土防御或海运能力不足";
                continue;
            }
            if(side.Aim!="" && Contact(side,C(side.Aim)) && side.Doctrine!="制海")continue;
            if(Expedition(side)!=w)continue;
            var estimate=StaffEstimate(side,enemy);
            bool serious=enemy.Def.GreatPower;
            double air=ReadyPlanes(side)/(estimate.Airframes.Estimate+500);
            double distance=SailingKm(side,p.From,p.To);
            double logistics=LandingLogistics(side);
            bool remote=IsOverseas(enemy,p.To);
            bool flank=serious && !remote && CoastalFront(side,enemy,p.To,distance);
            p.Required=flank?FlankWork(p.To,distance):LandingWork(side,enemy,remote,distance);
            double build=Pulse*logistics*Limit(.66+air*.24,.5,1.15);
            if(serious && !remote)
            {
                bool coalition=Active.Any(t=>t!=side && Allies(side,t) && t.Hostile(enemy.Tag) &&
                    t.Ships>40 && t.Convoys>85 && ReadyPlanes(t)>1200);
                if(!coalition && air<1.15 && enemy.VictoryLoss<.23)build*=.44;
                if(side.Fatigue>40 || side.Convoys<90)build*=.5;
                if(estimate.Fleet.Estimate<side.Ships*.15 && SeaControl(side,p.From,p.To).control>.77)p.Required*=.79;
            }
            p.Preparation=Math.Min(p.Required,p.Preparation+build);
            p.Status=PreparingLanding;
            if(p.Preparation<p.Required*.57)continue;
            var unit=side.Armies.Find(u=>u.Id==p.Unit && u.Order=="auto" && u.Theatre==enemy.Tag &&
                !u.Withdrawing(D) && u.Strength>.3 && !InAction(u.Id) && u.Org>.20);
            if(unit==null)
            {
                p.Unit=0;
                unit=AssembleLanding(side,enemy,p);
            }
            if(unit==null)
            {
                p.Status="等待可用的登陆部队";
                if(HomeExcess(side,true)==0)p.Status="等待预备队接替本土守备";
                else if(p.Preparation>=p.Required)ReleaseLanding(side,p,36,"未能调运突击部队");
                continue;
            }
            unit.Until=D+45;
            if(unit.At!=p.From && unit.To==0 && unit.Route.Count==0)
            {
                Reception? berths=new(this,side,true);
                unit.Route=TransferRoute(side,unit,p.From,ref berths);
                if(unit.Route.Count==0){p.Status="集结道路受阻";p.Unit=0;CancelPost(unit);continue;}
            }
            if(unit.Afloat){p.Status="运往前进基地";continue;}
            DivertAtPort(side,unit);
            var control=SeaControl(side,p.From,p.To);
            string blocked=LandingCheck(side,unit,p.From,p.To,control.control);
            if(blocked!="")
            {
                p.Status=blocked;
                continue;
            }
            if(p.Preparation<p.Required)continue;
            if(Weather(p.To) is "严寒" or "季风"){p.Status="等待天气转好";continue;}
            // A last report may identify troops missed during planning.
            // A fleet that has already sailed never reaches this branch.
            if(ReconsiderBeach(side,enemy,unit,p))continue;
            StartCrossing(w,side,enemy,unit,p.From,p.To);p.Status="正在登陆";
            return;
        }
    }

    private bool SelectBeach(Country side,Country enemy,InvasionLanding plan,bool flankOnly=false,bool riverStudy=false)
    {
        int home=HomeTerminal(side);
        var ports=new List<(int Port,double Staging)>();
        foreach(int id in Harbors(side).Concat(CoBelligerents(side,enemy)
            .Where(t=>t.SeaAccess>=.3).SelectMany(Harbors)))
        {
            var source=R(id);
            if(source.Port==0 || Pinned(id) || Controller(id)!=side && (D-source.LastChange<15 || !HostileBase(side,enemy,id)))continue;
            if(riverStudy && !AI(side) && !side.Armies.Any(u=>u.At==id && LandingReserve(side,u,enemy.Tag)))continue;
            double assembly=Distance(id,side.Capital)*.16;
            bool forward=side.Armies.Any(u=>u.At==id && LandingReserve(side,u,enemy.Tag));
            if(!forward && !Connected(id,side.Capital))
            {
                if(home==0)continue;
                double voyage=SailingKm(side,home,id);
                if(!double.IsFinite(voyage))continue;
                assembly=voyage*.28+235+Math.Max(0,4-source.Port)*40;
                var approach=SeaRoute(side,Oceans.Harbor[home],Oceans.Harbor[id]);
                if(approach.Length==0 || approach.Any(z=>DangerAt(side,z).Risk>=.83))continue;
            }
            ports.Add((id,forward?0:assembly));
        }
        var inland=BeachRoads(side,enemy);
        double wave=FirstWave(side,enemy,plan);
        double reach=AmphibiousRange(side),oil=OilRisk(side);
        double best=double.NegativeInfinity;
        int port=0,target=0;
        bool mandate=YangtzeMandate(side,enemy);
        foreach(int dest in Harbors(enemy))
        {
            var place=Map[dest];
            if(!place.Port || R(dest).Port==0 || !Ready("rest/"+side.Tag+"/"+dest,150))continue;
            int src=0;
            double cost=double.PositiveInfinity,range=0,staging=0,power=0,possible=0;
            foreach(var candidate in ports)
            {
                double leg=SailingKm(side,candidate.Port,dest);
                if(leg>reach || leg>4500 && side.Convoys<90 || leg+candidate.Staging>=cost)continue;
                double local=SeaControl(side,candidate.Port,dest).control;
                double supported=local;
                if(local<.5 && side.Patrol<0 && side.SeaTarget==0)
                    supported=Math.Max(local,RouteControl(side,candidate.Port,dest,.45).control);
                if(supported<.44)continue;
                src=candidate.Port;range=leg;staging=candidate.Staging;cost=leg+staging;
                power=local;possible=supported;
            }
            if(src==0 || flankOnly && !CoastalFront(side,enemy,dest,range))continue;
            bool approach=(riverStudy || mandate) && RiverApproach(dest);
            if(riverStudy && !approach || !riverStudy && RiverOperationPaused(side,enemy,dest))continue;
            var observation=ObserveBeach(side,dest);
            // National charts show the surveyed port and pre-war works.
            // A photograph of troops does not reveal today's construction.
            int works=(place.Flags.Contains('f')?4:0)+(place.Capital?1:0);
            double prior=Math.Min(4,.55+place.Value*.13+ChartedPort(dest)*.22+works*.18);
            double guards=prior+(observation.Divisions-prior)*observation.Confidence;
            double support=Math.Min(3.2,Math.Sqrt(AirCover(side,dest).Support)*.13);
            double berth=Math.Min(R(src).Port*(1-.6*R(src).Damage),ChartedPort(dest));
            double closer=(Distance(src,enemy.Capital)-Distance(dest,enemy.Capital))/1300;
            double objective=place.Value*.46;
            if(inland.TryGetValue(dest,out double road) && road>0)
                objective=Math.Max(objective,3.7*Math.Exp(-road/330));
            double resistance=BeachRisk(side,enemy,src,observation,guards,wave);
            double score=8*Math.Exp(-range/1500)+objective-works*1.25-resistance+
                Math.Clamp(closer,-3,3)+power*3+possible*2-Math.Min(14,guards*1.64)+support+Math.Sqrt(berth)-staging/800;
            if(S.LocalResources)
            {
                // Use known deposits near the quay, never hidden stocks
                // or the enemy's current production or repair schedule.
                var goods=Deposits[dest];
                foreach(int near in place.Adjacent)
                    if(Controller(near)==enemy)goods+=Deposits[near]*.6;
                score+=Limit(Math.Sqrt(goods.Oil/8))*(2+7*oil)+
                    Limit(Math.Sqrt(goods.Rubber/6))*(1+3*(1-side.RubberSupply));
            }
            if(R(dest).Owner!=enemy.Tag && Allies(side,C(R(dest).Owner)))score+=4;
            if(IsOverseas(enemy,dest))score-=2;
            if(approach && mandate)score+=8;
            if(side.SeaTarget==dest)score+=20;
            if(side.Patrol>=0 && Oceans.Harbor[dest]==side.Patrol)score+=6;
            if(place.Tag==side.Tag)score+=7;
            if(score>best){target=dest;port=src;best=score;}
        }
        if(target!=plan.To || port!=plan.From)
        {
            if(plan.Unit!=0 && side.Armies.Find(a=>a.Id==plan.Unit) is {} unit && unit.Duty=="landing")CancelPost(unit);
            plan.Preparation*=.72;plan.Unit=0;
        }
        plan.To=target;plan.From=port;plan.Review=D+98;
        if(target==0)plan.Status="没有航程内的安全出发港与目标";
        return target>0;
    }
}
