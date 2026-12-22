using System.Diagnostics;
using System.Globalization;
using IronFront.Core;
using static IronFront.Core.Catalog;

// Observer experiments deliberately live outside the simulation. Historical
// checkpoints are measurements, never inputs to AI or battle resolution.
internal static class Campaign
{
    private static string Stamp(int day)=>day<0?"—":Format(day);

    internal static int Run(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        bool audit=args.Contains("--audit");
        const string header="seed,scenario,china,poland,world,france,eastern,moscow,volga,highWater,germany,japan,end,result,stories,elapsed";
        Console.WriteLine(header);
        var seeds=args.Skip(1).Where(a=>!a.StartsWith("--")).Select(int.Parse).ToArray();
        if(seeds.Length==0)seeds=[1936];
        foreach(int seed in seeds)
        {
            var control=args.Contains("--neutral")?"GER":"";
            var sim=new Simulation(seed,control);
            string scenario=control==""?"observe":"neutral";
            if(args.Contains("--abundance"))
            {
                // Test a large alternative domestic source. This substitution
                // does not force any decision or battlefield result.
                scenario="abundance";
                sim.C("GER").BaseOil+=135;
            }
            var sw=Stopwatch.StartNew();
            var s=sim.S;
            int stop=Day("1949-01-01");
            while(sim.D<stop && s.EndDay<0)
            {
                sim.Advance(Math.Min(28,stop-sim.D),g=>g.S.EndDay>=0);
                sim.Validate();
                if(audit)Audit(sim);
            }
            War? War(string a,string b)=>s.Wars.FirstOrDefault(w=>w.A==a && w.B==b);
            var east=War("GER","SOV");
            string Battle(string location)=>Stamp(east?.Milestones.GetValueOrDefault("repulse/"+location,-1)??-1);
            Console.WriteLine(string.Join(',',seed,scenario,
                Stamp(War("JAP","CHI")?.Start??-1),Stamp(War("GER","POL")?.Start??-1),
                Stamp(s.WorldWarDay),Stamp(sim.C("FRA").DefeatedDay),Stamp(east?.Start??-1),
                Battle("莫斯科"),Battle("斯大林格勒"),east?.HighWater??0,
                Stamp(sim.C("GER").DefeatedDay),Stamp(sim.C("JAP").DefeatedDay),Stamp(s.EndDay),
                s.Ending,s.NextNotice-1,sw.Elapsed.TotalSeconds.ToString("0.00")));
        }
        return 0;
    }
    private static void Audit(Simulation sim)
    {
        var g=sim.C("GER");
        var east=sim.Conflict("GER","SOV");
        if(sim.Date.Month==1 && sim.Date.Day<29)
            foreach(string tag in new[]{"GER","SOV","JAP","USA","ENG"})
            {
                var nation=sim.C(tag);
                Console.Error.WriteLine($"@ {sim.Date.Year} {tag} pop{nation.Population/1e6:0} army{nation.Divisions} active{nation.Fielded/1000:0}k"+
                    $" rear{nation.SecurityFraction:P0} held{nation.OccupiedPopulation/1e6:0}M reserve{nation.Reserves/1000:0}k"+
                    $" loss{nation.Losses/1000:0}k air{Simulation.ReadyPlanes(nation):0}/{nation.Aircraft:0} navy{nation.Ships:0} sea{nation.SeaAccess:P0} fuel{nation.Fuel:0}");
            }
        if(!g.Active)return;
        string trade=string.Join(" ",sim.S.Agreements.Where(a=>a.A=="GER" && a.Kind=="trade" && a.Goods=="oil")
            .Select(a=>$"{a.B}:{a.Delivered:0.0}/{a.Amount:0.0}"));
        var line=sim.S.Battles.Where(b=>b.War==east?.Id).Select(b=>$"{b.Attacker}{sim.At(b.To)}{b.Attack/Math.Max(.1,b.Defense):0.0}");
        if(east is {PlanA.Active:true})
            Console.Error.WriteLine($"# {sim.Today} {sim.At(east.PlanA.Staging)} → {sim.At(east.PlanA.Goal)} {east.PlanA.Stage} {east.PlanA.Preparation:P0} {east.PlanA.Setbacks} {east.PlanA.Reason}");
        Console.Error.WriteLine($"{sim.Today} {g.Posture,-8} oil {g.Fuel,6:0} extract {Simulation.Extraction(g,"oil"),5:0.0}"+
            $" demand {g.Consumption,5:0.0} synth {g.StoredOil:0.0} sea {g.SeaAccess:0.00} supply {g.Supply:0.00}"+
            $" vp {g.VictoryLoss:0.00} {east?.Occupied??0} {east?.EffortA:0}/{east?.EffortB:0} {trade} | {string.Join(' ',line)}");
    }
}
