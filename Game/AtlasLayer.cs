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
        if(_map.Mode==WarTable.NavalMode){DrawSeaLanes();return;}
        if(_map.Mode==7)DrawCorridors();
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
        if(_screen==Screen.Campaign && !_atlasOnly)DrawOrders();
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
            foreach(var c in Game.Active)
            {
                if(c.Capital<=0 || _map.Zoom<1.06f && !c.Def.GreatPower && c!=Side)continue;
                City(Map[c.Capital],true);
            }
            if(_map.Mode==7 && _map.Zoom>.8f)
            {
                foreach(int id in Corridors.SelectMany(line=>line.Hubs.Prepend(line.Source)).Distinct())
                    if(Map[id].Value>=(_map.Zoom<1.05f?7:3) && id!=Game.Controller(id).Capital)
                        City(Map[id],false);
            }
            if(_map.Mode==0 && _map.Zoom>=1.10f)DrawPorts();
            if(_map.Zoom>1.26f)
            {
                int threshold=_map.Zoom switch { <2.1f=>7,<2.8f=>5,<3.3f=>4,<4.3f=>3,_=>1 };
                foreach(var p in Hubs)
                    if(p.Id>0 && p.Value>=threshold && !p.Capital && p.Id!=Game.Controller(p.Id).Capital &&
                       (_map.Mode!=7 || p.Value<3 || Junctions[p.Id].Length+Departures[p.Id].Length==0))City(p,false);
            }
        }
        if(_screen==Screen.Campaign && !_atlasOnly)
        {
            if(_showTroops && _map.Zoom>=.72f)Counters();
            foreach(var b in S.Battles)
            {
                Vector2 p=_map.Project(b.To);
                if(!VisibleMap.HasPoint(p))continue;
                var here=p+new Vector2(0,-19);
                float x=here.X,y=here.Y;
                Dot(x,y,17,Black);Dot(x,y,15,b.Attack>b.Defense?Olive:Rust);
                Ring(x,y,16,Brass,1.4f);
                _pen.DrawArc(here,13,-Mathf.Pi/2,(float)b.Progress*Mathf.Tau-Mathf.Pi/2,28,Paper,2.8f,true);
                CenterText(x-15,y-9,30,$"{Math.Round(b.Progress*100)}",13,White,_mono);
                HitArea(Rect(x-17,y-17,34,34),"战斗",()=>Select(b.To),
                    $"{b.Type} · {Map[b.To].Name}\n{b.Attacker} {b.Attack:0.0}  /  {b.Defender} {b.Defense:0.0}\n{b.Weather}  补给 {b.Supply:P0}  进度 {b.Progress:P0}");
            }
        }
    }

    private void City(Place p,bool capital)
    {
        var loc=_map.Project(p.Id);float x=loc.X,y=loc.Y;
        if(!VisibleMap.HasPoint(loc))return;
        if(_map.Zoom>3.15f && _screen==Screen.Campaign && !_atlasOnly && _showTroops &&
           Game.Controller(p.Id).Armies.Any(a=>a.At==p.Id) && (_map.Mode!=WarTable.NavalMode))
        {
            var berth=_field.Berth(p.Id);
            var station=_map.Project(berth.X,berth.Y,_map.Ground(berth.X,berth.Y));
            var delta=new Vector2(station.X<x?1:-1,-.2f).Normalized()*Math.Clamp(_map.Zoom*2.36f,10,29);
            _pen.DrawLine(loc,loc+delta,Op(Black,.81f),2.9f,true);
            _pen.DrawLine(loc,loc+delta,Op(Paper,.76f),1.1f,true);
            loc+=delta;x=loc.X;y=loc.Y;
        }
        if(capital)
        {
            float r=_map.Zoom>1.2f?12.0f:9.5f;
            Star(x,y,r,Ink);
            Star(x,y-.5f,r-3,p.Id==Side.Capital?Gold:new Color("797c85"));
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
        if(_map.Mode==3 && _map.Zoom>2 && !capital)label+="  "+Game.R(p.Id).Rail;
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
            spot=Rect(near,y-33,w,22);
            _labels.Add(spot);
        }
        Vector2 join=loc.Clamp(spot.Position,spot.End);
        if(loc.DistanceTo(join)>margin+3)
        {
            var start=loc.MoveToward(join,capital?10:5);
            _pen.DrawLine(start,join,Op(Black,.75f),2.8f,true);
            _pen.DrawLine(start,join,Op(Paper,.83f),1.1f,true);
        }
        if(_order=="" && !_atlasOnly && _screen==Screen.Campaign)
            HitArea(spot,"地名 "+p.Name,()=>Select(p.Id),
                $"{p.Name}  ·  {Name(Game.R(p.Id).Control)}  #{p.Id}\n{p.Terrain}    胜利点 {p.Value}",()=>Alternate(p.Id));
        LabelAt(spot.Position.X+2,spot.Position.Y-1,label,fs,White,w,_bold,HorizontalAlignment.Left,4);
    }

    private void Counters()
    {
        // One compact counter per stack. Fog hides non-neighboring deployments.
        foreach(var c in Game.Active.OrderByDescending(c=>c.Tag==S.Player))
        {
            if(_map.Zoom<1 && !c.Def.GreatPower)continue;
            bool ours=c==Player;
            if(!ours && _map.Mode==0 && !Side.Hostile(c.Tag) && _map.Zoom<2.21f &&
                _panel is not ("army" or "military") && (Player!=null || !c.AtWar))continue;
            bool visible=Player==null || !S.Fog || Game.Allies(Side,c);
            foreach(var stack in c.Armies.GroupBy(a=>a.At))
            {
                var i=stack.Key;
                var pt=_map.Project(i);
                if(!VisibleMap.HasPoint(pt))continue;
                if(!visible && !Map[i].Adjacent.Any(j=>Game.R(j).Control==S.Player) && !Side.Armies.Any(x=>Distance(x.At,i)<200))continue;
                if(_map.Zoom<1.2f && !ours && stack.Sum(u=>u.Divisions)<6)continue;
                var unit=stack.FirstOrDefault(x=>x.Id==_army)??stack.First();
                int total=stack.Sum(u=>u.Divisions);
                float w=ours?66:52,h=ours?27:23;
                float x=Mathf.Floor(pt.X-w*.5f), y=Mathf.Floor(pt.Y-(Map[i].Capital?49:39));
                Rect2 rect=Rect(x,y,w,h);
                if(!Reserve(rect))
                {
                    // Keep deployments selectable even where the country name
                    // crosses a city. Vertical offsets preserve the map x-axis.
                    bool placed=false;
                    foreach(var delta in CounterOffsets)
                    {
                        if(Map[i].Capital && delta.X!=0)continue;
                        var slot=Rect(x+delta.X,Mathf.Floor(pt.Y+delta.Y),w,h);
                        if(!Reserve(slot))continue;
                        rect=slot;x=slot.Position.X;y=slot.Position.Y;
                        var stop=pt.Clamp(slot.Position,slot.End);
                        var start=pt.MoveToward(stop,6);
                        Stroke(start.X,start.Y,stop.X,stop.Y,Op(Black,.7f),2.7f);
                        Stroke(start.X,start.Y,stop.X,stop.Y,Op(Paper,.79f),1.1f);
                        placed=true;
                        break;
                    }
                    if(!placed)
                    {
                        if(!ours)continue;
                        _labels.Add(rect);
                    }
                }
                bool chosen=stack.Any(a=>_team.Contains(a.Id));
                bool hover=!UseChart && rect.HasPoint(_pointer);
                var shade=ours?new Color("40534a"):c.Hostile(S.Player)?new Color("673c38"):new Color("354449");
                Box(x+2,y+3,w,h,Op(Black,.52f));
                Bevel(x,y,w,h,hover?Steel:shade,chosen||hover?Gold:Black);
                Box(x+2,y+2,2,h-4,_map.Tint(c.Tag));
                Flag(c.Tag,x+6,y+5,ours?24:20,ours?15:13);
                if(ours)
                {
                    if(unit.Type=="armor")Icon("tank",x+39,y+12,13,Paper);
                    else
                    {
                        Frame(x+33,y+8,12,8,Paper);Stroke(x+33,y+8,x+45,y+16,Paper,1);
                        Stroke(x+45,y+8,x+33,y+16,Paper,1);
                    }
                }
                CenterText(x+w-24,y+2,23,total.ToString(),14,Paper,_mono);
                Box(x+4,y+h-4,(w-7)*(float)stack.Average(u=>u.Org),2,unit.Supply>.45?Green:Red);
                HitArea(rect,unit.Name,()=>
                {
                    if(_order!=""){Select(i);return;}
                    if(ours)
                    {
                        int index=stack.ToList().FindIndex(u=>u.Id==_army);
                        SelectArmy(stack.ElementAt((index+1)%stack.Count()).Id);
                    }
                    else { _foreign=c.Tag;_area=i;Panel("diplomacy"); }
                },$"{c.Name}   {AtName(i)}   ·   {total} 师\n组织度 {unit.Org:P0}    补给 {unit.Supply:P0}"+(stack.Count()>1?"\n点击轮换同地部队":""),()=>Alternate(i));
            }
        }
    }
    private static readonly Vector2[] CounterOffsets=[
        new(0,16),new(0,-73),new(0,37),new(42,-19),new(-42,-19),new(57,12),new(-57,12)
    ];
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
            if(p.Id==0 || !VisibleMap.HasPoint(_map.Project(p.Id)))continue;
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
        foreach(var b in S.Battles)
            if(VisibleMap.HasPoint(_map.Project(b.To)))Arrow(_map.Project(b.From),_map.Project(b.To),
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
            Bevel(x,y,196,27,Ink,ink);
            CenterText(x+4,y+3,188,note,14,Paper);
            HitArea(Rect(x,y,196,27),"战役计划",()=>Select(plan.Goal),plan.Reason);
        }
        if(Player==null)return;
        foreach(var a in Player.Armies.Where(u=>u.Order!="auto" || u.Id==_army))
        {
            if(a.Objective>0 && a.Route.Count==0 && a.Objective!=a.To && a.Order!="front")
                Arrow(_map.Project(a.At),_map.Project(a.Objective),a.Executing?Green:Gold,true);
        }
        if(!UseChart && Unit!=null && _order is not ("" or "line"))Arrow(_map.Project(Unit.At),_pointer,Paper,true);
    }
}

