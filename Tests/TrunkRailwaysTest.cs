using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class TrunkRailwaysTest
{
    public static void Run(Action<bool,string> check)
    {
        var g=new Simulation(61,"GER");var c=g.Player!;
        g.S.GlobalAI=false;
        check(TrunkLines.Lines.Count>45 && TrunkLines.Lines.All(t=>t.Track.Length>1 &&
            t.Track.Zip(t.Track.Skip(1)).All(p=>Map[p.First].Adjacent.Contains(p.Second) &&
                TrunkLines.Joins(p.First,p.Second) && TrunkLines.Joins(p.Second,p.First))),
            "Every surveyed transfer follows actual adjacent ground in either direction");
        check(TrunkLines.At(641).Contains("平汉") && TrunkLines.At(969).Contains("多瑙") &&
            TrunkLines.At(944).Contains("布列斯特") && TrunkLines.At(999).Contains("巴尔干"),
            "The eastern, Balkan and Chinese surveys include named interchange stations");
        check(!g.TraceSupply(c,985).Linked,"A drawn main line never grants transit through neutral territory");
        foreach(string tag in new[]{"AUS","HUN","ROM","BUL"})g.C(tag).Bloc=c.Bloc;
        g=Simulation.Deserialize(g.Serialize());c=g.Player!;
        var intact=g.TraceSupply(c,985);
        check(intact.Linked && intact.Stations.Count(s=>s.Role=="干线直运")>6 &&
            intact.Stations.Any(s=>g.Controller(s.At).Tag=="HUN") &&
            intact.Stations.Any(s=>g.Controller(s.At).Tag=="ROM") &&
            intact.Stations.Zip(intact.Stations.Skip(1)).All(p=>Map[p.First.At].Adjacent.Contains(p.Second.At)),
            "A real Danube route can supply Bulgaria through allied Hungary and Romania");
        var broken=Simulation.Deserialize(g.Serialize());
        int stop=intact.Stations.First(s=>s.Role=="干线直运" && g.Controller(s.At).Tag=="ROM").At;
        var item=intact.Stations.Single(s=>s.At==stop);
        int index=Array.IndexOf(intact.Stations,item);
        broken.EditSite("damage",stop,80);
        check(!broken.ThroughTrains(broken.Player!,intact.Stations[index-1].At,stop) &&
            broken.TransitKm(broken.Player!,985)>intact.Distance,
            "Bombing a Romanian relay breaks through service and increases the price of onward supply");
        g.C("HUN").Bloc="";
        var closed=Simulation.Deserialize(g.Serialize());
        check(!closed.TraceSupply(closed.Player!,985).Linked,"Withdrawing a single intermediary closes the corridor after load");
        var x=TrunkLines.Lines[0].Track.First(i=>!Map[i].IsHub && g.R(i).Rail==3);
        g.S.SurveyedTrunks=false;g.R(x).Rail=1;g.R(x).Damage=.2;
        var old=Simulation.Deserialize(g.Serialize());
        check(old.R(x).Rail==1 && old.S.SurveyedTrunks && old.Serialize()==Simulation.Deserialize(old.Serialize()).Serialize(),
            "Survey migration leaves damaged track untouched and is idempotent");
    }
}
