using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class DivisionalOrdersTest
{
    public static void Run(Action<bool,string> check)
    {
        var g=new Simulation(317,"GER");
        g.S.GlobalAI=false;
        var c=g.Player!;
        var d=new Desk(g);
        var line=g.FrontSector(c,g.C("POL"),2115);
        int serial=g.S.NextArmy;
        double Personnel()=>c.Armies.Sum(a=>a.Men);
        double Ammo()=>c.Armies.Sum(a=>a.Carried);
        double Stores()=>c.Armies.Sum(a=>a.Stocks*a.Divisions*a.Demand);
        double Equipment()=>c.Armies.Sum(a=>a.Rifles*a.Divisions*a.Needs.Guns+a.ArmorFleet*a.Divisions*a.Needs.Tanks);
        int[] Commands()=>c.Officers.Select(o=>Simulation.Assigned(c,o.Id)).ToArray();
        bool Equal(double x,double y)=>Math.Abs(x-y)<1e-6;
        int[] orders=Commands();var kit=Equipment();var men=Personnel();var ammo=Ammo();var stores=Stores();
        int size=c.Divisions;
        bool Conserved()=>Commands().SequenceEqual(orders) && Equal(men,Personnel()) &&
            Equal(kit,Equipment()) && Equal(ammo,Ammo()) && Equal(stores,Stores()) && size==c.Divisions;
        int before=c.Armies.Count;
        var baseSave=g.Serialize();
        var response=d.Run("deploy all POL 2115");
        check(response.Ok && response.Data is PlanStatus report && report.Units.Length==line.Length &&
            line.Length>before && report.SplitFrom?.Count==line.Length-before &&
            report.SplitFrom.All(p=>p.Key>=serial && p.Value<serial) && c.Armies.Select(a=>a.Station).ToHashSet().SetEquals(line) &&
            c.Armies.Count==line.Length && c.Armies.All(u=>u.FieldPlan==1 && u.Order=="front"),
            "Spread the original formations over every post of the connected front");
        check(Conserved() && g.S.NextArmy==serial+line.Length-before &&
            c.Armies.All(u=>u.At!=u.Station?u.Route.LastOrDefault()==u.Station:u.Route.Count==0),
            "Expanding a line preserves all divisions, equipment, ammunition, stores, commanders and marching distance");
        g.AdvanceHours(5);
        var moving=c.Armies.Where(u=>u.To>0).Select(u=>(u.Id,u.To,u.ArrivesAt,u.DepartedAt,u.Front)).ToArray();
        check(moving.Length>=2 && d.Run("offensive @1 华沙 罗兹").Ok &&
            c.Armies.Where(u=>u.To>0).Select(u=>(u.Id,u.To,u.ArrivesAt,u.DepartedAt,u.Front)).SequenceEqual(moving) &&
            c.Armies.All(u=>u.FieldPlan==2 && u.Order=="plan" && !u.Executing),
            "An objective uses the line's new roster without restarting their active road legs");
        var paused=g.Serialize();
        check(!d.Run("detach "+moving[0].Id).Ok && !d.Run("order @1 hold").Ok && paused==g.Serialize(),
            "A moving unit cannot be duplicated and a stale plan reference does not match a different plan");
        var other=Simulation.Deserialize(paused);
        g.AdvanceHours(73);other.AdvanceHours(73);
        check(g.Serialize()==other.Serialize(),"Split columns travel deterministically across save and restore");
        g.Validate();

        var detach=Simulation.Deserialize(baseSave);
        var commander=detach.Player!;
        var desk=new Desk(detach);
        var parent=commander.Armies[0];
        check(desk.Run("deploy 1 POL 2115 2115").Ok && parent.Divisions==6,
            "A single occupied post needs no additional formations");
        int officer=parent.Leader;
        double load=parent.Carried;
        check(desk.Run("detach 1 1").Ok && commander.Armies[^1] is {Divisions:1,ReturnPlan:1,Order:"hold",Route.Count:0} child &&
            child.Leader==officer && child.At==parent.At && parent.Divisions==5 && parent.FieldPlan==1 &&
            Equal(load,parent.Carried+child.Carried) && desk.Run($"rejoin {child.Id}").Ok &&
            child.FieldPlan==1 && child.Route.LastOrDefault()==2115,
            "A single division can leave a planned corps, hold position and return to its front");
        detach.Validate();

        var isolated=Simulation.Deserialize(baseSave);
        var iso=isolated.Player!;
        iso.Convoys=0;
        var unchanged=isolated.Serialize();
        check(!new Desk(isolated).Run("deploy all POL 2115").Ok && unchanged==isolated.Serialize(),
            "A disconnected origin cannot leave half a line split after a rejected deployment");
    }
}
