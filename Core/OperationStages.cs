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

    // An amendment belongs to the numbered operation, even if its first
    // phase finished between pressing and releasing the mouse. Never apply
    // an old handle to the new first phase.
    public Result Retarget(Country side,int number,int stage,int start,int end=0)
    {
        var p=S.FieldPlans.Find(x=>x.Id==number && x.Tag==side.Tag && x.Offensive && x.Finished<0);
        if(p==null)return Result.No("请选择一份尚未结束的进攻计划");
        int index=stage-p.Completed-1;
        if(index<0 || index>p.Following.Count)return Result.No("该段已完成或不存在，原命令保持不变");
        var goals=ObjectiveLine(start,end==0?start:end).ToArray();
        if(goals.Length is 0 or >96 || Controller(start).Tag!=p.Enemy)
            return Result.No("请在同一对手的连通陆地上标绘新目标，最多 96 格");
        int[] AtStage(int i)=>i==0?p.Goals:p.Following[i-1].Goals;
        if(AtStage(index).SequenceEqual(goals))return Result.No("目标没有变化");
        if(index>0 && !AtStage(index-1).Any(i=>Connected(i,start)) ||
            index<p.Following.Count && !AtStage(index+1).Any(i=>Connected(i,start)) ||
            index==0 && !p.Line.Any(i=>Friendly(side,i) && FacesObjective(i,start)))
            return Result.No("新目标与接触线或相邻阶段之间没有连续陆路");
        for(int i=0;i<=p.Following.Count;i++)
            if(i!=index && (goals.All(AtStage(i).Contains) || AtStage(i).All(goals.Contains)))
                return Result.No("另一阶段已包含该目标");
        if(index>0)p.Following[index-1].Goals=goals;
        else
        {
            p.Goals=goals;p.ContactLost=false;p.NextReview=D;
            // Active co-attackers keep the same bearing. The battle already
            // underway, its casualties and each road leg remain untouched.
            foreach(var u in side.Armies)
            {
                if(u.FieldPlan!=p.Id || u.Order!="plan")continue;
                int origin=Encounter(u.Id)?.To??u.Front;
                if(origin==0)origin=u.At;
                u.Objective=goals.MinBy(i=>Distance(origin,i));
            }
        }
        return Result.Yes($"计划 #{number}   第 {stage} 段改向{GoalLabel(goals)}，保留现有交战与行军");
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
    private Reply RetargetDesk()
    {
        if(_args.Length is <4 or >5)return Reply.No("retarget 计划号 段号 新目标 [终点]");
        int id=Number(1,1);
        var result=Game.Retarget(Me,id,Number(2,1),Loc(3),_args.Length==5?Loc(4):0);
        return result.Ok?Reply.Yes(result.Message,Game.Inspect(S.FieldPlans.Single(p=>p.Id==id))):result;
    }

    private Reply StageDesk()
    {
        int id=Number(1,1);
        if(_args.Length is <3 or >4 || Key(2)=="undo" && _args.Length!=3)
            return Reply.No("phase 计划号 目标 [终点] 或 phase 计划号 undo");
        var result=Key(2)=="undo"?Game.AddStage(Me,id,0):Game.AddStage(Me,id,Loc(2),Arg(3)==""?0:Loc(3));
        return result.Ok?Reply.Yes(result.Message,Game.Inspect(S.FieldPlans.Single(p=>p.Id==id))):result;
    }
}
