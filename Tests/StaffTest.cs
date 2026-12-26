using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class StaffTest
{
    public static void Run(Action<bool,string> check)
    {
        var founding=new Simulation(94,"GER");
        var desk=new Desk(founding);
        var command=founding.Player!;
        var initial=command.Armies.Select(u=>u.Leader).ToHashSet();
        var old=founding.Serialize();
        check(!desk.Run("formarmy all").Ok && !desk.Run("formarmy 1,999999").Ok &&
            old==founding.Serialize(),"An invalid roster or excessive size does not evict an existing commander");
        check(desk.Run("offensive 1,2 华沙").Ok && desk.Run("operation 1 dawn").Ok,
            "Prepare a departing formation before appointing its commander");
        founding.AdvanceHours(1);
        var columns=command.Armies.Where(u=>u.Id is 1 or 2).ToArray();
        var plan=founding.S.FieldPlans.Single();
        var expected=founding.VacantCommand(command,columns);
        var priorOrders=columns.Select(u=>(u.At,u.Route.Count,u.To,u.ArrivesAt,u.Men,u.Carried,u.FieldPlan)).ToArray();
        check(desk.Run("formarmy 1,2").Data is Officer next && next==expected && !initial.Contains(next.Id) &&
            columns.All(u=>u.Leader==next.Id) && Simulation.Assigned(command,next.Id)==columns.Sum(u=>u.Divisions) &&
            columns.Select(u=>(u.At,u.Route.Count,u.To,u.ArrivesAt,u.Men,u.Carried,u.FieldPlan)).SequenceEqual(priorOrders) &&
            plan.ExecuteAt>0 && plan.Running,
            "The new officer takes exactly the selected troops and keeps their marching, supply and plan clocks");
        expected!.Until=founding.D+1;
        var locked=founding.Serialize();
        check(!desk.Run("formarmy 1").Ok && locked==founding.Serialize(),"A quick appointment cannot bypass a running directive");
        expected.Until=0;founding.Validate();

        // The remote exhausted group is eligible for assignment but already
        // sitting on a working depot. Its commander should let it recover.
        var game=new Simulation(184,"POL");
        var side=game.C("GER");var rival=game.Player!;
        game.RemoveUnits(side,0,false);
        game.Declare(side,rival,true);
        foreach(var c in game.Active){c.NextInitiative=90;c.NextPlan=90;}
        foreach(var u in rival.Armies)u.Order="hold";
        var rear=game.Raise(side,"infantry",2,Find("科隆"));
        rear.Org=.095;rear.LastMoved=0;
        var fresh=game.Raise(side,"infantry",3,side.Capital);
        fresh.Org=.90;
        var capital=game.Raise(side,"infantry",5,side.Capital);
        capital.Order="hold";capital.Org=1;
        var manual=game.Raise(side,"infantry",2,Find("汉堡"));
        manual.Org=.16;manual.Order="hold";
        game.Advance(4);
        check(rear.Duty=="recover" && rear.Post==rear.At && rear.To==0 && rear.Route.Count==0,
            "A tired column with supplies receives a rest assignment before another long march");
        check(fresh.Duty!="recover" && fresh.Theatre!="" && (fresh.Route.Count>0 || fresh.Post!=0) &&
            manual.Duty=="" && manual.Order=="hold","The staff assigns fresh forces and respects manual holds");
        var snapshot=Simulation.Deserialize(game.Serialize());
        var start=rear.Org;
        game.Advance(9);snapshot.Advance(9);
        check(rear.Org>start+.12 && rear.At==Find("科隆") && snapshot.Serialize()==game.Serialize(),
            "A rested formation recovers in place and still has the same orders after loading");
        game.Advance(20);
        check(rear.Org>.42 && rear.Duty!="recover" && (rear.To>0 || rear.At!=Find("科隆") || rear.Route.Count>0),
            "Reconstituted troops become available to the staff again");

        var deployed=Simulation.Practice("assault",419);
        var nation=deployed.Player!;var mission=deployed.S.Exercise!;
        nation.Auto=true;nation.Posture="hold";nation.Supply=1;
        var line=nation.Armies.Single(a=>a.Id==mission.Lead);
        line.Order="auto";line.Theatre=mission.Enemy;
        var supporting=nation.Armies.Single(a=>a.Id==mission.Support);
        supporting.Order="auto";supporting.Theatre=mission.Enemy;
        var reserveUnit=nation.Armies.Single(a=>a.Id==mission.Reserve);
        reserveUnit.Theatre=mission.Enemy;
        var before=deployed.Serialize();
        var status=deployed.InspectSector(nation,mission.Enemy);
        check(status.OnLine>=5 && status.Fit==5 && status.Assessment.Contains("局部") &&
            status.StartingFields.Contains(line.At) && status.StartingFields.Contains(supporting.At) &&
            new Desk(deployed).Run("fronts CHI").Ok && deployed.Serialize()==before,
            "Staff inspection counts the fit divisions actually at the front and never orders an attack");
        line.Org=.12;supporting.Stocks=0;supporting.Issued=.22;
        var depleted=deployed.InspectSector(nation,mission.Enemy);
        check(depleted.Fit==0 && depleted.Fatigued==line.Divisions && depleted.StartingFields.Length==0,
            "Weak or unsupplied columns and manual holds cannot authorize a local offensive");
        var drill=Simulation.Practice("assault",184);
        var chi=drill.Player!;var ex=drill.S.Exercise!;
        var main=chi.Armies.First(a=>a.Id==ex.Lead);
        var support=chi.Armies.First(a=>a.Id==ex.Reserve);
        int baseTile=main.At;
        drill.MoveNow(chi,support,baseTile);support.Order="auto";support.Theatre=ex.Enemy;
        chi.Decisions.Add("delegate");
        drill.C(ex.Enemy).Armies.ForEach(u=>u.Org=.01);
        drill.Direct(chi,main.Id,"attack",ex.Goal);
        drill.Advance(1);
        var contact=drill.S.Battles.Single(e=>e.To==ex.Goal);
        check(contact.Troops.Any(u=>u.Unit==support.Id && u.Role=="support"),
            "A nearby automatic formation can support an attack from the same origin");
        drill.Advance(5);
        check(main.At==ex.Goal && support.At==baseTile,
            "The advancing column leaves an actual screening force behind instead of moving the whole stack");
    }
}
