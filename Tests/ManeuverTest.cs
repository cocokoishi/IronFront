using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class ManeuverTest
{
    private static Simulation Border()
    {
        var g=new Simulation(127);
        var side=g.C("GER");var foe=g.C("POL");
        foreach(var c in g.Active)c.Auto=false;
        g.S.InvasionAI=false;
        g.S.Day=Day("1936-07-01");
        while(g.D%4!=1 || g.Weather(2117) is "泥泞" or "严寒" || g.Weather(2203) is "泥泞" or "严寒")
            g.S.Day++;
        g.RemoveUnits(side,0,false);g.RemoveUnits(foe,0,false);
        g.Declare(side,foe,true);
        side.Auto=true;side.Readiness=side.Supply=side.Training=side.FuelFulfilled=1;
        side.Fuel=5000;side.NextPlan=side.NextInitiative=g.D+30;
        return g;
    }

    private static Army Place(Simulation g,string tag,int at,string kind,int count,bool automatic=false)
    {
        var side=g.C(tag);
        if(!g.Spawn(side,kind,at,count).Ok)throw new InvalidOperationException("Invalid station in manoeuvre test");
        var u=side.Armies[^1];
        u.Theatre=tag=="GER"?"POL":"GER";u.Front=at;
        if(automatic)u.Order="auto";
        u.Org=u.Strength=u.Supply=u.Issued=1;u.Magazine=u.DailyRounds*4;u.Stocks=4;
        return u;
    }

    private static void Dawn(Simulation g)=>g.AdvanceHours(g.ToDawn(g.C("POL").Capital));

    public static void Run(Action<bool,string> check)
    {
        // One occupied salient, two separated crossings, and a third
        // exit which the observer may or may not already control.
        var g=Border();var side=g.C("GER");var foe=g.C("POL");
        var left=Place(g,"GER",2069,"motor",3,true);
        var right=Place(g,"GER",2248,"armor",3,true);
        Place(g,"GER",2069,"infantry",2);
        Place(g,"GER",2248,"infantry",2);
        Place(g,"POL",2116,"infantry",2);
        var open=g.Fork();
        if(!g.Reassign(side,[2159],false).Ok)throw new InvalidOperationException("Missing rear exit");
        var veto=g.Fork();veto.Direct(veto.C("GER"),right.Id,"hold");
        var other=g.Fork();other.Switch("GER");
        var guarded=g.Fork();Place(guarded,"POL",2117,"infantry",3);
        var hidden=g.Fork();
        var distant=Place(hidden,"POL",hidden.C("POL").Capital,"infantry",9);
        var replay=Simulation.Deserialize(g.Serialize());
        foreach(var sample in new[]{g,open,veto,other,guarded,hidden,replay})Dawn(sample);

        bool Pair(Simulation s)=>s.S.Battles.Any(e=>e.Lead==left.Id && e.To==2117) &&
            s.S.Battles.Any(e=>e.Lead==right.Id && e.To==2203);
        check(Pair(g) && g.S.Battles.Where(e=>e.Attacker=="GER").All(e=>e.BeganAt==g.TotalHours &&
            e.AssignedSupport is {Length:0}) && g.Controller(2117)==foe && g.Controller(2203)==foe,
            "Two independent columns start coordinated approaches behind the defenders before either road changes hands");
        check(!Pair(open) && !Pair(veto) && !Pair(guarded) && other.S.Battles.All(e=>e.Attacker!="GER") &&
            veto.S.Battles.All(e=>e.Lead!=right.Id) && guarded.S.Battles.All(e=>e.To!=2117),
            "Another escape road, occupied crossing, hold order or player control rules out the encirclement");
        check(!hidden.InSight(hidden.C("GER"),hidden.C("POL"),distant.At) && Pair(hidden) &&
            g.Serialize()==replay.Serialize(),"Unobserved reserves cannot change the pincer and the saved orders replay");
        g.AdvanceHours(28);
        check(g.Controller(2117)==side && g.Controller(2203)==side && g.Controller(2116)==foe &&
            g.Pockets(foe).Any(p=>p.At==2116 && p.Isolated) && side.Divisions==10 && foe.Divisions==2,
            "Only actual occupation of the two exits isolates the defenders without destroying them");
        g.Validate();

        Relief(check);
        ChangeAxis(check);
        Counterstroke(check);
    }

    private static void Relief(Action<bool,string> check)
    {
        var g=Border();var side=g.C("GER");
        var point=Place(g,"GER",2069,"motor",2,true);
        Place(g,"GER",side.Capital,"armor",4,true);
        var foot=Place(g,"GER",2025,"infantry",2,true);
        Place(g,"POL",2116,"infantry",2);
        var held=g.Fork();held.Direct(held.C("GER"),foot.Id,"hold");
        Dawn(g);Dawn(held);
        check(foot.At==2025 && foot.To==point.At && foot.Duty=="relief" && point.Duty=="screen" &&
            g.S.Battles.All(e=>e.Lead!=point.Id) && held.C("GER").Armies.Single(u=>u.Id==foot.Id).To==0,
            "The point waits for actual infantry and the staff cannot commandeer a held reserve");
        int eta=foot.ArrivesAt;
        var replay=Simulation.Deserialize(g.Serialize());
        g.AdvanceHours(eta-g.TotalHours-1);
        check(foot.At!=point.At && point.Duty=="screen","An approaching relief column does not count as a guard");
        g.AdvanceHours(1);replay.AdvanceHours(eta-replay.TotalHours);
        check(foot.At==point.At && point.Duty=="" && foot.Post==point.At && g.Serialize()==replay.Serialize(),
            "Handover on arrival releases the mobile group while preserving command through a save");
        g.Validate();
    }

    private static void Counterstroke(Action<bool,string> check)
    {
        var g=Border();var side=g.C("GER");var foe=g.C("POL");
        const int tip=2116,road=2158,objective=2159;
        if(!g.Reassign(foe,[2068,2069,2115],false).Ok || !g.Reassign(side,[tip],false).Ok)
            throw new InvalidOperationException("Invalid salient");
        var point=Place(g,"GER",tip,"motor",3,true);
        Place(g,"GER",road,"infantry",2);
        var threat=Place(g,"POL",2203,"infantry",4);
        var plan=g.Conflict(side.Tag,foe.Tag)!.For(side.Tag);
        plan.NextSignal=g.TotalHours+2;
        var order=new AxisOrder{From=tip,To=objective,Lead=point.Id,Start=plan.NextSignal};
        plan.Fronts.Add(new ArmyFront{Drawn=g.TotalHours,Line=[tip],Units=[point.Id],Anchor=tip,
            Goal=objective,Orders=[order],Task="突击",Ready=3,Strength=3});
        var quiet=g.Fork();
        if(!g.Direct(foe,threat.Id,"attack",road).Ok)throw new InvalidOperationException("No enemy counterstroke");
        g.AdvanceHours(2);quiet.AdvanceHours(2);
        check(quiet.S.Battles.Any(e=>e.Lead==point.Id && e.To==objective) &&
            g.S.Battles.Any(e=>e.To==road) && order.State=="cancel" &&
            g.S.Battles.All(e=>e.Lead!=point.Id) && point.At==tip && point.To==road && point.Duty=="relief",
            "A counterstroke at the only exit before H-hour brings the column back along the road");
        quiet.Validate();g.Validate();
    }

    private static void ChangeAxis(Action<bool,string> check)
    {
        var g=Border();var side=g.C("GER");
        var point=Place(g,"GER",2068,"motor",3,true);
        Place(g,"GER",side.Capital,"armor",3,true);
        Place(g,"GER",2069,"infantry",2);
        Place(g,"POL",2116,"infantry",4);
        var uncovered=g.Fork();
        Place(g,"GER",2068,"infantry",2);
        Dawn(g);Dawn(uncovered);
        check(point.At==2068 && point.To==2069 && g.Controller(point.To)==side &&
            point.ArrivesAt>g.TotalHours && uncovered.C("GER").Armies.Single(u=>u.Id==point.Id).To==0,
            "A screened motor column may change axis by road while a lone defender keeps its position");
        g.Validate();uncovered.Validate();
    }
}
