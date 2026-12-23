using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class ConsolidationTest
{
    public static void Run(Action<bool,string> check)
    {
        OperationalReliefTest.Run(check);
        OperationalRecoveryTest.Run(check);
        var game=Simulation.Practice("defense",273);
        var ex=game.S.Exercise!;
        var c=game.C(ex.Enemy);var home=game.Player!;
        int city=ex.Goal;
        game.RemoveUnits(home,0,false);
        var lead=c.Armies[0];lead.Theatre=home.Tag;
        var flank=c.Armies[1];
        game.Direct(c,flank.Id,"hold");
        game.Advance(1);
        check(game.Controller(city)==home && game.Encounter(lead.Id)?.To==city,
            "A column must still march before consolidating a junction");
        var manual=Simulation.Deserialize(game.Serialize());
        var human=manual.C(ex.Enemy);
        manual.Switch(human.Tag);
        // Keep the theatre but remove the direct order's final waypoint,
        // as Launch does for a staff-initiated contact.
        lead.Order="auto";lead.Route.Clear();lead.Executing=false;lead.Objective=0;
        game.Advance(14);manual.Advance(14);
        check(lead.At==city && game.Controller(city)==c && lead.Post==city && lead.Duty=="screen" &&
            lead.Until>game.D && lead.To==0 && lead.Route.Count==0,
            "A successful automatic assault actually posts a screen at a contested junction");
        var playerUnit=human.Armies.First(a=>a.Id==lead.Id);
        check(playerUnit.At==city && playerUnit.Order=="hold" && playerUnit.Post==0 && playerUnit.Duty=="",
            "Consolidation does not supersede a player's direct assault order");
        check(flank.At==Find("顺义") && flank.Order=="hold" && flank.To==0,
            "A neighboring formation under an explicit hold order stays put");
        var state=game.Serialize();var copy=Simulation.Deserialize(state);
        check(copy.Serialize()==state && copy.C(c.Tag).Armies.First(a=>a.Id==lead.Id).Post==city,
            "A bridgehead screen remains a real formation on reload");
    }
}
