using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class FreightTest
{
    internal static void Run(Action<bool,string> check)
    {
        static bool Near(double a,double b)=>Math.Abs(a-b)<.00001;
        var sim=new Simulation(49,"GER");sim.S.GlobalAI=false;
        var home=sim.Player!;var italy=sim.C("ITA");var lux=sim.C("LUX");var belgium=sim.C("BEL");
        home.Guns=250;lux.Guns=75;
        check(sim.Lend(home,lux,"guns",80).Ok && sim.Lend(home,italy,"guns",80).Ok &&
            sim.Lend(lux,belgium,"guns",60).Ok,"A three-way contract chain is available before stocks fall");
        home.Guns=60;lux.Guns=0;
        var reverse=Simulation.Deserialize(sim.Serialize());reverse.S.Agreements.Reverse();
        string original=sim.Serialize();
        var preview=sim.QuoteFreight(sim.S.Agreements.First(d=>d.A==home.Tag && d.B==lux.Tag));
        check(preview!=null && Near(preview.Loaded,30) && preview.Constraint=="供货不足" && sim.Serialize()==original,
            "A dry freight quote shares an opening balance without consigning cargo");
        sim.Advance(1);reverse.Advance(1);
        var outbox=sim.S.Agreements.Where(x=>x.A=="GER" && x.Goods=="guns").ToArray();
        var onward=sim.S.Agreements.Single(x=>x.A=="LUX" && x.Goods=="guns");
        check(outbox.Length==2 && outbox.All(x=>Near(x.Shipped,30)) && onward.Shipped==0 &&
            Near(lux.Guns,lux.Ledger.Inward.Guns) && lux.Guns>0,
            "Parallel orders split the available stock and cannot forward today's incoming delivery");
        check(sim.Active.All(c=>Near(c.Guns,reverse.C(c.Tag).Guns)) &&
            outbox.All(d=>Near(d.Delivered,reverse.S.Agreements.Single(x=>x.A==d.A && x.B==d.B && x.Goods==d.Goods).Delivered)),
            "Changing the order of agreements cannot change who receives a scarce shipment");
        double received=lux.Guns;
        sim.Advance(1);
        check(Near(onward.Shipped,received),"The consignment can be forwarded the day after it arrives");

        var funds=new Simulation(52,"GER");funds.S.GlobalAI=false;
        var desk=new Desk(funds);var clean=funds.Serialize();
        check(desk.Run("freight ROM oil 4").Message.Contains("陆运") && !desk.Run("freight 18").Ok &&
            !desk.Run("freight USA oil -1").Ok && funds.Serialize()==clean,
            "Freight quotes are read-only and refuse impossible contracts");
        var importer=funds.Player!;var overseas=funds.C("USA");var nearby=funds.C("ROM");
        importer.SeaAccess=.5;importer.Bank=Simulation.ImportPrice*3;
        check(funds.Buy(importer,nearby,"oil",4).Ok && funds.Buy(importer,overseas,"oil",4).Ok,
            "Two producing countries accept a purchase on different routes");
        funds.Advance(1);
        var purchases=funds.S.Agreements.Where(d=>d.A=="GER" && d.Goods=="oil").ToArray();
        check(purchases.All(d=>d.Freight is {Constraint:"货款不足"} && d.Shipped>0) &&
            Near(purchases.Sum(d=>d.Freight!.Payment),Simulation.ImportPrice*3) &&
            Near(purchases.Sum(d=>d.Delivered),3) && Near(purchases[0].Shipped,purchases[1].Shipped),
            "The opening cash budget is shared in proportion to expected invoices and pays only for arrivals");
        check(purchases.Any(d=>d.Freight!.Waters.Length>0 && d.Delivered<d.Shipped) &&
            purchases.Any(d=>d.Route=="陆运" && d.Freight!.Stations.Length>=2 && d.Freight.Hulls==0),
            "A dated waybill distinguishes sea losses from physical land crossings");

        int pick=funds.S.Agreements.Where(d=>d.A=="GER" || d.B=="GER").ToList().IndexOf(purchases[0])+1;
        check(desk.Run("waybill "+pick).Message.Contains("货款不足") && desk.Run("shipments").Ok,
            "The agreed contract number resolves the last invoice and the next dispatch forecast");
        var rail=new Simulation(96,"GER");rail.S.GlobalAI=false;
        var exporter=rail.Player!;var partner=rail.C("LUX");
        exporter.Trucks=2100;exporter.Tanks=620;
        check(rail.Lend(exporter,partner,"trucks",900).Ok && rail.Lend(exporter,partner,"tanks",180).Ok,
            "Two different goods compete for the same rail approaches");
        var first=rail.S.Agreements.Single(x=>x.Goods=="trucks" && x.A=="GER");
        var healthy=rail.QuoteFreight(first)!;
        foreach(var spot in healthy.Stations)rail.R(spot).Damage=.84;
        var damaged=rail.QuoteFreight(first)!;
        check(healthy.Constraint=="铁路拥堵" && healthy.Loaded>damaged.Loaded && damaged.Loaded>0 &&
            healthy.Hulls==0,"Damage limits handling instead of destroying cargo that never left the depot");
        rail.Advance(1);
        var second=rail.S.Agreements.Single(x=>x.Goods=="tanks" && x.A=="GER");
        check(Near(first.Shipped/first.Amount,second.Shipped/second.Amount) &&
            Near(first.Shipped,damaged.Loaded) && Near(first.Delivered,first.Shipped),
            "Rail congestion scales both orders by a common fulfillment ratio");

        var sea=new Simulation(181,"ENG");sea.S.GlobalAI=false;
        var island=sea.Player!;var usa=sea.C("USA");var canada=sea.C("CAN");
        island.Convoys=6;usa.Convoys=canada.Convoys=0;
        usa.Tanks=canada.Tanks=200;
        foreach(var army in island.Armies)sea.MoveNow(island,army,island.Capital);
        check(sea.Lend(usa,island,"tanks",85).Ok && sea.Lend(canada,island,"tanks",85).Ok,
            "An importing country can charter its own hulls for multiple exporters");
        sea.Advance(1);
        var invoices=sea.S.Agreements.Where(x=>x.B=="ENG" && x.Goods=="tanks").Select(x=>x.Freight!).ToArray();
        check(invoices.Length==2 && invoices.All(p=>p.Loaded>0 && p.Constraint=="运力不足" && p.ExporterHulls==0) &&
            Near(invoices.Sum(p=>p.ImporterHulls),6) && Near(invoices[0].Loaded,invoices[1].Loaded),
            "All ocean contracts share six real hulls even when origins differ");
        var saved=Simulation.Deserialize(sea.Serialize());
        check(saved.Serialize()==sea.Serialize(),"Paid invoices and their original itinerary survive a saved turn");
        var bad=Simulation.Deserialize(sea.Serialize());
        var broken=bad.S.Agreements.First(d=>d.Freight!=null);
        broken.Freight=broken.Freight! with { Stations=[int.MaxValue,0] };
        try { Simulation.Deserialize(bad.Serialize());check(false,"Invalid itinerary was accepted"); }
        catch(InvalidDataException){check(true,"Invalid freight stops cannot reach a map or terminal report");}
        saved.Advance(3);sea.Advance(3);
        check(saved.Serialize()==sea.Serialize(),"Shared freight capacity is rebuilt deterministically after reloading");
        sea.Validate();funds.Validate();rail.Validate();sim.Validate();
    }
}
