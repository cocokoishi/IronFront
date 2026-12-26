using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private static readonly Color PlanGreen=new("78c8a1"),PlanGold=new("efc26f");
    private bool ShouldShowPlan(FieldPlan plan,Army[] members)
    {
        if(members.Length==0 || plan.Finished>=0 && S.Day-plan.Finished>9)return false;
        if(_map.Mode==5)return true;
        return plan.Tag==S.Player;
    }
    // The static arrow and its moving chevrons share one live objective.
    // A multi-tile operation must not point back at a liberated centre.
    private (int start,int goal) PlanAxis(FieldPlan plan,Army[] members)
    {
        int goal=0,center=plan.Goals.Length/2,best=int.MaxValue;
        for(int i=0;i<plan.Goals.Length;i++)
        {
            int delta=Math.Abs(i-center);
            if(delta>=best || Game.Controller(plan.Goals[i]).Tag!=plan.Enemy)continue;
            goal=plan.Goals[i];best=delta;
        }
        int start=plan.Pivot>0?plan.Pivot:plan.Line[plan.Line.Length/2];
        if(plan.Running && goal>0 && plan.Pivot==0)
            foreach(var u in members)
                if(u.To==0 && !u.Withdrawing(S.Day) && plan.Line.Contains(u.At) &&
                    Distance(u.At,goal)<Distance(start,goal))start=u.At;
        return (start,goal);
    }
    private void FieldInk()
    {
        _planTraces.Clear();_tracing=0;
        if(_map.Zoom<.55)return;
        if(_map.Mode==5)StaffFronts();
        if(S.FieldPlans.Count==0)return;
        foreach(var plan in S.FieldPlans)
        {
            if(!Game.C(plan.Tag).Active || Player!=null && S.Fog && !Game.Allies(Side,Game.C(plan.Tag)))continue;
            var members=Game.C(plan.Tag).Armies.Where(a=>a.FieldPlan==plan.Id).ToArray();
            if(members.Length==0)members=Game.C(plan.Tag).Armies.Where(a=>a.ReturnPlan==plan.Id).ToArray();
            if(!ShouldShowPlan(plan,members))continue;
            bool selected=members.Any(a=>_team.Contains(a.Id));
            var ink=Ribbon(members[0].Leader).Lightened(.21f);
            if(plan.Tag==S.Player && selected)ApproachRoutes(plan,members,ink);
            _tracing=plan.Tag==S.Player?plan.Id:0;
            float opacity=selected?.98f:_team.Count>0?.44f:.79f;
            var destination=plan.Running && plan.ExecuteAt<=Game.TotalHours && Game.C(plan.Tag).Hostile(plan.Enemy)?
                new Color("f07952"):PlanGold;
            int start=plan.Line[plan.Line.Length/2];
            if(selected && (plan.Wings.Length>0 || plan.Corridor.Length>0))FlankMarks(plan,members,Op(ink,.9f));
            if(plan.Kind=="guard")GuardMarks(plan.Line,Op(ink,opacity),false);
            else if(!TraceFront(plan.Line,plan.Enemy,Op(ink,opacity),false))
            {
                if(plan.Kind=="border" || plan.Line.Zip(plan.Line.Skip(1)).Any(p=>!Map[p.First].Adjacent.Contains(p.Second)))
                    FrontStroke(plan.Line,Op(ink,opacity),false);
                else Trail(plan.Line,Op(ink,opacity),false);
            }
            if(plan.Offensive && plan.Goals.Length!=0)
            {
                var axis=PlanAxis(plan,members);
                start=axis.start;
                if(axis.goal>0 && plan.Finished<0 && !plan.ContactLost)
                    PlanRibbon(plan,start,axis.goal,Op(destination,opacity),selected);
                Trail(plan.Goals,Op(axis.goal==0?PlanGreen:destination,opacity),true);
                if(selected && axis.goal>0)StageRoutes(plan,axis.goal,destination);
            }
            _tracing=0;
            if(!selected && (_map.Zoom<1.55 || _team.Count>0))continue;
            var anchor=_map.Project(start);
            if(!VisibleMap.HasPoint(anchor))continue;
            var status=Game.Inspect(plan);
            string caption=status.ExecuteAt>Game.TotalHours?$"#{plan.Id}   黎明发起   还有 {status.ExecuteAt-Game.TotalHours} 时":
                status.Units.Length==0?$"#{plan.Id}   等待归队   {status.Detached.Length} 军":
                plan.Kind=="guard"?$"区域防卫   {status.Ready}/{status.Divisions} 师就位":
                plan.Offensive && plan.Started>=0?$"#{plan.Id}   {status.Phase}   {status.Divisions} 师   目标 {status.Taken}/{status.Goals.Length}":
                $"#{plan.Id}   {status.Phase}   {status.Divisions} 师   {status.Preparation:P0}";
            float w=Measure(_bold,14,caption)+26;
            var slot=Slot(anchor,w,29,Vector2.Down,3);
            if(slot.Size.X==0)continue;
            MapLeader(anchor,slot,ink);
            float x=slot.Position.X,y=slot.Position.Y;
            Bevel(x,y,w,29,Op(Ink,.97f),ink,true);
            Box(x+2,y+2,4,25,ink);
            LabelAt(x+12,y+3,caption,14,Bone,w-16,_bold);
            HitArea(slot,"查看计划 "+plan.Id,()=>
            {
                if(_order!=""){Select(start);return;}
                if(plan.Tag==S.Player)PickPlan(plan.Id);else CenterOn(start);
            },$"{status.Mode} · {status.Title}\n{status.Note}\n单击选中计划   Ctrl + 单击编入选中部队",()=>Alternate(start),start);
        }
    }

    private void FlankMarks(FieldPlan plan,Army[] members,Color ink)
    {
        // The movement corridor is the road behind the arrow, not another
        // objective line. Distinguish an unguarded neck while planning relief.
        Vector2? last=null;
        foreach(int tile in plan.Corridor)
        {
            var pt=_map.Project(tile);
            if(last is {} from && pt.DistanceTo(from)<1650 &&
                (VisibleMap.HasPoint(pt) || VisibleMap.HasPoint(from)))
            {
                _pen.DrawLine(from,pt,Op(Ink,.8f),7,true);
                _pen.DrawDashedLine(from,pt,PlanGreen,4,9,true,true);
            }
            last=pt;
        }
        foreach(var u in members)
        {
            if(u.Order!="front")continue;
            var pt=_map.Project(u.Front>0?u.Front:u.At);
            if(!VisibleMap.HasPoint(pt))continue;
            Dot(pt.X,pt.Y,11,Ink);Ring(pt.X,pt.Y,10,ink,2);
            Icon("shield",pt.X,pt.Y,14,u.At==u.Front?PlanGreen:PlanGold);
        }
    }
    private void ApproachRoutes(FieldPlan plan,Army[] members,Color ink)
    {
        var drawn=new HashSet<(int,int)>();
        foreach(var unit in members)
        {
            if(unit.FieldPlan!=plan.Id || !_team.Contains(unit.Id) || unit.Route.Count==0)continue;
            int from=unit.At;
            var foot=_field.Seat(unit);
            var a=_map.Project(foot.X,foot.Y,_map.Ground(foot.X,foot.Y));
            foreach(int next in unit.Route)
            {
                var b=_map.Project(next);
                if(drawn.Add((from,next)) && a.DistanceTo(b) is >4 and <1800 &&
                    (VisibleMap.HasPoint(a) || VisibleMap.HasPoint(b)))
                {
                    bool sea=!Map[from].Adjacent.Contains(next);
                    _pen.DrawDashedLine(a,b,Op(Black,.72f),4,9,true,true);
                    _pen.DrawDashedLine(a,b,Op(sea?Blue:ink.Lightened(.22f),.93f),2,9,true,true);
                    if(!sea && a.DistanceTo(b)>42)
                    {
                        var d=a.DirectionTo(b);
                        var p=a.Lerp(b,.55f);
                        Tri(p+5*d,p-4*d+4*d.Orthogonal(),p-4*d-4*d.Orthogonal(),ink);
                    }
                }
                a=b;from=next;
            }
            if(VisibleMap.HasPoint(a))
            {
                Dot(a.X,a.Y,5,Ink);Ring(a.X,a.Y,4,ink,2.5f);
            }
        }
    }

    private void GuardMarks(int[] sites,Color ink,bool preview)
    {
        foreach(int id in sites)
        {
            var delta=_map.Project(id);
            if(!VisibleMap.HasPoint(delta))continue;
            float radius=Math.Clamp(15+_map.Zoom*1.8f,16,33);
            Ring(delta.X,delta.Y,radius,Op(Black,.76f),4.5f);
            Ring(delta.X,delta.Y,radius,ink,2.2f);
            if(preview)Icon("shield",delta.X,delta.Y,23,ink);
        }
    }

    private void FrontStroke(int[] ids,Color color,bool drafting)
    {
        if(ids.Length==0)return;
        var cells=ids.ToHashSet();
        foreach(int id in ids)
        {
            var left=_map.Project(id);
            foreach(int next in Map[id].Adjacent)
            {
                if(next<=id || !cells.Contains(next))continue;
                var right=_map.Project(next);
                if(left.DistanceTo(right)>1700 || !VisibleMap.Grow(120).HasPoint(left) && !VisibleMap.Grow(120).HasPoint(right))continue;
                TraceHit([left,right]);
                _pen.DrawLine(left,right,Op(Black,.78f),8,true);
                _pen.DrawLine(left,right,color,4.6f,true);
                if(drafting)_pen.DrawDashedLine(left,right,White,1.4f,7,true,true);
            }
            if(!VisibleMap.HasPoint(left))continue;
            if(id==ids[0] || id==ids[^1])
            {
                Ring(left.X,left.Y,8,Black,4);Ring(left.X,left.Y,8,color,2);
            }
            else Dot(left.X,left.Y,3.5f,color);
        }
    }

    private void Trail(int[] ids,Color color,bool offensive)
    {
        Vector2 left=_map.Project(ids[0]),point=left;
        for(int n=1;n<ids.Length;n++)
        {
            point=_map.Project(ids[n]);
            if(left.DistanceTo(point)<2000 && (VisibleMap.Grow(140).HasPoint(left) || VisibleMap.Grow(140).HasPoint(point)))
            {
                TraceHit([left,point]);
                _pen.DrawLine(left,point,Op(Black,.83f),9.5f,true);
                _pen.DrawLine(left,point,color,6,true);
                _pen.DrawLine(left,point,Op(White,.54f),1.1f,true);
                if(!offensive)
                {
                    var orth=left.DirectionTo(point).Orthogonal();
                    int count=(int)Math.Max(1,left.DistanceTo(point)/24);
                    for(int i=0;i<count;i++)
                    {
                        var tick=left.Lerp(point,(i+.5f)/count);
                        _pen.DrawLine(tick,tick+orth*10,Black,5,true);
                        _pen.DrawLine(tick,tick+orth*9,color,2.8f,true);
                    }
                }
            }
            left=point;
        }
        foreach(int n in new[]{ids[0],ids[^1]}.Distinct())
        {
            var at=_map.Project(n);
            if(!VisibleMap.HasPoint(at))continue;
            if(offensive)
            {
                Ring(at.X,at.Y,13,Black,5);Ring(at.X,at.Y,13,color,3);
                for(int t=0;t<4;t++)
                {
                    var v=Vector2.Right.Rotated(Mathf.Pi*t/2);
                    _pen.DrawLine(at+v*8,at+v*19,color,2.3f,true);
                }
            }
            else
            {
                Dot(at.X,at.Y,7,Black);Dot(at.X,at.Y,4.4f,color);
                _pen.DrawLine(at,at+Vector2.Up*22,Paper,2,true);
                Tri(at+new Vector2(0,-23),at+new Vector2(16,-18),at+new Vector2(0,-12),color);
            }
        }
    }
    private static Vector2 PlanPoint(Vector2 start,Vector2 end,float t)
    {
        var direction=start.DirectionTo(end);
        float bend=MathF.Min(76,start.DistanceTo(end)*.135f);
        return start.Lerp(end,t)+direction.Orthogonal()*Mathf.Sin(t*Mathf.Pi)*bend;
    }
    private void CampaignArrow(Vector2 start,Vector2 end,Color color,bool thrust,bool selected)
    {
        float length=start.DistanceTo(end);
        if(length<22 || length>2600)return;
        var points=new Vector2[21];
        for(int i=0;i<points.Length;i++)points[i]=PlanPoint(start,end,i/20f);
        DrawRibbon(points,color,selected?thrust?15:23:11);
    }
    private void MovingArrows(float seconds)
    {
        if(_map.Zoom<.55f || S.FieldPlans.Count==0 || Player==null)return;
        foreach(var p in S.FieldPlans)
        {
            if(p.Tag!=S.Player || !p.Running || p.ExecuteAt>Game.TotalHours || p.ContactLost || p.Goals.Length==0 || !Player.Hostile(p.Enemy))continue;
            var members=Side.Armies.Where(a=>a.FieldPlan==p.Id).ToArray();
            if(!ShouldShowPlan(p,members))continue;
            var (start,goal)=PlanAxis(p,members);
            if(goal==0)continue;
            Sweep(AxisCurve(p,start,goal),seconds,Paper);
        }
    }
}
