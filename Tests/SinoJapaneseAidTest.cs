using IronFront.Core;

internal static class SinoJapaneseAidTest
{
    private static void Require(Result r)
    {
        if(!r.Ok)throw new InvalidOperationException(r.Message);
    }

    private static void Treaty(Simulation world,string key,bool vote=true)
    {
        var plan=Simulation.Negotiations[key];
        world.Switch(plan.From);
        Require(world.Propose(key));
        world.Switch(plan.To);world.Advance(1);
        var item=world.S.Choices.Single(x=>x.Brief==key);
        Require(world.Decide(item.Id,vote?"a":"b"));
    }

    private static Relation Shipment(Simulation g,string code)=>g.S.Agreements.Single(r=>r.Kind=="aid" && r.Relay==code);

    public static void Run(Action<bool,string> check)
    {
        var g=new Simulation(2512,"CHI");
        g.S.GlobalAI=false;
        var china=g.C("CHI");var sov=g.C("SOV");var us=g.C("USA");var uk=g.C("ENG");
        us.Trucks=3600;us.Convoys=500;sov.Guns=120000;
        check(!g.Conference("xinjiangpass").Available && !g.RegionalAidRoutes(sov,china).Any(),
            "International aid proposals require an actual war");
        Require(g.Declare(g.C("JAP"),china,true));
        Treaty(g,"xinjiangpass");
        var denied=Simulation.Deserialize(g.Serialize());
        Treaty(denied,"hexipass",false);
        check(!denied.Conference("northwestaid").Available &&
            denied.RegionalAidRoutes(denied.C("SOV"),denied.C("CHI")).Length==0,
            "A transit refusal blocks the overland route even if the first host consented");
        Treaty(g,"hexipass");
        check(!g.Agreement("CHI","SIK","access") && !g.Allies(china,g.C("SIK")) &&
            !g.S.Agreements.Any(r=>r.Relay=="northwest"),
            "Freight permission grants neither military access nor an automatic arms shipment");
        var line=g.RegionalAidRoutes(sov,china).Single(r=>r.Code=="northwest");
        var before=g.Serialize();
        var report=g.QuoteRelay(sov,china,"guns",28,line);
        line.Stops[0]=0;
        check(report is {Received:>0,Hulls:0} && report.RelayStops.Contains(861) &&
            g.RegionalAidRoutes(sov,china).Single(r=>r.Code=="northwest").Stops[0]==322 &&
            g.Serialize()==before,"Reading or modifying a copy of the route cannot spend goods or change the survey");
        var custom=Simulation.Deserialize(before);
        custom.Switch("SOV");
        var desk=new Desk(custom);
        check(desk.Run("relays CHI guns 10").Data is AidOption[] plans &&
            plans.Any(p=>p is {Code:"northwest",Forecast.Received:>0}) && desk.Run("aid CHI guns 10 northwest").Ok &&
            !custom.Conference("northwestaid").Available && Shipment(custom,"northwest").Amount==10,
            "A voluntary dispatch uses the approved relay and cannot be overwritten by the diplomatic offer");
        var declined=Simulation.Deserialize(before);
        Treaty(declined,"northwestaid",false);
        declined.Switch("SOV");
        check(!new Desk(declined).Run("aid CHI guns 28 northwest").Ok &&
            !declined.S.Agreements.Any(r=>r.Relay=="northwest"),
            "A refusal at the receiving end prevents reissuing the same dispatch through the console");
        var empty=Simulation.Deserialize(before);
        empty.C("SOV").Guns=0;
        check(!empty.Conference("northwestaid").Available,"A depleted supplier cannot approve new equipment deliveries");
        Treaty(g,"northwestaid");
        var arms=Shipment(g,"northwest");
        check(arms.Freight==null && arms.Delivered==0 && arms.Start==g.D,
            "Political acceptance registers the contract without crediting tomorrow's deliveries");
        g.Advance(1);
        check(arms.Freight is {Loaded:>0,Received:>0,Hulls:0} && arms.Delivered<arms.Shipped &&
            sov.Ledger.Outward.Guns==arms.Shipped && china.Ledger.Inward.Guns==arms.Delivered,
            "Only physical arrivals enter the Chinese ledger and the supplier pays the full dispatch");
        Treaty(g,"yunnanpass");Treaty(g,"rangoonpass");
        check(!g.Conference("burmatrucks").Available && g.RegionalAidRoutes(us,china).Length==0,
            "Port and provincial permission still require the colonial administration's external authority");
        Treaty(g,"burmapass");
        var sea=g.RegionalAidRoutes(us,china).Single(r=>r.Code=="burmaroad");
        check(g.RegionalAidRoutes(uk,china).Any(r=>r.Code==sea.Code) && !g.Agreement("YUN","USA","access"),
            "British and American voluntary dispatches can use a licensed road without stationing troops");
        Treaty(g,"burmatrucks");g.Advance(1);
        var freight=Shipment(g,"burmaroad");
        check(freight.Freight is {Loaded:>0,Hulls:>0,Received:>0} bill && bill.RelayStops.First()==1298 &&
            bill.Stations[1]==1298 && bill.RelayTrack.Contains(918) && bill.RelayTrack.Last()==627 &&
            us.Ledger.Outward.Trucks==freight.Shipped && china.Ledger.Inward.Trucks==freight.Delivered,
            "Only the first leg uses ships and the transhipment reaches the domestic station through Yunnan");
        var replay=Simulation.Deserialize(g.Serialize());
        var stranded=Simulation.Deserialize(g.Serialize());
        stranded.C("USA").Convoys=stranded.C("CHI").Convoys=0;
        stranded.Advance(1);
        check(Shipment(stranded,"burmaroad").Delivered==0 && Shipment(stranded,"northwest").Delivered>0,
            "A shortage of transport ships interrupts the maritime programme alone");
        int road=freight.Freight!.RelayTrack.First(i=>!sea.Stops.Contains(i));
        var owner=g.Controller(road);
        Require(g.Reassign(g.C("JAP"),[road],false));g.Advance(1);
        check(freight.Delivered==0 && freight.Shipped==0 && freight.Freight?.At==road && arms.Delivered>0,
            "An occupied road between waypoints blocks dispatch instead of silently changing the route");
        Require(g.Reassign(owner,[road],false));g.Advance(1);
        check(freight.Delivered>0 && freight.Freight!.Day==g.D,"Reopening the route restores current shipments only");
        var expired=Simulation.Deserialize(g.Serialize());
        expired.Advance(arms.Start+180-g.D);
        check(Shipment(expired,"northwest").Freight?.Day==expired.D,"The 180th day is still authorised");
        expired.Advance(1);
        check(!expired.S.Agreements.Any(r=>r.Relay=="northwest") && Shipment(expired,"burmaroad").Delivered>0,
            "The next day needs a new aid agreement and leaves the other programme untouched");
        var copy=Simulation.Deserialize(replay.Serialize());
        replay.Advance(12);copy.Advance(12);
        check(replay.Serialize()==copy.Serialize(),"Both freight ledgers replay across a save boundary");
        Require(g.Peace(china,g.C("JAP"),true));g.Advance(8);
        check(!g.S.Agreements.Any(r=>r.Relay is "northwest" or "burmaroad") &&
            g.RegionalAidRoutes(sov,china).Length==0,"Peace ends wartime relief without disturbing ordinary trade");
        g.Validate();denied.Validate();stranded.Validate();replay.Validate();expired.Validate();
        custom.Validate();declined.Validate();
    }
}
