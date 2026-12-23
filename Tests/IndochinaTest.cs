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
        int road=across!.RelayTrack[across.RelayTrack.Length/2];
        Require(g.Reassign(g.C("JAP"),[road],false));
        check(g.QuoteRelay(us,cn,"guns",250,rail) is {Received:0} cutoff && cutoff.At==road &&
            g.QuoteRelay(us,cn,"guns",250,convoy) is {Received:>0},"An actual break in Burma stops its own traffic, without closing the separate French route");
        g.R(162).Port=0;
        check(g.QuoteRelay(us,cn,"guns",250,convoy) is {Received:0,At:162} &&
            g.QuoteRelay(sov,cn,"guns",250,desert) is {Received:>0},"One lost harbour cannot close a separate continental aid corridor");
    }
}
