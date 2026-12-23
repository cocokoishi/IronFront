using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class Maritime
{
    public static void Run(Action<bool,string> check)
    {
        var s=new Simulation(1936,"GER");
        s.S.GlobalAI=false;
        var c=s.Player!;var home=s.C("ENG");
        int source=Find("汉堡"),port=Find("多佛"),zone=Oceans.Harbor[port];
        var unit=c.Armies[0];
        s.Declare(c,home,true);
        c.Ships=400;home.Ships=0;home.Yards=0;
        foreach(var a in c.Armies.Concat(home.Armies))a.Order="hold";
        s.MoveNow(c,unit,source);
        s.SetNavalTask(c,"reserve",0);
        check(s.Direct(c,unit.Id,"land",port).Ok && s.Crossings(c).Single() is {Preparation:0, Security:0} &&
            new Desk(s).Run("crossings").Ok,
            "A port can prepare troops while inactive fleets provide no sea control");
        s.Advance(24);
        check(home.Blockade==0 && home.SeaAccess==1 && unit.At==source && !s.S.Battles.Any(e=>e.Landing),
            "No fleet at sea means no blockade and no premature crossing");
        s.SetNavalTask(c,"supremacy",0,zone);
        check(s.SeaControl(c,source,port).control>.5 && s.Crossings(c).Single().Preparation==1 &&
            s.Fighting.Single(w=>w.Involves(home.Tag)).CrossingB.Preparation==0,
            "Real patrols open a prepared route and do not advance the enemy timetable");
        var resume=Simulation.Deserialize(s.Serialize());
        s.Advance(1);resume.Advance(1);
        check(s.Serialize()==resume.Serialize() && s.S.Battles.Concat(s.S.BattleReports)
            .Any(b=>b.Landing && b.Lead==unit.Id && b.From==source && b.To==port),
            "A saved landing launches from its embarkation port only after the weak segment is covered");
        s.Advance(12);
        check(home.Blockade>0 && home.Approaches.Any(p=>p.Zone==zone && p.Raiders>0 && p.Escort==0) &&
            Math.Abs(home.Approaches.Sum(p=>p.Traffic)-1)<.0001 && new Desk(s).Run("blockade ENG").Ok,
            "A fleetless country still faces port interdiction and all merchandise is counted once");
        s.Validate();
        var demo=new Simulation(65,"JAP");
        var japan=demo.Player!;var usa=demo.C("USA");
        demo.S.GlobalAI=false;
        demo.Declare(usa,japan,true);
        usa.Ships=1500;usa.Fuel=100000;usa.Convoys=1200;
        demo.Reassign(usa,[Find("大阪")],false);
        japan.Yards=0;japan.Ships=0;japan.Fuel=0;japan.Refineries=0;
        double initial=japan.IndustryHealth;
        demo.SetNavalTask(usa,"raid",0);
        demo.Advance(60);
        check(japan.RationDays>0 && japan.Fuel==0 && Simulation.FuelUse(japan).Civil>0,
            "A wartime ration card reduces commuting demand without conjuring a tanker of fuel");
        var limited=Simulation.Deserialize(demo.Serialize());
        demo.Advance(60);limited.Advance(60);
        check(demo.Serialize()==limited.Serialize(),"Civilian ration expiry and merchant losses persist through a checkpoint");
        check(japan.MaritimeStress>.06 && japan.IndustryHealth<initial && japan.Active,
            "A sustained import crisis affects island production gradually, without instant surrender");
        double stress=japan.MaritimeStress;
        demo.SetNavalTask(usa,"reserve",0);demo.Advance(84);
        check(japan.SeaAccess>0 && japan.Blockade==0 && japan.MaritimeStress<stress,
            "Standing down the blockading fleet removes local pressure and allows recovery");
        check(japan.RationDays==0,"The temporary restriction expires after its budgeted days");
        demo.Validate();
    }
}
