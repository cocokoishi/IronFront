using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class ForceTest
{
    public static void Run(Action<bool,string> check)
    {
        var school=new Simulation(447,"GER");
        var depot=school.Player!;depot.Guns=300000;depot.Trucks=34000;
        foreach(var u in depot.Armies)
        {
            school.MoveNow(depot,u,depot.Capital);
            u.Supply=u.Strength=u.Org=1;u.Experience=.55;
        }
        var wellStaffed=school.ForcePlan(depot);
        check(wellStaffed.Cadres>=2 && wellStaffed.ClassSize>=3 &&
            new Desk(school).Run("forceplan").Message.Contains("教官组"),
            "An experienced home reserve can train several incoming drafts in parallel");
        foreach(var u in depot.Armies)u.Org=.28;
        var tired=school.ForcePlan(depot);
        check(tired.Cadres==0 && tired.ClassSize<wellStaffed.ClassSize && tired.Parallel<wellStaffed.Parallel,
            "Exhausted parents cannot provide instructors for a new training wave");
        foreach(var u in depot.Armies)u.Org=1;
        depot.Guns=depot.Trucks=depot.Tanks=0;
        check(school.ForcePlan(depot) is {Cadres:>=2,Batch:0} && depot.Recruits.Count==0,
            "Instructor capacity cannot substitute for the equipment needed to raise a formation");
        var game=new Simulation(448,"GER");
        var desk=new Desk(game);var c=game.Player!;
        double before=Simulation.Burn(c);
        var armor=c.Armies.First(u=>u.Type=="armor");
        var weight=Simulation.FieldWeight(c,armor);
        c.Tanks+=90000;c.Trucks+=450000;
        check(weight==Simulation.FieldWeight(c,armor),
            "Unissued vehicles do not inflate the staff estimate of a fighting unit");
        check(before==Simulation.Burn(c),"A depot of unissued vehicles creates no fuel bill");
        double idle=Simulation.FuelUse(c).Ground;
        armor.To=Map[armor.At].Adjacent[0];
        var moving=Simulation.FuelUse(c);
        armor.ArmorFleet=0;
        var dismounted=Simulation.FuelUse(c);
        check(Simulation.FieldWeight(c,armor)<weight*.72,
            "An armored corps missing its fighting vehicles loses priority despite full depots");
        check(moving.Ground>idle && dismounted.Ground<moving.Ground &&
            dismounted.Tanks<moving.Tanks && moving.Air==dismounted.Air && moving.Fleet==dismounted.Fleet,
            "Only assigned, crewed vehicles burn fuel, and a moving tank corps costs more than a stationary one");
        armor.To=0;armor.ArmorFleet=1;
        var sailing=Simulation.FuelUse(c);
        c.SeaMission="reserve";
        var anchored=Simulation.FuelUse(c);
        check(sailing.Fleet>anchored.Fleet && sailing.Air==anchored.Air && sailing.Ground==anchored.Ground,
            "Naval orders change the naval fuel bill without discounting land or air operations");
        c.SeaMission="supremacy";
        c.Technologies.Add("armor");c.Technologies.Add("machine");
        c.Fuel=50000;c.FuelFulfilled=1;
        var us=game.C("USA");
        us.Guns=5000000;us.Tanks=700000;us.Trucks=500000;
        us.Technologies.Add("armor");us.Technologies.Add("machine");us.Technologies.Add("landing");
        us.ArmsBonus+=100;
        game.Declare(c,us,true);
        var status=game.Serialize();var ample=game.ForcePlan(us);
        check(ample.Arms.Sum(a=>a.Goal)==ample.Target &&
            ample.Arms.Single(a=>a.Kind=="infantry").Goal>ample.Target*.5 &&
            ample.Arms.Single(a=>a.Kind=="armor").Goal<ample.Target*.20 &&
            ample.Arms.Single(a=>a.Kind=="marines").Goal>0 && ample.Target<us.Population*.03/14000,
            "A naval power sizes an expeditionary army with riflemen, armor and marines despite unlimited tanks");
        check(desk.Run("forceplan USA").Ok && desk.Run("fueluse").Ok && status==game.Serialize(),
            "Staff and fuel reports have no effect on the war, inventory or RNG");
        int plenty=game.ForcePlan(c).Arms.Single(x=>x.Kind=="armor").Goal;
        var ready=Simulation.FieldWeight(c,armor);
        c.Fuel=0;c.FuelFulfilled=0;
        check(Simulation.FieldWeight(c,armor)<ready*.7,
            "Fuel shortages degrade a mobile column before it is chosen to lead an assault");
        check(plenty>game.ForcePlan(c).Arms.Single(x=>x.Kind=="armor").Goal,
            "A field army short of fuel plans fewer tank divisions");
        us.Reserves=12;
        var crisis=game.ForcePlan(us);
        check(crisis.Batch==0 && crisis.Target>crisis.Existing && crisis.ManpowerFloor>0,
            "A cabinet with a replacement crisis avoids draining the last reserves into training");
        us.Reserves=1200000;
        int total=us.Divisions;
        var next=game.ForcePlan(us);
        check(next.Batch>0 && game.Enlist(us,next.Kind,next.Batch,next.At).Ok &&
            game.ForcePlan(us).Existing==total+next.Batch &&
            game.ForcePlan(us).Arms.Single(g=>g.Kind==next.Kind).InTraining==next.Batch,
            "Training orders already placed are credited toward both role and army targets");
        game.Validate();
    }
}
