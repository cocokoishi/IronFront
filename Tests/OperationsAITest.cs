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

    private static void CoastalShortcut(Action<bool,string> check)
    {
        var game=new Simulation(514,"GER");
        var own=game.Player!;var foe=game.C("POR");
        foreach(var side in game.S.Countries.Values)side.Auto=false;
        game.S.InvasionAI=false;
        int origin=Find("波尔多"),north=Find("汉堡"),paris=Find("巴黎");
        int[] corridor=game.Lands("FRA").Where(i=>Distance(i,paris)<900).ToArray();
        int enclave=Map[north].Adjacent.First(i=>game.Controller(i)==own && !Map[i].IsHub);
        check(game.Reassign(own,corridor,false).Ok && game.Reassign(foe,[enclave],false).Ok,
            "A friendly land corridor connects the Atlantic depot with the threatened northern coast");
        game.Declare(own,foe,true);
        game.RemoveUnits(own,0,false);game.RemoveUnits(foe,0,false);
        own.Auto=true;own.Convoys=4;
        var unit=Put(game,own,foe,origin,"armor",2,true);
        unit.Theatre="";
        game.Advance(4);
        bool LandOnly(List<int> route)=>route.Prepend(origin).Zip(route).All(step=>
            Map[step.First].Adjacent.Contains(step.Second));
        check(unit.Front!=0 && unit.Route.Count>0 && Map[unit.Front].Adjacent.Contains(enclave) &&
            Simulation.HullsRequired(unit)>own.Convoys && !LandOnly(game.Route(own,origin,unit.Front)) &&
            LandOnly(unit.Route),
            "When the map suggests a quicker sea route but there are too few hulls the corps marches overland");
        game.Advance(1);
        check(unit.To!=0 && !unit.Afloat && Map[origin].Adjacent.Contains(unit.To),
            "The column starts its first road leg without waiting at the quay");
        game.Validate();
    }

    private static void LimitedLanding(Action<bool,string> check)
    {
        var game=new Simulation(515,"GER");
        var home=game.Player!;var fleet=game.C("POR");var neighbour=game.C("POL");
        foreach(var side in game.S.Countries.Values)side.Auto=false;
        game.S.InvasionAI=false;
        int coast=Find("敦刻尔克"),rear=Find("勒阿弗尔"),paris=Find("巴黎");
        int[] territory=game.Lands("FRA").Where(i=>Distance(i,paris)<900).ToArray();
        if(!game.Reassign(home,territory,false).Ok || !game.Reassign(fleet,[coast],false).Ok)
            throw new InvalidOperationException("Failed to create a detached enemy harbour");
        game.Declare(home,fleet,true);
        game.RemoveUnits(home,0,false);game.RemoveUnits(fleet,0,false);
        int east=game.Lands(home.Tag).First(i=>Map[i].Adjacent.Any(j=>game.Controller(j)==neighbour));
        Put(game,fleet,home,coast,"infantry",2,false);
        for(int i=0;i<12;i++)Put(game,home,neighbour,east,"infantry",4,true).Front=east;
        for(int i=0;i<5;i++)Put(game,home,fleet,rear,"infantry",3,true).Theatre="";
        home.Auto=true;
        var urgent=Simulation.Deserialize(game.Serialize());
        urgent.C(home.Tag).Priority=coast;
        game.Advance(4);urgent.Advance(4);
        int Staged(Country side)=>side.Armies.Where(u=>u.Theatre==neighbour.Tag && u.At==east &&
            u.To==0 && u.Route.Count==0).Sum(u=>u.Divisions);
        check(Staged(home)>=24 && home.Armies.Any(u=>u.Theatre==fleet.Tag && u.At==rear &&
            u.Route.Count>0 && Map[coast].Adjacent.Contains(u.Route[^1])),
            "A lone landing draws a nearby response while an unrelated border keeps its reserves");
        check(Staged(urgent.C(home.Tag))<Staged(home),
            "A national priority can release more troops to attack a small lodgement");
        game.Validate();urgent.Validate();
    }

    private static void ForeignPass(Action<bool,string> check)
    {
        var game=new Simulation(516,"GER");
        var own=game.Player!;var host=game.C("BUL");var opponent=game.C("GRE");
        foreach(var side in game.Active)side.Auto=false;
        game.S.InvasionAI=false;
        game.Annex(own,game.C("AUS"),"union");
        foreach(string tag in new[]{"HUN","ROM","BUL"})
            if(!game.Ally(own,game.C(tag),true).Ok)throw new InvalidOperationException("Cannot create allied corridor");
        game.S.Agreements.Add(new Relation{A=own.Tag,B=host.Tag,Goods=opponent.Tag,Kind="base",Start=game.D});
        game.Declare(own,opponent,true);
        game.RemoveUnits(own,0,false);
        int yard=Find("维也纳");
        for(int i=0;i<22;i++)Put(game,own,opponent,yard,"infantry",3,true).Theatre="";
        var manual=Put(game,own,opponent,yard,"armor",2,false);manual.Order="hold";
        own.Auto=true;int roster=own.Divisions;
        var priority=Simulation.Deserialize(game.Serialize());
        priority.C(own.Tag).Priority=opponent.Capital;
        int Sent(Simulation g)=>g.C(own.Tag).Armies.Where(u=>u.Order=="auto" && u.Theatre=="GRE").Sum(u=>u.Divisions);
        var crowded=Simulation.Deserialize(game.Serialize());var deployed=crowded.C("GER");
        int frontier=crowded.Lands("BUL").First(i=>Map[i].Adjacent.Any(j=>crowded.Controller(j).Tag=="GRE"));
        foreach(var u in deployed.Armies.Where(u=>u.Order=="auto").ToArray())
        {
            if(!crowded.MoveNow(deployed,u,frontier).Ok || !crowded.Direct(deployed,u.Id,"auto").Ok)
                throw new InvalidOperationException("Unable to stage the foreign screen");
            u.Supply=u.Org=1;
        }
        crowded.Advance(4);
        check(deployed.Armies.Any(u=>u.At==frontier && u.Theatre=="" && u.Duty=="reserve" &&
                u.Route.Count>0 && crowded.Controller(u.Route[^1])==deployed) &&
            deployed.Armies.Any(u=>u.At==frontier && u.Route.Count==0 && u.Theatre=="GRE") &&
            deployed.Divisions==roster,
            "Surplus corps return along a real road while a stationary screen still covers the departure field");
        crowded.Validate();
        game.Advance(4);priority.Advance(4);
        check(Sent(game)>0 && Sent(game)<roster*.7 && Sent(priority)>Sent(game) &&
            own.Armies.Any(u=>u.Route.Count>0 && game.Controller(u.Route[^1])==host) &&
            own.Armies.Any(u=>u.At==yard && u.Duty=="reserve" && u.Theatre=="") &&
            !host.Hostile(opponent.Tag),"A limited offensive through a host calls a field force, keeping an uncommitted reserve until prioritized");
        check(own.Divisions==roster && manual.Order=="hold" && manual.At==yard && manual.Route.Count==0,
            "Foreign theatre quotas neither create units nor override a human order");
        var again=Simulation.Deserialize(game.Serialize());game.Advance(18);again.Advance(18);
        check(game.Serialize()==again.Serialize(),"Marching corps and the uncommitted reserve retain their orders after reload");
        game.Validate();
    }

    public static void Run(Action<bool,string> check)
    {
        ForeignPass(check);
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
        var signal=game.Conflict(own.Tag,foe.Tag)!.For(own.Tag);
        if(signal.NextSignal>game.TotalHours)
        {
            check(signal.Fronts.SelectMany(f=>f.Orders).Any(o=>o.Lead==lead.Id && o.To==shoulder) &&
                signal.NextSignal<=game.TotalHours+24,"The night order selects the supported shoulder before dawn");
            game.AdvanceHours(signal.NextSignal-game.TotalHours);
        }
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
        check(foot.Duty=="relief" && foot.To==shoulder && foot.At==origin && foot.ArrivesAt>reserveGame.TotalHours &&
            foot.Route.SequenceEqual(new[]{shoulder}) && sentry.At==origin && sentry.To==0 && point.Order=="hold",
            "An infantry reserve follows a thinly held advance on a real marching leg without moving the sentry");
        check(rear.At==origin && rear.To==0 && rear.Post==origin,
            "Without another sentry the same reserve stays to protect the approach");
        var replay=Simulation.Deserialize(reserveGame.Serialize());
        int remaining=foot.ArrivesAt-reserveGame.TotalHours;
        reserveGame.AdvanceHours(remaining);replay.AdvanceHours(remaining);
        check(foot.At==shoulder && foot.To==0 && reserveGame.Serialize()==replay.Serialize(),
            "A dispatched reserve arrives on schedule and replay preserves all campaign decisions");

        var rally=Simulation.Deserialize(start);
        var commander=rally.C(own.Tag);var opponent=rally.C(foe.Tag);
        var first=Put(rally,commander,opponent,origin,"armor",2,true);
        Put(rally,commander,opponent,commander.Capital,"infantry",20,true);
        commander.Priority=shoulder;
        var drive=rally.Conflict(commander.Tag,opponent.Tag)!.For(commander.Tag);
        drive.Goal=shoulder;drive.Started=rally.D;drive.Staging=origin;drive.Preparation=1;
        drive.IsOrder=true;drive.Mode="ordered";drive.Path=[shoulder];drive.DistanceKm=Distance(origin,shoulder);
        rally.Advance(4);
        check(!drive.Advancing && first.At==origin && first.Duty=="reserve" && first.Until>=rally.D &&
            rally.Encounter(first.Id)==null && drive.Waiting.Contains("主攻地段") &&
            rally.InspectSector(commander,opponent.Tag).Assessment.Contains("集结待命"),
            "The first ready corps stays available at its assembly field while more troops are needed");
        check(rally.Direct(commander,first.Id,"attack",shoulder).Ok && first.Post==0,
            "The player can release the assembled corps and issue a direct order");
        rally.Validate();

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
        CoastalShortcut(check);
        LimitedLanding(check);
        CoastOperationsTest.Run(check);
        LineRotationTest.Run(check);
    }
}
