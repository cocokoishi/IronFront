using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class IndochinaTest
{
    private static void Require(Result r){if(!r.Ok)throw new Exception(r.Message);}
    public static void Run(Action<bool,string> check)
    {
        var g=new Simulation(82,"JAP");g.S.GlobalAI=false;
        var japan=g.C("JAP");var france=g.C("FRA");
        var grant=new Relation{A=japan.Tag,B=france.Tag,Kind="base",Stations=[162,160],Start=g.D};
        g.S.Agreements.Add(grant);
        int start=579;
        check(g.HasStation(japan,france,162) && g.Friendly(japan,160) && !g.Friendly(france,start) &&
            !g.HasStation(japan,france,161) && !g.Friendly(japan,121) && !g.Friendly(japan,176) &&
            !g.LaunchRight(japan,france,g.C("CHI")),
            "A northern concession does not open Saigon, Paris or a front against China");
        check(g.Route(japan,start,162).Count>0 && g.Route(japan,start,161).Count==0 &&
            g.Route(japan,start,121).Count==0 && double.IsFinite(g.TransitKm(japan,162)) &&
            !double.IsFinite(g.TransitKm(japan,161)) && !double.IsFinite(g.TransitKm(japan,121)),
            "Movement orders and cargo routes respect the same station limits");
        check(Simulation.BaseClause(grant).Contains("海防") &&
            !g.Route(japan,start,160).Any(i=>g.Controller(i)==france && !grant.Stations.Contains(Map[i].Hub)),
            "A scoped port appears in the treaty and cannot use ungiven intermediate stations");
        var replay=Simulation.Deserialize(g.Serialize());
        check(replay.HasStation(replay.C("JAP"),replay.C("FRA"),162) && !replay.Friendly(replay.C("JAP"),161),
            "The precise set of station rights round trips with the save");
        g.Cancel(grant);
        check(!g.HasStation(japan,france,162) && !double.IsFinite(g.TransitKm(japan,162)) &&
            g.Route(japan,start,162).Count==0,"Revoking a port concession closes the supply and passenger routes together");
        g.Validate();
        SurveyRoutes(check);
        Crisis(check);
    }

    private static void Vote(Simulation g,string key,bool yes=true)
    {
        var topic=Simulation.Negotiations[key];
        g.Switch(topic.From);
        var request=g.Propose(key);
        if(!request.Ok)throw new Exception(key+" · "+request.Message);
        if(!topic.Internal){g.Switch(topic.To);g.Advance(1);}
        var issue=g.S.Choices.Single(x=>x.Brief==key);
        Require(g.Decide(issue.Id,yes?"a":"b"));
        g.Validate();
    }

    private static void Crisis(Action<bool,string> check)
    {
        var g=new Simulation(203,"CHI");g.S.GlobalAI=false;g.S.Tension=75;
        var japan=g.C("JAP");var china=g.C("CHI");var france=g.C("FRA");var usa=g.C("USA");
        foreach(var c in g.Active){c.Power=500;c.SeaAccess=.95;c.Convoys=140;c.Fuel=8000;c.Support=68;}
        Require(g.Declare(japan,china,true));
        check(!g.Conference("yunnanrail").Available && !g.Conference("haiphong").Available,
            "A war in northern China alone cannot enlist Yunnan or bypass an intact colonial administration");
        Require(g.Ally(china,g.C("YUN"),true));
        Vote(g,"yunnanrail");g.Advance(1);
        var deal=g.S.Agreements.Single(r=>r.Relay=="yunnanrail");
        check(deal.Freight is {Received:>0,Hulls:>0} invoice && invoice.RelayTrack.Contains(921) &&
            invoice.RelayTrack.Contains(160) && invoice.Received==deal.Delivered &&
            invoice.Loaded==deal.Shipped && france.Ledger.Outward.Guns>=invoice.Loaded &&
            china.Ledger.Inward.Guns>=invoice.Received,"Signed transit actually dispatches French inventory through Haiphong");
        var preview=Simulation.Deserialize(g.Serialize());preview.Switch("FRA");
        var desk=new Desk(preview);string stamp=preview.Serialize();
        var offer=desk.Run("relays CHI trucks 1");
        check(offer.Ok && offer.Data is AidOption[] candidates && candidates.Any(x=>
            x.Code=="yunnanrail" && x.Forecast is {Received:>0} && x.Block=="") &&
            desk.Complete("aid CHI trucks 1 yunn").Contains("aid CHI trucks 1 yunnanrail") &&
            !desk.Run("aid CHI trucks 1 unknown").Ok && !desk.Run("aid CHI trucks 1 yunnanrail junk").Ok &&
            preview.Serialize()==stamp,"Console route previews and incorrect codes never dispatch or fall back to ordinary transport");
        check(desk.Run("aid CHI trucks 1 yunnanrail").Ok && !desk.Run("aid CHI trucks 1").Ok &&
            desk.Run("relays CHI trucks 20").Data is AidOption[] existing && existing is [{Existing:true,Amount:1}] &&
            desk.Run("freight").Message.Contains("yunnanrail"),"Commands and the aid panel identify the same outstanding shipment and daily commitment");
        preview.Advance(1);
        check(preview.S.Agreements.Single(r=>r.Goods=="trucks" && r.Relay=="yunnanrail").Freight is
            {RelayName:"滇越铁路",Received:>0},"A selected aid route reaches the ordinary daily logistics board");
        var old=Simulation.Deserialize(g.Serialize());
        old.R(162).Port=0;old.Advance(1);
        check(old.S.Agreements.Single(r=>r.Relay=="yunnanrail").Delivered==0 && invoiceStatus(g)>0,
            "Closing a transfer port halts daily deliveries without rewriting the original ledger");
        static double invoiceStatus(Simulation game)=>game.S.Agreements.Single(r=>r.Relay=="yunnanrail").Freight!.Received;
        france.Stability=31;
        var independent=Simulation.Deserialize(g.Serialize());Vote(independent,"haiphong",false);
        check(!independent.HasStation(independent.C("JAP"),independent.C("FRA")) &&
            !independent.C("FRA").Hostile("JAP") && invoiceStatus(independent)>0,
            "Refusing Japanese stationing neither hands over the port nor interrupts neutral aid");
        Vote(g,"haiphong");
        check(deal.Delivered>0 && g.HasStation(japan,france,162) && g.Friendly(japan,160) &&
            !g.Friendly(japan,161) && !g.Friendly(japan,121) && !g.Conference("camranh").Available,
            "Signing for the north leaves other districts closed and the railway running until a real arrival");
        Require(g.Spawn(japan,"infantry",579,1));var north=japan.Armies[^1];
        Require(g.Direct(japan,north.Id,"move",162));
        g.Advance(1);
        check(north.Afloat && deal.Delivered>0 && g.Controller(162)==france,"A convoy on the way is not yet a garrison");
        g.Advance(22);
        check(!north.Afloat && north.At==162 && deal.Delivered==0 && g.R(162).Owner=="FRA" &&
            !g.LaunchRight(japan,france,china),"Inspection starts after the sea crossing with no annexation or offensive rights");
        check(deal.Freight is {RelayName:"滇越铁路",Received:0,Constraint:"中转许可或通行条件失效"} &&
            !new Desk(g).Run("aid CHI tanks 1 yunnanrail").Ok,"A suspended order still names the interrupted route and refuses new dispatches");
        var second=g.C("VEN");Require(g.Embargo(second,japan));Vote(g,"camranh");
        check(g.Friendly(japan,161) && !g.Friendly(japan,121) && !g.Conference("pacificban").Available,
            "The second signature extends only to the southern districts and cannot trigger a ban before deployment");
        Require(g.Spawn(japan,"infantry",579,1));var south=japan.Armies[^1];
        Require(g.Direct(japan,south.Id,"move",161));g.Advance(25);
        check(south.At==161 && g.Conference("pacificban").Available,"A southern deployment raises a separate American decision");
        Vote(g,"pacificban");
        check(g.RestrictsOil(usa,japan) && !usa.Hostile("JAP") && g.RestrictsOil(second,japan),
            "Each supplier remains the authority for its own restrictions");
        Vote(g,"modus");
        check(g.RestrictsOil(usa,japan) && g.HasStation(japan,france),"A promise of withdrawal cannot release oil or invalidate passage at sea");
        var missed=Simulation.Deserialize(g.Serialize());missed.Advance(63);
        check(missed.RestrictsOil(missed.C("USA"),missed.C("JAP")) && missed.S.Timers.ContainsKey("modus/failed"),
            "Leaving troops in place past the agreed deadline keeps the sanction in effect");
        Require(g.Direct(japan,north.Id,"move",579));Require(g.Direct(japan,south.Id,"move",579));
        g.Advance(2);var restored=Simulation.Deserialize(g.Serialize());g.Advance(35);restored.Advance(35);
        check(north.At==579 && south.At==579 && !g.RestrictsOil(usa,japan) && g.RestrictsOil(second,japan) &&
            !g.HasStation(japan,france) && invoiceStatus(g)>0 && g.Serialize()==restored.Serialize(),
            "The actual withdrawal reopens the railway and only American exports, replaying from a save at sea");
        g.Validate();g.ValidateNewsroom();
    }

    private static void SurveyRoutes(Action<bool,string> check)
    {
        var g=new Simulation(83,"USA");g.S.GlobalAI=false;
        var us=g.C("USA");var cn=g.C("CHI");var sov=g.C("SOV");
        var rail=new AidRelay("road","滇缅公路",1298,[1298,1299,918,914,913,912,627],["RAJ","YUN"],.50);
        var convoy=new AidRelay("coast","滇越铁路",162,[162,160,921,920,912,627],["FRA","YUN"],.45);
        var desert=new AidRelay("northwest","西北公路",0,[322,862,859,861,927,926,693],["SIK","XSM"],.41);
        string before=g.Serialize();
        var across=g.QuoteRelay(us,cn,"guns",250,rail);
        var through=g.QuoteRelay(us,cn,"guns",250,convoy);
        var trucks=g.QuoteRelay(sov,cn,"guns",250,desert);
        check(g.Serialize()==before && !g.RelayAid(us,cn,"guns",250,convoy).Ok &&
            g.S.Agreements.All(r=>r.Relay==""),"A physical feasibility study cannot commit a diplomatic partner or change a save");
        check(across is {Received:>0,Hulls:>0,Constraint:"中转线路满载",Loaded:100} &&
            across.Stations[1]==1298 && across.Itinerary().Contains("畹町") && across.Km>across.RoadKm &&
            across.RelayTrack.Zip(across.RelayTrack.Skip(1)).All(p=>Map[p.First].Adjacent.Contains(p.Second)),
            "Rangoon transhipment accounts for a true sea passage followed by contiguous land cells. "+across?.Status);
        check(through is {Received:>0,Hulls:>0} && through.RelayTrack.Contains(921) &&
            through.Itinerary().Contains("海防"),"The Haiphong approach crosses the actual frontier near Hekou. "+through?.Status);
        check(trucks is {Received:>0,Hulls:0} && trucks.RelayTrack.Contains(927) && trucks.Km==trucks.RoadKm,
            "The overland aid survey through Xinjiang and the Gansu corridor needs no ships. "+trucks?.Status);
        cn.SeaAccess=.06;
        var stillOpen=g.QuoteRelay(us,cn,"guns",250,convoy);
        g.C("FRA").SeaAccess=.3;
        var restricted=g.QuoteRelay(us,cn,"guns",250,convoy);
        check(stillOpen!.Received==through!.Received && restricted!.Received<through.Received*.4,
            "A blockade of Chinese ports cannot stop foreign transshipment but the actual port operator's blockade can");
        cn.SeaAccess=g.C("FRA").SeaAccess=1;
        int road=across!.RelayTrack[across.RelayTrack.Length/2];
        Require(g.Reassign(g.C("JAP"),[road],false));
        check(g.QuoteRelay(us,cn,"guns",250,rail) is {Received:0} cutoff && cutoff.At==road &&
            g.QuoteRelay(us,cn,"guns",250,convoy) is {Received:>0},"An actual break in Burma stops its own traffic, without closing the separate French route");
        g.R(162).Port=0;
        check(g.QuoteRelay(us,cn,"guns",250,convoy) is {Received:0,At:162} &&
            g.QuoteRelay(sov,cn,"guns",250,desert) is {Received:>0},"One lost harbour cannot close a separate continental aid corridor");
    }
}
