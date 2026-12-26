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
    // The paper extends beyond the viewport while the orthographic buffer
    // pans. These exclusions are in the same logical pixels as the HUD.
    private readonly List<Rect2> _mapWindows=[];
    private Rect2 _paper;
    private void MapMargins()
    {
        _mapWindows.Clear();
        _paper=Full.Grow(-7);
        if(_atlasOnly)return;
        if(_screen==Screen.Setup)
        {
            _paper=Rect(382,85,794,802);
            return;
        }
        _paper=Rect(7,103,1586,790);
        _mapWindows.Add(Rect(1206,72,394,49));
        if(_panel!="")
        {
            float edge=_panel switch {"build"=>691,"battle" or "forecast"=>555,_=>WideDesk?824:467};
            _mapWindows.Add(Rect(0,100,edge,789));
        }
        if(S.Exercise!=null)_mapWindows.Add(Rect(1220,87,380,_collapseLesson?61:380));
        else if(EntryVisible && _briefExpanded)
        {
            _mapWindows.Add(Rect(1307,116,293,313));
            _mapWindows.Add(Rect(1349,428,251,235));
        }
        else
        {
            int groups=_collapsedTheatres?0:Math.Clamp(Side.Armies.Select(a=>a.Theatre).Distinct().Take(4).Count(),1,4);
            float bottom=180+groups*57+(Game.Fighting.Any()?42:0)+(EntryVisible?39:0);
            if(_reports)bottom+=326;
            else
            {
                int active=S.Battles.Count(LocalReport);
                if(active==0 && S.BattleReports.LastOrDefault(LocalReport) is {} recent && S.Day-recent.Finish<=16)active=1;
                if(active>0)bottom+=46+Math.Min(3,active)*36;
                if(S.News.Count>0)bottom+=45;
            }
            _mapWindows.Add(Rect(1349,116,251,bottom-116));
        }
        _mapWindows.Add(Rect(1554,609,46,232));
        _mapWindows.Add(Rect(1264,836,336,64));
        if(_showMini)_mapWindows.Add(Rect(1360,662,199,177));
        else if(_showTroops)_mapWindows.Add(Rect(1360,798,199,42));
        if(!WideDesk && _panel is not ("battle" or "forecast") && !PassageOpen)
        {
            if(Player==null)_mapWindows.Add(Rect(610,834,383,66));
            else
            {
                int officers=Math.Clamp(Side.Armies.Select(u=>u.Leader).Distinct().Take(7).Count(),1,7);
                float width=146+89*officers;
                _mapWindows.Add(Rect(864-width*.5f,807,width,93));
            }
        }
        if(ArmyTools)_mapWindows.Add(Rect(477,700,774,111));
        if(_order!="" && _panel!="army")_mapWindows.Add(Rect(564,663,512,49));
        if(_map.Mode>0 && _order=="")
            _mapWindows.Add(LegendFrame(LegendKey()).Grow(6));
    }
    private bool OnPaper(Rect2 box,bool buffer=false)
    {
        if(buffer && UseChart && !Full.Intersects(box))return true;
        if(!_paper.Encloses(box))return false;
        foreach(var window in _mapWindows)
            if(window.Intersects(box))return false;
        return true;
    }
    private bool BookLabel(Rect2 box)=>OnPaper(box,true) && Reserve(box);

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
        _stacks.Clear();_flares.Clear();
        MapMargins();
        _countryNames.Clear();
        if(_fieldView && _screen==Screen.Campaign)return;
        if(_panel=="nation" && _tab==4 && Side.Column is {} relief)
        {
            if(relief.Transport>0 && Side.Armies.Find(u=>u.Id==relief.Transport) is {Convoy:{} ferry} escort)
            {
                var loc=ferry.Position(escort,DisplayDay);
                var at=_map.Project((float)loc.X,(float)loc.Y,0);
                Dot(at.X,at.Y,16,Ink);Ring(at.X,at.Y,15,Gold,2);Icon("navy",at.X,at.Y,20,Paper);
            }
            else if(relief.Transport==0)
            {
                Trail([relief.At,..relief.Route],PlanGold,true);
                var vehicle=_map.Project(relief.At);
                Icon("truck",vehicle.X,vehicle.Y,24,Paper);
            }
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
                float width=Measure(_zh,size,water.name)+8;
                var band=Rect(point.X-width*.5f,point.Y-size*.6f,width,size*1.42f);
                if(BookLabel(band))CenterText(band.Position.X,band.Position.Y,width,water.name,size,Op(Blue,.72f));
            }
        }
        if(_area>0 && _screen==Screen.Campaign && _panel is "area" or "build")
        {
            var pt=_map.Project(_area);Ring(pt.X,pt.Y,16,Gold,2.2f);
        }
        if(_screen==Screen.Campaign && !_atlasOnly)
        {
            DrawOrders();
            if(_map.Mode!=6)
            {
                ReserveTownMarks();
                if(_panel!="supply")PlanMarkers();
                FieldInk();
            }
        }
        if(_panel=="supply" && !_atlasOnly)SupplyMap();
        if(_panel=="pockets" && !_atlasOnly)DrawRetreat();
        if(_panel=="build" && !_atlasOnly)WorksMap();
        if(_map.Zoom>.36f && _showNames)
        {
            if(_map.Zoom>=1.78f && (_screen!=Screen.Campaign || _atlasOnly || _map.Mode==6))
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
            DrawTitles();
            if(_map.Mode==7 && _map.Zoom>.8f)
            {
                foreach(int id in _terminals)
                    if(Map[id].Value>=(_map.Zoom<1.05f?7:3) && !_seatMarks.Contains(id))
                        City(Map[id],false);
            }
            if(_map.Mode==0 && _map.Zoom>=1.10f)DrawPorts();
            if(_map.Zoom>1.26f)
            {
                int threshold=TownThreshold;
                foreach(var p in Hubs)
                    if(p.Id>0 && p.Value>=threshold && !_seatMarks.Contains(p.Id) &&
                       (_map.Mode!=7 || p.Value<3 || Junctions[p.Id].Length+Departures[p.Id].Length==0))City(p,false);
            }
        }
        if(_map.Zoom<=.36f && _showNames)DrawTitles();
        if(_screen==Screen.Campaign && !_atlasOnly)
        {
            if(_map.Mode==6)AirChart();
            else if(_panel!="supply")DrawMarkers();
        }
    }

    private int TownThreshold=>_map.Zoom switch { <2.1f=>7,<2.8f=>5,<3.3f=>4,<4.3f=>3,_=>1 };

    // The station and town can occupy the same ground. Find the displayed
    // town symbol before placing the cards, then draw it at that exact point.
    private Vector2 TownSpot(Place p,Vector2 loc,bool terminal)
    {
        if(terminal || _map.Zoom<=3.15f || _screen!=Screen.Campaign || _atlasOnly || !_showTroops ||
           _map.Mode==WarTable.NavalMode)return loc;
        var side=Game.Controller(p.Id);
        if(!CanLocate(side,p.Id) || !side.Armies.Any(a=>!a.Afloat && a.At==p.Id &&
           _field.Placement(a,out _) && !VisibleMarch(side,a)))return loc;
        var berth=_field.Berth(p.Id);
        var station=_map.Project(berth.X,berth.Y,_map.Ground(berth.X,berth.Y));
        return loc+new Vector2(station.X<loc.X?1:-1,-.2f).Normalized()*Math.Clamp(_map.Zoom*2.36f,10,29);
    }

    private void ReserveTownMarks()
    {
        if(!_showNames || _map.Zoom<=.36f)return;
        void ReserveMark(Place p,int r)
        {
            var loc=_map.Project(p.Id);
            if(!VisibleMap.HasPoint(loc))return;
            bool terminal=_map.Mode==7 && (Departures[p.Id].Length>0 || Junctions[p.Id].Length>0);
            var at=TownSpot(p,loc,terminal);
            _labels.Add(Rect(at.X-r,at.Y-r,2*r,2*r));
        }
        foreach(var c in Game.Active)
            if(c.GovernmentAt>0 && (_map.Zoom>=1.06f || c.Def.GreatPower || c==Side))ReserveMark(Map[c.GovernmentAt],13);
        if(_map.Zoom<=1.26f)return;
        int minimum=TownThreshold;
        foreach(var p in Hubs)
            if(p.Id>0 && p.Value>=minimum)ReserveMark(p,p.Value>=6?6:4);
    }

    private void City(Place p,bool capital)
    {
        var loc=_map.Project(p.Id);float x=loc.X,y=loc.Y;
        if(!VisibleMap.HasPoint(loc) || !OnPaper(Rect(x-5,y-5,10,10).Grow(capital?8:1),true))return;
        bool terminal=_map.Mode==7 && (Departures[p.Id].Length>0 || Junctions[p.Id].Length>0);
        if(_map.Mode==6 && _screen==Screen.Campaign && !_atlasOnly && Game.RunwayCapacity(Side,p.Id)>0)return;
        var spotAt=TownSpot(p,loc,terminal);
        if(spotAt!=loc)
        {
            _pen.DrawLine(loc,spotAt,Op(Black,.81f),2.9f,true);
            _pen.DrawLine(loc,spotAt,Op(Paper,.76f),1.1f,true);
            loc=spotAt;x=loc.X;y=loc.Y;
        }
        if(_panel=="supply" && _supplyPoints.Contains(p.Id) || terminal && !capital)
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
            if(!Stamp("city",p.Value>=6?6:4,x-8,y-8))CityDot(x,y,r);
            if(_map.Mode==0 && _map.Zoom<(p.Value>=7?2.08f:2.56f))return;
        }
        if(p.Port && _map.Zoom>2.7f && _map.Mode!=0)Icon("navy",x-11,y+6,12,Op(White,.85f));
        int fs=capital?16:p.Value>=5?15:14;
        string label=p.Name;
        if(_map.Mode==3 && _map.Zoom>2 && !capital && _panel!="supply" && Game.SharesGround(Game.Controller(p.Id)))
            label+=" 铁"+Game.R(p.Id).Rail;
        var w=Measure(_bold,fs,label)+7;
        float margin=capital?15:terminal?13:9;
        bool left=_map.Zoom>3.15f && x<_map.Project(p.Id).X;
        float near=left?x-w-margin:x+margin,far=left?x+margin:x-w-margin;
        Rect2 spot=default;
        foreach(var option in new[]{Rect(near,y-11,w,22),Rect(far,y-11,w,22),Rect(x-w*.5f,y+14,w,22),
            Rect(x-w*.5f,y-36,w,22),Rect(near,y+8,w,22),Rect(far,y+8,w,22),
            Rect(near,y-31,w,22),Rect(far,y-31,w,22),Rect(x-w*.5f,y+35,w,22)})
        {
            if(!BookLabel(option))continue;
            spot=option;break;
        }
        if(spot.Size==Vector2.Zero)
        {
            if(!capital && p.Value<7)return;
            foreach(float offset in new[]{-52f,50f,-76f,74f})
            {
                var extra=Rect(x-w*.5f,y+offset,w,22);
                if(BookLabel(extra)){spot=extra;break;}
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
        // The name can be displaced over open water or the other side
        // of a border. A narrow dark keyline stays legible on either.
        var baseline=new Vector2(spot.Position.X+3,spot.Position.Y-1+_bold.GetAscent(fs)).Round();
        _pen.DrawStringOutline(_bold,baseline,label,HorizontalAlignment.Left,-1,fs,3,new Color("121b1cee"));
        _pen.DrawString(_bold,baseline,label,HorizontalAlignment.Left,-1,fs,capital?White:Paper);
    }

    private string AtName(int i)=>Map[i].Name;
    private readonly record struct RouteEdge(Corridor Path,int From,int To);
    // Index by the undirected geographic edge, then use the first route's
    // direction for every lane. Opposing traffic cannot paint over its twin.
    private static readonly RouteEdge[][] _routesByEdge=Corridors.SelectMany(path=>path.Hubs
        .Select((to,index)=>new RouteEdge(path,index==0?path.Source:path.Hubs[index-1],to)))
        .GroupBy(e=>(Math.Min(e.From,e.To),Math.Max(e.From,e.To)))
        .Select(g=>g.OrderBy(e=>e.Path.Goods,StringComparer.Ordinal).ToArray()).ToArray();
    private static readonly int[] _terminals=Corridors.SelectMany(p=>p.Hubs.Prepend(p.Source)).Distinct().ToArray();
    private static Color FreightInk(string cargo)=>cargo switch
    {
        "steel"=>Blue,"rubber"=>Green,"coal"=>new("e0b287"),_=>Gold
    };
    private bool CorridorOpen(Corridor route)=>Game.ReportedThroughput(route) is null or >.2;
    private void DrawCorridors()
    {
        var open=Corridors.ToDictionary(route=>route,CorridorOpen);
        var view=VisibleMap.Grow(22);
        foreach(var lines in _routesByEdge)
        {
            var a=_map.Project(lines[0].From);
            var b=_map.Project(lines[0].To);
            if(!view.HasPoint(a) && !view.HasPoint(b) && !view.Intersects(new Rect2(a,b-a).Abs()))continue;
            if(a.DistanceSquaredTo(b)<4)continue;
            var normal=a.DirectionTo(b).Orthogonal();
            const float spacing=4.65f;
            if(lines.Length>1 || lines.Any(l=>!open[l.Path]))
            {
                // Protect the narrow ribbon, not the whole bounding box of
                // a diagonal. Both endpoints are booked below as terminals.
                int n=Math.Clamp(Mathf.CeilToInt(a.DistanceTo(b)/14),1,96);
                for(int j=1;j<n;j++)
                {
                    var point=a.Lerp(b,j/(float)n);
                    if(view.HasPoint(point))_labels.Add(Rect(point.X-8,point.Y-8,16,16));
                }
            }
            _pen.DrawLine(a,b,Op(Black,.78f),5.2f+spacing*(lines.Length-1),true);
            for(int i=0;i<lines.Length;i++)
            {
                var route=lines[i].Path;
                var shift=normal*((i-(lines.Length-1)*.5f)*spacing);
                var ink=FreightInk(route.Goods);
                _pen.DrawLine(a+shift,b+shift,open[route]?ink:Op(ink,.38f),2.46f,true);
                if(!open[route])_pen.DrawDashedLine(a+shift,b+shift,Red,2.61f,6,true,true);
            }
        }
        foreach(int id in _terminals)
        {
            var p=_map.Project(id);
            if(!view.HasPoint(p))continue;
            bool source=Departures[id].Length!=0;
            var lines=Departures[id].Concat(Junctions[id]).OrderBy(r=>r.Goods,StringComparer.Ordinal).ToArray();
            float radius=Map[id].Capital?15.5f:source?9.5f:6;
            _labels.Add(Rect(p.X-radius,p.Y-radius,radius*2,radius*2).Grow(1));
            if(source)Ring(p.X,p.Y,radius,Black,4.5f);
            else Dot(p.X,p.Y,radius,Black);
            if(lines.Length==1 && !source)
            {
                var path=lines[0];
                Diamond(p.X,p.Y,radius-1,open[path]?FreightInk(path.Goods):Red);
                continue;
            }
            float sweep=Mathf.Tau/lines.Length;
            for(int i=0;i<lines.Length;i++)
            {
                var path=lines[i];
                float start=-Mathf.Pi*.5f+sweep*i;
                float breakWidth=lines.Length==1?0:.107f;
                _pen.DrawArc(p,source?radius:radius*.56f,start+breakWidth,start+sweep-breakWidth,24,
                    open[path]?FreightInk(path.Goods):Red,source?2.45f:3.65f,true);
            }
        }
    }
    private static readonly bool[] SurveyTrunks=Map.Select(p=>Simulation.SurveyRail(p)>=3).ToArray();
    private void DrawRailNetwork()
    {
        // Public trunk routes remain on the chart as dashed survey marks.
        // Updating a remote railway must not change a single line of them.
        bool Main(int i,bool shared)=>shared?Game.R(i).Rail>=3:SurveyTrunks[i];
        foreach(var p in Map)
        {
            if(p.Id==0)continue;
            bool shared=Game.SharesGround(Game.Controller(p.Id));
            if(!Main(p.Id,shared) || !VisibleMap.HasPoint(_map.Project(p.Id)))continue;
            foreach(int j in p.Adjacent)
            {
                if(p.Id>=j)continue;
                bool other=Game.SharesGround(Game.Controller(j));
                if(!Main(j,other))continue;
                Vector2 a=_map.Project(p.Id),b=_map.Project(j);
                if(a.DistanceTo(b)>560)continue;
                bool surveyed=!shared || !other;
                _pen.DrawLine(a,b,Op(Black,surveyed?.29f:.42f),surveyed?2:3,true);
                _pen.DrawDashedLine(a,b,Op(Paper,surveyed?.39f:.64f),1.1f,5,true,true);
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
        {
            if(UnitFilter==0 && !LocalReport(b) || !CanSee(b))continue;
            var end=_map.Project(b.To);
            if(!VisibleMap.HasPoint(end))continue;
            var start=_map.Project(b.From);
            float detail=_showTroops && !b.Landing?Mathf.SmoothStep(6.5f,11.2f,_map.Zoom):0;
            var inset=start.DirectionTo(end)*Math.Min(17,start.DistanceTo(end)*.2f)*detail;
            var color=b.Attacker==S.Player?Green:Op(Red,.91f);
            Arrow(start+inset,end-inset,Op(color,color.A*(1-.29f*detail)),b.Landing);
        }
        foreach(var war in Game.Fighting)
        foreach(var tag in new[]{war.A,war.B})
        {
            var plan=war.For(tag);
            if(_map.Mode==5 && plan.Fronts.Count>0)continue;
            if(!plan.Active || plan.Staging<=0 || S.Player!=tag && (_map.Mode!=5 || Player!=null && S.Fog && !Game.Allies(Player,Game.C(tag))))continue;
            Vector2 end=_map.Project(plan.Goal);
            if(!VisibleMap.HasPoint(end))continue;
            var ink=plan.Advancing?Red:Gold;
            Arrow(_map.Project(plan.Staging),end,ink,!plan.Advancing);
            Ring(end.X,end.Y,25,ink,2);
            string note=AtName(plan.Goal)+"   "+plan.Stage+"   "+plan.Preparation.ToString("P0");
            float x=end.X-98,y=end.Y+31;
            if(!BookLabel(Rect(x-2,y-2,200,31)))continue;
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

