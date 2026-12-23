using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private static readonly (string name,float lon,float lat)[] Waters=[
        ("北 大 西 洋",-27,45),("北 海",3.4f,56.4f),("波 罗 的 海",19.1f,56.27f),
        ("黑 海",34.3f,43.1f),("地 中 海",17.3f,35.6f),("太 平 洋",165,29),
        ("日 本 海",135.3f,40.4f),("东 海",125.3f,29.16f),("南 海",114.3f,14.2f),
        ("孟 加 拉 湾",89.2f,14.55f),("印 度 洋",76,-15),("南 大 西 洋",-18,-19),
        ("太 平 洋",-141,15),("大 西 洋",-47,25),("墨 西 哥 湾",-90,25)];
    private readonly List<Rect2> _labels=[];
    private readonly HashSet<int> _seatMarks=[];
    private bool Reserve(Rect2 area)
    {
        foreach(var b in _labels)if(b.Intersects(area))return false;
        _labels.Add(area);return true;
    }
    private Rect2 VisibleMap=>UseChart?new(_startOffset-new Vector2(280,166),new Vector2(2160,1232)):
        _atlasOnly?new(-35,-35,1670,970):new(-30,50,1660,827);
    private Vector2 Geo(float lon,float lat)
    {
        float x=(lon+180)*Width/360,y=(84-lat)*32;
        return _map.Project(x,y,_map.Elevation(x,y));
    }

    partial void DrawCartography()
    {
        _labels.Clear();
        if(_panel=="nation" && _tab==4 && Side.Column is {} relief)
        {
            Trail([relief.At,..relief.Route],PlanGold,true);
            var vehicle=_map.Project(relief.At);
            Icon("truck",vehicle.X,vehicle.Y,24,Paper);
        }
        if(_map.Mode==WarTable.NavalMode){DrawSeaLanes();return;}
        if(_map.Mode==7)DrawCorridors();
        if(ForeignOpen && _studyPath)StudyChart();
        if(_map.Zoom>1.62f && (_map.Mode==3 || _panel is "army" or "build"))DrawRailNetwork();
        if(_showNames)
        {
            if(_map.Mode!=0 || _map.Zoom<1.14f)
            foreach(var water in Waters)
            {
                var point=Geo(water.lon,water.lat);
                if(!VisibleMap.HasPoint(point) || _map.Zoom<.6f && water.name.Length<7)continue;
                int size=(int)Mathf.Clamp(12+3*_map.Zoom,13,25);
                CenterText(point.X-110,point.Y-size*.6f,220,water.name,size,Op(Blue,.62f));
            }
            DrawTitles();
        }
        if(_area>0 && _screen==Screen.Campaign && _panel is "area" or "build")
        {
            var pt=_map.Project(_area);Ring(pt.X,pt.Y,16,Gold,2.2f);
        }
        if(_screen==Screen.Campaign && !_atlasOnly)
        {
            DrawOrders();
            if(_map.Mode!=6){PlanMarkers();FieldInk();}
        }
        if(_panel=="supply" && !_atlasOnly)SupplyMap();
        if(_panel=="pockets" && !_atlasOnly)DrawRetreat();
        if(_panel=="build" && !_atlasOnly)WorksMap();
        if(_map.Zoom>.36f && _showNames)
        {
            if(_map.Zoom>=1.78f)
            {
                // Reserve the actual dots before placing labels. At strategic
                // scale, adjacent capitals and rail junctions can be closer
                // together than the width of either name.
                foreach(var p in Hubs)
                {
                    if(p.Value<6 && !p.Capital)continue;
                    var pos=_map.Project(p.Id);
                    if(VisibleMap.HasPoint(pos))_labels.Add(Rect(pos.X-6,pos.Y-6,12,12));
                }
            }
            _seatMarks.Clear();
            foreach(var c in Game.Active)
            {
                if(c.Capital<=0 || _map.Zoom<1.06f && !c.Def.GreatPower && c!=Side)continue;
                if(_seatMarks.Add(c.GovernmentAt))City(Map[c.GovernmentAt],true);
            }
            if(_map.Mode==7 && _map.Zoom>.8f)
            {
                foreach(int id in Corridors.SelectMany(line=>line.Hubs.Prepend(line.Source)).Distinct())
                    if(Map[id].Value>=(_map.Zoom<1.05f?7:3) && !_seatMarks.Contains(id))
                        City(Map[id],false);
            }
            if(_map.Mode==0 && _map.Zoom>=1.10f)DrawPorts();
            if(_map.Zoom>1.26f)
            {
                int threshold=_map.Zoom switch { <2.1f=>7,<2.8f=>5,<3.3f=>4,<4.3f=>3,_=>1 };
                foreach(var p in Hubs)
                    if(p.Id>0 && p.Value>=threshold && !_seatMarks.Contains(p.Id) &&
                       (_map.Mode!=7 || p.Value<3 || Junctions[p.Id].Length+Departures[p.Id].Length==0))City(p,false);
            }
        }
        if(_screen==Screen.Campaign && !_atlasOnly)
        {
            if(_map.Mode==6)AirChart();
            else if(_panel!="supply")DrawMarkers();
        }
    }

    private void City(Place p,bool capital)
    {
        var loc=_map.Project(p.Id);float x=loc.X,y=loc.Y;
        if(!VisibleMap.HasPoint(loc))return;
        if(_map.Mode==6 && _screen==Screen.Campaign && !_atlasOnly && Game.RunwayCapacity(Side,p.Id)>0)return;
        if(_map.Zoom>3.15f && _screen==Screen.Campaign && !_atlasOnly && _showTroops &&
           Game.Controller(p.Id).Armies.Any(a=>!a.Afloat && a.At==p.Id) && (_map.Mode!=WarTable.NavalMode))
        {
            var berth=_field.Berth(p.Id);
            var station=_map.Project(berth.X,berth.Y,_map.Ground(berth.X,berth.Y));
            var delta=new Vector2(station.X<x?1:-1,-.2f).Normalized()*Math.Clamp(_map.Zoom*2.36f,10,29);
            _pen.DrawLine(loc,loc+delta,Op(Black,.81f),2.9f,true);
            _pen.DrawLine(loc,loc+delta,Op(Paper,.76f),1.1f,true);
            loc+=delta;x=loc.X;y=loc.Y;
        }
        if(_panel=="supply" && _supplyPoints.Contains(p.Id))
        {
            // The colored route marker already occupies the town's anchor.
        }
        else if(capital)
        {
            float r=_map.Zoom>1.2f?12.0f:9.5f;
            Star(x,y,r,Ink);
            Star(x,y-.5f,r-3,p.Id==Side.GovernmentAt?Gold:new Color("797c85"));
            var border=new Vector2[11];
            for(int k=0;k<=10;k++)
                border[k]=loc+Vector2.Up.Rotated(k*Mathf.Pi/5)*(r*(k%2==0?1:.43f));
            _pen.DrawPolyline(border,Op(Black,.88f),3.3f,true);
            _pen.DrawPolyline(border,White,1.25f,true);
            _labels.Add(Rect(x-r,y-r,r*2,r*2));
        }
        else
        {
            float r=p.Value>=6?5.6f:4;
            Dot(x+1,y+1,r+1.1f,Op(Black,.46f));
            Dot(x,y,r,Paper);Dot(x,y+.55f,r-.78f,Black);
            Dot(x-.8f,y-1,r*.57f,Steel);Dot(x-1.25f,y-1.65f,r*.29f,White);
            if(_map.Mode==0 && _map.Zoom<(p.Value>=7?1.77f:2.32f))return;
        }
        if(p.Port && _map.Zoom>2.7f && _map.Mode!=0)Icon("navy",x-11,y+6,12,Op(White,.85f));
        int fs=capital?16:p.Value>=5?15:13;
        string label=p.Name;
        if(_map.Mode==3 && _map.Zoom>2 && !capital && _panel!="supply")label+=" 铁"+Game.R(p.Id).Rail;
        var w=Measure(_zh,fs,label)+6;
        float margin=capital?14:9;
        bool left=_map.Zoom>3.15f && x<_map.Project(p.Id).X;
        float near=left?x-w-margin:x+margin,far=left?x+margin:x-w-margin;
        Rect2 spot=default;
        foreach(var option in new[]{Rect(near,y-11,w,22),Rect(far,y-11,w,22),Rect(x-w*.5f,y+14,w,22),
            Rect(x-w*.5f,y-36,w,22),Rect(near,y+8,w,22),Rect(far,y+8,w,22),
            Rect(near,y-31,w,22),Rect(far,y-31,w,22),Rect(x-w*.5f,y+35,w,22)})
        {
            if(!Reserve(option))continue;
            spot=option;break;
        }
        if(spot.Size==Vector2.Zero)
        {
            if(!capital && p.Value<7)return;
            foreach(float offset in new[]{-52f,50f,-76f,74f})
            {
                var extra=Rect(x-w*.5f,y+offset,w,22);
                if(Reserve(extra)){spot=extra;break;}
            }
            if(spot.Size==Vector2.Zero)return;
        }
        Vector2 join=loc.Clamp(spot.Position,spot.End);
        if(loc.DistanceTo(join)>margin+3)
        {
            var start=loc.MoveToward(join,capital?10:5);
            _pen.DrawLine(start,join,Op(Black,.75f),2.8f,true);
            _pen.DrawLine(start,join,Op(Paper,.83f),1.1f,true);
        }
        if(!_atlasOnly && _screen==Screen.Campaign)
            HitArea(spot,"地名 "+p.Name,()=>Select(p.Id),
                $"{p.Name}  ·  {Name(Game.R(p.Id).Control)}  #{p.Id}\n{p.Terrain}    胜利点 {p.Value}",()=>Alternate(p.Id),p.Id);
        LabelAt(spot.Position.X+2,spot.Position.Y-1,label,fs,White,w,_bold,HorizontalAlignment.Left,4);
    }

    private string AtName(int i)=>Map[i].Name;
    private void DrawCorridors()
    {
        foreach(var line in Corridors)
        {
            int start=line.Source;
            bool open=Game.Throughput(line)>.2;
            var col=open?line.Goods=="rubber"?Green:line.Goods=="steel"?Blue:Gold:Red;
            foreach(int junction in line.Hubs)
            {
                Vector2 a=_map.Project(start),b=_map.Project(junction);
                if(VisibleMap.HasPoint(a) || VisibleMap.HasPoint(b))
                {
                    _pen.DrawLine(a,b,Op(Black,.72f),5,true);
                    if(open)_pen.DrawLine(a,b,col,2.2f,true);
                    else _pen.DrawDashedLine(a,b,col,2,6,true,true);
                    Dot(b.X,b.Y,5,Black);Diamond(b.X,b.Y,4,col);
                }
                start=junction;
            }
            var point=_map.Project(line.Source);
            if(VisibleMap.HasPoint(point))
            {
                Ring(point.X,point.Y,9,Black,4);
                Ring(point.X,point.Y,9,col,2);
            }
        }
    }
    private void DrawRailNetwork()
    {
        foreach(var p in Map)
        {
            if(p.Id==0 || Game.R(p.Id).Rail<3 || !VisibleMap.HasPoint(_map.Project(p.Id)))continue;
            foreach(int j in p.Adjacent)
            {
                if(p.Id>=j || Game.R(p.Id).Rail<3 || Game.R(j).Rail<3)continue;
                Vector2 a=_map.Project(p.Id),b=_map.Project(j);
                if(a.DistanceTo(b)>560)continue;
                _pen.DrawLine(a,b,Op(Black,.42f),3,true);
                _pen.DrawDashedLine(a,b,Op(Paper,.64f),1.1f,5,true,true);
            }
        }
    }
    private void Arrow(Vector2 a,Vector2 b,Color col,bool dashed=false)
    {
        float length=a.DistanceTo(b);
        if(length<14 || length>1900)return;
        var dir=(b-a)/length;
        var perpendicular=new Vector2(-dir.Y,dir.X);
        Vector2 mid=(a+b)*.5f+perpendicular*Math.Min(length*.18f,45);
        var curve=new Vector2[15];
        for(int i=0;i<curve.Length;i++)
        {
            float t=i/14f;
            curve[i]=a*(1-t)*(1-t)+mid*2*t*(1-t)+b*t*t;
        }
        _pen.DrawPolyline(curve,Op(Black,.67f),dashed?3:6,true);
        if(dashed)
        {
            for(int i=0;i<14;i+=2)_pen.DrawLine(curve[i],curve[i+1],col,2,true);
        }
        else _pen.DrawPolyline(curve,col,3.6f,true);
        var end=(b-curve[12]).Normalized();
        var tip=new Vector2(-end.Y,end.X);
        Tri(b+end*5,b-end*11+tip*7,b-end*11-tip*7,col);
    }
    private void DrawOrders()
    {
        if(_map.Zoom<.58f)return;
        if(!GroupMap || _map.Zoom>2.5f)
        foreach(var b in S.Battles)
            if((UnitFilter!=0 || LocalReport(b)) && VisibleMap.HasPoint(_map.Project(b.To)) && CanSee(b))Arrow(_map.Project(b.From),_map.Project(b.To),
                b.Attacker==S.Player?Green:Op(Red,.91f),b.Landing);
        foreach(var war in Game.Fighting)
        foreach(var tag in new[]{war.A,war.B})
        {
            var plan=war.For(tag);
            if(!plan.Active || plan.Staging<=0 || S.Player!=tag && (_map.Mode!=5 || Player!=null && S.Fog && !Game.Allies(Player,Game.C(tag))))continue;
            Vector2 end=_map.Project(plan.Goal);
            if(!VisibleMap.HasPoint(end))continue;
            var ink=plan.Advancing?Red:Gold;
            Arrow(_map.Project(plan.Staging),end,ink,!plan.Advancing);
            Ring(end.X,end.Y,25,ink,2);
            string note=AtName(plan.Goal)+"   "+plan.Stage+"   "+plan.Preparation.ToString("P0");
            float x=end.X-98,y=end.Y+31;
            if(!Reserve(Rect(x-2,y-2,200,31)))continue;
            Bevel(x,y,196,27,Ink,ink);
            CenterText(x+4,y+3,188,note,14,Paper);
            HitArea(Rect(x,y,196,27),"战役计划",()=>Select(plan.Goal),plan.Reason);
        }
        if(Player==null)return;
        foreach(var a in Player.Armies.Where(u=>u.Order!="auto" || u.Id==_army))
        {
            if(a.FieldPlan==0 && a.Objective>0 && a.Route.Count==0 && a.Objective!=a.To && a.Order!="front" && Game.Encounter(a.Id)==null)
                Arrow(_map.Project(a.At),_map.Project(a.Objective),a.Executing?Green:Gold,true);
        }
        if(!UseChart && Unit!=null && _order!="" && !DrawsFront)Arrow(_map.Project(Unit.At),_pointer,Paper,true);
    }
}

