using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class InventoryTest
{
    internal static void Run(Action<bool,string> check)
    {
        static bool Near(double a,double b)=>Math.Abs(a-b)<.000001;
        static bool Reconciled(EquipmentStatement r)=>Near(r.Opening+r.Made+r.Inward-r.Outward-
            r.Replacements-r.Recruits-r.RegisterLoss+r.Other,r.Closing) && Near(r.Closing+r.SinceClose,r.Current);
        var sim=new Simulation(196,"GER");sim.S.GlobalAI=false;
        var c=sim.Player!;var desk=new Desk(sim);
        string state=sim.Serialize();
        check(desk.Run("inventory").Data is EquipmentStatement[] initial && initial.Length==6 &&
            initial.All(r=>r.Day<0 && Near(r.Net,0) && Reconciled(r)) && desk.Run("stockledger LUX").Ok &&
            sim.Serialize()==state,"Inspecting a fresh depot reports the on-hand count without inventing yesterday's deliveries");
        var unit=c.Armies.First();
        sim.MoveNow(c,unit,c.Capital);unit.Rifles=.6;
        var start=c.Guns;double kits=unit.Needs.Guns*unit.Divisions;var ratio=unit.Rifles;
        var friend=sim.C("ITA");double stock=friend.Guns;
        check(sim.Lend(c,friend,"guns",15).Ok,"An actual aid train connects the two ledgers");
        sim.Advance(1);
        var row=Simulation.Statements(c)[0];var other=Simulation.Statements(friend)[0];
        check(row.Day==1 && Near(row.Opening,start) && Near(row.Current,c.Guns) && Near(other.Opening,stock) &&
            row.Made>0 && row.Outward==15 && other.Inward>0 && other.Inward<=row.Outward &&
            Near(sim.S.Agreements.Single(a=>a.Kind=="aid" && a.A==c.Tag).Delivered,other.Inward),
            "Record dispatch and receipt separately, including loss in transit");
        check(row.Replacements>0 && Near(row.Replacements,(unit.Rifles-ratio)*kits) && Near(row.Other,0) &&
            Near(row.Missing,(1-unit.Rifles)*kits) && Near(row.AverageIssued,row.Replacements+row.Outward),
            "The equipment log reconciles delivered rifles, reserves and remaining establishment gaps");
        check(desk.Run("stock guns 80").Ok && Near(Simulation.Statements(c)[0].SinceClose,80) &&
            Near(Simulation.Statements(c)[0].Closing,row.Closing),"An edit at pause leaves the completed day's books unchanged");
        var replay=Simulation.Deserialize(sim.Serialize());
        check(Simulation.Statements(replay.Player!).SequenceEqual(Simulation.Statements(c)),
            "Daily stock, losses, demand and pause adjustments survive a save cycle");
        for(int day=0;day<32;day++)sim.Advance(1);
        replay.Advance(32);
        check(sim.Serialize()==replay.Serialize() && c.Ledger.Samples==30 &&
            sim.Active.All(side=>Simulation.Statements(side).All(Reconciled)),
            "Equipment reports balance across a live month and advance identically after loading");
        c.Ledger.Samples=1000;
        try{Simulation.Deserialize(sim.Serialize());check(false,"Invalid ledger history was accepted");}
        catch(InvalidDataException){check(true,"Reject a malformed equipment ledger before rendering it");}
    }
}
