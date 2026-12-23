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
    }
}
