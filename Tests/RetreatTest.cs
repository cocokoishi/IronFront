using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class RetreatTest
{
    public static void Run(Action<bool,string> check)
    {
        var world=new Simulation(18,"GER");
        var c=world.Player!;var foe=world.C("POL");
        world.S.GlobalAI=false;
        int rear=c.Capital;
        int neck=Map[rear].Adjacent.First(i=>Map[i].Adjacent.Length>=5 && !Map[i].Port);
        int tip=Map[neck].Adjacent.First(i=>i!=rear && !Map[rear].Adjacent.Contains(i) &&
            !Map[i].Port && Map[i].Adjacent.Length>=4);
        int flank=Map[tip].Adjacent.First(i=>Map[neck].Adjacent.Contains(i));
        int enemy=Map[tip].Adjacent.First(i=>i!=neck && !Map[neck].Adjacent.Contains(i));
        var circle=Map[tip].Adjacent.Where(i=>i!=neck).ToArray();
        world.RemoveUnits(c,0,false);world.RemoveUnits(foe,0,false);
        world.Declare(foe,c,true);
        world.Reassign(foe,circle,false);
        world.Spawn(c,"infantry",tip,3);
        world.Spawn(foe,"armor",enemy,5);
        var guard=c.Armies.Single();var armor=foe.Armies.Single();
        armor.Stance="rapid";armor.Stocks=8;foe.Posture="balanced";foe.Fuel=20000;
        guard.Stocks=6;guard.Org=.93;
        world.R(neck).Damage=.88;world.R(neck).Rail=1;
        world.Direct(foe,armor.Id,"attack",tip);
        world.AdvanceHours(29);
        var e=world.S.Battles.Single(b=>b.To==tip);
        var start=world.Serialize();
        var route=world.InspectRetreat(c,tip);
        check(route is {Days:>=2,Gather:>0} && route.To==neck && route.Divisions==guard.Divisions &&
            world.InspectRetreat(c,tip,enemy)==null && start==world.Serialize(),
            "The retreat estimate counts the real road, recovery time and local troops without changing the battle");
        var exposed=world.Fork();
        var police=exposed.C(foe.Tag);
        var second=exposed.Raise(police,"armor",2,flank);
        second.Org=.85;second.Stocks=6;second.Supply=1;
        check(route is {Outlets:>0,RearOutlets:>0,BreachHours:null,Late:false} &&
            exposed.Direct(police,second.Id,"attack",neck).Ok,
            "An open road counts the deeper friendly exits and ignores the position being abandoned");
        exposed.AdvanceHours(1);
        var rearFight=exposed.S.Battles.Single(b=>b.To==neck);
        rearFight.Progress=.90;rearFight.LastChange=.60;
        string threatened=exposed.Serialize();
        check(exposed.InspectRetreat(exposed.Player!,tip) is {Pinned:true,BreachHours:24,Late:true} &&
            exposed.Serialize()==threatened,"Threat estimates respect the minimum contact time and leave the game untouched");
        rearFight.LastChange=-.03;
        check(exposed.InspectRetreat(exposed.Player!,tip) is {Pinned:true,BreachHours:null,Late:false},
            "A losing attack at the next junction cannot be extrapolated to a capture time");
        int departure=world.D;
        var desk=new Desk(world);
        check(desk.Run("retreats GER").Data is RetreatBrief brief && brief.Choices is [var choice] &&
            choice.Recommended && choice.Command==$"breakoff {tip} {neck}" && choice.Route==route &&
            !desk.Run("retreats POL").Ok && desk.Run("help retreats").Ok && world.Serialize()==start,
            "The desk offers an executable exit with the same estimate as the map and respects the fog of war");
        check(!world.BreakOff(c,tip,enemy).Ok && desk.Run($"breakoff {tip} {neck}").Ok &&
            guard.At==tip && guard.To==neck && guard.Depart==departure && guard.DepartHour==5 &&
            guard.ArrivesAt==world.TotalHours+route!.Hours && route.ArrivalAt==guard.ArrivesAt &&
            guard.RegroupUntil==guard.Arrive+route.Gather && guard.Retreat is {Forced:false} &&
            !e.TakingPart(guard.Id) && !world.BreakOff(c,tip).Ok,
            "An organized withdrawal leaves the line once and takes the forecast time on the chosen road");
        string marching=world.Serialize();
        check(desk.Run("retreats").Data is RetreatBrief {Choices:[],Columns:[{Phase:"marching"}]},
            "The command client follows the active column without offering another withdrawal");
        check(!world.Direct(c,guard.Id,"hold").Ok && !world.Direct(c,guard.Id,"attack",enemy).Ok &&
            !world.CommandMany(c,[guard.Id],"move",guard.At).Ok && !world.MarkPlan(c,[guard.Id],"line",neck,rear).Ok &&
            !world.Waypoint(c,[guard.Id],rear).Ok && !world.Split(c,guard.Id).Ok && !world.MoveNow(c,guard,rear).Ok &&
            !world.FallBack(c,tip).Ok && world.Serialize()==marching,
            "Individual, group, plan, fallback and scenario orders cannot clear a live withdrawal");
        double food=guard.Stocks;
        world.Advance(1);
        check(guard.At==tip && guard.Retreat!=null && guard.Stocks<food && guard.Issued==0 && guard.LastIssue==0 &&
            e.Garrison.Divisions==0 && e.Withdrawal==guard.Divisions && e.Retreats.Count==1,
            "A marching column lives off carried stock, never draws at the old tile or joins its defense twice");
        var travel=Simulation.Deserialize(world.Serialize());
        int remaining=guard.ArrivesAt-world.TotalHours;
        world.AdvanceHours(remaining-1);
        check(guard.Retreat is {} active && active.StartHour==5 && guard.At==tip && guard.ArrivesAt==world.TotalHours+1 &&
            desk.Run("retreats").Message.Contains(Simulation.AtHour(guard.ArrivesAt)),
            "A column remains in transit an hour before its scheduled arrival, including across midnight");
        world.AdvanceHours(1);travel.AdvanceHours(remaining);
        check(world.Serialize()==travel.Serialize() && guard.At==neck && guard.Retreat==null && guard.Regrouping(world.D) &&
            e.Retreats.Single().Outcome=="arrived" && !world.Direct(c,guard.Id,"move",rear).Ok &&
            !world.Split(c,guard.Id).Ok,"Road arrival and a distinct regrouping interval survive a mid-march save");
        world.Spawn(foe,"infantry",flank,2);
        check(world.Estimate(foe,[foe.Armies.Last().Id],neck,out var after).Ok && after!.Garrison.Divisions==0,
            "A force still reassembling cannot defend another position on the following day");
        world.Advance(1);
        check(world.Estimate(foe,[foe.Armies.Last().Id],neck,out var screen).Ok &&
            screen is {Rearguard:>0,RearDelay:>0 and <=.55,Garrison.Divisions:0} &&
            !world.Direct(c,guard.Id,"attack",flank).Ok,
            "A rested rear guard can delay an advance after one night but cannot furnish a second full firing line");
        world.Advance(guard.RegroupUntil-world.D);
        check(!guard.Regrouping(world.D) && world.Direct(c,guard.Id,"move",rear).Ok,
            "A reassembled column accepts fresh orders on the advertised date");
        var routed=Simulation.Deserialize(start);
        var g=routed.Player!.Armies.Single();
        var pulse=routed.S.Battles.Single(b=>b.To==tip);
        var pursuer=routed.C(foe.Tag).Armies.Single();
        pulse.AdvanceKm=pulse.Km;pulse.Progress=.96;g.Org=.05;
        routed.AdvanceHours(48,s=>s.Controller(tip).Tag==foe.Tag);
        check(pulse.Finish*24+pulse.FinishHour==routed.TotalHours && g.Retreat is {Forced:true} r && r.Gather>route!.Gather && r.Pursuer==pursuer.Id &&
            r.Materiel.Guns>e.Retreats[0].Materiel.Guns && pursuer.At==tip && g.At==tip &&
            g.To==neck && !routed.Direct(routed.Player!,g.Id,"auto").Ok,
            "A field lost under fire forces a slower, costlier rout and exposes the rear to an advancing mobile unit");
        var pursuit=routed.Serialize();
        // A second attack along the exact road of a routed column
        // cannot travel at the pace of an empty province. Compare against
        // a fork where the column has been withdrawn from the scenario.
        var convoy=Simulation.Deserialize(pursuit);
        var chaser=convoy.C(foe.Tag);
        var follow=convoy.Raise(chaser,"infantry",2,tip);
        follow.Magazine=4;follow.Org=.86;
        var clear=convoy.Fork();
        clear.RemoveUnits(clear.Player!,0,false);
        check(convoy.Direct(chaser,follow.Id,"attack",neck).Ok &&
            clear.Direct(clear.C(foe.Tag),follow.Id,"attack",neck).Ok,"A relief column can follow the same road");
        convoy.AdvanceHours(1);clear.AdvanceHours(1);
        var busy=convoy.Encounter(follow.Id)!;
        var empty=clear.Encounter(follow.Id)!;
        check(busy.RoadColumns==g.Divisions && busy.RoadDelay>0 && empty.RoadColumns==0 && empty.RoadDelay==0 &&
            busy.LastChange<empty.LastChange && busy.Garrison.Divisions==0 && busy.Troops.All(t=>t.Unit!=g.Id),
            "A retreat slows an overtake without defending the destination twice");
        var overnight=Simulation.Deserialize(convoy.Serialize());
        convoy.AdvanceHours(23);overnight.AdvanceHours(23);
        check(convoy.Serialize()==overnight.Serialize(),"On-road contact and pursuit keep their own clocks across a save");
        convoy.Validate();overnight.Validate();
        double before=g.Men;
        var replay=Simulation.Deserialize(pursuit);
        routed.AdvanceHours(23);
        check(g.Retreat is {Caught:0} chase && chase.PursuitAt==routed.TotalHours+1 && g.Men==before,
            "Pursuit cannot be resolved by an early midnight roll");
        routed.AdvanceHours(1);replay.Advance(1);
        var rec=pulse.Retreats.Single();
        check(routed.Serialize()==replay.Serialize() && rec.CaughtAt==routed.TotalHours && rec.Losses>0 &&
            Math.Abs(rec.Losses-(before-g.Men))<.01 && pursuer.LastPursuit==routed.D &&
            pursuer.RestUntil>routed.D && pursuer.At==tip && routed.Controller(neck)==routed.Player &&
            Math.Abs(pulse.LossB-pulse.DailyLog.Sum(d=>d.LostB))<.01,
            "A pursuing detachment pays time, strikes once, and neither occupies another tile nor double-counts daily losses");
        double losses=rec.Losses;
        routed.Advance(1);
        check(rec.Losses==losses && g.Retreat!=null,"Pursuit is limited to one contact before the column reassembles");
        var cautious=Simulation.Deserialize(pursuit);
        cautious.C(foe.Tag).Armies.Single().Stance="cautious";
        cautious.Advance(1);
        check(cautious.Player!.Armies.Single().Retreat is {Pursuer:0,Caught:0,Losses:0},
            "A cautious order can recall the pursuing detachment before contact");
        var mobile=cautious.C(foe.Tag);
        cautious.Spawn(mobile,"infantry",flank,2);
        cautious.Direct(mobile,mobile.Armies.Last().Id,"attack",neck);
        cautious.Advance(1);
        var log=cautious.S.BattleReports;
        var pending=log.Single(b=>b.Id==pulse.Id);
        log.Clear();log.Add(pending);
        for(int i=1;i<144;i++)log.Add(new Engagement{Id=cautious.S.NextBattle++,From=enemy,To=tip,
            War=pending.War,Attacker=foe.Tag,Defender=c.Tag,Begin=1,Last=1,Finish=1,Outcome="cancel"});
        int expired=log[1].Id;
        cautious.Switch("");
        check(cautious.BreakOff(mobile,neck).Ok && log.Count==144 && log.Contains(pending) &&
            log.All(b=>b.Id!=expired),"A full rolling archive keeps live withdrawals before older completed engagements");
        var trapped=replay.Player!;
        var closing=replay.C(foe.Tag);
        var column=trapped.Armies.Single();
        var battle=replay.S.BattleReports.Single(b=>b.Id==pulse.Id);
        double surrendered=column.Men;double initial=trapped.Losses;
        check(replay.Reassign(closing,[neck],false).Ok && column.At==tip && column.To==neck,
            "A severed exit cannot repatriate a moving army behind enemy lines");
        replay.AdvanceHours(column.ArrivesAt-replay.TotalHours);
        var cutoff=battle.Retreats.Single();
        check(trapped.Armies.Count==0 && cutoff.Outcome=="cutoff" &&
            cutoff.Prisoners==(int)Math.Round(before-cutoff.Losses) && Math.Abs(trapped.Losses-initial-surrendered)<.01,
            "With both ends lost and no exposed flank, survivors surrender once and appear in the original report");
        check(new Desk(replay).Run("withdrawals").Data is RetreatBrief {Columns:[],Recent:[{Withdrawal.Outcome:"cutoff"}]},
            "The read-only desk retains the cutoff after the last soldier has left the roster");
        var spare=Simulation.Deserialize(pursuit);
        var friends=spare.Player!;
        var diverted=friends.Armies.Single();
        spare.Reassign(friends,[flank],false);
        spare.Reassign(spare.C(foe.Tag),[neck],false);
        spare.AdvanceHours(diverted.ArrivesAt-spare.TotalHours);
        check(diverted.Retreat is {} leg && leg.Diverted==neck && diverted.At==neck && diverted.To==flank &&
            diverted.Arrive>spare.D && !spare.Direct(friends,diverted.Id,"move",rear).Ok,
            "A surviving flank shared by both ends of the road requires a second timed leg around the blockade");
        var crossing=Simulation.Deserialize(spare.Serialize());
        var tail=crossing.Player!.Armies.Single();
        crossing.Reassign(crossing.C(foe.Tag),[flank],false);
        crossing.AdvanceHours(tail.ArrivesAt-crossing.TotalHours);
        check(tail.Retreat is {} redirected && redirected.Via.SequenceEqual([neck,flank]) &&
            Map[neck].Adjacent.Contains(tail.To) && Map[flank].Adjacent.Contains(tail.To) &&
            crossing.Controller(tail.To)==crossing.Player && tail.Arrive>crossing.D,
            "A second intercepted road still allows a timed turn onto an open shared flank");
        var twice=Simulation.Deserialize(crossing.Serialize());
        var survivor=twice.Player!.Armies.Single();
        int destination=survivor.To;
        twice.AdvanceHours(survivor.ArrivesAt-twice.TotalHours);
        check(survivor.At==destination && survivor.Regrouping(twice.D),
            "An officer following consecutive diversions reaches the receiving flank after a reload");
        var turn=Simulation.Deserialize(spare.Serialize());
        int turnHours=diverted.ArrivesAt-spare.TotalHours;
        spare.AdvanceHours(turnHours);turn.AdvanceHours(turnHours);
        check(diverted.At==flank && diverted.Regrouping(spare.D) && spare.Serialize()==turn.Serialize(),
            "An interrupted diversion rejoins the same friendly flank on the same date");
        var allies=Simulation.Deserialize(start);
        allies.R(neck).Damage=0;allies.R(neck).Rail=7;
        check(allies.InspectRetreat(allies.Player!,tip,neck) is {} repaired && repaired.Hours<route!.Hours,
            "A repaired railway shortens the same withdrawal in the same weather");
        var host=allies.C("DEN");var home=allies.Player!;var enemySide=allies.C(foe.Tag);
        home.Bloc=host.Bloc="cooperation";
        allies.Reassign(host,[neck],false);
        check(allies.Friendly(home,neck) && allies.InspectRetreat(home,tip,neck)==null &&
            !allies.BreakOff(home,tip,neck).Ok,
            "An allied neutral with passage rights does not supply a fighting exit");
        allies.Declare(enemySide,host,true);
        var bare=allies.InspectRetreat(home,tip,neck);
        allies.Spawn(host,"infantry",neck,6);
        var screened=allies.InspectRetreat(home,tip,neck);
        check(bare!=null && screened!=null && screened.Cover>bare.Cover && allies.BreakOff(home,tip,neck).Ok,
            "A co-belligerent posted at the receiving end screens an allied withdrawal");
        var friend=home.Armies.Single();
        allies.AdvanceHours(friend.ArrivesAt-allies.TotalHours);
        check(friend.At==neck && allies.Controller(neck)==host && friend.Regrouping(allies.D),
            "Allied arrivals leave the host's control and garrison intact");
        var broken=Simulation.Deserialize(marching);
        broken.Player!.Armies.Single().Route=[rear];
        bool rejected=false;
        try{Simulation.Deserialize(broken.Serialize());}
        catch(InvalidDataException){rejected=true;}
        check(rejected,"An inconsistent retreat route cannot bypass the hourly save validator");
    }
}
