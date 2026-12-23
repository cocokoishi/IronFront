using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class CloseSupportTest
{
    public static void Run(Action<bool,string> check)
    {
        int home=Find("北平"),into=Find("通县");
        var s=Simulation.Practice("assault",117);
        var c=s.Player!;var rival=s.C("EHB");
        s.S.GlobalAI=false;
        c.Aircraft=c.Crews=380;
        c.Fuel=4200;c.FuelFulfilled=1;
        s.R(home).Airfield=3;s.R(into).Flak=s.R(into).Radar=0;
        int id=s.S.Exercise!.Lead;
        check(s.DeployWing(c,home,72,"support",into).Ok && s.DeployWing(c,home,54,"reserve").Ok,
            "A separate support and a grounded wing can share a base");
        s.Advance(2);
        var before=s.Serialize();
        check(s.Estimate(c,[id],into,out var reading).Ok && reading!.Assault.Aviation.Sorties>10 &&
            reading.Assault.Aviation.Flights.All(f=>f.Wing==1 && f.Base==home) &&
            c.AirLosses==0 && before==s.Serialize(),
            "Air tasking in a battle estimate does not launch, spend fuel or destroy aircraft");
        var grounded=Simulation.Deserialize(before);
        var guns=Simulation.Deserialize(before);
        var control=Simulation.Deserialize(before);
        var reload=Simulation.Deserialize(before);
        var fuel=Simulation.Deserialize(before);
        fuel.Player!.Fuel=fuel.Player.FuelFulfilled=0;
        check(fuel.Estimate(fuel.Player,[id],into,out var without).Ok && without!.Assault.Aviation.Sorties==0,
            "A grounded wing cannot fly on empty fuel tanks");
        grounded.TaskWing(grounded.Player!,1,"reserve");
        control.TaskWing(control.Player!,1,"superiority",into);
        guns.R(into).Flak=8;guns.R(into).Radar=4;
        Engagement Fight(Simulation sim)
        {
            if(!sim.Direct(sim.Player!,id,"attack",into).Ok)throw new InvalidOperationException("Orders refused");
            sim.Advance(1);
            return sim.S.Battles.Concat(sim.S.BattleReports).Single(e=>e.To==into);
        }
        double rifles=c.Armies.Single(u=>u.Id==id).Rifles;
        var on=Fight(s);var off=Fight(grounded);var aa=Fight(guns);var cap=Fight(control);Fight(reload);
        var action=on.Assault.Aviation;
        var day=on.DailyLog.Single();
        check(action.Sorties>0 && action.Sorties<=72 && action.OnTarget>0 && action.OnTarget<=action.Support &&
            Math.Abs(c.Wings[0].Sorties-action.Sorties)<.00001 && c.Wings[1].Sorties==0 &&
            Math.Abs(c.AirLosses-action.Airframes)<.00001 && Math.Abs(c.AirLosses-c.Wings[0].Losses)<.00001 &&
            action.Fuel>0 && action.Fuel<=Simulation.FuelUse(c).Air && day.AirA!.Lost==action.Airframes &&
            Math.Abs(c.Fuel-control.Player!.Fuel)<.00001,
            "One paid mission reconciles wing, daily, fuel and national aircraft ledgers");
        var posted=Simulation.Statements(c)[3];
        check(posted.Wear>0 && posted.Wear<action.Sorties*.01 && Math.Abs(posted.Combat-action.Airframes)<1e-7 &&
            Math.Abs(posted.Opening+posted.Made-posted.Combat-posted.Wear-posted.Closing)<1e-6 &&
            grounded.Player!.Ledger.Wear.Planes==0,"Only flown sorties incur airframe wear, apart from combat losses");
        check(off.Assault.Aviation.Sorties==0 && cap.Assault.Aviation.Sorties>0 && cap.Assault.Aviation.Support==0 &&
            cap.Assault.Aviation.GroundLoss==0 && action.GroundLoss>0 && action.GroundLoss<day.LostB && action.Shock>0 &&
            on.LossB>off.LossB && rival.Armies[0].Org<grounded.C("EHB").Armies[0].Org,
            "Only close support directly harms the troops, and ground losses include each air casualty once");
        check(aa.Assault.Aviation.Airframes>action.Airframes && aa.Assault.Aviation.OnTarget<action.OnTarget &&
            aa.Assault.Aviation.GroundLoss<action.GroundLoss,
            "A defended target costs more aircraft and receives fewer strikes");
        var lead=c.Armies.Single(u=>u.Id==id);
        check(day.GearA.Guns>0 && day.GearB.Guns>0 && day.GearA==on.Assault.Materiel &&
            Math.Abs(day.GearA.Guns-(rifles-lead.Rifles)*lead.Divisions*lead.Needs.Guns)<.001 &&
            day.GearA==on.Troops.Single(t=>t.Unit==lead.Id).Materiel,
            "Daily equipment losses reconcile with each formation's actual missing stock");
        var desk=new Desk(s);var state=s.Serialize();
        check(desk.Run("cas 通县").Message.Contains("联队 #1") && desk.Run("combatdays 通县").Message.Contains("武器") &&
            s.Serialize()==state,"Air and equipment reports are read-only in the desk");
        check(s.Serialize()==reload.Serialize() && s.S.Strikes.Any(v=>v.Kind=="ground" && v.Battle==on.Id),
            "Aircraft, crews, sorties and the supported engagement replay identically");
        var resumed=Simulation.Deserialize(s.Serialize());
        s.Advance(4);resumed.Advance(4);
        check(s.Serialize()==resumed.Serialize(),"Loading a mid-battle save never reissues yesterday's flights");
        s.Validate();grounded.Validate();guns.Validate();control.Validate();
    }
}
