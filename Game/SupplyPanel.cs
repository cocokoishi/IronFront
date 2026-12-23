using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private int _beforeSupply=-1;
    private readonly HashSet<int> _supplyPoints=[];
    private int[] _returnUnits=[];
    private void OpenSupplies(int target=0,bool center=false)
    {
        if(_panel!="supply")
        {
            _returnUnits=_panel=="army"?_team.ToArray():[];
            _beforeSupply=_map.Mode;
            Panel("supply");SetMode(3);
        }
        _tab=target>0?1:0;_page=0;
        if(target>0)_area=target;
        if(_area<=0 || !Game.Friendly(Side,_area))_area=Side.Capital;
        _map.Selected=_tab==1?_area:-1;
        _map.Dirty=true;
        if(center && target>0)
        {
            var line=Game.TraceSupply(Side,target);
            int first=line.Source>0?line.Source:target;
            var a=new Vector2(Map[first].X,Map[first].Y);
            var b=new Vector2(Map[target].X,Map[target].Y);
            var mid=a.Lerp(b,.5f);
            float span=Math.Max(1,Math.Max(Math.Abs(a.X-b.X),Math.Abs(a.Y-b.Y)*1.46f));
            _map.FramePoint(mid,new(907,443),Math.Clamp(656/span,.63f,6.5f),58,0);
        }
        RequestRedraw();
    }

    private static Color FreightInk(Simulation.SupplyStop stop)=>stop.Share<.74?Red:stop.Share<1?Gold:Green;
    private static string StopHint(Simulation.SupplyStop s)=>
        $"{s.Name} · {s.Role}\n每日需求 {s.Demand:0.0} 师   运力 {s.Capacity:0.0} 师   通过 {s.Share:P0}"+
        (s.At>0?$"\n铁路 {s.Rail}  港口 {s.Port}  损坏 {s.Damage:P0}":"\n各处海外港口共享运输船队");
    private void SupplyPane()
    {
        var c=Side;
        Button(Left,179,202,38,"全国运力",()=>OpenSupplies(),active:_tab==0,size:16);
        Button(Left+209,179,201,38,"沿线追踪",()=>OpenSupplies(_area>0?_area:c.Capital),active:_tab!=0,size:16);
        var all=_tab==0;
        Simulation.SupplyStop[] stops;
        var at=_area>0?_area:c.Capital;
        Picture(34,Rect(Left,227,Pane,94));
        Box(Left,227,Pane,94,Op(Black,.68f));
        if(all)
        {
            stops=Game.BusyStations(c);
            int count=stops.Count(s=>s.Share<1);
            int low=c.Armies.Where(u=>Game.UnitSupply(c,u)<.55).Sum(u=>u.Divisions);
            LabelAt(Left+13,235,$"{count} 处超载",21,count>0?Red:Green,194,_bold);
            Right(End-12,239,$"{low} 师运输不足",16,low>0?Gold:Bone,_bold,196);
            Small(Left+13,274,$"在用节点 {stops.Length}     运输船 {K(c.Convoys)}     航线可用 {c.SeaAccess:P0}",Bone,385);
        }
        else
        {
            var line=Game.TraceSupply(c,at);
            stops=line.Stations;
            LabelAt(Left+13,235,line.Linked?AtName(line.Source)+" → "+AtName(at):AtName(at)+" · 线路中断",
                19,line.Linked?White:Red,line.ExtraKm>.05?237:389,_bold);
            if(line.ExtraKm>.05)
                Right(End-12,238,$"绕行 {line.ExtraKm:0.#} km",15,Green,_bold,141);
            string status=line.Bottleneck is {} key?$"受阻于{key.Name}  通过 {line.Share:P0}":
                line.Linked?$"折算距离 {line.Distance:0} km":"请打通通道或恢复港口";
            Small(Left+13,275,$"送达 {line.Delivery:P0}    "+status,line.Linked && line.Share>=1?Bone:Gold,385);
        }
        Section(Left,335,Pane,all?"按拥堵程度排列":"按运输方向排列","需求 / 运力  ·  步兵师 / 日");
        const int shown=6;
        int start=LimitPage(stops.Length,shown);
        for(int row=0;row<shown && row+start<stops.Length;row++)
            SupplyRow(stops[row+start],371+row*60,all);
        if(stops.Length==0)Para(Left,396,Pane,all?"当前没有部队使用这条运输网。":"补给线中断。检查沿线控制权、港口损坏、海域控制和运输船余量。",16,Muted,4,6);
        Small(Left,735,all?"点击站名查看线路，右键定位。点击地图追踪补给。":"满载时看沿途最低通过率。点击站名可定位。",Muted,Pane);
        bool canReturn=Player!=null && Side.Armies.Any(u=>_returnUnits.Contains(u.Id));
        Button(Left,768,200,42,canReturn?"返回部队":"查看驻军",canReturn?()=>SelectForces(_returnUnits):
            Player!=null && c.Armies.Any(u=>u.At==at)?()=>SelectForces(c.Armies.Where(u=>u.At==at).Select(u=>u.Id),true):null,
            glyph:"army",size:16);
        Button(Left+210,768,200,42,"施工队列",()=>{Panel("build");_tab=1;},"调整施工顺序或取消工程",glyph:"build",size:16);
        PageControls(stops.Length,shown);
    }

    private void SupplyRow(Simulation.SupplyStop station,float y,bool all)
    {
        int id=station.At;
        var color=FreightInk(station);
        void Locate()
        {
            if(id==0){ToggleDesk("fleet",1);return;}
            CenterOn(id);
        }
        bool over=HitArea(Rect(Left,y,313,55),station.Name,()=>
        {
            if(all && id>0)OpenSupplies(id,true);
            else Locate();
        },StopHint(station),Locate);
        Bevel(Left,y,Pane,55,over?Steel:Gun,Line);
        Box(Left+1,y+1,4,53,color);
        LabelAt(Left+11,y+3,station.Name,16,White,136,_bold);
        LabelAt(Left+11,y+28,station.Role,14,Muted,118);
        Right(Left+299,y+3,$"{station.Demand:0.#} / {station.Capacity:0.#}",15,color,_mono,149);
        Meter(Left+140,y+34,104,8,station.Share,color);
        Right(Left+303,y+27,station.Share.ToString("P0"),14,color,_mono,57);
        if(id==0)
        {
            Button(End-92,y+9,83,36,"船团",Locate,"查看航线和海军任务",size:15);
            return;
        }
        string kind=station.Damage>=.02?"repair":station.Role=="海运接卸"?"port":"rail";
        int level=Simulation.Level(Game.R(id),kind);
        bool built=Side.Building.Any(b=>b.Kind==kind && b.At==id);
        bool owner=Player!=null && Game.Controller(id)==Player;
        bool full=level>=Simulation.Buildings[kind].Max;
        string name=!owner?"定位":built?"已排队":full?"已满级":kind=="repair"?"维修":kind=="port"?"扩港":"铺轨";
        Button(End-92,y+9,83,36,name,!owner?Locate:built || full?null:()=>RunFor($"build {kind} {id}"),
            !owner?"该节点由其他政权控制":built?"工程已在队列中":$"{station.Name} · {Simulation.Buildings[kind].Name}    {Simulation.Buildings[kind].Cost} 工时",
            active:owner && !built && !full && station.Shortage>0,size:15);
    }

    private void SupplyMap()
    {
        _supplyPoints.Clear();
        if(_tab==0)
        {
            foreach(var s in Game.BusyStations(Side))
            {
                if(s.At==0 || _map.Zoom<1.85f && s.Share>=1)continue;
                var loc=_map.Project(s.At);
                if(!VisibleMap.HasPoint(loc))continue;
                var rect=Rect(loc.X-26,loc.Y-11,52,23);
                if(!Reserve(rect))continue;
                _supplyPoints.Add(s.At);
                bool hover=HitArea(rect,s.Name,()=>OpenSupplies(s.At,true),StopHint(s),()=>CenterOn(s.At),s.At);
                Bevel(rect.Position.X,rect.Position.Y,52,23,hover?Steel:Ink,FreightInk(s));
                CenterText(rect.Position.X,loc.Y-10,52,s.Share.ToString("P0"),13,FreightInk(s),_mono);
            }
        }
        else
        {
            var line=Game.TraceSupply(Side,_area);
            Vector2? last=null;
            foreach(var s in line.Stations)
            {
                if(s.At==0)continue;
                var p=_map.Project(s.At);
                if(last is {} before && p.DistanceTo(before)<2200)
                {
                    _pen.DrawLine(before,p,Op(Black,.9f),9.2f,true);
                    _pen.DrawLine(before,p,FreightInk(s),5.4f,true);
                }
                last=p;
            }
            foreach(var s in line.Stations)
            {
                if(s.At==0)continue;
                var p=_map.Project(s.At);
                if(!VisibleMap.HasPoint(p))continue;
                bool key=s.At==line.Source || s.At==line.Destination || s.Shortage>0;
                float radius=key?12:5;
                _supplyPoints.Add(s.At);
                _labels.Add(Rect(p.X-radius-4,p.Y-radius-4,radius*2+8,radius*2+8));
                Dot(p.X,p.Y,radius+2,Black);Dot(p.X,p.Y,radius,FreightInk(s));
                if(key)Icon(s.At==line.Destination?"target":s.Role=="海运接卸"?"navy":"truck",p.X,p.Y,17,Black);
                HitArea(Rect(p.X-14,p.Y-14,28,28),s.Name,()=>CenterOn(s.At),StopHint(s),tile:s.At);
            }
        }
    }

    private void DrawDispatch(float time)
    {
        var line=Game.TraceSupply(Side,_area);
        Vector2? previous=null;
        foreach(var station in line.Stations)
        {
            if(station.At==0)continue;
            var here=_map.Project(station.At);
            if(previous is {} start)
            {
                float length=start.DistanceTo(here);
                if(length is >27 and <2200)
                {
                    var dir=start.DirectionTo(here);
                    for(float t=15+time*(21+46*(float)line.Share)%48;t<length-10;t+=48)
                    {
                        var tip=start+dir*t;
                        var left=dir.Orthogonal()*3.4f;
                        Tri(tip,tip-dir*7+left,tip-dir*7-left,Ink);
                    }
                }
            }
            previous=here;
        }
    }
}
