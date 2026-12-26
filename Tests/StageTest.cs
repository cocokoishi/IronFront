using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class StageTest
{
    public static void Run(Action<bool,string> check)
    {
        var g=new Simulation(75,"GER");g.S.GlobalAI=false;
        var side=g.Player!;var enemy=g.C("POL");
        g.RemoveUnits(side,0,false);g.RemoveUnits(enemy,0,false);
        var a=g.Raise(side,"armor",3,2115);
        a.Magazine=a.DailyRounds*3;
        var d=new Desk(g);
        check(d.Run("axis all 2115 2116").Ok && d.Run("operation 1 dawn").Ok && d.Run("phase 1 2159").Ok,
            "An ordered follow-on to a narrow breakthrough leaves the clock and assembly available");
        var p=g.S.FieldPlans.Single();
        int due=p.ExecuteAt;
        var unchanged=g.Serialize();
        check(!d.Run("phase 1 柏林").Ok && !d.Run("phase 1 巴黎").Ok && !d.Run("phase 1 2159").Ok &&
            !d.Run("phase 1 华沙 巴黎").Ok && unchanged==g.Serialize(),
            "Rejected duplicate, friendly and cross-country stages leave every order intact");
        check(d.Run("phase 1 华沙 罗兹").Ok && p.Following.Count==2 && d.Run("phase 1 undo").Ok &&
            p.Following.Single().Goals.SequenceEqual([2159]) && p.ExecuteAt==due && a.Objective==2116 && !side.AtWar,
            "Removing only the final arrow preserves the current objective, H-hour, and peace");
        g.Declare(side,enemy,true);
        g.AdvanceHours(due);
        var battle=g.Encounter(a.Id);
        check(battle!=null && battle.To==2116 && p.Completed==0 && p.Running && g.Controller(2159)==enemy,
            "An assault in progress is not sufficient evidence of possession");
        var replay=Simulation.Deserialize(g.Serialize());
        var neutral=g.Fork();neutral.Reassign(neutral.C("FRA"),[2159],true);
        g.AdvanceHours(360,s=>s.S.FieldPlans[0].Completed>0);
        check(p.Completed==1 && p.Goals.SequenceEqual([2159]) && p.Following.Count==0 && p.Running &&
            g.Controller(2116)==side && g.Controller(2159)==enemy && a.At==2116 && a.Objective==2159 &&
            a.RestUntil>=g.D && g.S.BattleReports.Any(e=>e.Id==battle!.Id && e.Outcome=="taken"),
            "Taking the first line releases the follow-on from the real field without teleporting or cancelling recovery");
        int wait=g.TotalHours-replay.TotalHours;
        replay.AdvanceHours(wait);
        check(replay.Serialize()==g.Serialize(),"The order queue and its active index survive save/load and worker publication");
        g.Advance(20);neutral.Advance(30);
        check(p.Finished>=0 && !p.Running && g.Controller(2159)==side && g.Inspect(p).Phase=="达成目标",
            "The same operation can finish a subsequent objective without a second execution command");
        check(neutral.Controller(2159).Tag=="FRA" && !neutral.Player!.Hostile("FRA") &&
            !neutral.S.FieldPlans[0].Running && neutral.S.BattleReports.All(e=>e.To!=2159),
            "A transfer to a third country during the first fight never starts an unauthorized follow-on war");
        g.Validate();neutral.Validate();replay.Validate();

        var batch=new Simulation(716,"GER");
        batch.S.GlobalAI=false;
        var staff=new Desk(batch);
        check(staff.Run("offensive 1 华沙").Ok && staff.Run("axis 2 2115 罗兹").Ok &&
            staff.Run("operation 1 dawn").Ok,"Two officers can maintain independent offense timetables");
        int hour=batch.S.FieldPlans[0].ExecuteAt;
        var frozen=batch.Serialize();
        check(!staff.Run("operation 1,99 pause").Ok && frozen==batch.Serialize(),
            "A bad plan number cannot partially disarm a coordinated order");
        check(staff.Run("operation 1,2 toggle").Ok && batch.S.FieldPlans.All(o=>o.Running) &&
            batch.S.FieldPlans[0].ExecuteAt==hour && batch.S.FieldPlans[1].ExecuteAt==0 && !batch.Player!.AtWar,
            "Starting a mixed selection leaves another plan's dawn order alone");
        batch.AdvanceHours(2);
        var legs=batch.Player!.Armies.Where(u=>u.FieldPlan>0 && u.To>0).Select(u=>(u.Id,u.To,u.ArrivesAt)).ToArray();
        check(legs.Length>0 && staff.Run("operation 1,2 toggle").Ok && batch.S.FieldPlans.All(o=>!o.Running) &&
            legs.All(t=>batch.Player.Armies.Any(u=>u.Id==t.Id && u.To==t.To && u.ArrivesAt==t.ArrivesAt && u.Route.SequenceEqual([t.To]))),
            "A grouped pause lets friendly legs already in progress finish at their original arrival hour");
        batch.Validate();
    }
}
