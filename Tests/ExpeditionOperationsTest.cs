using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class ExpeditionOperationsTest
{
    private static Simulation NarrowQuay(bool accessible)
    {
        var game=new Simulation(544);
        var home=game.C("ITA");var foe=game.C("ETH");
        foreach(var side in game.S.Countries.Values)side.Auto=false;
        game.S.InvasionAI=false;home.Auto=true;
        game.RemoveUnits(home,0,false);game.RemoveUnits(foe,0,false);
        home.Convoys=350;home.Fuel=36000;home.Guns=62000;
        game.EditSite("port",Find("马萨瓦"),0);
        game.EditSite("port",Find("摩加迪沙"),accessible?1:0);
        game.Spawn(home,"infantry",home.Capital,10);
        home.Armies[0].Order="auto";
        // The home guards have standing orders. They are counted for
        // national reserves but cannot be split to make a landing party.
        foreach(var at in game.Lands(home.Tag).Where(i=>Distance(i,home.Capital)<440 && i!=home.Capital).Take(16))
            game.Spawn(home,"infantry",at,1);
        return game;
    }

    public static void Run(Action<bool,string> check)
    {
        var game=NarrowQuay(true);var home=game.C("ITA");
        int before=home.Divisions;
        var orders=home.Armies.Skip(1).Select(a=>(a.Id,a.At)).ToArray();
        var main=home.Armies[0];
        game.Advance(4);
        var voyagers=game.TroopPassages(home).ToArray();
        int sent=voyagers.Sum(p=>p.Divisions);
        check(sent is >0 and <10 && voyagers.All(t=>t.To==Find("摩加迪沙")) &&
            main.At==home.Capital && main.Divisions+sent==10 && home.Divisions==before,
            $"A distant open quay accepts a first wave of {sent} divisions when the nearest port is closed");
        check(orders.All(order=>home.Armies.Any(g=>g.Id==order.Id && g.At==order.At &&
            g.Order=="hold" && g.Route.Count==0 && g.Divisions==1)),
            "Standing orders survive the staff's decision to detach an expedition");
        var wave=home.Armies.Single(u=>u.Id==voyagers[0].Id);
        game.Advance(1);
        check(wave.Afloat && Simulation.CommittedHulls(home)==Simulation.HullsRequired(wave) &&
            wave.At==home.Capital && !main.Afloat,"The first wave departs only after real ships become available");
        var copy=Simulation.Deserialize(game.Serialize());
        int days=wave.Arrive-game.D+1;
        game.Advance(days);copy.Advance(days);
        check(!wave.Afloat && wave.At!=home.Capital && game.MilitaryConvoys(home)>0 &&
            game.Serialize()==copy.Serialize(),"The expedition starts local resupply on arrival and replays across the crossing");
        game.Validate();
        var blocked=NarrowQuay(false);var waiting=blocked.C("ITA");
        int formations=waiting.Armies.Count;
        blocked.Advance(12);
        check(waiting.Armies.Count==formations && waiting.Armies[0].Divisions==10 &&
            !blocked.TroopPassages(waiting).Any(),"With both ports closed the army remains together at home");
        blocked.Validate();
    }
}
