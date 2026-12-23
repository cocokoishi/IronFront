using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class ResistanceTest
{
    private static void Require(Result result){if(!result.Ok)throw new Exception(result.Message);}

    private static Simulation Occupation()
    {
        var g=new Simulation(131,"GER");g.S.GlobalAI=false;
        var ger=g.C("GER");var yug=g.C("YUG");
        Require(g.Declare(ger,yug,true));
        Require(g.Annex(ger,yug,"defeat"));
        return g;
    }

    private static void Flights(Action<bool,string> check)
    {
        var g=Occupation();var uk=g.C("ENG");var net=g.S.Resistance["YUG"];
        foreach(int i in Origins["YUG"])g.R(i).Resistance=34;
        g.Advance(7);
        check(!g.PlanDrop(uk,"YUG").Available,"Staying out of the conflict denies an enemy rear supply operation");
        Require(g.Declare(uk,g.C("GER"),true));g.Switch("ENG");
        uk.Power=140;uk.Fuel=10000;uk.Guns=12000;
        int baseId=Find("马耳他");g.R(baseId).Airfield=3;
        var offer=g.PlanDrop(uk,"YUG");var flight=offer.Flight??throw new Exception(offer.Block);
        int free=g.AvailableRoom(uk,flight.From);double ready=Simulation.ReadyPlanes(uk);
        int weapons=net.Weapons;string before=g.Serialize();
        check(g.PlanDrop(uk,"YUG")==offer && g.Serialize()==before &&
            Distance(flight.From,flight.To)<=Simulation.Reach(uk,"bomb"),
            "Checking the range and the receiving zone neither books a flight nor exposes hidden air strength");
        Require(g.SupportResistance(uk,"YUG"));
        check(uk.Guns==12000-flight.Cargo && uk.Fuel==10000-flight.Fuel && uk.Power==128 &&
            free-g.AvailableRoom(uk,flight.From)==flight.Planes && ready-Simulation.ReadyPlanes(uk)==flight.Planes &&
            !g.SupportResistance(uk,"YUG").Ok && net.Weapons==weapons,
            "An aid sortie reserves runway capacity, planes, crews, equipment and fuel until return");
        var interrupted=Simulation.Deserialize(g.Serialize());var ger=interrupted.C("GER");
        interrupted.Switch("GER");
        var file=interrupted.ResistanceFiles("YUG").Single();
        check(file is {Arms:null,People:null,Drop:null,EnRoute:null,Occupier:true} &&
            !new Desk(interrupted).Run("airdrop YUG").Ok && new Desk(g).Run("partisans YUG").Message.Contains("返航"),
            "The occupation staff cannot inspect a hidden cache or discover an incoming supply flight from console reports");
        Require(interrupted.MoveNow(ger,ger.Armies[0],flight.To));
        interrupted.Advance(flight.Return-interrupted.D);
        check(interrupted.S.Resistance["YUG"].Weapons==weapons && interrupted.C("ENG").Drop==null,
            "A new garrison can cut the reception point after dispatch");
        var resumed=Simulation.Deserialize(g.Serialize());
        int days=flight.Return-g.D;
        g.Advance(days);resumed.Advance(days);
        check(g.Serialize()==resumed.Serialize() && uk.Drop==null && net.Received>0 && net.Received<flight.Cargo &&
            net.Weapons==weapons+net.Received && !g.PlanDrop(uk,"YUG").Available,
            "A resumed flight credits only recovered cargo, releases crews, and pauses between operations");
        check(g.ResistanceFiles("YUG").Single().Delivered==net.Received,
            "The donor receives the recovered stock count when contact is confirmed");
        g.ValidateNewsroom();g.Validate();
    }

    private static void Recovery(Action<bool,string> check)
    {
        var g=Occupation();var germans=g.C("GER");var british=g.C("ENG");var yug=g.C("YUG");
        var group=g.S.Resistance["YUG"];group.Organization=63;
        british.Power=300;
        Require(g.Declare(british,germans,true));
        check(!g.Recovery(germans,"YUG").Available && !g.Recovery(british,"YUG").Available,
            "Defeating the occupying army abroad does not entitle anyone to a distant capital");
        int isolated=Origins["YUG"].First(i=>Map[i].Hub==990 && i!=990);
        int[] district=Origins["YUG"].Where(i=>Map[i].Hub!=990 || i==isolated).ToArray();
        Require(g.Reassign(british,district,false));
        check(!g.Recovery(british,"YUG").Available,"Possession on paper cannot replace a garrison in the capital");
        Require(g.MoveNow(british,british.Armies[0],989));
        var terms=g.Recovery(british,"YUG");
        if(!terms.Available)throw new Exception(terms.Block);
        int men=group.People,inventory=group.Weapons;
        int width=terms.Territory.Length;
        g.Switch("ENG");
        var desk=new Desk(g);
        check(desk.Complete("restoregov YU").Contains("restoregov YUG") &&
            desk.Run("partisans YUG").Message.Contains("restoregov") && desk.Run("restoregov YUG").Ok,
            "The cabinet can review then authorize restoration through either console");
        check(yug.Active && yug.Overlord=="" && yug.Capital==989 && g.Lands("YUG").Count==width &&
            g.Controller(990)==germans && g.R(990).Owner=="YUG" && !g.S.Resistance.ContainsKey("YUG") &&
            g.Friendly(british,989) && yug.Hostile("GER") && !g.RestoreGovernment(british,"YUG").Ok,
            "Restoration returns the secured region without overriding unrecovered sectors or starting unrelated wars");
        var unit=yug.Armies.Single();
        check(Math.Abs(yug.Reserves+yug.Fielded-men)<.001 && Math.Abs(yug.Guns+unit.Rifles*unit.Needs.Guns-inventory)<.001 &&
            yug.Ships==0 && yug.Aircraft==0 && yug.Convoys==0 && unit.At==989 && british.Power==276,
            "The new garrison and its reserve account for exactly the surviving people and weapons");
        var restored=Simulation.Deserialize(g.Serialize());
        g.Advance(12);restored.Advance(12);
        check(g.Serialize()==restored.Serialize() && yug.Active && g.Controller(989)==yug,
            "A provisional administration survives its first war review and replays after loading");
        g.ValidateNewsroom();g.Validate();
    }

    public static void Run(Action<bool,string> check)
    {
        var annexed=new Simulation(131,"GER");
        Require(annexed.Annex(annexed.C("GER"),annexed.C("YUG")));
        check(!annexed.S.Resistance.ContainsKey("YUG"),"A console annexation does not forge a military surrender");
        var g=Occupation();
        var movement=g.S.Resistance["YUG"];
        check(movement is {Home:"YUG",Invader:"GER",People:>0,Weapons:>0,Actions:0} &&
            g.C("YUG").Armies.Count==0 && g.C("YUG").Guns==0 && g.C("YUG").Reserves==0,
            "Local survivors retain a limited cache rather than remaining in the field army or depots");
        int volunteers=movement.People,rifles=movement.Weapons;
        var naked=new Simulation(131,"GER");naked.S.GlobalAI=false;
        var unarmed=naked.C("YUG");unarmed.Guns=unarmed.Reserves=0;
        foreach(var u in unarmed.Armies)u.Rifles=0;
        Require(naked.Annex(naked.C("GER"),unarmed,"defeat"));
        check(naked.S.Resistance["YUG"].Weapons==0,"An unarmed capitulation leaves no hidden weapons");
        g.Advance(7);
        check(movement.Hideout!=0 && movement.Actions==0 && movement.Organization<1,
            "Occupation alone does not create an organized revolt");
        foreach(var i in Origins["YUG"])g.R(i).Resistance=48;
        var guarded=Simulation.Deserialize(g.Serialize());
        var watched=guarded.C("GER");
        Require(guarded.MoveNow(watched,watched.Armies.First(),989));
        guarded.R(989).Resistance=88;
        var clone=Simulation.Deserialize(g.Serialize());
        g.Advance(105);clone.Advance(105);guarded.Advance(105);
        check(movement.Actions==1 && movement.LastAt!=0 && g.R(movement.LastAt).Damage>.05 &&
            movement.Weapons<rifles && movement.People==volunteers && g.R(movement.LastAt).Owner=="YUG" &&
            g.R(movement.LastAt).Control=="GER","Organizing and interrupting a supply route takes time, costs weapons and cannot award territory");
        check(guarded.S.Resistance["YUG"].LastAt!=989 && guarded.R(989).Resistance<88,
            "Stationed troops deny the movement a high-value rail target");
        check(clone.Serialize()==g.Serialize(),"The protected cache, selected target and local actions replay deterministically");
        var invalid=Simulation.Deserialize(g.Serialize());
        invalid.S.Resistance["YUG"].Hideout=1;
        bool rejected=false;
        try{Simulation.Deserialize(invalid.Serialize());}catch(InvalidDataException){rejected=true;}
        check(rejected,"The save reader rejects underground coordinates in a different homeland");
        Require(g.Release(g.C("GER"),g.C("YUG")));
        check(!g.S.Resistance.ContainsKey("YUG"),"Release closes the occupation ledger");
        g.Validate();g.ValidateNewsroom();
        Flights(check);Recovery(check);
    }
}
