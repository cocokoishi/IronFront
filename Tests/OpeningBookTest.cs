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
            foreach(var tag in new[]{side.Tag,rival.Tag})
            {
                var staff=new Desk(sim);
                var before=sim.Serialize();
                check(!staff.Run($"opening {entry.Key} USA").Ok && staff.Game.Serialize()==before,
                    "An invalid opening cannot replace the existing world");
                var start=staff.Run($"opening {entry.Key} {tag}");
                var game=staff.Game;
                if(!start.Ok)throw new Exception(start.Message);
                var report=game.OpeningStatus()!;
                Console.WriteLine($"{entry.Key} {tag}   {report.Orders.Length} plans, {report.Units.Length} columns, {report.Reserve.Length} reserves");
                check(report.Orders.Length>0 && report.Units.Length>0 && report.Tag==tag && game.S.GlobalAI &&
                    !game.Player!.Auto && game.S.FieldPlans.All(p=>p.Tag==tag && !p.Running) && game.TotalHours==sim.TotalHours &&
                    game.Player.Divisions==sim.C(tag).Divisions && game.S.RandomState==sim.S.RandomState &&
                    game.Player.Armies.Select(u=>(u.Id,u.At,u.Divisions,u.Men,u.Carried,u.Org)).SequenceEqual(
                        sim.C(tag).Armies.Select(u=>(u.Id,u.At,u.Divisions,u.Men,u.Carried,u.Org))),
                    "Choosing a side drafts real plans without moving or refilling any unit");
                if(tag==entry.Attacker)check(staff.Run($"operation {string.Join(',',report.Orders)} run").Ok,
                    "The field commander can start every proposed advance immediately");
                var replay=Simulation.Deserialize(game.Serialize());
                game.AdvanceHours(26);replay.AdvanceHours(26);game.Validate();
                check(game.Serialize()==replay.Serialize() && staff.Run("opening status").Ok,
                    "Opening selection, operations and the wider war survive a save");
            }
            int hour=sim.TotalHours;
            sim.AdvanceHours(6);sim.Validate();
            check(sim.TotalHours==hour+6 && sim.S.Exercise==null,$"{entry.Key} keeps the world clock and other theatres running");
        }
        var original=Simulation.StartOpening("poland","GER");
        var branch=original.Fork();
        var orders=branch.OpeningStatus()!;
        var staffOrders=orders.Orders.ToArray();
        var army=branch.Player!;
        int first=staffOrders[0];
        int[] formation=army.Armies.Where(a=>a.FieldPlan==first).Select(a=>a.Id).ToArray();
        check(formation.Length>1 && branch.MarkPlan(army,[formation[0]],"advance",Find("罗兹")).Ok &&
            branch.OpeningStatus()!.Orders.SequenceEqual(staffOrders) && !branch.OpeningStatus()!.Units.Contains(formation[0]),
            "A separately redrawn column is not launched with the rest of the opening");
        var joining=branch.OpeningStatus()!.Units;
        check(branch.MarkPlan(army,joining,"advance",Find("华沙")).Ok &&
            branch.OpeningStatus() is {Orders:[var replacement]} updated &&
            replacement>staffOrders.Max() && updated.Units.ToHashSet().SetEquals(joining) &&
            branch.Operate(army,replacement,"run").Ok && original.OpeningStatus()!.Orders.SequenceEqual(staffOrders),
            "Combining the remaining full plans updates the live briefing without mutating a shared opening");
        branch.Validate();
        var raw=Simulation.StartOpening("poland","POL",false);
        check(raw.S.FieldPlans.Count==0 && raw.OpeningStatus()!.Orders.Length==0,"Manual start leaves the staff unassigned");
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
