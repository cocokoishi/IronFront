using System.IO.Compression;
using System.Text;
using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class OpeningBookTest
{
    public static void Run(Action<bool,string> check)
    {
        foreach(var entry in Simulation.Openings)
        {
            var sim=Simulation.ReadOpening(entry.Key);
            var side=sim.C(entry.Attacker);var rival=sim.C(entry.Defender);
            check(sim.S.GlobalAI && sim.Player==null && sim.Fighting.Any(w=>w.Involves(side.Tag) && w.Involves(rival.Tag)) &&
                entry.Cities.All(name=>Find(name)>0) && entry.Day==sim.D && entry.Seed==sim.S.Seed,
                $"The {entry.Key} archive opens a live observer campaign with every landmark");
            int hour=sim.TotalHours;
            sim.AdvanceHours(6);sim.Validate();
            check(sim.TotalHours==hour+6 && sim.S.Exercise==null,$"{entry.Key} keeps the world clock and other theatres running");
        }
    }

    // Run from the repository root. Write to a separate directory so that
    // a timeline diverging before one of the wars cannot damage the book.
    public static void Rebuild(string destination,int seed)
    {
        Directory.CreateDirectory(destination);
        var world=new Simulation(seed);
        var entries=Simulation.Openings.ToList();
        var rows=new Dictionary<string,string>();
        for(int i=0;i<3100 && entries.Count!=0;i++)
        {
            world.Advance(1);
            foreach(var entry in entries.ToArray())
            {
                var war=world.Conflict(entry.Attacker,entry.Defender);
                if(war==null || world.D<=war.Start)continue;
                if(!entry.Cities.All(name=>Find(name)>0))throw new InvalidDataException("Missing objective");
                world.Validate();
                string json=world.Serialize();
                string path=Path.Combine(destination,entry.Key+".br");
                using(var packed=new BrotliStream(File.Create(path),CompressionLevel.Optimal))
                    packed.Write(Encoding.UTF8.GetBytes(json));
                int left=world.C(entry.Attacker).Divisions,right=world.C(entry.Defender).Divisions;
                rows.Add(entry.Key,$"{entry.Key}|{world.D}|{left}|{right}|{seed}");
                Console.WriteLine($"{world.Timestamp}  {entry.Key}  {left} / {right} divisions");
                entries.Remove(entry);
            }
        }
        if(entries.Count!=0)throw new InvalidOperationException("Wars did not occur on this timeline: "+
            string.Join(", ",entries.Select(e=>e.Key)));
        File.WriteAllText(Path.Combine(destination,"Index.psv"),
            "# key|day|attacker divisions|defender divisions|seed\n"+string.Join('\n',Simulation.Openings.Select(e=>rows[e.Key]))+"\n");
    }
}
