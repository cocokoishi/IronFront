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
    }
}
