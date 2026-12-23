using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class LineRotationTest
{
    private static void Require(Result result)
    {
        if(!result.Ok)throw new InvalidOperationException(result.Message);
    }

    private static (Simulation World,int Post,int Target) Front()
    {
        var world=new Simulation(1098);
        world.S.InvasionAI=false;
        foreach(var nation in world.Active)
        {
            nation.Auto=false;nation.NextInitiative=180;nation.NextPlan=180;
        }
        var side=world.C("GER");var foe=world.C("POL");
        Require(world.RemoveUnits(side,0,false));
        Require(world.RemoveUnits(foe,0,false));
        world.Raise(foe,"infantry",8,foe.Capital).Order="hold";
        int capital=side.Capital;
        int post=Map[capital].Adjacent.First(i=>world.Controller(i)==side && !Map[i].IsHub &&
            !Map[i].Port && world.R(i).Fort<3 && Map[i].Adjacent.All(n=>world.Controller(n)==side));
        int target=Map[post].Adjacent.First(i=>i!=capital && !Map[capital].Adjacent.Contains(i));
        Require(world.Reassign(foe,[target],false));
        Require(world.Declare(side,foe,true));
        world.Advance(59);
        side.Auto=true;side.Readiness=.9;side.Posture="balanced";side.Priority=0;
        return(world,post,target);
    }

    private static Army Station(Simulation world,int count)
    {
        var side=world.C("GER");
        var sentry=world.Raise(side,"infantry",count,side.Capital);
        sentry.Duty="guard";sentry.Post=side.Capital;sentry.Theatre="POL";sentry.Until=140;
        sentry.Org=.92;sentry.Magazine=3.8;sentry.Stocks=5;
        return sentry;
    }

    private static void Screen(Action<bool,string> check)
    {
        var (world,post,target)=Front();var side=world.C("GER");
        side.Posture="hold";side.Guns=side.Trucks=side.Fuel=0;
        Station(world,5);
        var unit=world.Raise(side,"infantry",3,post);
        unit.Theatre="POL";unit.Org=.05;unit.Stocks=0;unit.Leader=0;unit.Magazine=1.7;
        world.EditSite("rail",post,0);
        world.EditSite("damage",post,100);
        world.R(post).Resistance=80;
        int other=Map[post].Adjacent.First(i=>i!=side.Capital && i!=target);
        var manual=Simulation.Deserialize(world.Serialize());
        Require(manual.Direct(manual.C("GER"),unit.Id,"hold"));
        var exposed=Simulation.Deserialize(world.Serialize());
        Require(exposed.Reassign(exposed.C("POL"),[other],false));
        var healthy=Simulation.Deserialize(world.Serialize());
        var fit=healthy.C("GER").Armies.Single(u=>u.Id==unit.Id);
        fit.Org=.92;fit.Stocks=5;
        world.Advance(1);manual.Advance(1);exposed.Advance(1);healthy.Advance(1);
        var resting=side.Armies.FirstOrDefault(u=>u.Duty=="recover");
        check(resting!=null && resting.At==post && resting.To==0 && resting.Route.LastOrDefault()==side.Capital &&
            unit.At==post && unit.Divisions==2 && unit.Route.Count==0 && side.Divisions==8 &&
            Math.Abs(resting.Magazine-unit.Magazine)<1e-9,
            $"An isolated screen can rest a detachment without removing its last defenders. Supply {unit.Supply:F2}, detachments {side.Armies.Count}.");
        check(!manual.C("GER").Armies.Any(u=>u.Duty=="recover") &&
            !exposed.C("GER").Armies.Any(u=>u.Duty=="recover") &&
            manual.C("GER").Armies.Single(u=>u.Id==unit.Id).Order=="hold",
            "A direct hold order or a second enemy approach keeps the full screen in place");
        check(fit.Divisions==3 && !healthy.C("GER").Armies.Any(u=>u.Duty=="recover"),
            "A supplied column can keep its post despite a damaged railway");
        var resume=Simulation.Deserialize(world.Serialize());
        int before=world.D;
        world.Advance(20,_=>resting!.At==side.Capital);
        resume.Advance(world.D-before);
        check(world.D>before+1 && resting!.At==side.Capital && unit.At==post &&
            resting.Org<.3 && world.Serialize()==resume.Serialize(),
            "Rotation consumes march time and continues deterministically through a save");
        world.Validate();manual.Validate();exposed.Validate();healthy.Validate();
    }

    private static void Surplus(Action<bool,string> check)
    {
        var (world,post,target)=Front();
        var side=world.C("GER");var shelter=Station(world,7);
        var neighbor=world.Raise(side,"infantry",2,post);
        neighbor.Theatre="POL";neighbor.Org=.95;neighbor.Magazine=4;neighbor.Stocks=5;
        var minimum=Simulation.Deserialize(world.Serialize());
        minimum.C("GER").Armies.Single(u=>u.Id==shelter.Id).Divisions=5;
        var commander=Simulation.Deserialize(world.Serialize());
        Require(commander.Direct(commander.C("GER"),shelter.Id,"hold"));
        foreach(string role in new[]{"bunker","mission"})
        {
            var protectedPost=Simulation.Deserialize(world.Serialize());
            var keeper=protectedPost.C("GER").Armies.Single(u=>u.Id==shelter.Id);
            keeper.Duty=role;
            protectedPost.Advance(1);
            check(keeper.Divisions==7 && keeper.Duty==role && keeper.Route.Count==0,
                $"The reserve detail cannot borrow divisions posted to a {role}");
            protectedPost.Validate();
        }
        var human=Simulation.Deserialize(world.Serialize());
        human.Switch(side.Tag);human.Player!.Auto=true;
        human.Advance(1);
        check(!human.Player.Armies.Any(u=>u.Duty=="relief") &&
            human.Player.Armies.Single(u=>u.Id==shelter.Id).Divisions==7,
            "Local staff automation does not break up a player garrison");
        world.Advance(1);minimum.Advance(1);commander.Advance(1);
        var column=side.Armies.FirstOrDefault(u=>u.Duty=="relief");
        check(column!=null && column.At==side.Capital && Map[target].Adjacent.Contains(column.Post) &&
            column.Post!=post && column.Route.LastOrDefault()==column.Post &&
            shelter.Divisions==5 && side.Divisions==9,
            $"A stalled domestic front can cover a vacant flank from the excess garrison. Garrison {shelter.Divisions}, supply {shelter.Supply:F2}.");
        check(!minimum.C("GER").Armies.Any(u=>u.Duty=="relief") &&
            !commander.C("GER").Armies.Any(u=>u.Duty=="relief") &&
            commander.C("GER").Armies.Single(u=>u.Id==shelter.Id).Order=="hold",
            "The staff respects a city's minimum garrison and the commander's orders");
        world.Validate();minimum.Validate();commander.Validate();
    }

    private static void Counterattack(Action<bool,string> check)
    {
        // A mountain flank outside both lead columns' sight has no
        // observation post until the nearby side valley is occupied.
        var world=new Simulation(1099);
        foreach(var c in world.Active)c.Auto=false;
        var side=world.C("PRU");var enemy=world.C("COL");
        Require(world.RemoveUnits(side,0,false));Require(world.RemoveUnits(enemy,0,false));
        world.Raise(enemy,"infantry",56,enemy.Capital).Order="hold";
        int target=Find("利马·东北"),hidden=Find("普兰尔帕·南2");
        int[] approaches=[Find("利马·北3"),Find("利马·东")];
        int[] openings=Map[target].Adjacent.Except(approaches).ToArray();
        var occupied=Map[hidden].Adjacent.Concat(openings).Append(target).Distinct().ToArray();
        Require(world.Reassign(enemy,occupied,false));
        Require(world.Declare(side,enemy,true));
        side.Auto=true;side.Readiness=.9;side.Posture="balanced";
        side.NextPlan=side.NextInitiative=90;
        foreach(int post in occupied)
            if(post!=target)world.S.Timers[$"rest/{side.Tag}/{post}"]=world.D;
        foreach(int flank in approaches)
        {
            var group=world.Raise(side,"infantry",2,flank);
            group.Theatre=enemy.Tag;group.Org=.95;group.Magazine=4;group.Stocks=4;
        }
        var blind=Simulation.Deserialize(world.Serialize());
        int lookout=occupied.First(i=>i!=target && !openings.Contains(i));
        Require(world.Reassign(side,[lookout],false));
        check(!blind.InSight(blind.C(side.Tag),blind.C(enemy.Tag),hidden) && world.InSight(side,enemy,hidden),
            "A field post can observe a neighbouring approach hidden from both attacking columns");
        bool Trying(Simulation s)=>s.Controller(target).Tag==side.Tag ||
            s.S.Battles.Concat(s.S.BattleReports).Any(b=>b.To==target && b.Attacker==side.Tag && b.Begin==s.D);
        var opposed=Simulation.Deserialize(world.Serialize());
        opposed.Raise(opposed.C(enemy.Tag),"infantry",10,hidden).Order="hold";
        var shortOfAmmo=Simulation.Deserialize(world.Serialize());
        var store=shortOfAmmo.C(side.Tag).Ordnance;
        store.Automatic=false;store.Stock=0;store.Share=0;
        foreach(var u in shortOfAmmo.C(side.Tag).Armies)u.Magazine=0;
        var wing=Simulation.Deserialize(world.Serialize());
        var support=wing.C(side.Tag).Armies.Single(u=>u.At==approaches[0]);
        Require(wing.Direct(wing.C(side.Tag),support.Id,"hold"));
        foreach(var scenario in new[]{world,blind,opposed,shortOfAmmo,wing})scenario.Advance(4);
        check(Trying(world) && !Trying(opposed) && !Trying(blind),
            $"Two supplied directions may retake a salient with clear approaches. Clear {Trying(world)}, hidden {Trying(blind)}, opposed {Trying(opposed)}.");
        check(!Trying(shortOfAmmo) && !Trying(wing),
            "The flanking column needs ammunition and permission to support the assault");
        world.Validate();blind.Validate();opposed.Validate();shortOfAmmo.Validate();wing.Validate();
    }

    public static void Run(Action<bool,string> check)
    {
        Screen(check);
        Surplus(check);
        Counterattack(check);
    }
}
