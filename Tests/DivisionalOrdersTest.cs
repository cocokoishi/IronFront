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

        var expand=Simulation.Deserialize(baseSave);
        var sender=expand.Player!;
        var controls=new Desk(expand);
        check(controls.Run("borderplan 1 POL 2115").Ok && controls.Run("offensive @1 波兹南").Ok &&
            controls.Run("phase 2 华沙").Ok && controls.Run("operation 2 dawn").Ok,
            "A prepared army can request more outposts without redrawing its advance");
        var operation=expand.S.FieldPlans.Single();
        int at=operation.ExecuteAt;
        var core=sender.Armies.Single(a=>a.Id==1);
        int count=core.Divisions,seat=core.Station;
        var frontRoad=core.Route.ToArray();
        double force=core.Men,stock=core.Carried;
        int open=expand.Coverage(operation).Vacant.Length;
        var fix=controls.Run("fillline 2");
        var spread=sender.Armies.Where(a=>a.FieldPlan==operation.Id).ToArray();
        check(fix.Ok && fix.Data is PlanStatus {Coverage:{} cover,SplitFrom:{} parents} && parents.Count>0 &&
            parents.Keys.All(k=>k>=serial && parents[k]==1) && open-cover.Vacant.Length==parents.Count &&
            spread.Length==parents.Count+1 && spread.Select(u=>u.Station).Distinct().Count()==spread.Length,
            "An undeployed division is assigned only to an empty post, with its source and destination exposed");
        check(expand.S.FieldPlans.Single()==operation && at>0 && operation.ExecuteAt==at && operation.Following.Count==1 &&
            operation.Running && core.Station==seat && core.Route.SequenceEqual(frontRoad) &&
            spread.All(u=>u.At==core.At && u.Executing && u.Objective==core.Objective && u.Leader==core.Leader &&
                (u.Station==u.At || u.Route.LastOrDefault()==u.Station)) &&
            spread.Sum(u=>u.Divisions)==count && Equal(spread.Sum(u=>u.Carried),stock) && Equal(spread.Sum(u=>u.Men),force),
            "Filling the line retains the departure time, second objective, old route, troops, ammunition and officer");
        string filled=expand.Serialize();
        check(!controls.Run("fillline 2").Ok && !controls.Run("fillline 1").Ok && filled==expand.Serialize(),
            "Repeating a full deployment neither overbooks existing routes nor consumes a new army id");
        var twin=Simulation.Deserialize(filled);
        expand.AdvanceHours(51);twin.AdvanceHours(51);
        check(expand.Serialize()==twin.Serialize(),"New columns follow real orders over a save and the scheduled dawn");
        expand.Validate();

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
