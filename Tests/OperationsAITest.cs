using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class OperationsAITest
{
    private static Army Put(Simulation game,Country side,Country enemy,int at,string type,int divisions,bool automatic)
    {
        if(!game.Spawn(side,type,at,divisions).Ok)throw new InvalidOperationException("Invalid test station");
        var unit=side.Armies[^1];
        unit.Theatre=enemy.Tag;
        if(automatic)unit.Order="auto";
        return unit;
    }

    public static void Run(Action<bool,string> check)
    {
        var game=new Simulation(513,"GER");
        var own=game.Player!;var foe=game.C("POL");
        foreach(var side in game.S.Countries.Values)side.Auto=false;
        game.S.InvasionAI=false;
        game.Declare(own,foe,true);
        game.RemoveUnits(own,0,false);
        game.RemoveUnits(foe,0,false);
        own.Auto=true;own.Posture="rapid";
        int Friends(int i)=>Map[i].Adjacent.Count(n=>game.Controller(n)==own);
        int Foes(int i)=>Map[i].Adjacent.Count(n=>game.Controller(n)==foe);
        bool Deep(int i)=>game.Controller(i)==foe && Friends(i)==1 && Foes(i)>=4 && !Map[i].IsHub;
        bool Broad(int i)=>game.Controller(i)==foe && Friends(i)>=3 && Foes(i) is 2 or 3 && !Map[i].IsHub;
        int origin=game.Lands(own.Tag).First(i=>!Map[i].IsHub && Map[i].Adjacent.Any(Deep) &&
            Map[i].Adjacent.Any(Broad) && game.TraceSupply(own,i).Delivery>.55);
        int exposed=Map[origin].Adjacent.First(Deep);
        int shoulder=Map[origin].Adjacent.First(Broad);
        var start=game.Serialize();
        var lead=Put(game,own,foe,origin,"armor",4,true);
        var orders=Simulation.Deserialize(game.Serialize());
        game.Advance(4);
        check(game.Encounter(lead.Id)?.To==shoulder,
            "The mobile corps widens the secured approach before entering a one-road salient");
        var manual=orders.C(own.Tag);
        check(orders.Direct(manual,lead.Id,"attack",exposed).Ok && orders.Advance(1)==1 &&
            orders.Encounter(lead.Id)?.To==exposed,
            "A direct player assault on the exposed road has priority over staff caution");

        var reserveGame=Simulation.Deserialize(start);
        var defender=reserveGame.C(own.Tag);
        var enemy=reserveGame.C(foe.Tag);
        reserveGame.Reassign(defender,[shoulder],false);
        var point=Put(reserveGame,defender,enemy,shoulder,"armor",1,false);
        var foot=Put(reserveGame,defender,enemy,origin,"infantry",2,true);
        foot.Duty="reserve";foot.Post=origin;foot.Until=40;
        var alone=Simulation.Deserialize(reserveGame.Serialize());
        var sentry=Put(reserveGame,defender,enemy,origin,"infantry",2,false);
        reserveGame.Advance(4);alone.Advance(4);
        var rear=alone.C(defender.Tag).Armies.Single(u=>u.Id==foot.Id);
        check(foot.Duty=="relief" && foot.To==shoulder && foot.At==origin && foot.Arrive>reserveGame.D &&
            foot.Route.SequenceEqual(new[]{shoulder}) && sentry.At==origin && sentry.To==0 && point.Order=="hold",
            "An infantry reserve follows a thinly held advance on a real marching leg without moving the sentry");
        check(rear.At==origin && rear.To==0 && rear.Post==origin,
            "Without another sentry the same reserve stays to protect the approach");
        var replay=Simulation.Deserialize(reserveGame.Serialize());
        int remaining=foot.Arrive-reserveGame.D;
        reserveGame.Advance(remaining);replay.Advance(remaining);
        check(foot.At==shoulder && foot.To==0 && reserveGame.Serialize()==replay.Serialize(),
            "A dispatched reserve arrives on schedule and replay preserves all campaign decisions");

        var distant=Simulation.Deserialize(start);
        var staff=distant.C(own.Tag);var target=distant.C(foe.Tag);
        var column=Put(distant,staff,target,staff.Capital,"armor",6,true);
        staff.Priority=shoulder;
        distant.Advance(4);
        var op=distant.Conflict(staff.Tag,target.Tag)!.For(staff.Tag);
        op.Preparation=1;
        distant.Advance(4);
        check(op.Active && !op.Advancing && op.Waiting.Contains("主攻地段") &&
            column.At==staff.Capital && distant.S.Battles.All(e=>e.Lead!=column.Id),
            "A prepared operation waits for deployable forces at the objective even when national strength is high");
        op.Launched=distant.D;
        double fuel=op.FuelCost;
        distant.Advance(4);
        check(op.Active && !op.Advancing && op.Preparation<1 && op.FuelCost==fuel && op.Goal==shoulder,
            "Losing the entire spearhead pauses the operation and its fuel surcharge without erasing a priority");
        distant.Validate();reserveGame.Validate();orders.Validate();
    }
}
