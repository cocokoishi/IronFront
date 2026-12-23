using IronFront.Core;
using static IronFront.Core.Catalog;
using static System.Console;

internal static class Frontier
{
    internal static int Run(string[] args)
    {
        int read=Array.IndexOf(args,"--read"),write=Array.IndexOf(args,"--save");
        var sim=read>=0?Simulation.Load(args[read+1]):new Simulation(args.Length>1?int.Parse(args[1]):1936);
        var until=args.Length>2?args[2]:"1949";
        var stop=Day(until.Length==4?until+"-01-01":until);
        if(stop<sim.D)throw new ArgumentOutOfRangeException(nameof(args),"End date precedes the starting position");
        var side=args.Length>3?args[3]:"GER";
        var enemy=args.Length>4?args[4]:"SOV";
        var a=sim.C(side);var b=sim.C(enemy);
        int battles=0,remote=0,impossible=0,displaced=0,returns=0,voyages=0,walks=0;
        int last=read>=0?sim.S.NextNotice-1:0;
        int[] check=side=="GER" || enemy=="GER"?new[]{side=="GER"?"莫斯科":"柏林",side=="GER"?"斯大林格勒":"汉堡","基辅","明斯克","列宁格勒","华沙","巴黎","斯摩棱斯克"}.Select(s=>Find(s)).ToArray():
            new[]{"北平","天津","南京","上海","武汉","重庆","广州"}.Select(s=>Find(s)).ToArray();
        int AtBorder(string country,string against)=>sim.Lands(country).Count(i=>Map[i].Adjacent.Any(j=>sim.R(j).Control==against));
        double DistanceTo(int point,string country)=>sim.Lands(country).Select(j=>Distance(point,j)).DefaultIfEmpty(9999).Min();
        bool announced=false,contacts=args.Contains("--contacts");
        var reports=new List<Engagement>();
        while(sim.D<stop && sim.S.EndDay<0)
        {
            sim.Advance(1);
            foreach(var e in sim.S.Battles.Where(e=>!e.Landing))
            {
                if(e.Begin!=sim.D)continue;
                battles++;
                var lead=sim.C(e.Attacker).Armies.FirstOrDefault(u=>u.Id==e.Lead);
                if(lead==null || lead.At!=e.From)remote++;
                if(!Map[e.From].Adjacent.Contains(e.To))impossible++;
            }
            var w=sim.Conflict(side,enemy);
            foreach(var m in sim.S.Movements.Where(m=>m.Start==sim.D))
            {
                if(m.Kind=="return"){returns++;continue;}
                if(Map[m.From].Adjacent.Contains(m.To)){walks++;continue;}
                if(Map[m.From].Port && Map[m.To].Port && m.Kind is "transport" or "landing" or "retreat")voyages++;
                else
                {
                    displaced++;
                    WriteLine($"! {sim.Today} {m.Side} #{m.Id} {Map[m.From].Name} → {Map[m.To].Name} ({Distance(m.From,m.To):0}km)");
                }
            }
            if(contacts && w!=null)
            {
                for(int k=sim.S.BattleReports.Count-1;k>=0;k--)
                {
                    var report=sim.S.BattleReports[k];if(report.Finish<sim.D)break;
                    if(report.War!=w.Id)continue;
                    reports.Add(report);
                    if(report.Prisoners>0)
                        WriteLine($"  pocket {sim.Today} {report.Attacker} {Map[report.To].Name} #{report.To} {report.Prisoners} prisoners");
                }
                if(sim.D%28==0 || sim.D==stop)
                {
                    foreach(string t in new[]{side,enemy})
                    {
                        var finished=reports.Where(r=>r.Attacker==t).ToArray();
                        int taken=finished.Count(r=>r.Outcome=="taken"),failed=finished.Count(r=>r.Outcome=="repelled");
                        var forces=sim.C(t).Armies.Where(u=>u.Theatre==(t==side?enemy:side)).ToArray();
                        var cut=forces.Where(u=>!double.IsFinite(sim.TransitKm(sim.C(t),u.At))).Sum(u=>u.Divisions);
                        int risk=forces.Where(u=>Map[u.At].Adjacent.Count(i=>sim.Controller(i).Tag==t)==1).Sum(u=>u.Divisions);
                        WriteLine($"  ledger {sim.Today} {t} {taken} taken {failed} repulses {finished.Length-taken-failed} cancelled "+
                            $"losses {finished.Sum(r=>r.LossA):0}/{finished.Sum(r=>r.LossB):0} prisoners {finished.Sum(r=>r.Prisoners)} "+
                            $"isolated {cut} exposed {risk} of {forces.Sum(u=>u.Divisions)}");
                    }
                    reports.Clear();
                }
            }
            if(sim.D%28!=0)continue;
            sim.Validate();
            foreach(var n in sim.S.News.Where(n=>n.Id>last && (n.Actor==side || n.Other==side || n.Actor==enemy || n.Other==enemy) &&
                (n.Severity>=3 || n.Topic is "repulse" or "redirect" or "city" or "capital" or "siege" or "encircle" or "liberate" &&
                check.Contains(n.At))))
                WriteLine($"* {Format(n.Day)} {n.Actor}/{n.Other} {n.Topic} {n.Title}");
            last=sim.S.NextNotice-1;
            if(w==null)
            {
                if(a.Active && b.Active && !announced && sim.Date.Month is 1 or 6)
                {
                    WriteLine($"{sim.Today} {side} {a.Aim} {a.Pressure:0.00} {a.Divisions}d · {b.Tag} {b.Divisions}d · {a.Rivals.Count} wars {a.Plan}");
                    if(a.Aim!="" && args.Contains("--aims"))
                    {
                        var status=sim.StudyCampaign(a,sim.C(a.Aim));
                        WriteLine($"  staging {status.Summary} {status.Wait}");
                    }
                }
                continue;
            }
            announced=true;
            var units=a.Armies.Where(u=>u.Theatre==enemy).ToArray();
            var present=units.Where(u=>Map[u.At].Adjacent.Any(i=>sim.R(i).Control==enemy)).ToArray();
            if(args.Contains("--aims"))
            {
                var op=w.For(side);
                var goals=sim.Objectives(a,b).Take(4);
                WriteLine($"  mission {sim.Today} {op.Stage} {op.Preparation:P0} {op.Waiting} {op.Reason} · {op.LastResult}");
                WriteLine("  options "+string.Join(" ",goals.Select(g=>$"{g.Name} {g.Score:0.0} @ {g.Distance:0}km")));
            }
            if(args.Contains("--traffic"))
            {
                var hot=sim.BusyStations(a).Where(s=>s.Share<1).ToArray();
                int supplied=present.Count(u=>u.Org>.4 && u.Supply>.52 && u.To==0);
                int ready=units.Count(u=>u.Duty=="reserve");
                var worst=string.Join("  ",hot.Take(4).Select(s=>
                    $"{s.Name}({s.Demand:0.0}/{s.Capacity:0.0}, {s.Share:P0})"));
                var troops=units.GroupBy(u=>u.At).OrderByDescending(g=>g.Sum(u=>u.Divisions)).Take(5);
                var stacks=string.Join("  ",troops.Select(g=>
                    $"{Map[g.Key].Name}×{g.Sum(u=>u.Divisions)} s{g.Average(u=>u.Supply):0.00} o{g.Average(u=>u.Org):0.00}"));
                int fronts=a.Armies.Count(u=>u.Duty=="guard");
                int repairs=a.Building.Count(g=>g.Kind is "port" or "rail" or "repair");
                WriteLine($"  {sim.Today} {supplied}/{present.Length} fit · {ready} reserves · {fronts} guards · {repairs} projects · {hot.Length} overloaded {worst}");
                WriteLine($"  {stacks}");
                if(sim.D%84==0)
                {
                    var weak=units.OrderBy(u=>u.Issued).Where(u=>u.Issued<.65).DistinctBy(u=>u.At).Take(4);
                    foreach(var unit in weak)
                    {
                        var line=sim.TraceSupply(a,unit.At);
                        WriteLine($"  #{unit.Id} {unit.Divisions} {unit.Duty} at {Map[unit.At].Name} {line.Distance:0} km {line.Delivery:P0}   "+
                            string.Join(" → ",line.Stations.Select(s=>$"{s.Name} {s.Demand:0}/{s.Capacity:0}")));
                    }
                }
            }
            string attacks=string.Join(" ",sim.S.Battles.Where(e=>e.War==w.Id).Select(e=>
                $"{(e.Attacker==side?"+":"-")}{Map[e.To].Name}({e.Attack/Math.Max(.1,e.Defense):0.00}/{e.Progress:0.0})"));
            var nearest=string.Join(" ",check.Take(2).Select(id=>$"{Map[id].Name} {DistanceTo(id,side):0}"));
            WriteLine($"{sim.Today} {w.EffortA:0}/{w.EffortB:0} units{units.Length} on{present.Length}/{AtBorder(side,enemy)} " +
                $"held{w.Occupied} goal{Map[w.For(side).Goal].Name} {w.For(side).Preparation:0.00} oil{a.Fuel:0} s{a.Supply:0.00} "+
                $"vp{a.VictoryLoss:0.00}/{b.VictoryLoss:0.00} {nearest} {a.Posture}/{b.Posture} bs{b.Supply:0.00} bo{b.Fuel:0} " +
                $"air{Simulation.ReadyPlanes(a):0}/{Simulation.ReadyPlanes(b):0} {attacks} · {b.Tag} {b.Divisions}d {b.Fielded:N0} {b.Guns:N0}g seat {Map[b.GovernmentAt].Name} capitulation {sim.BreakingPoint(b):0.00}");
        }
        sim.Validate();
        if(write>=0)sim.Save(args[write+1]);
        WriteLine($"{sim.Today} {sim.S.Ending} active {side}={a.Active} {enemy}={b.Active}");
        WriteLine($"Field checks · {battles} multi-day starts · {remote} remote leads · {impossible} non-adjacent attacks · {walks} steps · {voyages} voyages · {returns} repatriations · {displaced} invalid relocations");
        return remote+impossible+displaced>0?2:0;
    }
}
