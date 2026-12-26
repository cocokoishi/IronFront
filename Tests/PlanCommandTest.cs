using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class PlanCommandTest
{
    private static void QueueAttack(Action<bool,string> check)
    {
        var g=new Simulation(75,"GER");
        var side=g.Player!;var foe=g.C("POL");
        g.S.GlobalAI=false;
        g.RemoveUnits(side,0,false);g.RemoveUnits(foe,0,false);
        g.Declare(side,foe,true);
        const int from=2115,first=2116;
        int second=Map[first].Adjacent.First(i=>g.Controller(i)==foe && !Map[from].Adjacent.Contains(i));
        var lead=g.Raise(side,"armor",3,from);lead.Magazine=lead.DailyRounds*3;
        var staff=new Desk(g);
        check(g.Direct(side,lead.Id,"attack",first).Ok && g.Schedule(side,[lead.Id],4).Ok &&
            staff.Run($"waypoint {lead.Id} {second}").Ok && lead.Objective==first && lead.ExecuteAt==4 &&
            lead.Route.SequenceEqual([first,second]),"Shift orders queue adjacent enemy fields behind a scheduled attack");
        g.AdvanceHours(4);
        int contact=g.Encounter(lead.Id)!.Id;
        string saved=g.Serialize();
        check(!g.Waypoint(side,[lead.Id],first).Ok && !g.Waypoint(side,[lead.Id],Find("巴黎")).Ok &&
            saved==g.Serialize(),"An illegal extension does not disturb combat already under way");
        var freedom=Simulation.Deserialize(saved);
        freedom.Reassign(freedom.C("FRA"),[second],true);
        g.AdvanceHours(300,s=>s.Controller(first)==side);
        check(lead.At==first && lead.Objective==second && lead.Route.SequenceEqual([second]) &&
            g.Controller(second)==foe && g.S.BattleReports.Any(e=>e.Id==contact && e.Outcome=="taken"),
            "Only the first objective changes hands before the next approach");
        var replay=Simulation.Deserialize(g.Serialize());
        g.Advance(16);replay.Advance(16);freedom.Advance(20);
        check(lead.At==second && lead.Order=="hold" && g.S.BattleReports.Any(e=>e.To==second && e.From==first) &&
            replay.Serialize()==g.Serialize(),"The next fight starts at the captured cell after actual rest and survives reload");
        check(freedom.C(side.Tag).Armies.Single(u=>u.Id==lead.Id) is {At:first,Order:"hold"} &&
            freedom.Controller(second).Tag=="FRA","A change of control never transfers a queued attack to a neutral power");
        freedom.Validate();g.Validate();
    }

    private static void DeepOrders(Action<bool,string> check)
    {
        var g=new Simulation(75,"GER");g.S.GlobalAI=false;
        var side=g.Player!;var foe=g.C("POL");
        g.RemoveUnits(side,0,false);g.RemoveUnits(foe,0,false);
        g.Declare(side,foe,true);
        const int from=2115;
        int goal=Find("华沙");
        var u=g.Raise(side,"armor",3,from);u.Org=1;u.Magazine=u.DailyRounds*3;
        var desk=new Desk(g);
        var path=g.CommandRoute(side,from,goal);
        int first=path.FindIndex(i=>g.Controller(i)==foe);
        check(first>=0 && path.Count-first>=3 && path.LastOrDefault()==goal &&
            path.Take(first).All(i=>g.Friendly(side,i)) && path.Skip(first).All(i=>g.Controller(i)==foe) &&
            path.Zip(path.Prepend(from)).All(p=>Map[p.Second].Adjacent.Contains(p.First)) &&
            g.Route(side,from,goal,true).Count==0 && desk.Run($"path {from} {goal}").Data is List<int> seen && path.SequenceEqual(seen),
            "An offensive click can plot a contiguous axis through a single enemy without opening a friendly supply route");
        check(g.CommandMany(side,[u.Id],"move",goal).Ok && path.SequenceEqual(u.Route) && u.Order=="attack" &&
            u.Objective==path[first] && u.Theatre==foe.Tag && g.Controller(goal)==foe,
            "A right-click sets the first contact, not the capital behind it, as the current assault objective");
        var old=g.Serialize();
        check(!g.Waypoint(side,[u.Id],path[first]).Ok && !g.CommandMany(side,[u.Id],"move",Find("巴黎")).Ok &&
            g.Serialize()==old,"A neutral target or a loop cannot destroy a queued assault");
        var turn=Simulation.Deserialize(old);
        int next=path[first+1];
        turn.Reassign(turn.C("FRA"),[next],true);
        g.AdvanceHours(24*28,s=>s.Controller(next)==side);
        turn.AdvanceHours(24*28);
        var reports=g.S.BattleReports.Where(e=>e.Attacker==side.Tag).OrderBy(e=>e.BeganAt).ToArray();
        check(reports.Length>=2 && reports[0].To==path[first] && reports[1].To==next && reports[1].From==path[first] &&
            u.At==next && u.Route.LastOrDefault()==goal && g.Controller(goal)==foe,
            "Each intervening tile is approached, fought over and occupied in order before the army advances");
        check(turn.Controller(next).Tag=="FRA" && turn.Player!.Armies.Single(a=>a.Id==u.Id) is {Order:"hold",Route.Count:0} stop &&
            stop.At==path[first],"A mid-order change of control stops a drive at the new neutral border");
        var shift=Simulation.Deserialize(old);var player=shift.Player!;
        var tank=player.Armies.Single(a=>a.Id==u.Id);
        int border=2116;
        check(shift.Direct(player,tank.Id,"attack",border).Ok && shift.Schedule(player,[tank.Id],3).Ok &&
            shift.Waypoint(player,[tank.Id],goal).Ok && tank.Route.Count>=3 && tank.Route[^1]==goal &&
            tank.Route[0]==border && tank.Objective==border && tank.ExecuteAt==3,
            "A distant Shift-click appends a ground route without bypassing the specified breach or losing H-hour");
        g.Validate();turn.Validate();shift.Validate();
    }

    private static void Reshape(Action<bool,string> check)
    {
        var g=new Simulation(117,"GER");g.S.GlobalAI=false;
        var desk=new Desk(g);var side=g.Player!;
        check(desk.Run("offensive 1,2 波兹南").Ok && desk.Run("phase 1 罗兹").Ok &&
            desk.Run("operation 1 dawn").Ok,"Set up a timed, multi-stage offensive before adjusting the sector");
        var p=g.S.FieldPlans.Single();
        int stamp=p.ExecuteAt;
        g.AdvanceHours(1);
        var roads=side.Armies.Where(u=>u.FieldPlan==1 && u.To!=0)
            .Select(u=>(u.Id,u.To,u.DepartedAt,u.ArrivesAt)).ToArray();
        string frozen=g.Serialize();
        check(!desk.Run("reshape 1 巴黎 华沙").Ok && !desk.Run("reshape 2 2115").Ok &&
            g.Serialize()==frozen,"An invalid edge or plan number cannot disturb pending orders");
        check(roads.Length>0 && desk.Run("reshape 1 2115 2158").Ok &&
            p.Running && p.ExecuteAt==stamp && p.Line.SequenceEqual([2115,2158]) &&
            p.Goals.SequenceEqual([Find("波兹南")]) && p.Following.Single().Goals.SequenceEqual([Find("罗兹")]) &&
            roads.All(r=>side.Armies.Any(u=>u.Id==r.Id && u.To==r.To && u.DepartedAt==r.DepartedAt &&
                u.ArrivesAt==r.ArrivesAt && u.Route[0]==u.To && u.Route[^1]==u.Station)),
            "Adjusting the front reroutes only future legs, keeps the operation number, dawn clock and later stage");
        var replay=Simulation.Deserialize(g.Serialize());
        g.AdvanceHours(53);replay.AdvanceHours(53);
        check(replay.Serialize()==g.Serialize() && !side.AtWar,"A redrawn battle line remains deterministic and never declares a war");
        g.Validate();
    }

    private static void MixedSelection(Action<bool,string> check)
    {
        var g=Simulation.Practice("assault",617);
        var side=g.Player!;var task=g.S.Exercise!;
        var desk=new Desk(g);
        var lead=side.Armies.Single(u=>u.Id==task.Lead);
        var support=side.Armies.Single(u=>u.Id==task.Support);
        var far=g.Raise(side,"infantry",2,Find("南京"));
        var reserve=g.Raise(side,"infantry",1,support.At);
        reserve.RegroupUntil=reserve.RestUntil=g.D+2;
        check(g.Direct(side,lead.Id,"attack",task.Goal).Ok && g.Direct(side,far.Id,"hold").Ok,
            "Select the assault, a usable flank, a remote reserve and a column still regrouping");
        g.AdvanceHours(1);
        int fight=g.Encounter(lead.Id)!.Id;
        string save=g.Serialize();
        string ids=$"{lead.Id},{support.Id},{far.Id},{reserve.Id}";
        check(!desk.Run($"order {ids} support {task.Goal}").Ok &&
            !desk.Run($"dispatch {support.Id},999999 support {task.Goal}").Ok &&
            !desk.Run($"dispatch {ids} attack {side.Capital}").Ok && save==g.Serialize(),
            "Strict orders, invalid ids and a wholly illegal order never leave partial changes");
        int[] mixed=[lead.Id,support.Id,far.Id,reserve.Id];
        var preview=g.PreviewDispatch(side,mixed,"support",task.Goal);
        check(preview is {Issued:[var ready],Retained.Length:3} && ready==support.Id &&
            g.PreviewDispatch(side,[reserve.Id,lead.Id],"support",task.Goal) is {Issued.Length:0,Retained.Length:2} &&
            g.PreviewDispatch(side,[support.Id,999999],"move",lead.At)==null &&
            g.PreviewDispatch(side,[far.Id],"move",lead.At) is {Issued.Length:1} && save==g.Serialize(),
            "Inspecting mixed selections previews real routes and every rejection without changing orders or contacts");
        var receipt=desk.Run($"dispatch {ids} support {task.Goal}");
        check(receipt is {Ok:true,Data:DispatchReceipt {Issued:[var active],Retained:var held}} &&
            active==support.Id && preview!=null && held.SequenceEqual(preview.Retained) && held.Select(q=>q.Unit).ToHashSet().SetEquals([lead.Id,far.Id,reserve.Id]) &&
            held.All(q=>q.Reason.Length>0) && far.Order=="hold" && reserve.Regrouping(g.D) &&
            lead.Order=="attack" && lead.Objective==task.Goal && support.Order=="support",
            "An area support command keeps the attacker, distant units and recovering divisions on their original orders");
        g.AdvanceHours(1);
        check(g.Encounter(lead.Id) is {} b && b.Id==fight && b.Lead==lead.Id &&
            b.Troops.Any(t=>t.Unit==support.Id && t.Left<0 && t.Role=="support"),
            "New support joins the existing assault on the next hour without taking it over");
        check(desk.Run($"dispatch {far.Id},{reserve.Id} move {lead.At}").Data is DispatchReceipt {Issued:[var moving]} &&
            far.Id==moving && far.Route.LastOrDefault()==lead.At && reserve.Regrouping(g.D),
            "A second mixed order schedules only troops with a real route and no recovery lock");
        g.Validate();
    }

    internal static void Run(Action<bool,string> check)
    {
        Reshape(check);
        MixedSelection(check);
        var g=Simulation.Practice("assault",414);
        var task=g.S.Exercise!;var side=g.Player!;
        var lead=side.Armies.Single(u=>u.Id==task.Lead);
        var flank=side.Armies.Single(u=>u.Id==task.Support);
        int[] ids=[lead.Id,flank.Id];
        g.AdvanceHours(2);
        check(g.MarkPlan(side,ids,"border",lead.At,flank.At,task.Enemy).Ok &&
            g.MarkPlan(side,ids,"advance",task.Goal).Ok && lead.Front==lead.At && flank.Front==flank.At,
            "A drawn two-road attack retains the actual occupied line of departure");
        int plan=lead.FieldPlan;
        var copy=g.Fork();
        check(g.Operate(side,plan,"run").Ok && g.S.Battles.Count==0,"The order does not spend an hour while paused");
        g.AdvanceHours(1);
        var contact=g.S.Battles.SingleOrDefault(e=>e.Attacker==side.Tag);
        check(contact is {BeginHour:3,Directions:2} && contact.Attacking(lead.Id) && contact.Attacking(flank.Id) &&
            contact.Width>Simulation.BaseWidth(task.Goal),
            "At the next hour two adjacent plan columns open one wider engagement without a four-day delay");
        var editing=g.Fork();
        var offered=editing.Player!;
        var oldContact=editing.Encounter(lead.Id)!;
        var oldLeader=offered.Armies.Single(u=>u.Id==lead.Id);
        double ammo=oldLeader.Carried;
        check(editing.ReshapeFront(offered,plan,lead.At,lead.At).Ok &&
            editing.Encounter(lead.Id)==oldContact && oldLeader.Carried==ammo && oldLeader.To==0 &&
            oldContact.Attacking(flank.Id),"Changing frontage leaves troops at the current battle and does not spend a round");
        editing.AdvanceHours(1);
        check(editing.Encounter(lead.Id)?.Id==oldContact.Id && oldContact.Attacking(flank.Id),
            "The two committed axes remain engaged on the first hour of a narrower line");
        editing.Validate();
        check(g.Operate(side,plan,"pause").Ok && g.S.Battles.All(e=>e.Attacker!=side.Tag),
            "Pausing the plan immediately cancels its pending attack");
        var desk=new Desk(copy);
        int wait=copy.ToDawn(task.Goal);
        check(desk.Run($"operation {plan} dawn").Ok && copy.S.FieldPlans.Single().ExecuteAt==copy.TotalHours+wait,
            "A whole operation can be synchronized on the central objective's dawn");
        copy.AdvanceHours(wait-1);
        check(copy.S.Battles.All(e=>e.Attacker!=side.Tag),"The dawn order holds through staff reviews");
        var resume=Simulation.Deserialize(copy.Serialize());
        copy.AdvanceHours(1);resume.AdvanceHours(1);
        check(copy.S.Battles.Any(e=>e.To==task.Goal && e.BeganAt==copy.TotalHours) &&
            copy.LocalHour(task.Goal)==6 && copy.Serialize()==resume.Serialize(),
            "Scheduled plan execution has one unambiguous hour across a save boundary");
        g.Validate();copy.Validate();

        var game=new Simulation(81,"GER");var commander=game.Player!;
        game.S.GlobalAI=false;var staff=new Desk(game);
        var a=commander.Armies[0];var b=commander.Armies[1];
        game.MarkPlan(commander,[a.Id,b.Id],"advance",Find("华沙"));
        int id=a.FieldPlan;
        check(game.Direct(commander,a.Id,"move",Find("马格德堡")).Ok && a.FieldPlan==0 && a.ReturnPlan==id &&
            b.FieldPlan==id && game.Inspect(game.S.FieldPlans.Single()).Detached.SequenceEqual([a.Id]),
            "Manual movement detaches just the chosen column and preserves the original line");
        game.AdvanceHours(6);
        var redraw=game.Fork();var reserve=redraw.Player!.Armies.Single(u=>u.Id==a.Id);
        check(redraw.MarkPlan(redraw.Player,[b.Id],"thrust",Find("华沙")).Ok && redraw.S.FieldPlans.Count==1 &&
            reserve.ReturnPlan!=id && redraw.Attach(redraw.Player,[reserve.Id]).Ok &&
            reserve.FieldPlan==redraw.S.FieldPlans.Single().Id,
            "Redrawing the whole parent operation updates the return point of a detached column");
        int started=a.DepartedAt,eta=a.ArrivesAt;
        check(a.To>0 && game.Direct(commander,a.Id,"move",Find("马格德堡")).Ok &&
            a.To>0 && a.DepartedAt==started && a.ArrivesAt==eta && a.ReturnPlan==id,
            "Repeating a right-click does not rewind a march already in progress");
        var before=game.Serialize();
        check(!staff.Run($"rejoin {a.Id},{b.Id}").Ok && before==game.Serialize(),
            "Invalid mixed recall cannot erase a live march or change another formation");
        check(game.CommandMany(commander,[a.Id,b.Id],"hold").Ok && game.S.FieldPlans.Single().Id==id,
            "Stopping every column does not discard the plan");
        game.Advance(5);
        check(a.Order=="hold" && b.Order=="hold" && a.Route.Count==0 && b.Route.Count==0,
            "Detached troops do not silently move back to a line");
        var other=Simulation.Deserialize(game.Serialize());
        check(new Desk(other).Run($"rejoin {a.Id},{b.Id}").Ok && other.Player!.Armies.Count(u=>u.FieldPlan==id)==2 &&
            other.Player.Armies.All(u=>u.ReturnPlan==0),"A saved detached group can rejoin in a single order");
        check(staff.Run($"rejoin {a.Id} {id}").Ok && game.Operate(commander,id,"erase").Ok &&
            b.ReturnPlan==0 && b.Order=="hold","Erasing a plan clears its return references without moving independent units");
        other.Validate();game.Validate();
        QueueAttack(check);DeepOrders(check);
    }
}
