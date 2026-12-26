using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private readonly Dictionary<(int plan,int start,int end),int[]> _axesOnMap=[];
    private (GameState? state,int day,int revision) _axesTime;

    private Vector2[] AxisCurve(FieldPlan p,int start,int goal)
    {
        var stamp=(S,S.Day,S.Revision);
        if(_axesTime!=stamp){_axesOnMap.Clear();_axesTime=stamp;}
        if(!_axesOnMap.TryGetValue((p.Id,start,goal),out var path))
        {
            bool future=Game.Controller(start).Tag==p.Enemy;
            path=future?Game.ObjectiveLine(start,goal).Skip(1).ToArray():Game.AssaultPath(start,goal,p.Enemy);
            _axesOnMap[(p.Id,start,goal)]=path;
        }
        return CurveThrough(start,goal,path);
    }

    private Vector2[] CurveThrough(int start,int goal,int[] path)
    {
        var a=_map.Project(start);var b=_map.Project(goal);
        float length=a.DistanceTo(b);
        if(length<20 || length>4000 || !VisibleMap.Grow(600).HasPoint(a) && !VisibleMap.Grow(600).HasPoint(b) &&
            !VisibleMap.Intersects(new Rect2(a,b-a).Abs().Grow(40)))return [];
        if(path.Length<2)
        {
            var result=new Vector2[21];
            for(int i=0;i<result.Length;i++)result[i]=PlanPoint(a,b,i/20f);
            return result;
        }
        // Round the corners of the actual ordered road. A sharp turn at
        // a river or mountain pass remains visible as the camera rotates.
        var pts=new List<Vector2>{a};
        var here=a;
        for(int i=0;i<path.Length-1;i++)
        {
            var bend=_map.Project(path[i]);
            var end=bend.Lerp(_map.Project(path[i+1]),.5f);
            if(here.DistanceTo(end)>2200)return [];
            for(int j=1;j<=8;j++)
            {
                float t=j/8f;
                pts.Add(here.Lerp(bend,t).Lerp(bend.Lerp(end,t),t));
            }
            here=end;
        }
        pts.Add(b);
        return [..pts];
    }

    private void PlanRibbon(FieldPlan plan,int from,int to,Color ink,bool selected)
    {
        var points=AxisCurve(plan,from,to);
        TraceHit(points);
        DrawRibbon(points,ink,selected?plan.Kind=="thrust"?15:23:11);
    }

    private void DrawRibbon(Vector2[] points,Color ink,float breadth)
    {
        if(points.Length<2 || points.Any(p=>p.X< -90000))return;
        float distance=0;
        for(int i=1;i<points.Length;i++)distance+=points[i].DistanceTo(points[i-1]);
        float width=Math.Min(breadth,distance*.14f);
        if(width<3)return;
        int j=points.Length-1;
        var end=points[j];
        float clip=Math.Min(distance*.41f,width*1.65f+7);
        for(;j>1;j--)
        {
            float step=points[j].DistanceTo(points[j-1]);
            if(clip<step)break;
            clip-=step;
        }
        var shaft=points[..(j+1)];
        shaft[j]=points[j].MoveToward(points[j-1],clip);
        var knee=shaft[j];var direction=knee.DirectionTo(end);
        var wing=direction.Orthogonal();
        var tip=end-direction*Math.Min(6,width*.35f);
        _pen.DrawPolyline(shaft,Op(Black,.64f*ink.A),width+5f,true);
        _pen.DrawPolyline(shaft,ink,width+2f,true);
        _pen.DrawPolyline(shaft,Op(ink.Darkened(.30f),ink.A*.86f),width-2,true);
        if(width>8)_pen.DrawPolyline(shaft,Op(ink.Lightened(.10f),ink.A*.78f),width*.52f,true);
        Tri(tip+direction*4,knee-direction*2+wing*(width+4),knee-direction*2-wing*(width+4),Op(Black,ink.A*.9f));
        Tri(tip,knee-direction+wing*width,knee-direction-wing*width,ink);
        Tri(tip-direction*3,knee+wing*width*.63f,knee-wing*width*.63f,Op(ink.Darkened(.22f),ink.A*.86f));
    }
    private void Sweep(Vector2[] path,float now,Color tint)
    {
        if(path.Length<2 || path.Any(p=>p.X< -90000))return;
        float gap=Mathf.PosMod(now*40,36)+9;
        for(int i=1;i<path.Length;i++)
        {
            var a=path[i-1];var b=path[i];float length=a.DistanceTo(b);
            var d=a.DirectionTo(b);var wing=d.Orthogonal()*4;
            while(gap<length)
            {
                var at=a+d*gap;gap+=36;
                if(!Full.HasPoint(at) || path[^1].DistanceTo(at)<30)continue;
                _pen.DrawLine(at-d*5+wing,at,tint,2.3f,true);
                _pen.DrawLine(at-d*5-wing,at,tint,2.3f,true);
            }
            gap-=length;
        }
    }

    private void StaffFronts()
    {
        foreach(var war in Game.Fighting)
        {
            Draw(war,war.A,war.B);Draw(war,war.B,war.A);
        }
        void Draw(War war,string tag,string foe)
        {
            var plan=war.For(tag);
            if(plan.Fronts.Count==0 || !Game.SharesGround(Game.C(tag)))return;
            foreach(var front in plan.Fronts)
            {
                int start=front.Anchor;
                var origin=_map.Project(start);
                var ink=tag==war.A?new Color("eca564"):new Color("73d8d0");
                bool active=front.Orders.Any(o=>o.State is "active" or "queued");
                var mask=Op(ink,active?.94f:.67f);
                TraceFront(front.Line,foe,mask,false,true);
                foreach(var axis in front.Orders)
                {
                    if(axis.State is not ("active" or "queued"))continue;
                    var at=_map.Project(axis.From);var end=_map.Project(axis.To);
                    if(!VisibleMap.HasPoint(at) && !VisibleMap.HasPoint(end))continue;
                    if(axis.State=="queued")Arrow(at,end,Op(ink,.82f),true);
                    else if(_map.Zoom<2.6f)Arrow(at,end,ink);
                }
                if(!VisibleMap.HasPoint(origin))continue;
                if(plan.Active && plan.Staging==start && front.Goal==plan.Goal)
                {
                    var path=CurveThrough(start,front.Goal,plan.Path);
                    DrawRibbon(path,Op(ink,plan.Advancing?.92f:.65f),plan.Advancing?17:11);
                }
                if(_map.Zoom<1 || !active && (_map.Zoom<2.6f || front.Strength<4))continue;
                string text=Simulation.FrontPhase(front);
                if(text.StartsWith("待发 "))text="待发 "+text[^5..];
                string caption=$"{text}  {front.Ready}/{front.Strength} 师";
                float width=Measure(_bold,14,caption)+55;
                var slot=Slot(origin,width,29,tag==war.A?Vector2.Left:Vector2.Right,3);
                if(slot.Size.X<1)continue;
                MapLeader(origin,slot,ink);
                float x=slot.Position.X,y=slot.Position.Y;
                Bevel(x,y,width,29,Op(Ink,.97f),ink,true);
                Flag(tag,x+5,y+5,31,19);
                LabelAt(x+43,y+3,caption,14,Bone,width-47,_bold);
                HitArea(slot,"参谋部战线 "+tag,()=>OpenWarBriefing(war),
                    $"{Name(tag)}  对  {Name(foe)}\n"+Game.DescribeFront(front)+"\n点击查看战区",()=>Alternate(start),start);
            }
        }
    }
}
