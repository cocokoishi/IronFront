using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class PortRailwaysTest
{
    private static void DistantRelief(Action<bool,string> check)
    {
        var game=new Simulation(613);var side=game.C("ITA");
        foreach(var nation in game.Active)nation.Auto=nation==side;
        game.RemoveUnits(side,0,false);
        side.Fuel=30000;side.Convoys=350;side.NextPlan=1;
        int port=Find("摩加迪沙");
        int yard=game.Lands(side.Tag).Where(i=>!Map[i].Port && Distance(i,port)<1350 &&
            !Map[i].Adjacent.Any(j=>side.Hostile(game.Controller(j).Tag)))
            .Select(i=>game.TraceSupply(side,i)).Where(p=>p.Source==port && p.Stations.Length>=4)
            .MaxBy(p=>p.Distance)!.Destination;
        game.EditSite("rail",yard,1);
        game.EditSite("depot",side.Capital,1);
        game.Spawn(side,"infantry",yard,8);
        var unit=side.Armies.Single();unit.Stocks=0;unit.Issued=.31;
        var untroubled=Simulation.Deserialize(game.Serialize());
        var fresh=untroubled.C(side.Tag).Armies.Single();fresh.Stocks=4;fresh.Issued=1;
        game.Advance(1);untroubled.Advance(1);
        bool Remote(Build item)=>item.Kind is "rail" or "depot" && Distance(item.At,port)<1500;
        check(side.Building.Any(Remote) && !untroubled.C(side.Tag).Building.Any(Remote) &&
            game.R(yard).Depot==0 && game.R(yard).Rail==1,
            "An exhausted overseas force can justify paid rail works beyond the ordinary national depot target");
        game.Validate();
    }

    public static void Run(Action<bool,string> check)
    {
        DistantRelief(check);
        var game=new Simulation(610,"ITA");
        var side=game.Player!;
        game.S.GlobalAI=false;
        game.RemoveUnits(side,0,false);game.RemoveUnits(game.C("ETH"),0,false);
        side.Convoys=320;side.Fuel=55000;
        int port=Find("摩加迪沙");
        var candidate=game.Lands(side.Tag).Where(i=>!Map[i].Port && Distance(port,i)<1400)
            .Select(i=>game.TraceSupply(side,i)).Where(line=>line.Source==port && line.Stations.Length>=4)
            .MaxBy(line=>line.Distance)!;
        int yard=candidate.Destination;
        game.EditSite("rail",yard,1);
        game.Spawn(side,"infantry",yard,6);
        var proposal=game.WarehouseOptions(side).FirstOrDefault(o=>o.At==yard);
        check(proposal is {RailNeeded:2} && proposal.CurrentKm>proposal.ProjectedKm &&
            proposal.ProjectedKm>game.TransitKm(side,port),
            "An overseas railhead proposal retains sea handling and quotes only the truck mileage saved on land");
        check(game.BuildWarehouse(side,yard).Ok && side.Building.Count==3 &&
            side.Building[^1].Kind=="depot" && side.Building.All(b=>b.At==yard),
            "Opening the inland railway consumes the regular engineering queue including its missing track");
        game.S.InstantBuild=true;
        game.Advance(8);
        var line=game.TraceSupply(side,yard);
        var cargo=game.MilitaryConvoys(side);
        var order=side.Armies.Single().RequestedCargo;
        check(game.Junction(side,yard) is {Linked:true,Cost:>0} && line.Source==port &&
            line.Stations[0].At==0 && line.Stations[^1].Role=="港口铁路接力" && cargo>0 &&
            line.Stations.Skip(1).All(s=>Math.Abs(s.Demand-order)<1e-7),
            "A commissioned relay books the same consignment at the quay, every intermediate station and the depot");
        var copy=Simulation.Deserialize(game.Serialize());
        var clone=copy.Player!;
        check(copy.TraceSupply(clone,yard).Distance==line.Distance &&
            Math.Abs(copy.MilitaryConvoys(clone)-cargo)<1e-7,
            "A save restores overseas transport costs and the corresponding freight manifest");
        copy.EditSite("depot",yard,0);
        check(copy.TransitKm(clone,yard)>line.Distance && copy.SupplyAt(clone,yard)<line.Delivery &&
            Math.Abs(copy.MilitaryConvoys(clone)-cargo)<1e-7,
            "A depot shortens inland distribution without creating new cargo or freeing its supplying ships");
        foreach(int near in Map[yard].Adjacent)game.EditSite("rail",near,0);
        check(game.Junction(side,yard) is {Linked:false,Cost:null} && game.TraceSupply(side,yard).Source==port &&
            game.TransitKm(side,yard)>line.Distance,
            "Cutting the rail approaches disables through service while the slower road remains");
        foreach(int near in Map[yard].Adjacent)game.EditSite("rail",near,2);
        check(game.Junction(side,yard) is {Linked:true,Cost:>0},"Repairing the inland rail links reopens the service");
        game.EditSite("port",port,0);
        check(game.Junction(side,yard) is {Linked:false,Cost:null} && !game.TraceSupply(side,yard).Linked &&
            game.MilitaryConvoys(side)==0,"Closing the supplying port leaves an isolated depot unable to originate freight");
        game.Validate();
    }
}
