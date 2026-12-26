using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class OperationTest
{
    public static void Run(Action<bool,string> check)
    {
        var game=new Simulation(432,"GER");var a=game.Player!;var b=game.C("POL");
        var desk=new Desk(game);
        game.S.GlobalAI=false;
        int border=game.Lands(a.Tag).First(i=>Map[i].Adjacent.Any(j=>Map[j].Tag==b.Tag) && game.TraceSupply(a,i).Delivery>.5);
        game.Spawn(a,"armor",border,6);
        game.Declare(a,b,true);
        string before=game.Serialize();
        var ranked=game.Objectives(a,b).Where(o=>o.Axis!=0).ToArray();
        check(ranked.Length>0 && ranked.All(o=>Map[o.Axis].Adjacent.Any(i=>game.Controller(i)==b) &&
            o.Path.Length>0 && o.Path[^1]==o.At && o.Path.All(i=>game.Controller(i)==b) &&
            Map[o.Axis].Adjacent.Contains(o.Path[0]) && o.Path.Zip(o.Path.Skip(1)).All(p=>Map[p.First].Adjacent.Contains(p.Second)) &&
            game.Controller(o.At)==b && o.Distance<=480 && o.Transport>=.26 && o.Readiness is >=0 and <=1),
            "A staged objective has a supplied front, nearby troops, and a reachable enemy hub");
        check(game.Serialize()==before && desk.Run("objectives POL GER").Message.Contains(ranked[0].Name),
            "Inspecting operational choices neither issues orders nor consumes random numbers");
        var copy=Simulation.Deserialize(before);
        check(copy.Objectives(copy.C(a.Tag),copy.C(b.Tag)).Where(o=>o.Axis!=0).Select(o=>(o.Axis,o.At,o.Score,string.Join(",",o.Path)))
            .SequenceEqual(ranked.Select(o=>(o.Axis,o.At,o.Score,string.Join(",",o.Path)))),
            "Operational rankings are deterministic across a save boundary");
        var goal=ranked[0].At;
        check(desk.Run($"priority {goal}").Ok && a.Priority==goal,"A field order can override staff rankings");
        game.Advance(4);
        var op=game.Conflict(a.Tag,b.Tag)!.For(a.Tag);
        check(op.Active && op.IsOrder && op.Goal==goal && op.Preparation is >0 and <1 &&
            op.FuelCost>0 && op.Waiting!="" && desk.Run("operations").Message.Contains(op.Waiting),
            "The order shows actual assembly costs and explains why the operation cannot start yet");
        var offer=Simulation.OperationFuel(a,b.Tag,op);
        check(offer.Divisions>0 && offer.Assembly>0 && offer.Drive>offer.Assembly &&
            desk.Run("operations").Message.Contains(offer.Summary),
            "The staff shows the same formation-based assembly and drive estimate used by the simulation");
        var separate=game.Fork();var army=separate.C("GER");
        var order=separate.Conflict("GER","POL")!.For("GER");
        var second=new Offensive{Goal=Find("巴黎"),Staging=army.Capital};
        var mobile=separate.Raise(army,"armor",6,op.Staging);
        mobile.Theatre="FRA";army.Ships+=100;army.Aircraft+=300;
        var west=Simulation.OperationFuel(army,"FRA",second);
        check(west.Divisions==6 && west.Drive>0 && Simulation.OperationFuel(army,"POL",order)==offer &&
            offer.DailyGround+west.DailyGround<=Simulation.FuelUse(army).Ground+1e-8,
            "Other fronts, patrols and aircraft add no extra fuel train to a land operation");
        mobile.ArmorFleet=0;mobile.MotorPool=0;
        check(Simulation.OperationFuel(army,"FRA",second).Drive<west.Drive &&
            Simulation.OperationFuel(army,"POL",order)==offer,"A formation missing its vehicles can no longer draw fuel for them");
        mobile.Theatre="POL";
        check(Simulation.OperationFuel(army,"FRA",second).Drive==0 &&
            Simulation.OperationFuel(army,"POL",order).Divisions==offer.Divisions+6,
            "Reassignment transfers the fuel burden from one theatre to the other");
        check(desk.Run("priority off").Ok,"Theatre focus can be withdrawn");
        game.Advance(4);
        check(!op.Active && op.LastResult!="" && !a.Armies.Any(u=>u.Order=="attack"),
            "Withdrawing national priorities leaves independent field orders untouched");
        foreach(string place in new[]{"大阪","巴塞罗那"})
        {
            int cut=Find(place);
            check(cut>0 && game.SetArea(b,cut,false).Ok && desk.Run("priority "+cut).Ok,
                $"The defending state controls an isolated objective at {place}");
            game.Advance(4);
            check(!op.Active && op.Staging==0 && op.Path.Length==0 && op.LastResult!="" && game.Controller(cut)==b,
                $"A disconnected objective in {place} suspends the operation even if borders still touch elsewhere");
        }
        game.Validate();
        FrontOrderTest.Run(check);
        OperationsAITest.Run(check);
        ExpeditionOperationsTest.Run(check);
        MaritimeOperationsTest.Run(check);
        PortRailwaysTest.Run(check);
    }
}
