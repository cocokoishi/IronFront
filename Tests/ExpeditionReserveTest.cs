using IronFront.Core;
using static IronFront.Core.Catalog;
using static IronFront.Core.Simulation;

internal static class ExpeditionReserveTest
{
    private static Simulation Quiet(int seed)
    {
        var game=new Simulation(seed);
        foreach(var side in game.Active)side.Auto=false;
        return game;
    }

    private static void Require(Result result)
    {
        if(!result.Ok)throw new InvalidOperationException(result.Message);
    }

    private static (Simulation Game,Army Group,InvasionLanding Orders) Staged(int source,int force,int home,int abroad=0)
    {
        var game=Quiet(883);var side=game.C("ENG");var target=game.C("NOR");
        Require(game.RemoveUnits(side,0,false));
        Require(game.Spawn(side,"marines",source,force));
        if(home>0)Require(game.Spawn(side,"infantry",side.Capital,home));
        if(abroad>0)Require(game.Spawn(side,"infantry",Find("直布罗陀"),abroad));
        var group=side.Armies[0];group.Order="auto";group.Theatre=target.Tag;
        Require(game.Declare(side,target,true));
        side.Auto=true;side.Fuel=25000;side.Ships=300;side.Convoys=470;side.SeaMission="supremacy";
        side.Technologies.Add("landing");target.Ships=0;
        var plan=game.Conflict(side.Tag,target.Tag)!.Crossing(side.Tag);
        plan.To=side.Priority=Find("卑尔根");plan.From=source;plan.Required=plan.Preparation=180;
        plan.Review=game.D+90;
        return (game,group,plan);
    }

    private static void Garrison(Action<bool,string> check)
    {
        int quay=Find("贝尔法斯特");
        var (game,unit,orders)=Staged(quay,5,8);
        var side=game.C("ENG");
        int strength=side.Divisions;
        game.Advance(4);
        var wave=side.Armies.Find(u=>u.Id==orders.Unit);
        check(wave is {Divisions:3} && wave!=unit && unit.Divisions==2 && unit.At==quay &&
            side.Divisions==strength && side.Armies[1].Order=="hold",
            $"A rear port lends a real detachment while retaining a garrison. Wave {orders.Unit}, source {unit.Divisions}, {orders.Status}");
        game.Validate();
        var thin=Staged(quay,2,8);
        thin.Game.Advance(4);
        check(thin.Orders.Unit==0 && thin.Group.At==quay && thin.Group.Divisions==2,
            "A port with only two defending divisions cannot be stripped");
        var home=Staged(Find("多佛"),8,0,18);
        home.Game.Advance(4);
        check(home.Orders.Unit==0 && home.Group.Divisions==8 && home.Group.To==0,
            "A direct assault also respects the standing home reserve");
        var britain=home.Game.C("ENG");
        Require(home.Game.Spawn(britain,"infantry",britain.Capital,4));
        home.Game.Advance(4);
        check(home.Group.Divisions==5 && home.Orders.Unit>0 &&
            britain.Armies.Single(u=>u.Id==home.Orders.Unit).Divisions==3,
            "Fresh reinforcements only release the surplus above the new reserve floor");
        home.Game.Validate();
    }

    private static void FuelDuty(Action<bool,string> check)
    {
        var game=Quiet(884);var side=game.C("ITA");
        side.Auto=true;side.Fuel=0;side.SeaMission="raid";
        double full=FuelUse(side).Fleet;
        game.Advance(12);
        check(side.SeaMission=="reserve" && FuelUse(side).Fleet<full*.4,
            "A fuel-starved navy stops raiding an opponent with no coast");
        var manual=Simulation.Deserialize(game.Serialize());var admiral=manual.C(side.Tag);
        Require(manual.SetNavalTask(admiral,"reserve",0));
        Require(manual.Declare(admiral,manual.C("GRE"),true));
        manual.Advance(12);
        check(admiral.SeaMission=="reserve","A manual fleet reserve is not an automatic fuel pause");
        Require(game.Declare(side,game.C("GRE"),true));
        game.Advance(12);
        check(side.SeaMission!="reserve","A new coastal adversary causes the automatic reserve to return to sea");
        game.Validate();
    }

    private static void FuelImports(Action<bool,string> check)
    {
        var game=Quiet(885);var side=game.C("ITA");
        side.Fuel=0;side.Ships=335;
        Require(game.Buy(side,game.C("ROM"),"oil",18));
        Require(game.Buy(side,game.C("IRQ"),"oil",24));
        Require(game.SetNavalTask(side,"escort",0,Oceans.Harbor[Find("那不勒斯")]));
        game.Advance(52);
        var old=game.S.Agreements.Where(r=>r.Kind=="trade" && r.Goods=="oil" && r.A==side.Tag).ToArray();
        check(old.Length==2 && old.All(r=>r.Freight is { Constraint:"铁路拥堵" }) &&
            old[0].Freight!.At==old[1].Freight!.At && old.Sum(r=>r.Average)<20,
            "Two nominal oil suppliers share one constrained border crossing");
        double initial=old.Sum(d=>d.Delivered);
        side.Auto=true;
        int days=52-(game.D+Shift(side.Tag))%52;
        game.Advance(days);
        var newDeal=game.S.Agreements.FirstOrDefault(r=>r.Kind=="trade" && r.Goods=="oil" &&
            r.A==side.Tag && !old.Contains(r));
        check(newDeal!=null && old.All(r=>r.Amount>=r.Shipped) && old.Sum(r=>r.Amount)<42 &&
            side.TradeSlots<=ContractSlots(side),
            "A capacity shortage can free redundant reservations without rewriting paid invoices");
        game.Validate();
        game.Advance(1);
        check(newDeal!.Delivered>0 && newDeal.Freight!.At!=old[0].Freight!.At &&
            newDeal.Delivered+old.Sum(d=>d.Delivered)>initial+4,
            "The alternate supplier actually arrives through an independent route");
        game.Validate();
    }

    private static void CompetingObjective(Action<bool,string> check)
    {
        var game=Quiet(886);var side=game.C("JAP");
        side.Auto=true;side.Fuel=23000;side.Embargoed=true;side.Ships=230;side.Convoys=410;
        var second=Interests.Single(g=>g.Actor==side.Tag && g.Target=="MAL");
        Require(game.Declare(side,game.C("INS"),true));
        var blocked=game.Evaluate(side,second);
        check(blocked.Value==0 && blocked.Reason.Contains("登陆部队"),
            "An unresolved expedition cannot pledge the same forces to a second overseas dispute");
        var first=game.Conflict(side.Tag,"INS")!;
        first.Occupied=1;
        check(!game.Evaluate(side,second).Reason.Contains("登陆部队"),
            "An established foothold releases the political commitment when no landing is under way");
    }

    public static void Run(Action<bool,string> check)
    {
        Garrison(check);FuelDuty(check);FuelImports(check);CompetingObjective(check);
    }
}
