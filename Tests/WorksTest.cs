using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class WorksTest
{
    public static void Run(Action<bool,string> check)
    {
        const int yard=2061;
        var world=new Simulation(54,"GER");var c=world.Player!;world.S.GlobalAI=false;
        var desk=new Desk(world);world.EditSite("rail",yard,1);
        int capital=c.Capital;
        check(world.Construct(c,"rail",yard).Ok && desk.Run("warehouse 2061").Ok &&
            c.Building.Count(j=>j.At==yard && j.Kind=="rail")==2 && c.Building.Count(j=>j.Kind=="depot")==1,
            "A depot order funds only the missing track after counting existing rail work");
        string before=world.Serialize();
        check(!world.BuildWarehouse(c,yard).Ok && !world.BuildWarehouse(c,Find("巴黎")).Ok &&
            world.Serialize()==before,"Duplicate and foreign projects are refused without queuing extra track");
        var plan=world.ConstructionSchedule(c);
        check(plan.Length==3 && plan[0].Daily>plan[1].Daily && plan[1].Daily>0 && plan[2].Daily==0 &&
            plan[0].Days<plan[^1].Days && plan.Sum(p=>p.Daily)<=world.CivilCapacity(c)*1.38+.00001,
            "A forecast respects both national construction capacity and the per-project cap");
        var next=world.ConstructionSchedule(c,"fort",capital);
        check(next.Length==4 && next[^1].Days>0 && world.Serialize()==before,
            "Adding a hypothetical order to the schedule never reserves labor or changes a save");
        world.S.InstantBuild=true;
        var instant=world.ConstructionSchedule(c);
        world.Advance(instant[^1].Days);
        var r=world.R(yard);
        check(r.Rail==3 && r.Depot==1 && c.Building.Count==0 && world.Junction(c,yard) is {Cost:not null},
            "A new warehouse can supply a railway-connected minor field after actual handover");
        world.EditSite("damage",yard,70);
        check(world.Junction(c,yard) is {Cost:null},"An unusable terminal cannot serve as an independent source");
        world.EditSite("damage",yard,0);
        foreach(int near in Map[yard].Adjacent)world.EditSite("rail",near,0);
        check(world.Junction(c,yard) is {Cost:null,Linked:false},
            "Losing all connecting rails disables the depot even with friendly land on every side");
        int gate=Map[yard].Adjacent.First(i=>Map[i].Adjacent.Contains(capital));
        world.EditSite("rail",gate,1);
        check(world.Junction(c,yard) is {Cost:not null,Linked:true},"Repairing the last connection restores depot service");
        var clone=Simulation.Deserialize(world.Serialize());
        check(clone.Junction(clone.Player!,yard)==world.Junction(c,yard) &&
            new Desk(clone).Run("depots").Message.Contains(Map[yard].Name),
            "A save retains constructed warehouses while reconstructing usable trunk links");
        var enemy=world.C("POL");
        world.SetArea(enemy,yard,false);
        check(r.Depot==1 && world.Junction(c,yard)==null && world.Junction(enemy,yard) is {Cost:null,Wait:>0},
            "The captured building stays on the ground but cannot immediately resupply the new owner");

        var schedule=new Simulation(83,"GER");schedule.S.GlobalAI=false;
        var side=schedule.Player!;
        side.Stability=96;side.Conscription=1;
        schedule.Construct(side,"fort",side.Capital,3);
        var due=schedule.ConstructionSchedule(side);
        int first=due.Min(job=>job.Days),last=due.Max(job=>job.Days);
        schedule.Advance(first-1);
        check(side.Building.Count==3,"An estimated handover cannot prematurely activate a building");
        schedule.Advance(1);
        check(side.Building.Count==2,"At fixed capacity, the first project completes on its forecast date");
        schedule.Advance(last-first);
        check(side.Building.Count==0 && schedule.R(side.Capital).Fort>=3,
            "Released workers start queued projects on the predicted schedule");
        world.Validate();schedule.Validate();
    }
}
