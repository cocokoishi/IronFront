using IronFront.Core;
using static IronFront.Core.Catalog;
using static IronFront.Core.Simulation;

internal static class ConvoyWithdrawalTest
{
    private static void Require(Result result)
    {
        if(!result.Ok)throw new InvalidOperationException(result.Message);
    }

    private static Simulation CutOff(string tag="ENG",string rival="NOR",string quay="卑尔根")
    {
        var game=new Simulation(896);
        foreach(var nation in game.Active)nation.Auto=false;
        var side=game.C(tag);var foe=game.C(rival);
        int entry=Find(quay);
        Require(game.RemoveUnits(side,0,false));
        Require(game.RemoveUnits(foe,0,false));
        Require(game.Spawn(foe,"infantry",foe.Capital,12));
        Require(game.Spawn(side,"infantry",side.Capital,14));
        Require(game.Declare(side,foe,true));
        var coast=Origins[foe.Tag].Where(i=>!Map[i].IsHub && !Map[entry].Adjacent.Contains(i))
            .OrderBy(i=>Distance(entry,i)).Take(13).ToArray();
        var beach=Map[entry].Adjacent.Where(i=>game.Controller(i)==foe).Append(entry).ToArray();
        Require(game.Reassign(side,[..coast,..beach],false));
        Require(game.Spawn(side,"infantry",entry,9));
        game.Advance(8);
        Require(game.Reassign(foe,coast,false));
        game.Advance(5);
        var rear=side.Armies.Single(u=>u.At==entry);
        rear.Order="auto";rear.Theatre=foe.Tag;rear.Org=.8;
        side.Auto=true;side.Fuel=18000;side.Convoys=400;side.SeaAccess=.29;side.Blockade=.71;
        side.NextPlan=game.D+60;
        foreach(var enemy in side.Rivals)game.C(enemy).Ships=0;
        return game;
    }

    private static void Transit(Action<bool,string> check)
    {
        var closed=CutOff("GER","FRA","敦刻尔克");
        var opened=Simulation.Deserialize(closed.Serialize());
        int shore=Find("敦刻尔克");
        var army=opened.C("GER");
        var host=opened.C("BEL");
        host.Trust[army.Tag]=95;
        Require(opened.Access(army,host));
        int openSteps=opened.Route(army,shore,army.Capital,false,false).Count;
        int closedSteps=closed.Route(closed.C("GER"),shore,army.Capital,false,false).Count;
        closed.Advance(1);opened.Advance(1);
        check(openSteps>0 && closedSteps==0 && !opened.TroopPassages(army).Any() &&
            closed.TroopPassages(closed.C("GER")).Any(p=>p.From==shore),
            $"An overland corridor through a neutral power keeps the army off the ships. Routes {openSteps}/{closedSteps}.");
        closed.Validate();opened.Validate();
    }

    public static void Run(Action<bool,string> check)
    {
        var game=CutOff();var side=game.C("ENG");var enemy=game.C("NOR");
        int entry=Find("卑尔根");
        var war=game.Conflict(side.Tag,enemy.Tag)!;
        check(war.HighWater>war.Occupied+6 && game.D%14==13,
            "The staff has recorded a territorial reversal before the next review");
        string state=game.Serialize();
        var cheap=Simulation.Deserialize(state);var navy=cheap.C("ENG");
        navy.SeaAccess=1;navy.Blockade=0;
        cheap.Advance(1);
        check(navy.Armies.Count==2 && !cheap.TroopPassages(navy).Any(),
            "A secure sea route permits the same expedition to keep its full force");
        var quiet=Simulation.Deserialize(state);var garrison=quiet.C("ENG");
        garrison.Auto=false;
        quiet.Advance(84);
        garrison.Auto=true;garrison.NextPlan=quiet.D+60;
        garrison.Fuel=18000;garrison.Convoys=400;garrison.SeaAccess=.29;garrison.Blockade=.71;
        quiet.Advance(1);
        check(quiet.Conflict("ENG","NOR") is { } quietWar && quiet.D-quietWar.LastBattle>63 &&
            garrison.Armies.Count==2 && !quiet.TroopPassages(garrison).Any(),
            "An old reversal cannot order a new evacuation from a stable coast");
        var noShips=Simulation.Deserialize(state);
        var empty=noShips.C("ENG");empty.Convoys=0;empty.Yards=0;
        noShips.Advance(1);
        check(empty.Armies.Count==2 && !noShips.TroopPassages(empty).Any(),
            "A stranded command cannot invent a transport fleet");
        var hold=Simulation.Deserialize(state);var commander=hold.C("ENG");
        Require(hold.Direct(commander,commander.Armies.Single(u=>u.At==entry).Id,"hold"));
        hold.Advance(1);
        check(commander.Armies.Count==2 && commander.Armies.Single(u=>u.At==entry).Order=="hold",
            "A direct port defence order takes priority over staff advice");
        var stale=Simulation.Deserialize(state);var automatic=stale.C("ENG");
        int source=Find("多佛");
        Require(stale.Spawn(automatic,"infantry",source,2));
        var column=automatic.Armies[^1];
        column.Order="auto";column.Route=[entry];column.Theatre=enemy.Tag;
        var explicitOrder=Simulation.Deserialize(stale.Serialize());
        var manual=explicitOrder.C("ENG").Armies[^1];
        manual.Order="move";manual.Objective=entry;
        stale.Advance(1);explicitOrder.Advance(1);
        check(!column.Afloat && column.At==source && column.Route.Count==0 &&
            manual.Afloat && manual.To==entry,
            "The quay reassesses a stale automatic reinforcement but keeps a direct transfer order");
        int before=side.Divisions;
        game.Advance(1);
        var lift=game.TroopPassages(side).SingleOrDefault(p=>p.AtSea);
        check(lift is {From:>0,Ships:>0,Evacuating:true} && lift.From==entry && lift.Arrival>game.D &&
            lift.Divisions<9 && side.Divisions==before && side.Armies.Any(u=>!u.Afloat && u.At==entry) &&
            CommittedHulls(side)==lift.Ships,
            "A deteriorating overseas front may recover a detachment without abandoning its port or duplicating hulls");
        var occupied=Simulation.Deserialize(state);
        var fleet=occupied.C(side.Tag);var waiting=fleet.Armies.Single(u=>u.At==entry);
        waiting.Duty="evacuating";fleet.Convoys=HullsRequired(waiting);
        var busy=occupied.InspectPassage(fleet,waiting,entry,lift!.To);
        check(occupied.MilitaryConvoys(fleet)>0 && busy.Issue=="等待军需船只回港" &&
            CommittedHulls(fleet)==0,
            "A waiting relief convoy cannot board ships still carrying supplies");
        var replay=Simulation.Deserialize(game.Serialize());
        var normal=Simulation.Deserialize(game.Serialize());var protectedTrip=Simulation.Deserialize(game.Serialize());
        normal.C(side.Tag).Armies.Single(u=>u.Id==lift!.Id).Duty="reserve";
        foreach(var trial in new[]{normal,protectedTrip})
            Require(trial.SetNavalTask(trial.C(side.Tag),"escort",0));
        var baseline=normal.C(side.Tag).FleetShare;var escorted=protectedTrip.C(side.Tag).FleetShare;
        check(lift!.Route.Sum(i=>escorted[i])>lift.Route.Sum(i=>baseline[i]) &&
            Math.Abs(escorted.Sum()-1)<1e-7 && Math.Abs(baseline.Sum()-1)<1e-7,
            "Additional escorts come from a share of the existing navy on the actual route");
        int days=lift.Arrival-game.D;
        game.Advance(days);replay.Advance(days);
        check(game.Serialize()==replay.Serialize() && side.Armies.Any(u=>u.Id==lift.Id && u.At==lift.To) &&
            game.Controller(lift.To)==side && CommittedHulls(side)==0,
            "The returning force reaches a home harbour by normal sail time and replays from its voyage");
        game.Validate();
        Transit(check);
    }
}
