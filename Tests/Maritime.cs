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
        c.Yards=0;
        int required=Simulation.AssaultHulls(unit);
        var reserve=c.Convoys;
        var resume=Simulation.Deserialize(s.Serialize());
        s.Advance(1);resume.Advance(1);
        check(s.Serialize()==resume.Serialize() && unit.Convoy is {Beach:"ENG"} && unit.At==source &&
            unit.Arrive>s.D && s.S.Battles.All(b=>!b.Landing) && Math.Abs(reserve-c.Convoys-required)<1e-5 &&
            s.S.Journal.Any(n=>n.Topic=="assault_sail" && n.At==source) &&
            s.TroopPassages(c).Any(v=>v.Id==unit.Id && v.Assault && v.Fuel>0 && v.Status=="驶向滩头") &&
            Math.Abs(Simulation.CommittedHulls(c)-required)<1e-5,
            "A prepared landing reserves real hulls and sails before a beach battle can begin");
        int landingDay=unit.Arrive;
        var detour=Simulation.Deserialize(s.Serialize());var away=detour.Player!.Armies.First(a=>a.Id==unit.Id);
        detour.R(port).Port=0;detour.Advance(1);
        check(away.Convoy is {Beach:"",Diverted:>0} && away.To!=port && detour.S.Battles.All(e=>!e.Landing),
            "A landing fleet whose target closes reroutes without starting a land battle");
        detour.Advance(40,_=>!away.Afloat);
        check(!away.Afloat && away.At!=port && detour.Friendly(detour.Player,away.At) &&
            Math.Abs(detour.Player.Convoys-reserve)<1e-5,"Diverted lift returns only when the actual hulls reach a friendly quay");
        var recall=Simulation.Deserialize(s.Serialize());
        var turning=recall.Player!.Armies.Single(t=>t.Id==unit.Id);
        if(turning.Arrive>recall.D+1)recall.Advance(1);
        var start=turning.Convoy!.Position(turning,recall.D);
        check(new Desk(recall).Run($"hold {turning.Id}").Ok && turning.Convoy is {Homebound:true,Recall:not null} &&
            turning.To==source && turning.Arrive>recall.D && Math.Abs(recall.Player.Convoys-(reserve-required))<.00001,
            "A recalled assault keeps its assigned ships and sails back to the embarkation port");
        var pivot=turning.Convoy!.Position(turning,recall.D);
        check(Math.Abs(start.X-pivot.X)+Math.Abs(start.Y-pivot.Y)<.00001 && start.Zone==pivot.Zone,
            "Returning convoys turn at the exact point reached on the outbound course");
        var returnSave=Simulation.Deserialize(recall.Serialize());
        recall.Advance(16);returnSave.Advance(16);
        check(recall.Serialize()==returnSave.Serialize() && !turning.Afloat && turning.At==source &&
            Math.Abs(recall.Player.Convoys-reserve)<.00001 && !recall.S.BattleReports.Any(e=>e.Landing),
            "A saved recall retraces only the travelled leg, unloads and releases the surviving hulls");
        var seaSave=Simulation.Deserialize(s.Serialize());
        while(s.D<landingDay)s.Advance(1);
        var beach=s.S.Battles.Single(b=>b.Landing && b.Lead==unit.Id);
        check(!unit.Afloat && unit.At==source && beach.Begin==landingDay && beach.To==port &&
            beach.LandingTonnage==required && Math.Abs(unit.BeachLift+beach.LandingLost-required)<1e-6 &&
            Math.Abs(c.Convoys-(reserve-required))<.00001,"Shore contact starts on arrival with all surviving landing craft still committed");
        var halt=Simulation.Deserialize(s.Serialize());
        check(halt.BreakOff(halt.Player!,port).Ok && Math.Abs(halt.Player!.Convoys+beach.LandingLost-reserve)<1e-6 &&
            Simulation.CommittedHulls(halt.Player!)==0,"Breaking off the assault returns surviving offloading craft exactly once");
        halt.Validate();
        s.Advance(14);
        seaSave.Advance(s.D-seaSave.D);
        check(s.Serialize()==seaSave.Serialize(),"A mid-voyage save resumes landing and the subsequent fighting identically");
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
