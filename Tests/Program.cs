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
foreach(var library in new[]{Simulation.Focuses,Simulation.Techs})
{
    Check(library.Values.All(x=>x.Needs.All(library.ContainsKey)), "Valid prerequisites "+library.Count);
    HashSet<string> unlocked=[];
    while(true)
    {
        int before=unlocked.Count;
        foreach(var p in library.Values.Where(p=>p.Needs.All(unlocked.Contains)))unlocked.Add(p.Id);
        if(before==unlocked.Count)break;
    }
    Check(unlocked.Count==library.Count,"Acyclic program tree");
}
Check(Simulation.Wire.Count+Simulation.Press.Length>=110,"Newsroom catalog");
var german=baseline.C("GER");
Check(!baseline.Research(german,"jets").Ok && baseline.Research(german,"fighter").Ok,"Prerequisites and research slot");
var story=baseline.Report("fuel","GER");
var text=story.Text;
german.Fuel=1;
Check(text==story.Text && !story.Text.Contains('{'),"News is a publication-day snapshot");
