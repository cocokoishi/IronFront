using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class BreakthroughTest
{
    public static void Run(Action<bool,string> check)
    {
        var game=new Simulation(1936,"GER");
        game.S.GlobalAI=false;
        var desk=new Desk(game);var player=game.Player!;
        check(desk.Run("deploy all POL 2115").Ok && desk.Run("axis @1 2115 华沙").Ok,
            "The breakthrough tool accepts a real friendly post and a deep objective");
        var attack=game.S.FieldPlans.Single();
        check(attack.Kind=="thrust" && attack.Pivot==2115 && attack.Origin==2115 && attack.Line.Contains(2115) &&
            attack.Line.Length<=5 && player.Armies.Any(u=>u.Station==2115 && u.Type=="armor") &&
            game.Inspect(attack).Divisions==37,
            "A narrow thrust redirects armor to the indicated post even after an entire border was selected");
        check(attack.Wings.Length>=3 && attack.Wings.All(post=>!attack.Line.Contains(post) &&
            player.Armies.Any(u=>u.FieldPlan==attack.Id && u.Order=="front" && u.Station==post && u.Type=="infantry")),
            "A broad front retains stationary foot formations for both wings of the breakthrough");
        var before=game.Serialize();
        check(!desk.Run("axis all 巴黎 华沙").Ok && !desk.Run("axis all 2115 东京").Ok && game.Serialize()==before,
            "Neutral origins and unreachable objectives leave the old arrow and its marching orders intact");
        var v=game.Fork();var staff=new Desk(v);
        check(staff.Run("axis all 2158 华沙").Ok && v.S.FieldPlans.Single().Pivot==2158 && game.Serialize()==before,
            "Dragging the origin to an adjacent post really moves the main effort and does not alter another timeline");

        var g=new Simulation(317,"GER");
        g.S.GlobalAI=false;
        var side=g.Player!;var foe=g.C("POL");
        g.RemoveUnits(side,0,false);g.RemoveUnits(foe,0,false);
        var foot=g.Raise(side,"infantry",3,2115);
        var armor=g.Raise(side,"armor",3,2115);
        foot.Magazine=3*foot.DailyRounds;armor.Magazine=3*armor.DailyRounds;
        var d=new Desk(g);
        check(d.Run("axis all 2115 2159").Ok && d.Run("operation 1 run").Ok &&
            g.S.Battles.Count==0 && !side.AtWar,"A specified origin does not start a war");
        g.Declare(side,foe,true);g.AdvanceHours(1);
        var order=g.S.FieldPlans.Single();
        check(g.Encounter(armor.Id) is {From:2115,To:2116} opening && opening.Lead==armor.Id &&
            opening.Attacking(foot.Id) && g.S.Battles.Count(b=>b.Attacker==side.Tag)==1,
            "The mobile point and the infantry open one fight through the specified road in spite of roster order");
        var resumed=Simulation.Deserialize(g.Serialize());
        g.AdvanceHours(240,s=>s.Controller(2116)==side);
        resumed.AdvanceHours(240,s=>s.Controller(2116)==s.Player);
        check(armor.At==2116 && order.Pivot==2116 && order.Origin==2115 && g.Serialize()==resumed.Serialize(),
            "The head of the arrow moves only after real occupation and resumes identically from the middle of a battle");
        g.Validate();resumed.Validate();
        SeveredCorridor(check);
    }

    private static void SeveredCorridor(Action<bool,string> check)
    {
        var g=new Simulation(713,"GER");g.S.GlobalAI=false;
        var side=g.Player!;var foe=g.C("POL");
        g.RemoveUnits(side,0,false);g.RemoveUnits(foe,0,false);
        var reserve=g.Raise(side,"infantry",2,2115);
        var point=g.Raise(side,"armor",2,2115);
        reserve.Magazine=3*reserve.DailyRounds;point.Magazine=3*point.DailyRounds;
        var manual=g.Raise(side,"infantry",4,2115);
        g.Direct(side,manual.Id,"hold");
        g.Declare(side,foe,true);
        g.MarkPlan(side,[reserve.Id,point.Id],"thrust",Find("华沙"),origin:2115);
        var plan=g.S.FieldPlans.Single();
        g.Operate(side,plan.Id,"run");
        // Model two earlier captures and an enemy counterstroke in the
        // middle. Keep the orders, troops, supply and field clock real.
        g.Reassign(side,[2116,2159],false);
        plan.Corridor=[2115,2116,2159];plan.Pivot=point.At=point.Front=2159;
        g.Reassign(foe,[2116],false);
        g.AdvanceHours(1);
        check(g.S.Battles.Any(b=>b.Attacker==side.Tag && b.To==2116 && b.Type=="打通退路" &&
            !b.Attacking(manual.Id)) && manual.Order=="hold" && plan.Corridor.Contains(2116) &&
            !g.S.Battles.Any(b=>b.Attacker==side.Tag && b.To!=2116),
            "A counterstroke on the road diverts the next advance to recovery, respecting the independent garrison");
        g.AdvanceHours(240,s=>s.Controller(2116)==side);
        check(g.Controller(2116)==side && plan.Pivot==2159 && manual.At==2115 &&
            g.S.BattleReports.Any(b=>b.Type=="打通退路" && b.Outcome=="taken"),
            "Recovering a cut junction does not pull the arrow back or move a manually stationed formation");
        g.Validate();
    }
}
