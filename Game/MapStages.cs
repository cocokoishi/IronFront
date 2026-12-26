using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private void UndoStage()
    {
        if(ActivePlan() is not {} p)return;
        var reply=Send($"phase {p.Id} undo");
        if(reply.Ok){ClearArmyTool();_tab=1;_page=0;}
    }

    private void StageSheet(FieldPlan p)
    {
        int first=p.Completed+1;
        string hint=p.Following.Count==0?"当前目标全部占领后，自动向下一段推进。":
            string.Join("\n",p.Following.Select((s,n)=>$"第 {first+n+1} 段    "+AtName(s.Goals[0])+
                (s.Goals.Length>1?" — "+AtName(s.Goals[^1]):"")));
        bool adding=_order=="phase";
        Button(Left,602,135,38,adding?"取消追加":"追加目标",()=>Order("phase"),
            "点击城市，或在同一对手境内拖动目标线。\n也可以在进攻线工具中按住 Shift 标绘。",adding,"flag",15);
        if(p.Following.Count==0)
            Small(Left+146,610,"控制当前目标后转向下一段",Muted,262);
        else
        {
            var next=p.Following[0].Goals;
            Button(Left+141,602,164,38,$"下段  {AtName(next[next.Length/2])}",
                ()=>CenterOn(next[next.Length/2]),hint,size:15);
            Button(Left+311,602,99,38,"撤回末段",UndoStage,"仅移除最后一条后续命令    Backspace",size:15);
        }
    }

    private void StageRoutes(FieldPlan plan,int first,Color ink)
    {
        if(plan.Following.Count==0 || plan.Finished>=0)return;
        int previous=first;
        int index=plan.Completed+1;
        void LabelStage(int tile,int number,Color tone)
        {
            var at=_map.Project(tile);
            if(!VisibleMap.HasPoint(at))return;
            var tag=Slot(at,26,24,Vector2.Up,4);
            if(tag.Size.X<=0)return;
            var origin=tag.Position;
            MapLeader(at,tag,tone);
            Bevel(origin.X,origin.Y,26,24,Ink,tone);
            CenterText(origin.X,origin.Y+2,26,number.ToString(),14,tone,_bold);
            HitArea(tag,$"第 {number} 段",()=>PickPlan(plan.Id),$"{AtName(tile)}   点击选中计划",()=>Alternate(tile),tile);
        }
        LabelStage(first,index,ink);
        foreach(var phase in plan.Following)
        {
            int goal=phase.Goals[phase.Goals.Length/2];
            var path=AxisCurve(plan,previous,goal);
            TraceHit(path);
            var future=Op(new Color("abcad3"),.88f);
            DrawRibbon(path,future,10);
            Trail(phase.Goals,future,true);
            LabelStage(goal,++index,future);
            previous=goal;
        }
    }
}
