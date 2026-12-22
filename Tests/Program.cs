using IronFront.Core;
using static IronFront.Core.Catalog;
using static System.Console;

static void Check(bool ok, string reason)
{
    if(!ok) throw new Exception(reason);
    WriteLine("PASS  "+reason);
}
var baseline = new Simulation();
baseline.Validate();
Check(Map.Length==1304 && baseline.Active.Count()==82, "1936 roster and atlas");
Check(!Origins["GER"].Any(i=>Map[i].Adjacent.Any(j=>Map[j].Tag=="SOV")), "No Soviet–German land border in 1936");
Check(Map.Skip(1).All(p=>p.Adjacent.Length>0 || p.Port), "Islands have a transport endpoint");
Check(baseline.C("ITA").Hostile("ETH"), "Italy and Ethiopia start at war");
Check(baseline.C("SOV").Divisions==124, "Starting order of battle");
var restored=Simulation.Deserialize(baseline.Serialize());
Check(restored.Serialize()==baseline.Serialize(),"Stable save / load");
Check(baseline.Roll()==restored.Roll(), "Random stream restored");
