using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Army
{
    // Detached columns answer only to their current field order. Keep
    // a reference for explicit recall even after the last member departs.
    public int ReturnPlan;
}

public sealed partial class Simulation
{
    private void ManualOrder(Army unit)
    {
        int formation=unit.FieldPlan>0?unit.FieldPlan:unit.ReturnPlan;
        ResetOrder(unit);
        unit.ReturnPlan=formation>0 && S.FieldPlans.Exists(p=>p.Id==formation && p.Finished<0)?formation:0;
    }

    // Use exactly the same transaction for returning a detached column
    // and adding a fresh reserve by clicking on the line. A failed route
    // or a busy unit must leave all previous orders and timers intact.
    public Result Attach(Country side,int[] ids,int requested=0)
    {
        var group=side.Armies.Where(u=>ids.Contains(u.Id)).ToArray();
        if(!Deployable(side,group,ids))return Result.No("请选择本国现役部队");
        var orders=new List<(Army unit,Army draft,FieldPlan plan)>();
        var load=new Dictionary<(int plan,int tile),int>();
        foreach(var u in side.Armies)
        {
            if(u.FieldPlan==0 || ids.Contains(u.Id))continue;
            var key=(u.FieldPlan,u.Front>0?u.Front:u.Station);
            load[key]=load.GetValueOrDefault(key)+u.Divisions;
        }
        foreach(var u in group)
        {
            int id=requested>0?requested:u.ReturnPlan;
            var p=S.FieldPlans.Find(f=>f.Id==id && f.Tag==side.Tag && f.Finished<0);
            if(p==null)return Result.No($"#{u.Id} 没有可返回的计划，请指定有效的本国计划号");
            if(u.Afloat || u.Withdrawing(D) || InAction(u.Id))
                return Result.No($"#{u.Id} 暂时无法归队，其他命令保持不变");
            int target=0;
            List<int> route=[];
            // Prefer an open post within marching distance to packing
            // every reinforcement into the nearest friendly field.
            foreach(int at in p.Line.Where(i=>Friendly(side,i)).OrderBy(i=>
                Distance(u.At,i)+Math.Min(6,load.GetValueOrDefault((id,i)))*63))
            {
                if(u.At==at){target=at;break;}
                route=Route(side,u.At,at);
                if(route.Count>0){target=at;break;}
            }
            if(target==0)return Result.No($"#{u.Id} 无法抵达该战线，原命令已保留");
            int goal=p.Offensive?p.Goals.Where(i=>Controller(i).Tag==p.Enemy).MinByOrDefault(i=>Distance(i,target)):target;
            if(goal==0)return Result.No("目标已经易手，原命令已保留");
            var draft=u.Draft();
            ResetOrder(draft);
            draft.FieldPlan=id;draft.Order=p.Offensive?"plan":"front";
            draft.Theatre=p.Enemy;draft.Executing=p.Running;
            draft.Front=draft.Station=target;draft.Objective=goal;draft.Route=route;
            orders.Add((u,draft,p));
            load[(id,target)]=load.GetValueOrDefault((id,target))+u.Divisions;
        }
        foreach(var (unit,draft,plan) in orders)
        {
            unit.Accept(draft);plan.NextReview=D;
            ReviewContactOrder(unit);
        }
        RetireOrders();
        return Result.Yes($"{orders.Count} 军已编入战线，按计划状态集结");
    }
}
