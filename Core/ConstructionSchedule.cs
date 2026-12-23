namespace IronFront.Core;

public sealed record JobEstimate(int Number,string Kind,int At,double Done,double Budget,double Daily,int Days);

public sealed partial class Simulation
{
    // Work is assigned in queue order, with a ceiling of 20 per project.
    // Jump from one estimated handover to the next instead of simulating
    // years of unobserved politics and staffing changes for a tooltip.
    public JobEstimate[] ConstructionSchedule(Country c,string additional="",int at=0,int quantity=1)
    {
        var numbers=Enumerable.Range(0,c.Building.Count).Where(i=>Controller(c.Building[i].At)==c).ToList();
        var orders=numbers.Select(n=>c.Building[n]).ToList();
        if(additional!="" && CanBuild(c,additional,at,quantity).Ok)
            for(int i=0;i<quantity;i++){orders.Add(new(){Kind=additional,At=at});numbers.Add(c.Building.Count+i);}
        int count=orders.Count;
        var jobs=new JobEstimate[count];
        var left=new double[count];var pace=new double[count];
        for(int i=0;i<count;i++)left[i]=Math.Max(0,BuildCost(orders[i])-orders[i].Done);
        double capacity=CivilCapacity(c)*1.38;
        bool fast=S.InstantBuild && S.Player==c.Tag;
        int finished=0,elapsed=0;
        while(finished<count)
        {
            double available=capacity;
            int span=int.MaxValue;
            for(int i=0;i<count;i++)
            {
                if(jobs[i]?.Days>0)continue;
                double work=pace[i]=Math.Min(20,available);
                available-=work;
                var job=orders[i];
                jobs[i]??=new(numbers[i]+1,job.Kind,job.At,job.Done,BuildCost(job),work,0);
                if(work<=0)continue;
                span=Math.Min(span,fast?1:Math.Max(1,(int)Math.Ceiling(left[i]/work-1e-10)));
            }
            if(span==int.MaxValue)break;
            elapsed+=span;
            for(int i=0;i<count;i++)
            {
                if(jobs[i].Days>0 || pace[i]<=0)continue;
                left[i]-=pace[i]*span;
                if(left[i]>1e-7 && !fast)continue;
                jobs[i]=jobs[i] with {Days=elapsed};finished++;
            }
        }
        return jobs;
    }
}
