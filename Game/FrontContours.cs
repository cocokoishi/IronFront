using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    // The inside of an oriented edge is always on the right, so two
    // opposing staffs can draw their own side of exactly the same border.
    private readonly record struct Rim(int From,int To,int Across);
    private readonly Dictionary<int,List<Rim>> _faces=[];
    private const int Pitch=Width+1;
    private List<Rim> SurveyRim(int tile)
    {
        if(_faces.TryGetValue(tile,out var cached))return cached;
        var edges=_faces[tile]=[];
        if(_map.Strips[tile] is not {} rows)return edges;
        void Test(int a,int b,int x,int y)
        {
            int other=_map.Id(x,y);
            if(other!=tile && other>0)edges.Add(new(a,b,other));
        }
        foreach(var row in rows)
        {
            int y=row.Start/Width,x=row.Start%Width,end=row.End-y*Width;
            int at=y*Pitch+x;
            Test(at+Pitch,at,x-1,y);
            for(;x<end;x++,at++)
            {
                Test(at,at+1,x,y-1);
                Test(at+Pitch+1,at+Pitch,x,y+1);
            }
            Test(at,at+Pitch,end,y);
        }
        return edges;
    }

    private readonly record struct PlanTrace(int Plan,Vector2[] Path);
    private readonly List<PlanTrace> _planTraces=[];
    private int _tracing;
    private void TraceHit(Vector2[] points)
    {
        if(_tracing!=0 && points.Length>=2)_planTraces.Add(new(_tracing,points));
    }
    private int PlanUnder(Vector2 mouse)
    {
        if(Player==null || _screen!=Screen.Campaign || _atlasOnly || _modal!="" ||
            _map.Mode is 6 or WarTable.NavalMode || _order!="")return 0;
        if(UseChart)mouse-=_chartOffset-_startOffset;
        int choice=0;
        float best=9*9;
        foreach(var line in _planTraces)
        {
            var points=line.Path;
            for(int j=1;j<points.Length;j++)
            {
                var a=points[j-1];var v=points[j]-a;
                float t=Math.Clamp((mouse-a).Dot(v)/Math.Max(.01f,v.LengthSquared()),0,1);
                float error=mouse.DistanceSquaredTo(a+v*t);
                if(error<best){choice=line.Plan;best=error;}
            }
        }
        return choice;
    }
    private bool PickPlan(int id)
    {
        var plan=S.FieldPlans.Find(f=>f.Id==id && f.Tag==S.Player);
        if(plan==null)return false;
        if(_singleClick && ArmyTools){Rejoin(plan.Id);return true;}
        var status=Game.Inspect(plan);
        var columns=status.Units.Length==0?status.Detached:status.Units;
        if(columns.Length==0)return false;
        SelectForces(columns,false,_extend);_tab=1;
        RequestRedraw();return true;
    }

    // Join texel edges in map coordinates. Smooth once before the 3D
    // projection. Filtering the projected screen instead would make the
    // front float over the hills when the camera turns.
    private bool TraceFront(int[] sites,string enemy,Color ink,bool drafting,bool staff=false)
    {
        if(enemy=="" || sites.Length==0)return false;
        var links=new Dictionary<int,List<int>>();
        var incoming=new HashSet<int>();
        var bounds=VisibleMap.Grow(235);
        foreach(int at in sites)
        {
            if(Game.Controller(at).Tag==enemy)continue;
            if(!bounds.HasPoint(_map.Project(at)) && !Map[at].Adjacent.Any(i=>
                Game.Controller(i).Tag==enemy && bounds.HasPoint(_map.Project(i))))continue;
            foreach(var edge in SurveyRim(at))
            {
                if(Game.Controller(edge.Across).Tag!=enemy)continue;
                if(!links.TryGetValue(edge.From,out var list))links[edge.From]=list=[];
                list.Add(edge.To);incoming.Add(edge.To);
            }
        }
        if(links.Count==0)return false;
        var strip=new List<Vector2>();
        var visible=new List<Vector2>();
        void Paint(int first)
        {
            strip.Clear();int now=first;
            while(links.TryGetValue(now,out var choices) && choices.Count>0)
            {
                strip.Add(new(now%Pitch,now/Pitch));
                now=choices[^1];choices.RemoveAt(choices.Count-1);
                if(now==first)break;
            }
            if(strip.Count==0)return;
            strip.Add(new(now%Pitch,now/Pitch));
            visible.Clear();
            float offset=staff?4f:3.4f;
            for(int i=0;i<strip.Count;i++)
            {
                int last=strip.Count-1;
                var before=strip[Math.Max(0,i-1)];var after=strip[Math.Min(last,i+1)];
                var site=strip[i];
                if(i>0 && i<last)
                    site=(site*4+(before+after)*3+strip[Math.Max(0,i-2)]+strip[Math.Min(last,i+2)])/12;
                var pos=_map.Project(site.X,site.Y,_map.Ground(site.X,site.Y));
                if(pos.X< -90000)return;
                if(i==last || visible.Count==0 || visible[^1].DistanceSquaredTo(pos)>5)visible.Add(pos);
            }
            if(visible.Count<2)return;
            var stroke=visible.ToArray();
            for(int i=0;i<stroke.Length;i++)
            {
                var right=-visible[Math.Max(0,i-1)].DirectionTo(visible[Math.Min(visible.Count-1,i+1)]).Orthogonal();
                stroke[i]+=right*offset;
            }
            float thick=staff?4:5.6f;
            _pen.DrawPolyline(stroke,Op(Black,.76f),thick+3,true);
            _pen.DrawPolyline(stroke,ink,thick,true);
            _pen.DrawPolyline(stroke,Op(White,.34f),1.2f,true);
            TraceHit(stroke);
            float gap=8;
            for(int i=1;i<stroke.Length;i++)
            {
                var a=stroke[i-1];var b=stroke[i];float length=a.DistanceTo(b);
                if(length>900)continue;
                var d=a.DirectionTo(b);
                while(gap<length)
                {
                    var pt=a+d*gap;gap+=staff?29:23;
                    var post=pt-d.Orthogonal()*(staff?6:9);
                    _pen.DrawLine(pt,post,Op(Black,.76f),5,true);
                    _pen.DrawLine(pt,post,ink,3,true);
                    if(drafting)Dot(pt.X,pt.Y,2,Paper);
                }
                gap-=length;
            }
            if(staff || now==first || stroke.Length<3)return;
            foreach(var point in new[]{stroke[0],stroke[^1]})
            {
                Dot(point.X,point.Y,8,Ink);Ring(point.X,point.Y,7,ink,3);
                Dot(point.X,point.Y,3,drafting?White:ink);
            }
        }
        foreach(int start in links.Keys)if(!incoming.Contains(start))Paint(start);
        foreach(var pair in links)while(pair.Value.Count>0)Paint(pair.Key);
        return true;
    }
}
