using IronFront.Core;
using static IronFront.Core.Catalog;
using static IronFront.Core.Simulation;

internal static class OverseasReliefTest
{
    private static void Require(Result result)
    {
        if(!result.Ok)throw new InvalidOperationException(result.Message);
    }

    private static Simulation Occupied()
    {
        var game=new Simulation(889);
        var victor=game.C("ITA");var occupied=game.C("ETH");
        foreach(var side in game.Active)side.Auto=side==victor;
        Require(game.RemoveUnits(victor,0,false));
        Require(game.Annex(victor,occupied,"defeat"));
        victor.Fuel=22000;victor.Convoys=220;victor.NextPlan=game.D+200;
        foreach(int post in new[]{Find("马萨瓦"),Find("摩加迪沙"),Find("亚的斯亚贝巴"),victor.Capital})
            Require(game.Spawn(victor,"infantry",post,2));
        for(int n=0;n<7;n++)
        {
            Require(game.Spawn(victor,n==0?"motor":"infantry",Find("马萨瓦"),3));
            victor.Armies[^1].Order="auto";
        }
        return game;
    }

    private static void Transit(Action<bool,string> check)
    {
        var game=new Simulation(890);var side=game.C("GER");var former=game.C("HUN");
        foreach(var nation in game.Active)nation.Auto=nation==side;
        Require(game.Declare(side,former,true));
        Require(game.Annex(side,former,"defeat"));
        side.NextPlan=game.D+90;
        int capital=former.OriginalCapital;
        Require(game.Spawn(side,"infantry",capital,2));
        for(int n=0;n<5;n++)
        {
            Require(game.Spawn(side,"infantry",capital,3));
            side.Armies[^1].Order="auto";
        }
        var sealedBorder=Simulation.Deserialize(game.Serialize());
        game.C("AUS").Trust[side.Tag]=72;
        Require(game.Access(side,game.C("AUS")));
        game.Advance(14);sealedBorder.Advance(14);
        check(side.Armies.Any(u=>u.At==capital && u.Route.LastOrDefault()==side.Capital &&
            u.Route.Any(i=>game.Controller(i).Tag=="AUS") && !u.Afloat) &&
            sealedBorder.C(side.Tag).Armies.Where(u=>u.At==capital).All(u=>u.Route.Count==0),
            $"A disconnected command may return over a foreign corridor only with access. "+
            $"Legal path {game.Route(side,capital,side.Capital,false,false).Count} steps, "+
            $"assigned {side.Armies.Count(u=>u.Route.Count>0)}, local supply {game.SupplyAt(side,capital):F2}, guard {side.Armies.First(u=>u.At==capital).Org:F2}.");
        game.Validate();
    }

    private static void WaitForGuard(Action<bool,string> check)
    {
        var game=Occupied();
        var side=game.C("ITA");int seat=Find("亚的斯亚贝巴");
        var old=side.Armies.Single(u=>u.At==seat);
        int near=Map[seat].Adjacent.First(i=>game.Controller(i)==side);
        Require(game.MoveNow(side,old,near));
        old.Order="auto";
        game.Advance(14);
        var departing=side.Armies.Where(u=>u.Duty=="returning").ToArray();
        check(departing.Length>0 && departing.All(u=>!u.Afloat && u.Route.Count>0) &&
            old.To==seat && old.At!=seat,
            "Homebound troops may prepare at the quay while a replacement is marching to the administrative centre");
        var first=departing[0];
        Require(game.Direct(side,first.Id,"hold"));
        game.Advance(24,_=>side.Armies.Any(u=>u.Afloat));
        check(old.At==seat && side.Armies.Any(u=>u.Afloat) && first.Order=="hold" && !first.Afloat,
            "A late hold order takes precedence while the rest can sail once the replacement arrives");
        game.Validate();
    }

    public static void Run(Action<bool,string> check)
    {
        Transit(check);
        WaitForGuard(check);
        var game=Occupied();var side=game.C("ITA");
        var stalled=Simulation.Deserialize(game.Serialize());
        var held=stalled.C(side.Tag);held.Convoys=0;held.Yards=0;
        stalled.Advance(14);
        check(held.Armies.All(u=>!u.Afloat && u.Route.Count==0),
            "A victorious expedition cannot leave a colony without lift or an overland route");
        var quiet=Simulation.Deserialize(game.Serialize());
        quiet.Switch(side.Tag);quiet.Advance(14);
        check(quiet.Player!.Armies.All(u=>!u.Afloat && u.Route.Count==0),
            "A player does not receive automatic overseas return orders");
        var troops=side.Armies.ToDictionary(u=>u.Id,u=>u.At);
        int count=side.Divisions;
        game.Advance(14);
        var passage=game.TroopPassages(side).Where(p=>p.AtSea).ToArray();
        check(passage.Length>0 && passage.Sum(p=>p.Divisions)<=12 &&
            passage.All(p=>p.Route.Length>0 && p.Arrival>game.D && p.From==troops[p.Id]) &&
            CommittedHulls(side)==passage.Sum(p=>p.Ships),
            "After hostilities the first return wave sails on a real voyage within a shared hull budget");
        var copy=Simulation.Deserialize(game.Serialize());
        int duration=passage.Max(p=>p.Arrival)-game.D+18;
        game.Advance(duration);copy.Advance(duration);
        check(side.Armies.Take(4).All(u=>u.Order=="hold" && u.At==troops[u.Id]) &&
            side.Armies.Any(u=>u.Order=="auto" && Map[u.At].Tag==side.Tag &&
                Distance(u.At,side.Capital)<500) && side.Divisions==count,
            "A real return can release divisions at home without stripping manual posts or creating units");
        check(game.Serialize()==copy.Serialize(),"Occupied territory rotations replay through embarkation and arrival");
        game.Validate();
    }
}
