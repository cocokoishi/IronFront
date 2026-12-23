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

    // Only vessels covering the weakest leg of the real passage can open a
    // route. Reserve fleets in port cannot be counted as a covering force.
    public (double control,int zone) SeaControl(Country side,int from,int to)
    {
        int entry=Oceans.Harbor[from],exit=Oceans.Harbor[to];
        if(entry<0 || exit<0 || side.SeaMission=="reserve")return (0,-1);
        var route=SeaRoute(side,entry,exit);
        if(route.Length==0)return (0,-1);
        double worst=1;int zone=-1;
        foreach(int water in route)
        {
            double cover=LocalPower(side,water),threat=0;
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
            if(side.Armies.Any(u=>u.Convoy?.Beach==enemy.Tag))continue;
            if(!AI(side) && !side.Decisions.Contains("delegate") ||
                side.SeaMission=="reserve" || side.Ships<9 || side.Convoys<12 || side.Fuel<50 ||
                side.Divisions<5 || side.VictoryLoss>.13 || side.SeaAccess<.21 ||
                side.Armies.Any(u=>u.Order=="land" && u.Theatre==enemy.Tag))
            {
                p.Status="本土防御或海运能力不足";
                continue;
            }
            if(land && (side.Doctrine!="制海" || side.Divisions<26 || D-w.LastAdvance<76 && p.Unit==0))continue;
            if(side.Aim!="" && Contact(side,C(side.Aim)) && side.Doctrine!="制海")continue;
            if(side.Divisions<15 && enemy.Def.GreatPower)continue;
            if(side.Armies.All(u=>u.Theatre!=enemy.Tag && u.Id!=p.Unit || u.Order!="auto"))continue;
            var estimate=StaffEstimate(side,enemy);
            double ours=FleetScreen(side,enemy),theirs=estimate.Fleet.Estimate;
            double allies=0,largest=theirs;
            foreach(string other in side.Rivals)
            {
                if(other==enemy.Tag)continue;
                double fleet=StaffEstimate(side,C(other)).Fleet.Estimate;
                largest=Math.Max(largest,fleet);
                if(Allies(C(other),enemy))allies+=fleet;
            }
            theirs+=Math.Min(allies*.32,Math.Max(6,theirs*.6));
            if(ours<theirs*.77 || ours<largest*.42)
            {p.Status="等待海军取得优势";continue;}
            bool serious=enemy.Def.GreatPower;
            double air=ReadyPlanes(side)/(estimate.Airframes.Estimate+500);
            if(!side.Has("landing") && serious && air<1.55)continue;
            bool valid=p.From>0 && p.To>0 && Controller(p.To)==enemy && HostileBase(side,enemy,p.From) &&
                R(p.To).Port>0 && R(p.From).Port>0 && SailingKm(side,p.From,p.To)<=AmphibiousRange(side);
            // A dated report can justify a change of beach after assembly
            // has started. An unseen redeployment cannot trigger one.
            bool examine=p.Review<=D && p.Unit==0;
            if(valid && p.Review<=D && p.Unit!=0)
            {
                var shore=ObserveBeach(side,p.To);
                var column=side.Armies.Find(u=>u.Id==p.Unit);
                examine=column is {To:0} && shore.Confidence>.48 && shore.Divisions>column.Divisions*1.5;
                if(!examine)p.Review=D+28;
            }
            if(!valid || examine)
            {
                if(!valid && p.Review>D && p.To==0)continue;
                if(!SelectBeach(side,enemy,p))continue;
            }
            double distance=SailingKm(side,p.From,p.To);
            double logistics=(.36+Math.Min(1.06,side.Convoys/290))*side.SeaAccess*(side.Has("landing")?1.25:.61);
            bool remote=IsOverseas(enemy,p.To);
            double baseCost=serious?(remote?315:1140):115;
            p.Required=baseCost*(.89+Math.Min(.45,distance/11800));
            if(serious && enemy.Rivals.Count<=1)p.Required*=1.22;
            if(!serious && side.Doctrine=="制海")p.Required*=.72;
            double build=Pulse*logistics*Limit(.66+air*.24,.5,1.15);
            if(serious && !remote)
            {
                bool coalition=Active.Any(t=>t!=side && Allies(side,t) && t.Hostile(enemy.Tag) &&
                    t.Ships>40 && t.Convoys>85 && ReadyPlanes(t)>1200);
                if(!coalition && air<1.15 && enemy.VictoryLoss<.23)build*=.44;
                if(side.Fatigue>40 || side.Convoys<90)build*=.5;
                if(estimate.Fleet.Estimate<side.Ships*.15 && enemy.SeaAccess<.46)p.Required*=.79;
            }
            p.Preparation=Math.Min(p.Required,p.Preparation+build);
            p.Status=PreparingLanding;
            if(p.Preparation<p.Required*.57)continue;
            var unit=side.Armies.Find(u=>u.Id==p.Unit && u.Order=="auto" && u.Theatre==enemy.Tag &&
                !u.Withdrawing(D) && u.Strength>.3 && !InAction(u.Id) && u.Org>.20);
            if(unit==null)
            {
                p.Unit=0;
                Reception? berths=null;
                foreach(var candidate in side.Armies.Where(u=>u.Order=="auto" && u.Theatre==enemy.Tag && u.Org>.47 &&
                    !InTransit(u) && !u.Regrouping(D) && u.Strength>.59 && u.RestUntil<=D && !InAction(u.Id) && !Pinned(u.At) &&
                    !Posted(u,D) && !Map[u.At].Adjacent.Any(i=>side.Hostile(R(i).Control)))
                    .OrderByDescending(u=>UnitWeight(u)*(u.Type=="marines"?2:1)/(1+Distance(u.At,p.From)/2500)))
                {
                    var path=TransferRoute(side,candidate,p.From,ref berths);
                    if(candidate.At!=p.From && (path.Count==0 || !HasLift(side,candidate,path)))continue;
                    unit=candidate;unit.Route=path;unit.Post=p.From;unit.Duty="landing";
                    unit.Front=p.From;unit.Until=D+240;p.Unit=unit.Id;break;
                }
            }
            if(unit==null){p.Status="等待可用的登陆部队";continue;}
            unit.Until=D+45;
            if(unit.At!=p.From && unit.To==0 && unit.Route.Count==0)
            {
                Reception? berths=null;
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
                if(control.control<.5 && p.Review+180<D){p.Review=D;p.Unit=0;CancelPost(unit);}
                continue;
            }
            if(p.Preparation<p.Required)continue;
            if(Weather(p.To) is "严寒" or "季风"){p.Status="等待天气转好";continue;}
            StartCrossing(w,side,enemy,unit,p.From,p.To);p.Status="正在登陆";
            return;
        }
    }

    private bool SelectBeach(Country side,Country enemy,InvasionLanding plan)
    {
        var ports=Harbors(side).Concat(CoBelligerents(side,enemy)
            .Where(t=>t.SeaAccess>=.3).SelectMany(Harbors)).Where(i=>R(i).Port>0 && !Pinned(i) &&
                (Controller(i)==side || D-R(i).LastChange>14)).ToArray();
        double best=double.NegativeInfinity;
        int port=0,target=0;
        foreach(int dest in Harbors(enemy))
        {
            var place=Map[dest];
            if(!place.Port || R(dest).Port==0 || !Ready("rest/"+side.Tag+"/"+dest,150))continue;
            int src=ports.MinByOrDefault(i=>SailingKm(side,i,dest)+Distance(i,side.Capital)*.08);
            if(src<=0)continue;
            double range=SailingKm(side,src,dest);
            if(range>AmphibiousRange(side) || (range>4500 && side.Convoys<90))continue;
            double power=SeaControl(side,src,dest).control;
            var observation=ObserveBeach(side,dest);
            double prior=Math.Min(4,.55+place.Value*.13+R(dest).Port*.22+R(dest).Fort*.18);
            double guards=prior+(observation.Divisions-prior)*observation.Confidence;
            double support=Math.Min(3.2,Math.Sqrt(AirCover(side,dest).Support)*.13);
            double berth=Math.Min(R(src).Port*(1-.6*R(src).Damage),R(dest).Port*(1-.6*R(dest).Damage));
            double closer=(Distance(src,enemy.Capital)-Distance(dest,enemy.Capital))/1300;
            double score=8*Math.Exp(-range/1500)+place.Value*.46-R(dest).Fort*1.25+
                Math.Clamp(closer,-3,3)+power*5-Math.Min(14,guards*1.64)+support+Math.Sqrt(berth);
            if(R(dest).Owner!=enemy.Tag && Allies(side,C(R(dest).Owner)))score+=4;
            if(IsOverseas(enemy,dest))score-=2;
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
