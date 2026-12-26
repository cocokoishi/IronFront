using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class MobileInitiativeTest
{
    public static void Run(Action<bool,string> check)
    {
        const int from=2115,gap=2116;
        var game=new Simulation(127);
        foreach(var c in game.Active)c.Auto=false;
        var side=game.C("GER");var enemy=game.C("POL");
        // A single visible crossing west of Poznan between two staff pulses.
        game.S.Day=Day("1936-07-01");
        while(game.D%4==0 || game.Weather(gap) is "泥泞" or "严寒")game.S.Day++;
        game.Declare(side,enemy,true);
        foreach(var u in enemy.Armies.Where(a=>a.At==gap))game.MoveNow(enemy,u,enemy.Capital);
        foreach(var u in side.Armies)game.Direct(side,u.Id,"hold");
        var force=game.Raise(side,"armor",6,from);
        force.Theatre=enemy.Tag;force.Order="auto";
        force.Org=force.Supply=force.Strength=force.Issued=1;
        force.Magazine=force.DailyRounds*3;
        side.Supply=side.Readiness=side.FuelFulfilled=1;
        side.Fuel=5000;side.Auto=true;
        int dawn=game.ToDawn(enemy.Capital);
        game.AdvanceHours(dawn-1);
        check(game.S.Battles.All(e=>e.Lead!=force.Id),"Mobile exploitation waits for the theatre's dawn");
        var dry=game.Fork();dry.C("GER").Fuel=dry.C("GER").FuelFulfilled=0;
        var covered=game.Fork();
        covered.Raise(covered.C("POL"),"infantry",3,gap);
        var held=game.Fork();held.Direct(held.C("GER"),force.Id,"hold");
        var resumed=Simulation.Deserialize(game.Serialize());
        game.AdvanceHours(1);resumed.AdvanceHours(1);
        check(game.S.Battles.Any(e=>e.From==from && e.To==gap && e.Lead==force.Id &&
            e.Type=="机动穿插" && e.BeginHour==dawn && e.AdvanceKm>0) &&
            game.Controller(gap)==enemy && force.At==from && resumed.Serialize()==game.Serialize(),
            "A supplied mobile formation begins a real approach without an instantaneous transfer or a replay difference");
        foreach(var variant in new[]{dry,covered,held})variant.AdvanceHours(1);
        check(new[]{dry,covered,held}.All(g=>g.S.Battles.All(b=>b.Lead!=force.Id)),
            "Empty fuel tanks, a staffed position and explicit hold orders each close an exploitation opportunity");
        game.Validate();
        ManeuverTest.Run(check);
    }
}
