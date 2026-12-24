using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class PocketTest
{
    public static void Run(Action<bool,string> check)
    {
        var world=new Simulation(18,"GER");
        var c=world.Player!;var foe=world.C("POL");var desk=new Desk(world);
        world.S.GlobalAI=false;
        int rear=c.Capital;
        int neck=Map[rear].Adjacent.First(i=>Map[i].Adjacent.Length>=5 && !Map[i].Port);
        int tip=Map[neck].Adjacent.First(i=>i!=rear && !Map[rear].Adjacent.Contains(i) &&
            !Map[i].Port && Map[i].Adjacent.Length>=4);
        world.RemoveUnits(c,0,false);world.RemoveUnits(foe,0,false);
        world.Declare(c,foe,true);
        world.Spawn(c,"infantry",tip,4);
        var force=c.Armies.Single();
        var circle=Map[tip].Adjacent.Where(i=>i!=neck).ToArray();
        var surround=world.Reassign(foe,circle,false);
        string snapshot=world.Serialize();
        var threat=world.Pockets(c).Single();
        check(surround.Ok && !threat.Isolated && threat.Depth>=2 && threat.Exits==1 && threat.Route[0]==neck &&
            threat.Route.Zip(threat.Route.Skip(1)).All(x=>Map[x.First].Adjacent.Contains(x.Second)),
            "A threatened neck has one continuous escape route through friendly ground");
        check(desk.Run("pockets").Message.Contains(AtName(tip)) && world.Serialize()==snapshot,
            "Consulting the pocket map does not reserve troops or change the saved campaign");
        var cut=Simulation.Deserialize(snapshot);
        check(cut.SetArea(cut.C("POL"),neck,false).Ok && cut.Pockets(cut.Player!).Single() is {Isolated:true,Exits:0,Breach:>0},
            "Losing the neck isolates the column and identifies a one-cell breakout target");
        string trapped=cut.Serialize();
        check(!cut.FallBack(cut.Player!,tip).Ok && cut.Serialize()==trapped,
            "The staff cannot evacuate through enemy territory by issuing a withdrawal");
        check(desk.Run($"fallback {tip}").Ok && force.At==tip && force.Route.SequenceEqual(threat.Route),
            "A warning can turn directly into a real marching order without teleportation");
        world.AdvanceHours(1);
        check(force.At==tip && force.To==neck && force.ArrivesAt>world.TotalHours,"The first fallback leg has a departure and a real transit time");
        world.Advance(35);
        check(force.At==threat.Route[^1] && force.Order=="hold","The withdrawing force reaches the rear and stops");
        world.Validate();
        static string AtName(int i)=>Map[i].Name;
    }
}
