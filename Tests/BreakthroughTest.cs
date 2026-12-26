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
    }
}
