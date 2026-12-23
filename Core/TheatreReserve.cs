using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    private static bool AtDisposal(Army u)=>u.Theatre=="" && u.Duty=="reserve" &&
        u.Post==u.At && u.Order=="auto" && !InTransit(u);

    // A foreign front over a single pass or on a hostile beach is constrained
    // by both access and the opposing force. Credible reinforcements and visible
    // formations can raise the commitment. Do not impose a cap at home, on a
    // priority objective, or against another major on a continental front.
    private int ExpeditionLimit(Country side,Country enemy,List<Edge> edges,int center,
        bool home,double lift,int visitors)
    {
        if(!AI(side) || home || side.Divisions<32 || side.VictoryLoss>=.06 ||
            Distance(side.Capital,center)<500 || edges.Any(e=>R(e.To).Owner==side.Tag && !IsOverseas(side,e.To)))
            return 0;
        bool landing=double.IsFinite(lift);
        int width=edges.Select(e=>e.From).Distinct().Count();
        double estimate=StaffEstimate(side,enemy).Divisions.Estimate;
        if(!landing && (enemy.Def.GreatPower || estimate>=side.Divisions*.62))return 0;
        var line=edges.Select(e=>e.To).ToHashSet();
        int seen=0;
        foreach(var u in enemy.Armies)
            if(!u.Afloat && u.Retreat==null && line.Contains(u.At) && InSight(side,enemy,u.At))seen+=u.Divisions;
        double threat=Math.Max(seen,Math.Min(estimate,landing?3+lift:6+width*2.15))+visitors;
        double screen=3+Math.Min(1.45*width,threat+.45*width);
        double allowance=Math.Min(6+width*3.65,screen+threat*1.48);
        return (int)Math.Ceiling(Math.Max(allowance,5+(seen+visitors)*1.28));
    }

    // Allocate the forces left after guards, reserves and explicit orders.
    // Saturate a small front at most once and give the balance to the other
    // land fronts, preserving the original proportions between them.
    private static void LimitCommitments(Dictionary<string,double> weights,
        Dictionary<string,int> limits,Dictionary<string,int> axes,double force)
    {
        if(limits.Count==0 || force<=0)return;
        double original=weights.Values.Sum();
        var active=weights.Keys.Where(k=>axes[k]>0).ToHashSet();
        double remaining=active.Sum(k=>weights[k]);
        if(active.Count==limits.Count || remaining<=0)return;
        double pool=force*remaining/original;
        var limited=new Dictionary<string,double>();
        while(pool>0 && remaining>0)
        {
            var tag=active.FirstOrDefault(k=>limits.TryGetValue(k,out int cap) && weights[k]*pool>cap*remaining);
            if(tag==null)break;
            active.Remove(tag);
            remaining-=weights[tag];pool-=limits[tag];
            limited[tag]=original*limits[tag]/force;
        }
        if(active.Count==0 || limited.Count==0 || remaining<=0)return;
        foreach(string tag in active)weights[tag]*=original*pool/(force*remaining);
        foreach(var (tag,weight) in limited)weights[tag]=weight;
    }

    private void StandDown(Country side,Army u)
    {
        if(u.Host!="" || u.FieldPlan>0 || u.Order!="auto" || InTransit(u) ||
            InAction(u.Id) || Pinned(u.At) || u.Regrouping(D))return;
        // Never strip a contact. A surplus column behind a distant line can
        // physically march back to a supplied railhead on the home network.
        if(Map[u.At].Adjacent.Any(i=>side.Hostile(R(i).Control)))return;
        if(!Connected(u.At,side.Capital) && Distance(u.At,side.Capital)>450)
        {
            var yard=Lands(side.Tag).Where(i=>Map[i].IsHub && Connected(i,side.Capital) &&
                    R(i).Rail>=3 && R(i).Damage<.4 && !Pinned(i) &&
                    !Map[i].Adjacent.Any(n=>side.Hostile(R(n).Control)))
                .MinByOrDefault(i=>Distance(i,u.At)+Distance(side.Capital,i)*.36-
                    Math.Min(5,R(i).Rail)*16+side.Armies.Count(a=>a.Route.LastOrDefault(a.At)==i)*65);
            if(yard>0 && PostUnit(side,u,"",yard,"reserve",60))return;
        }
        PostUnit(side,u,"",u.At,"reserve",DeploymentInterval-1);
    }
}
