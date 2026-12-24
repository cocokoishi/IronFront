using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    private static class LowerYangtze
    {
        internal static readonly int Shanghai=Find("上海");
    }

    private bool RiverApproach(int at)=>at>0 && Connected(at,LowerYangtze.Shanghai) &&
        Distance(at,LowerYangtze.Shanghai)<=210;

    private bool YangtzeMandate(Country side,Country enemy)=>side.Tag=="JAP" && enemy.Tag=="CHI" &&
        side.SeaTarget==0 && side.Patrol<0 && side.Priority==0 && Held(enemy.Tag,LowerYangtze.Shanghai) &&
        Note("huangpu") is {State:NoteStatus.Signed} n && D-n.Closed<=160 && n.Closed>=Conflict(side.Tag,enemy.Tag)?.Start;

    private bool RiverOperationPaused(Country side,Country enemy,int at)=>side.Tag=="JAP" && enemy.Tag=="CHI" &&
        side.SeaTarget==0 && side.Priority==0 && side.Patrol<0 && RiverApproach(at) &&
        Note("huangpu") is {} n && (n.Pending || n.State==NoteStatus.Declined && D-n.Closed<=120);

    private sealed record RiverDetail(Army Unit,int Count,int From,int To,List<int> Route,string Reason);

    private RiverDetail? RiverDefence(Country side,Country foe)
    {
        // The garrison sees the coastal threat, never the opposing staff's
        // plan, sailing date or destination.
        if(side.Besieged!=0 || side.Priority!=0 || side.VictoryLoss>.28 ||
            StaffEstimate(side,foe).Fleet.Estimate<12)return null;
        var sites=Harbors(side).Where(i=>RiverApproach(i) && R(i).Port>=2 && !Pinned(i) &&
            !side.Armies.Any(u=>u.At==i && StandingGuard(u) || u.Route.LastOrDefault()==i))
            .OrderByDescending(i=>Map[i].Value+R(i).Rail+R(i).Port-Distance(i,LowerYangtze.Shanghai)/50)
            .ThenBy(i=>i).Take(3);
        var ready=side.Armies.Where(u=>u.Order=="auto" && u.Host=="" && u.FieldPlan==0 && !u.Executing &&
            u.RestUntil<=D && !Posted(u,D) && StandingGuard(u) && FreshColumn(u) && !Pinned(u.At) &&
            !Mobile(u) && u.At!=side.Capital && (u.Theatre=="" || u.Theatre==foe.Tag) &&
            Controller(u.At)==side && !Map[u.At].Adjacent.Any(i=>side.Hostile(Controller(i).Tag))).ToArray();
        foreach(int port in sites)
            foreach(var u in ready.OrderBy(a=>Distance(port,a.At)).Take(6))
            {
                if(Distance(port,u.At)>510)continue;
                int keep=Map[u.At].Value>=8?4:ValuablePost(u.At)?2:0;
                int size=Math.Min(3,u.Divisions-keep);
                if(size<1)continue;
                var path=Route(side,u.At,port,false,false);
                if(path.Count==0 || path.Any(Pinned))continue;
                var draft=u.Draft();draft.Divisions=size;
                double intake=new TrafficEstimate(this,side,[draft]).Forecast(port,size*u.Demand);
                if(intake<.47)continue;
                return new(u,size,u.At,port,path,
                    $"从{At(u.At)}的{u.Name}调 {size} 师，行军至{At(port)}。预计补给 {intake:P0}。");
            }
        return null;
    }

    private RiverDetail? RiverLanding(Country side,Country enemy)
    {
        if(side.SeaTarget!=0 || side.Patrol>=0 || side.Priority!=0 || side.SeaMission=="reserve" ||
            side.VictoryLoss>.09 || side.Ships<9 || side.Divisions<26 || side.Convoys<12 ||
            !CoastalFront(side,enemy) || side.Armies.Any(u=>u.Order=="land" || u.Duty=="landing" ||
                u.BeachLift>0 || u.Convoy is {Beach.Length:>0}))return null;
        if(AI(side) && (!S.InvasionAI || side.Doctrine!="制海" ||
            !side.Has("landing") && ReadyPlanes(side)<1.55*(StaffEstimate(side,enemy).Airframes.Estimate+500)))return null;
        var plan=new InvasionLanding();
        if(!SelectBeach(side,enemy,plan,true,true))return null;
        int from=plan.From,to=plan.To;
        double km=SailingKm(side,from,to);
        double control=RouteControl(side,from,to,AI(side)?.45:0).control;
        if(control<.50 || Pinned(to))return null;
        int free=HomeExcess(side,true);
        double hulls=side.Convoys-MilitaryConvoys(side);
        var coast=ObserveBeach(side,to);
        int seats=Math.Clamp(2*ChartedPort(to),2,8);
        var candidates=side.Armies.Where(u=>LandingReserve(side,u,enemy.Tag) && u.FireDays>=1.4 &&
            (AI(side) || u.At==from)).OrderBy(u=>Distance(u.At,from));
        foreach(var unit in candidates)
        {
            int spare=Connected(side.Capital,unit.At)?free:RearDetachment(side,unit);
            int count=Math.Min(Math.Min(seats,spare),unit.Divisions);
            if(count<Math.Max(2,ChartedPort(to)/2))continue;
            var draft=unit.Draft();draft.Divisions=count;
            int ships=AssaultHulls(draft);
            if(ships>hulls || ShipFuel(ships,km)>side.Fuel)continue;
            if(unit.At!=from)
            {
                Reception? berths=new(this,side,true);
                var path=TransferRoute(side,draft,from,ref berths);
                if(path.Count==0 || !HasLift(side,draft,path))continue;
            }
            string fleet=AI(side)?"拟集中护航后的制海":"当前制海";
            return new(unit,count,from,to,[], $"{At(from)}至{At(to)}约 {km:N0} 千米，首批可调{unit.Name} {count} 师，"+
                $"需 {ships} 艘运输船。{fleet} {control:P0}。{coast.Summary}。");
        }
        return null;
    }

    private NegotiatingPosition RiverTerms(Negotiation t)
    {
        var side=C(t.From);var foe=C(t.From=="JAP"?"CHI":"JAP");
        bool attack=t.Key=="huangpu";
        int anchor=LowerYangtze.Shanghai;
        var war=Conflict(side.Tag,foe.Tag);
        var local=Note("wanping");
        bool warning=!attack && local is {Pending:false} && MayFight(side,foe) && D-local.Closed<=168 &&
            S.Timers.GetValueOrDefault(BeipingDistrict.Cooling,-1)<local.Closed &&
            (local.State==NoteStatus.Declined || local.State==NoteStatus.Signed && WanpingBroken(local));
        if(war==null && !warning || !Held("CHI",anchor))
            return new("华北冲突尚未升级或上海已易手","",anchor,[]);
        var detail=attack?RiverLanding(side,foe):RiverDefence(side,foe);
        if(detail==null)return new(attack?"需要持续的陆上接触、可用舰队和空闲登陆部队":
            "海岸尚未受到明显威胁，或没有能安全调出的守备兵力","",anchor,[]);
        return new("",detail.Reason,detail.To,[]);
    }

    private (bool Yes,string Why) RiverChoice(Negotiation t)
    {
        var q=RiverTerms(t);
        if(q.Block!="")return (false,q.Block);
        var side=C(t.From);
        if(side.Stability<26 || side.Fatigue>50 || side.Supply<.5)return (false,"后方动员或军需不足");
        if(t.Key=="huangpu")
        {
            var report=ObserveBeach(side,q.At);
            if(report.Known && report.Divisions>FirstWave(side,C("CHI"),new())*1.25)
                return (false,"已确认的守军超过第一波可投入的兵力");
        }
        return (true,q.Evidence);
    }

    private void RiverAction(Negotiation t,DiplomaticNote n,bool agree)
    {
        var side=C(t.From);
        if(!agree)
        {
            if(t.Key=="huangpu" && Conflict("JAP","CHI")?.Crossing("JAP") is {To:>0,Unit:0} inactive &&
                RiverApproach(inactive.To) && side.SeaTarget==0 && side.Patrol<0)
                ReleaseLanding(side,inactive,28,"沿海行动暂缓");
            return;
        }
        if(t.Key=="songhu")
        {
            var post=RiverDefence(side,C("JAP"))!;
            var guard=post.Unit.Divisions>post.Count?Detach(side,post.Unit,post.Count):post.Unit;
            guard.Route=post.Route;
            PostUnit(side,guard,"JAP",post.To,"guard",side.AtWar?98:224);
            return;
        }
        var wave=RiverLanding(side,C("CHI"))!;
        if(!AI(side))
        {
            var unit=wave.Unit.Divisions>wave.Count?Detach(side,wave.Unit,wave.Count):wave.Unit;
            Direct(side,unit.Id,"land",wave.To);
            return;
        }
        var plan=Conflict("JAP","CHI")!.Crossing(side.Tag);
        if(plan.From!=wave.From || plan.To!=wave.To)plan.Preparation=0;
        plan.From=wave.From;plan.To=wave.To;plan.Review=D+35;
        plan.Required=FlankWork(wave.To,SailingKm(side,wave.From,wave.To));
        plan.Status=PreparingLanding;
    }

    private void ReviewRiverActions()
    {
        if(Conflict("JAP","CHI") is not {} war)return;
        foreach(string key in new[]{"huangpu","songhu"})
            if(Note(key) is {State:NoteStatus.Lapsed} prior && D-prior.Closed>=42 && Held("CHI",LowerYangtze.Shanghai))
                FileAway(prior);
        string headline="shanghai/fighting/"+war.Id;
        if(S.Timers.ContainsKey(headline))return;
        var battle=S.Battles.Concat(S.BattleReports).FirstOrDefault(e=>e.War==war.Id && D-e.Begin<7 &&
            Map[e.To].Tag=="CHI" && Distance(e.To,LowerYangtze.Shanghai)<=210);
        if(battle==null)return;
        S.Timers[headline]=D;
        Report("songhubattle",battle.Attacker,battle.Defender,battle.To,
            $"{battle.BeginHour:00} 时，{Name(battle.Attacker)}部队"+(battle.Landing?"从海上向港区发起进攻。":
                $"由{DispatchPlace(battle.From)}方向发起进攻。"),battle:battle);
    }
}
