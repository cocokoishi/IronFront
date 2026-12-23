using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class MaritimeOperationsTest
{
    public static void Run(Action<bool,string> check)
    {
        ExpeditionReserveTest.Run(check);
        var game=new Simulation(566);
        var home=game.C("ENG");var coast=game.C("NOR");var reserve=game.C("JAP");
        var alternative=game.C("DEN");
        foreach(var c in game.S.Countries.Values)c.Auto=false;
        game.RemoveUnits(home,0,false);
        game.Spawn(home,"marines",Find("多佛"),4);
        game.Spawn(home,"infantry",home.Capital,17);
        var marines=home.Armies[0];var guards=home.Armies[1];
        foreach(var foe in new[]{reserve,alternative,coast})
            if(!home.Hostile(foe.Tag))game.Declare(home,foe,true);
        reserve.Ships=690;reserve.SeaMission="reserve";
        coast.Ships=alternative.Ships=0;
        home.Auto=true;home.Fuel=58000;home.Ships=81;home.Convoys=400;home.SeaMission="supremacy";
        home.Technologies.Add("landing");home.Priority=coast.Capital;
        marines.Theatre=alternative.Tag;marines.Order="auto";
        game.Advance(4);
        var landing=game.Conflict(home.Tag,coast.Tag)!.Crossing(home.Tag);
        check(landing.To>0 && game.Controller(landing.To)==coast && game.Crossings(home).Count()==1 &&
            marines.Theatre==alternative.Tag && landing.Preparation>0,
            "A free reserve can prepare one priority landing despite a much larger fleet stationed in another ocean");
        var route=game.SeaRoute(home,Oceans.Harbor[landing.From],Oceans.Harbor[landing.To]);
        game.Advance(8);
        check(route.Length>0 && route.All(z=>home.FleetShare[z]>=.13/route.Length) &&
            Math.Abs(home.FleetShare.Sum()-1)<1e-7,
            "Escort concentration covers each passage leg by redistributing the existing fleet");
        var copy=Simulation.Deserialize(game.Serialize());
        int chosen=route[0];
        check(copy.SetNavalTask(copy.C(home.Tag),"escort",0,chosen).Ok &&
            copy.C(home.Tag).FleetShare[chosen]>=.47 &&
            Math.Abs(copy.C(home.Tag).FleetShare.Sum()-1)<1e-7,
            "A direct sea-zone order retains priority over automatic concentration");
        game.Advance(96,g=>landing.Unit!=0);
        check(landing.Unit==marines.Id && marines.Duty=="landing" && marines.Theatre==coast.Tag &&
            guards.Order=="hold" && guards.At==home.Capital && guards.Route.Count==0,
            "The expedition calls the marines and leaves the standing home order untouched");
        game.Validate();

        // Use a longer approach so the competing directive arrives
        // during a real voyage and is reviewed again during unloading.
        int from=Find("多佛"),to=Find("纳尔维克");
        game.MoveNow(home,marines,from);
        marines.Order="auto";marines.Theatre=coast.Tag;marines.Post=marines.Front=from;
        marines.Until=game.D+175;marines.Duty="landing";
        landing.From=from;landing.To=to;landing.Unit=marines.Id;
        landing.Preparation=landing.Required=300;landing.Review=game.D+175;
        home.Priority=to;
        game.RemoveUnits(coast,0,false);
        game.Spawn(coast,"infantry",to,3);
        game.SetNavalTask(home,"supremacy",0);
        game.Advance(120,_=>marines.Convoy?.Beach==coast.Tag);
        int eta=marines.Arrive;
        check(marines.Convoy?.Beach==coast.Tag && eta>game.D+4 && landing.Unit==marines.Id,
            $"The staff sends its assembled column on the {eta-game.D}-day assault passage");
        home.Priority=alternative.Capital;
        game.Spawn(home,"marines",from,4);
        var extra=home.Armies[^1];extra.Theatre=alternative.Tag;extra.Order="auto";
        var rival=game.Conflict(home.Tag,alternative.Tag)!.Crossing(home.Tag);
        var replay=Simulation.Deserialize(game.Serialize());
        int duration=eta-game.D+2;
        game.Advance(4);
        check(marines.Afloat && landing.Unit==marines.Id && rival.To==0 && rival.Unit==0 &&
            game.Crossings(home).Count()==1,"A competing priority cannot take the escort away during an assault voyage");
        game.Advance(eta-game.D+2);
        check(marines.BeachLift>0 && game.S.Battles.Any(b=>b.Landing && b.Lead==marines.Id) &&
            landing.To==to && landing.Unit==marines.Id && rival.To==0 && rival.Unit==0 &&
            game.Crossings(home).Count()==1 && extra.Duty!="landing",
            "Two days after arrival the unresolved beach battle still blocks a second operation");
        replay.Advance(duration);
        check(game.Serialize()==replay.Serialize(),"Maritime commitments replay through both arrival and fighting ashore");
        game.Validate();
    }
}
