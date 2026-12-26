using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    // The displayed route and the first field to attack share one path
    // through the opponent's ground. A third country is never a shortcut.
    public int[] AssaultPath(int start,int goal,string opponent)
    {
        if(start<=0 || goal<=0 || start>=Map.Length || goal>=Map.Length ||
            Controller(goal).Tag!=opponent || Controller(start).Tag==opponent)return [];
        if(Map[start].Adjacent.Contains(goal))return [goal];
        var enemy=Controller(goal);
        TraceAxis(enemy,start,double.PositiveInfinity,goal);
        return AxisPath(start,goal);
    }

    // Direct orders have first refusal every hour. A drawn operation can
    // start on the same watch, without waiting for the national staff cycle.
    private void ExecutePlans()
    {
        if(S.FieldPlans.Count==0)return;
        bool due=false;
        foreach(var p in S.FieldPlans)
            if(p.Running && p.NextReview<=D && C(p.Tag).Hostile(p.Enemy)){due=true;break;}
        if(due)GuidePlans(prompt:true);
        foreach(var p in S.FieldPlans)
        {
            if(!p.Running || p.Finished>=0 || p.ExecuteAt>TotalHours)continue;
            if(p.ExecuteAt>0){p.ExecuteAt=0;p.Note="已到预定时刻，按战线展开进攻。";}
            var side=C(p.Tag);
            if(p.ContactLost || !side.Hostile(p.Enemy) || Conflict(p.Tag,p.Enemy) is not {} war)continue;
            var enemy=C(p.Enemy);
            if(p.Kind=="thrust"){ExecuteBreakthrough(p,war,side,enemy);continue;}
            foreach(var u in side.Armies)
            {
                if(u.FieldPlan!=p.Id || u.Order!="plan" || !u.Executing || !CanPush(u,D) ||
                    u.Afloat || u.Withdrawing(D) || u.Route.Count!=0 || !p.Line.Contains(u.At) ||
                    InAction(u.Id) || Pinned(u.At) || !HostileBase(side,enemy,u.At) ||
                    u.Objective==0 || Controller(u.Objective)!=enemy || CheckAdvance(side,u)!=Delay.None)continue;
                // A circuitous approach can turn away from the final goal
                // to avoid a fort. Only a legal continuous road can do so.
                if(!FacesObjective(u.At,u.Objective))continue;
                int next=AssaultPath(u.At,u.Objective,p.Enemy).FirstOrDefault();
                if(next==0){p.Note=$"{At(u.At)}到目标的陆路已中断，请调整战线。";continue;}
                if(Pinned(next))
                {
                    var active=S.Battles.Find(b=>b.To==next && b.Attacker==p.Tag);
                    if(active!=null && u.LastCombat<D && FieldArmy(side,active.Lead) is {} lead &&
                        SharedAdvance(lead,u))active.Reassemble=true;
                    continue;
                }
                Begin(war,side,enemy,u.At,next,u,false);
            }
        }
    }
}
