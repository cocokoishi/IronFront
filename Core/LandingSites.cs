using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    // A lightly guarded harbour may serve the same political objective.
    // Price only continuous inland approaches over publicly charted ground.
    // The beachhead still has to take and supply every intermediate field.
    private Dictionary<int,double> BeachRoads(Country side,Country enemy)
    {
        int goal=side.Priority>0 && Controller(side.Priority)==enemy?side.Priority:enemy.Capital;
        var distances=new Dictionary<int,double>();
        if(Controller(goal)!=enemy || !Harbors(enemy).Any(i=>i!=goal && Distance(i,goal)<425))
            return distances;
        var queue=new PriorityQueue<int,double>();
        distances[goal]=0;queue.Enqueue(goal,0);
        while(queue.TryDequeue(out int at,out double cost))
        {
            if(cost>distances[at])continue;
            foreach(int next in Map[at].Adjacent)
            {
                if(Controller(next)!=enemy)continue;
                double leg=Math.Max(24,Distance(at,next))*Map[at].Difficulty*(Map[at].River?1.07:1);
                double km=cost+leg;
                if(km>425 || distances.TryGetValue(next,out var old) && old<=km)continue;
                distances[next]=km;queue.Enqueue(next,km);
            }
        }
        return distances;
    }

    private static double AssaultStrength(Country side,Army unit,int available)
    {
        double divisions=Math.Min(8,Math.Min(available,unit.Divisions));
        double proficiency=unit.Type=="marines"?1.07:.72;
        return divisions*proficiency*unit.Strength*unit.Usable*(.5+.5*unit.Org)*(side.Has("landing")?1:.72);
    }

    private double FirstWave(Country side,Country enemy,InvasionLanding plan)
    {
        int home=HomeExcess(side,true);
        double force=0;
        foreach(var unit in side.Armies)
        {
            bool prepared=unit.Id==plan.Unit && unit.Duty=="landing" && unit.Order=="auto" &&
                !unit.Withdrawing(D) && unit.Theatre==enemy.Tag;
            if(!prepared && !LandingReserve(side,unit,enemy.Tag))continue;
            int available=prepared?unit.Divisions:Connected(side.Capital,unit.At)?home:RearDetachment(side,unit);
            if(available<1)continue;
            // Only one formation can be the initial assault column.
            force=Math.Max(force,AssaultStrength(side,unit,available));
        }
        return Math.Max(1,force);
    }

    private bool ReconsiderBeach(Country side,Country enemy,Army unit,InvasionLanding plan)
    {
        if(side.SeaTarget==plan.To || side.Priority==plan.To)return false;
        var report=ObserveBeach(side,plan.To);
        if(report.Confidence<.48 || report.Divisions==0)return false;
        double wave=AssaultStrength(side,unit,unit.Divisions);
        if(BeachRisk(side,enemy,plan.From,report,report.Divisions,wave)<2.85)return false;
        int port=plan.From,target=plan.To;
        SelectBeach(side,enemy,plan);
        if(plan.From==port && plan.To==target)return false;
        if(plan.To!=0)plan.Status=$"岸防报告有变，改由{At(plan.To)}登陆";
        return true;
    }

    private double BeachRisk(Country side,Country enemy,int source,BeachObservation report,
        double defenders,double wave)
    {
        int at=report.At;
        double ground=EstimatedApproach(side,enemy,source,at);
        double frontage=Math.Min(54,BaseWidth(at))/18d;
        double strength=Math.Min(wave,Math.Min(frontage,2*ChartedPort(at)));
        double risk=defenders*ground/Math.Max(.75,strength);
        // A repulse remains operational evidence after the tactical report
        // expires. New observations of an empty coast can supersede it.
        double setback=0;
        if(S.Timers.TryGetValue("landing-failed/"+side.Tag+"/"+at,out int last) &&
            !(report.Known && report.Divisions==0 && report.Confidence>=.5))
            setback=5*Limit(1-(D-last)/180d);
        return Math.Min(11,2.1*risk)+setback;
    }
}
