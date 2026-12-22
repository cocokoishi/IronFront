using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    // Atlas label anchors in east longitude, north latitude. The military and
    // political layers still read control from the simulation on every redraw.
    private static readonly Dictionary<string,(float lon,float lat,float size,float angle)> Anchors=new()
    {
        ["GER"]=(10.8f,50.5f,35,-10), ["POL"]=(21.8f,51,31,-10), ["FRA"]=(2,46.42f,40,2),
        ["SOV"]=(40,55,52,0),["ITA"]=(12.85f,42.2f,25,32),["ENG"]=(-2.04f,53.28f,24,-45),
        ["SPR"]=(-3.42f,39,28,-8),["SPA"]=(-4.23f,42.1f,17,0),["POR"]=(-8.07f,39.8f,16,-82),
        ["SWE"]=(15.29f,60.6f,30,-45),["FIN"]=(26.2f,63.8f,26,-18),["NOR"]=(9,61.5f,21,-27),
        ["BUL"]=(25.82f,42.87f,15,-3),["HUN"]=(20,47.18f,15,-6),["ROM"]=(25.2f,46.6f,23,-15),
        ["AUS"]=(13.7f,47.48f,17,-12),["CZE"]=(17.54f,49.09f,16,10),["YUG"]=(17.86f,44.3f,20,24),
        ["SWI"]=(8.2f,46.78f,16,-6),["GRE"]=(22,39.75f,17,19),["TUR"]=(34.25f,39.04f,26,0),
        ["BEL"]=(4.76f,50.82f,14,21),["HOL"]=(5.67f,52.3f,14,-39),["DEN"]=(9.35f,55.96f,15,-70),
        ["IRE"]=(-8.4f,53.21f,16,-30),["LIT"]=(23.14f,55.45f,13,2),["LAT"]=(25.1f,56.82f,13,6),
        ["EST"]=(25.71f,58.61f,14,-3),["EGY"]=(29.68f,26.8f,26,-16),["ETH"]=(39.55f,8,23,-22),
        ["USA"]=(-100.44f,39.04f,55,0),["CAN"]=(-104,54.5f,53,-4),["MEX"]=(-102,23,30,27),
        ["CHI"]=(111.8f,31.92f,39,0),["PRC"]=(108.6f,36.7f,12,0),["SIA"]=(101,15,21,-16),
        ["MAN"]=(125.49f,45.66f,24,-23),["JAP"]=(137.65f,36.1f,26,-45),["RAJ"]=(78.5f,22.8f,30,0),
        ["SIK"]=(84,40.5f,23,0),["MON"]=(104.33f,46.42f,28,0),["TIB"]=(89.4f,31.2f,21,0),
        ["PER"]=(54,32.6f,28,-6),["SAU"]=(45.5f,23.4f,28,20),["AST"]=(134,-25,50,0),
        ["BRA"]=(-53,-10,41,-13),["ARG"]=(-65,-37,28,70),["SAF"]=(24,-29,25,0)
    };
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
    private Rect2 VisibleMap=>UseChart?new(-280,-166,2160,1232):new(-30,50,1660,827);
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
            foreach(var water in Waters)
            {
                var point=Geo(water.lon,water.lat);
                if(!VisibleMap.HasPoint(point) || _map.Zoom<.6f && water.name.Length<7)continue;
                int size=(int)Mathf.Clamp(12+3*_map.Zoom,13,25);
                CenterText(point.X-110,point.Y-size*.6f,220,water.name,size,Op(Blue,.62f));
            }
            foreach(var pair in Anchors)
            {
                if(!Game.C(pair.Key).Active)continue;
                var (lon,lat,fs,angle)=pair.Value;
                if(_map.Zoom*fs<16 || _map.Zoom>3.5f && fs>=30)continue;
                var point=Geo(lon,lat);
                if(!VisibleMap.HasPoint(point))continue;
                var c=Game.C(pair.Key);
                string title=c.Name;
                if(fs>=25)title=string.Join(title.Length<=2?"   ":" ",title.ToCharArray());
                int size=(int)Mathf.Clamp(fs*Mathf.Sqrt(_map.Zoom/1.6f),13,51);
                float width=Measure(_bold,size,title)+8;
                if(!Reserve(Rect(point.X-width*.48f,point.Y-size*.55f,width*.96f,size*1.13f)))continue;
                _pen.DrawSetTransform(point,Mathf.DegToRad(angle));
                CenterText(-width/2,-size*.69f+1.7f,width,title,size,Op(Paper,.46f),_bold);
                CenterText(-width/2,-size*.69f,width,title,size,Op(Black,.82f),_bold);
                _pen.DrawSetTransform(Vector2.Zero);
            }
        }
        if(_area>0 && _screen==Screen.Campaign && _panel is "army" or "area" or "build")
        {
            var pt=_map.Project(_area);Ring(pt.X,pt.Y,16,Gold,2.2f);
            if(_panel=="army")Ring(pt.X,pt.Y,21,Op(Gold,.66f),1);
        }
        if(_screen==Screen.Campaign)DrawOrders();
        if(_map.Zoom>.36f && _showNames)
        {
            foreach(var c in Game.Active)
            {
                if(c.Capital<=0 || _map.Zoom<1.2f && !c.Def.GreatPower || _map.Zoom<1.65f && !c.Def.GreatPower && c!=Side)continue;
                City(Map[c.Capital],true);
            }
            if(_map.Mode==7 && _map.Zoom>.8f)
            {
                foreach(int id in Corridors.SelectMany(line=>line.Hubs.Prepend(line.Source)).Distinct())
                    if(Map[id].Value>=(_map.Zoom<1.05f?7:3) && id!=Game.Controller(id).Capital)
                        City(Map[id],false);
            }
            if(_map.Zoom>1.72f)
            {
                int threshold=_map.Zoom switch { <2.1f=>7,<2.8f=>5,<3.3f=>4,<4.3f=>3,_=>1 };
                foreach(var p in Map)
                    if(p.Id>0 && p.Value>=threshold && !p.Capital && p.Id!=Game.Controller(p.Id).Capital &&
                       (_map.Mode!=7 || p.Value<3 || Junctions[p.Id].Length+Departures[p.Id].Length==0))City(p,false);
            }
        }
        if(_screen==Screen.Campaign)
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
        if(capital){Dot(x,y,7.8f,Op(Black,.8f));Star(x,y,6.9f,new Color("ffe09b"));}
        else {Dot(x,y,4,Black);Dot(x,y,p.Value>5?3:2.4f,Paper);}
        if(p.Port && _map.Zoom>2.7f)Icon("navy",x-11,y+6,12,Op(White,.85f));
        int fs=capital?16:p.Value>=5?15:13;
        string label=p.Name;
        if(_map.Mode==3 && _map.Zoom>2 && !capital)label+="  "+Game.R(p.Id).Rail;
        var w=Measure(_zh,fs,label)+6;
        var spot=Rect(x+10,y-11,w,22);
        if(!Reserve(spot))
        {
            spot=Rect(x-w-10,y-11,w,22);
            if(!Reserve(spot))return;
        }
        LabelAt(spot.Position.X+2,spot.Position.Y-1,label,fs,White,w,capital?_bold:_zh,HorizontalAlignment.Left,4);
    }

    private void Counters()
    {
        // One compact counter per stack. Fog hides non-neighboring deployments.
        foreach(var c in Game.Active.OrderByDescending(c=>c.Tag==S.Player))
        {
            if(_map.Zoom<1 && !c.Def.GreatPower)continue;
            bool ours=c==Player;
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
                if(!ours && !Reserve(rect))continue;
                bool chosen=stack.Any(a=>a.Id==_army);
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
            if(a.To>0)Arrow(_map.Project(a.At),_map.Project(a.To),new Color("f3c978"));
            if(a.Objective>0 && a.Objective!=a.To)
                Arrow(_map.Project(a.At),_map.Project(a.Objective),a.Executing?Green:Gold,true);
        }
        if(!UseChart && Unit!=null && _order!="")Arrow(_map.Project(Unit.At),_pointer,Paper,true);
    }
}

