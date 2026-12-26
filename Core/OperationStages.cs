using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed class OperationStage
{
    public int[] Goals=[];
}

public sealed partial class Simulation
{
    // Queued objectives are geographic orders, not scripted victories. Only
    // control of the current line by the same side can release the next one.
    public Result AddStage(Country side,int number,int start,int end=0)
    {
        var plan=S.FieldPlans.Find(p=>p.Tag==side.Tag && p.Id==number && p.Offensive && p.Finished<0);
        if(plan==null)return Result.No("请先选择一份未结束的进攻计划");
        if(start==0)
        {
            if(plan.Following.Count==0)return Result.No("没有可撤回的后续目标");
            var old=plan.Following[^1];
            plan.Following.RemoveAt(plan.Following.Count-1);
            return Result.Yes($"撤回末段 · {GoalLabel(old.Goals)}，当前命令保持不变");
        }
        if(plan.Following.Count>=8)return Result.No("最多可预先标绘八段后续目标");
        var goals=ObjectiveLine(start,end>0?end:start).ToArray();
        if(goals.Length is 0 or >96 || Controller(start).Tag!=plan.Enemy)
            return Result.No("请在同一对手境内选择连通的目标，单条目标线最多 96 格");
        var previous=plan.Following.Count==0?plan.Goals:plan.Following[^1].Goals;
        if(!previous.Any(i=>Connected(i,start)))return Result.No("两段目标之间没有连续的敌方陆地");
        if(goals.All(i=>plan.Goals.Contains(i) || plan.Following.Any(q=>q.Goals.Contains(i))))
            return Result.No("该目标已在计划中");
        plan.Following.Add(new(){Goals=goals});
        return Result.Yes($"计划 #{number}   第 {plan.Completed+plan.Following.Count+1} 段 · {GoalLabel(goals)}   控制前段后转进");
    }

    private void ShiftObjectives(Country side,FieldPlan p)
    {
        if(!p.Running || p.Following.Count==0 || !side.Hostile(p.Enemy))return;
        while(p.Following.Count>0 && p.Goals.All(i=>Allies(side,Controller(i))))
        {
            p.Completed++;
            p.Goals=p.Following[0].Goals;
            p.Following.RemoveAt(0);
            // Keep actual positions, stopped columns, field stocks, running
            // battles and rest clocks. Reassign destinations at staff review.
            p.Note=$"第 {p.Completed} 段完成，转向{GoalLabel(p.Goals)}";
        }
    }
}

public sealed partial class Desk
{
    private Reply StageDesk()
    {
        int id=Number(1,1);
        if(_args.Length is <3 or >4 || Key(2)=="undo" && _args.Length!=3)
            return Reply.No("phase 计划号 目标 [终点] 或 phase 计划号 undo");
        var result=Key(2)=="undo"?Game.AddStage(Me,id,0):Game.AddStage(Me,id,Loc(2),Arg(3)==""?0:Loc(3));
        return result.Ok?Reply.Yes(result.Message,Game.Inspect(S.FieldPlans.Single(p=>p.Id==id))):result;
    }
}
