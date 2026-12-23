using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class TransportTest
{
    public static void Run(Action<bool,string> check)
    {
        var world=new Simulation(705,"GER");
        var c=world.Player!;world.S.GlobalAI=false;
        world.RemoveUnits(c,0,false);
        var desk=new Desk(world);
        int near=Map[c.Capital].Adjacent.First(i=>Map[i].Tag==c.Tag && !Map[i].IsHub);
        world.EditSite("rail",near,1);
        world.Spawn(c,"infantry",near,24);
        var army=c.Armies.First();
        var start=world.TraceSupply(c,near);
        double pool=c.Trucks,oil=c.Fuel;
        check(!world.Dispatch(c,Find("巴黎"),1).Ok && !world.Dispatch(c,near,4).Ok &&
            !world.Dispatch(c,near,0).Ok && c.Columns.Count==0 && c.Trucks==pool && c.Fuel==oil,
            "Transport orders reject foreign, oversized and absent columns without debiting stores");
        c.Trucks=55;
        check(!world.Dispatch(c,near,1).Ok && c.Trucks==55,"An under-equipped country cannot book a company");
        c.Trucks=pool;
        check(desk.Run($"motorize {near} 2").Ok && c.Trucks==pool-240 && c.Fuel==oil-6 &&
            !world.Dispatch(c,near,1).Ok && Simulation.TransportFuel(c)>0 &&
            world.TraceSupply(c,near).Share==start.Share && world.PostStatus(c,near) is {Days:>1,Capacity:0},
            "A dispatch reserves vehicles and fuel immediately but does not improve the station in transit");
        int eta=world.PostStatus(c,near)!.Days;
        var saved=world.Serialize();
        var copy=Simulation.Deserialize(saved);
        for(int i=0;i<eta;i++)
        {
            army.LastCombat=world.D;copy.Player!.Armies[0].LastCombat=world.D;
            world.Advance(1);copy.Advance(1);
        }
        var line=world.TraceSupply(c,near);
        check(copy.Serialize()==world.Serialize() && line.Share>start.Share &&
            line.Stations[^1].MotorCapacity>10 && line.Stations[0].MotorCapacity==0 &&
            Math.Abs(line.Stations[0].Capacity-start.Stations[0].Capacity)<1e-6 &&
            desk.Run("truckfleet").Message.Contains("疏运中"),
            "Only the assigned station gains actual throughput after arrival, identically across saves");
        double available=c.Trucks,remaining=c.Columns[near].Vehicles;
        check(remaining is >239 and <240 && world.Dispatch(c,near,0).Ok && !world.Dispatch(c,near,0).Ok &&
            c.Trucks==available && world.TraceSupply(c,near).Stations[^1].MotorCapacity==0,
            "Withdrawal suspends the service without creating an immediate stockpile refund");
        int back=world.PostStatus(c,near)!.Days;
        c.Production=[100,0,0,0];world.Advance(back);
        check(world.PostStatus(c,near)==null && Math.Abs(c.Trucks-(available+remaining))<1e-6,
            "Remaining trucks return exactly once after deducting wear");
        world.Dispatch(c,near,2);
        world.Advance(eta+1);
        var foe=world.C("POL");
        world.Declare(c,foe,true);
        double before=c.Trucks,enemy=foe.Trucks;
        check(world.SetArea(foe,near,false).Ok && c.Trucks==before && c.Columns.Count==0 &&
            foe.Trucks>enemy && foe.Trucks<enemy+60,"Capture destroys or seizes the deployed fleet without an owner refund");
        world.Validate();
    }
}
