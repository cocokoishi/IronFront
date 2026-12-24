using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class PlanCommandTest
{
    internal static void Run(Action<bool,string> check)
    {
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
    }
}
