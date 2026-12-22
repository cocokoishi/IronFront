using System.Diagnostics;
using IronFront.Core;
using static IronFront.Core.Catalog;
using static System.Console;

internal static class Watch
{
    internal static int Run(string[] args)
    {
        int seed=args.Length>1 ? int.Parse(args[1]) : 1936;
        int year=args.Length>2 ? int.Parse(args[2]) : 1947;
        var sim=new Simulation(seed);
        var sw=Stopwatch.StartNew();
        var s=sim.S;
        int last=0;
        int period=args.Contains("trace")?12:args.Contains("verbose")?45:180;
        int end=Day(year+"-01-01");
        string[] major=["GER","SOV","ENG","FRA","JAP","CHI","USA","ITA"];
        while(sim.D<end)
        {
            sim.Advance(Math.Min(period,end-sim.D));
            sim.Validate();
            foreach(var n in s.News.Where(n=>n.Id>last && (n.Severity>=3 || n.Topic is "crisis" or "claim" or "refuse" or "embargo"
                || n.Topic=="city" && Map[n.At].Value>=6 || args.Contains("verbose") && n.Topic is "capture" or "liberate" or "repulse" or "siege" or "landing" or "beach")))
                WriteLine($"{Format(n.Day)}  {n.Actor}/{n.Other}  {n.Title} {(args.Contains("details")?n.Text:"")}");
            if(args.Contains("trace") && sim.Conflict("GER","SOV") is {} east)
            {
                Country g=sim.C("GER"),r=sim.C("SOV");
                WriteLine($"#E {sim.Today} {east.EffortA:0}/{east.EffortB:0} G {g.Armies.Where(u=>u.Theatre=="SOV").Sum(u=>u.Divisions)}-{g.Divisions} {g.Supply:P0} {g.Fuel:0} {g.Posture} S {r.Armies.Where(u=>u.Theatre=="GER").Sum(u=>u.Divisions)}-{r.Divisions} {r.Supply:P0} {r.Posture} {r.VictoryLoss:P0} {r.Mills} occ {east.Occupied} " +
                    string.Join(" ",s.Battles.Where(b=>b.War==east.Id).Select(b=>$"{b.Attacker}{Map[b.To].Name}[{b.Supply*100:0} {b.Attack/Math.Max(.1,b.Defense):0.00}x]")));
            }
            last=s.NextNotice-1;
            Write($"{sim.Today} {s.Tension,4:0}° ");
            foreach(string t in major)
            {
                var c=sim.C(t);
                if(c.Defeated)continue;
                Write($"{t} {c.Divisions}/{c.Mills}/{c.Fuel/1000:0.0} {c.Aim}{c.Pressure*100:0} ");
            }
            WriteLine();
            if(args.Contains("details"))
            {
                foreach(var w in sim.Fighting.Where(w=>w.Occupied>0||w.A=="GER"||w.B=="GER"||w.B=="SOV"||w.B=="CHI"||w.B=="ETH"))
                    WriteLine($"  {w.A} {w.EffortA,5:0.0} vs {w.B} {w.EffortB,5:0.0} · area {w.Occupied,3} · losses {w.LossA/1000:0}k/{w.LossB/1000:0}k · {w.Momentum:0.00} · {string.Join(" ",s.Battles.Where(b=>b.War==w.Id).Select(b=>$"{b.Attacker}:{Map[b.To].Name}({b.Progress*100:0}% {b.Attack/Math.Max(.1,b.Defense):0.00}x)"))}");
                foreach(string t in new[]{"GER","SOV","JAP","CHI","FRA"})
                {
                    var c=sim.C(t);if(!c.Active)continue;
                    WriteLine($"   {t} {c.PlanReason} {c.Supply:P0} ready{c.Readiness:P0} VP{c.VictoryLoss:P0} {c.Fielded/1000:0}k guns{c.Guns:0} trucks{c.Trucks:0} fuel {c.OilFlow+c.AidFuel:0} reserves{c.Reserves/1000:0}k");
                }
            }
            if(s.EndDay>=0 && sim.D>s.EndDay+180 && !args.Contains("long"))break;
        }
        WriteLine($"{sim.D} days · {sw.Elapsed.TotalSeconds:0.00}s · {s.Wars.Count} wars · {s.NextNotice-1} stories · {s.Ending}");
        return 0;
    }
}

