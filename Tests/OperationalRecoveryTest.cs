using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class OperationalRecoveryTest
{
    internal static void Run(Action<bool,string> check)
    {
        var game=new Simulation(827,"GER");
        game.S.InvasionAI=false;
        foreach(var nation in game.Active)
        {
            nation.Auto=false;nation.NextInitiative=90;nation.NextPlan=90;
        }
        var home=game.Player!;var enemy=game.C("POL");
        game.RemoveUnits(home,0,false);game.RemoveUnits(enemy,0,false);
        game.Declare(home,enemy,true);
        home.Auto=true;home.Posture="hold";
        int from=home.Capital;
        int depot=Map[from].Adjacent.First(i=>game.Controller(i)==home && !Map[i].IsHub &&
            Map[i].Adjacent.All(n=>game.Controller(n)==home));
        var guard=game.Raise(home,"infantry",5,from);
        guard.Order="hold";
        var column=game.Raise(home,"infantry",2,from);
        column.Theatre=enemy.Tag;column.Org=.05;column.Stocks=.2;
        column.Post=column.Front=depot;column.Duty="recover";column.Until=24;
        column.Route=[depot];
        Army Unit(Simulation sim)=>sim.Player!.Armies.Single(u=>u.Id==column.Id);
        var slow=Simulation.Deserialize(game.Serialize());
        Unit(slow).RestUntil=5;

        game.Advance(1);
        int eta=column.Arrive;int etaHours=column.ArrivesAt;
        check(column.At==from && column.To==depot && eta>game.D &&
            game.InspectSector(home,enemy.Tag).InTransit==column.Divisions,
            "A recovery assignment still has to cover the road to the rear");
        var resumed=Simulation.Deserialize(game.Serialize());
        game.AdvanceHours(etaHours-game.TotalHours);resumed.AdvanceHours(etaHours-resumed.TotalHours);
        slow.AdvanceHours(etaHours+144,s=>Unit(s).At==depot);
        int allowance=column.Until-game.D;
        check(column.At==depot && column.To==0 && column.Org<.25 &&
            Unit(slow).At==depot && slow.D>game.D && Unit(slow).Until-slow.D==allowance &&
            allowance is >=12 and <=24 && resumed.Serialize()==game.Serialize(),
            "The arrival day starts the recovery window even after a delay or a reload");

        var arrived=game.Serialize();
        var view=game.InspectRecovery(home,column);
        var staff=new Desk(game).Run($"unit {column.Id}");
        check(view is {Travelling:false,Recall:false,Review:12} && staff.Ok &&
            staff.Message.Contains("驻地休整") && staff.Message.Contains(Format(12)) &&
            game.Serialize()==arrived,"A rest report gives the next staff review without mutating the campaign");
        var freight=Simulation.Deserialize(arrived);
        Unit(freight).Issued=.65;Unit(freight).Stocks=.1;
        var low=freight.InspectRecovery(freight.Player!,Unit(freight));
        Unit(freight).Issued=.70;
        check(low is {Balance:<0} && freight.InspectRecovery(freight.Player!,Unit(freight)) is {Balance:>0},
            "A depleted column can rebuild its carriage only above its actual daily consumption");
        var other=Simulation.Deserialize(arrived);
        var owner=other.Player!;
        var privateUnit=Unit(other);
        other.Switch(enemy.Tag);
        check(other.InspectRecovery(owner,privateUnit)==null && other.InspectRecovery(other.Player!,privateUnit)==null &&
            !new Desk(other).Run($"unit {column.Id}").Ok,
            "The opposing staff cannot inspect a rest order or its projected supplies");

        var available=Simulation.Deserialize(arrived);
        var ready=Unit(available);
        ready.Org=.97;ready.Stocks=4;
        var manual=Simulation.Deserialize(game.Serialize());
        manual.Direct(manual.Player!,column.Id,"hold");
        var threatened=Simulation.Deserialize(game.Serialize());
        int close=Map[depot].Adjacent.First(i=>i!=from && !Map[i].IsHub);
        threatened.Reassign(threatened.C(enemy.Tag),[close],true);
        int review=12-game.D%12;
        game.Advance(review);available.Advance(review);manual.Advance(review);threatened.Advance(review);
        check(column.Duty=="recover" && column.At==depot && column.Until>=game.D &&
            column.Org<.49 && column.To==0,
            "An exhausted column stays at its depot at the next review");
        check(ready.Duty!="recover" && available.D<eta+allowance,
            "A formed column can be recalled before its full allowance expires");
        check(Unit(threatened).Duty!="recover",
            "A threatened depot is no longer a quiet rest area");
        check(Unit(manual).Order=="hold" && Unit(manual).Post==0 && Unit(manual).At==depot,
            "Replacing an assignment with a manual hold prevents a later staff recall");
        game.Validate();available.Validate();manual.Validate();threatened.Validate();
        ChooseDepot(check);
    }

    private static void ChooseDepot(Action<bool,string> check)
    {
        var game=new Simulation(827,"GER");
        game.S.InvasionAI=false;
        foreach(var nation in game.Active)
        {
            nation.Auto=false;nation.NextInitiative=90;nation.NextPlan=90;
        }
        var home=game.Player!;var enemy=game.C("POL");
        game.RemoveUnits(home,0,false);game.RemoveUnits(enemy,0,false);
        int capital=home.Capital;
        int post=Map[capital].Adjacent.First(i=>game.Controller(i)==home && !Map[i].IsHub &&
            Map[i].Adjacent.All(n=>game.Controller(n)==home));
        int danger=Map[post].Adjacent.First(i=>i!=capital && !Map[capital].Adjacent.Contains(i));
        int yard=Map[post].Adjacent.First(i=>i!=capital && i!=danger && !Map[danger].Adjacent.Contains(i));
        game.Reassign(enemy,[danger],true);game.Declare(home,enemy,true);
        home.Auto=true;home.Posture="hold";
        var garrison=game.Raise(home,"infantry",5,capital);
        garrison.Duty="guard";garrison.Post=capital;garrison.Theatre=enemy.Tag;garrison.Until=99;
        var sentry=game.Raise(home,"infantry",3,post);
        sentry.Order="hold";
        var column=game.Raise(home,"infantry",2,post);
        column.Org=.05;column.Stocks=0;column.Leader=0;
        var initial=game.Serialize();
        Army Unit(Simulation sim)=>sim.Player!.Armies.Single(u=>u.Id==column.Id);
        var alone=Simulation.Deserialize(initial);
        alone.RemoveUnits(alone.Player!,sentry.Id,false);
        alone.Advance(4);
        check(Unit(alone).At==post && Unit(alone).Route.Count==0 && Unit(alone).Duty!="recover",
            "The staff cannot rotate out the only column left on the line");

        // Two otherwise identical deployments choose between a damaged
        // yard and a working railway. Only the traffic conditions change.
        foreach(int healthy in new[]{capital,yard})
        {
            var sim=Simulation.Deserialize(initial);
            foreach(int i in Map[post].Adjacent.Where(i=>sim.Controller(i)==sim.Player))
            {
                sim.EditSite("rail",i,i==healthy?5:0);
                sim.EditSite("damage",i,i==healthy?0:100);
            }
            sim.Advance(4);
            var tired=Unit(sim);
            check(tired.At==post && tired.Duty=="recover" && tired.Post==healthy &&
                tired.Route.SequenceEqual([healthy]) && sim.InspectRecovery(sim.Player!,tired) is {Travelling:true},
                "The working approach determines the rest station at "+sim.At(healthy));
            sim.Advance(12);
            var guard=sim.Player!.Armies.Single(u=>u.Id==sentry.Id);
            check(tired.At==healthy && tired.Org<.49 && tired.Stocks>1 && guard.At==post &&
                guard.Order=="hold" && guard.Route.Count==0,
                "A recovering column receives real freight while its manual sentry holds the line");
            sim.Validate();
        }
    }
}
