using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private sealed record StackMarker(Country Country,int Tile,Army[] Troops,Vector2 Point,Rect2 Box,bool Compact,
        int Places,int Destination,Rect2 Column,int ColumnCount=0);
    private sealed record ContactMarker(Engagement Battle,Vector2 Point,Rect2 Box,Engagement[] Events);
    private readonly List<StackMarker> _stacks=[];
    private readonly List<ContactMarker> _flares=[];

    private int _unitFilter=-1;
    private int UnitFilter=>_unitFilter>=0?_unitFilter:Player is {AtWar:true}?0:1;
    private void SetUnitFilter(int value)
    {
        _unitFilter=value;_map.Dirty=true;RequestRedraw();
    }
    private bool CanLocate(Country c,int tile)=>Game.GroundContact(c,tile);
    private bool CanSee(Engagement e)=>Game.GroundBattleVisible(e);

    private bool VisibleMarch(Country c,Army unit)=>unit.To>0 && !unit.Afloat && unit.ArrivesAt>unit.DepartedAt &&
        Map[unit.At].Adjacent.Contains(unit.To) && CanLocate(c,unit.To);

    private Vector2 MarchPoint(Army unit)
    {
        // Use the same berth, interpolated hour and sloping relief as the
        // 3D column. At is still the origin until the movement completes.
        var here=_field.Seat(unit);
        return _map.Project(here.X,here.Y,_map.Ground(here.X,here.Y));
    }

    // The column is evidence of a crossing only on accessible, observed
    // ground. A straight interpolation may also cut over water or a corner
    // of a neutral country. Keep the origin for those cases and retreats.
    private int MarchTile(Country country,Army unit)
    {
        if(unit.Retreat!=null)return unit.At;
        var here=_field.Seat(unit);
        int tile=_map.Id(Mathf.FloorToInt(here.X),Mathf.FloorToInt(here.Y));
        return tile>0 && Game.Friendly(country,tile) && CanLocate(country,tile)?tile:unit.At;
    }

    // The 3D layer interpolates within an hour. Rebuild its map annotations
    // only when a visible marker actually moved or its click target changed.
    private bool CountersMoved()
    {
        if(_modal!="" || !_showTroops || _atlasOnly || _screen!=Screen.Campaign)return false;
        // Pausing snaps the model to the last published hour. Also account
        // for the exact translation of the cached orthographic chart.
        var shift=UseChart?_chartOffset-_startOffset:Vector2.Zero;
        foreach(var m in _stacks)
        {
            if(_paused && m.Destination==0)continue;
            if(!Full.Intersects(new Rect2(m.Box.Position+shift,m.Box.Size)) && !Full.HasPoint(m.Point+shift))continue;
            foreach(var a in m.Troops)
            {
                if(m.Destination==0)
                {
                    if(a.To>0 && VisibleMarch(m.Country,a))return true;
                    continue;
                }
                if(m.Destination!=a.To || !VisibleMarch(m.Country,a) || !CanLocate(m.Country,a.At) ||
                   (m.Point+shift).DistanceSquaredTo(MarchPoint(a))>.25f || m.Tile!=MarchTile(m.Country,a))return true;
            }
        }
        return false;
    }

    private sealed class District(Country country,int tile,Vector2 anchor,int rank,bool highlighted,int destination)
    {
        public readonly Country Side=country;
        public readonly int Tile=tile,Rank=rank,Destination=destination;
        public readonly Vector2 Anchor=anchor;
        public readonly bool Highlighted=highlighted;
        public readonly List<Army> Units=[];
        public int Places=1,Pin=-1;
    }

    // Screen distances follow projection and roll, without joining a chain
    // of adjacent markers into a single group extending along the whole front.
    // At operational scale the counter itself marks the ground. Only
    // separate it from its province when a city, battle or model needs it.
    private bool AtPosts=>_map.Zoom<4.85f && S.Exercise==null;
    private bool GroupMap=>_map.Zoom<6.85f && S.Exercise==null &&
        _order=="" && (_map.Zoom<2.55f || !ArmyTools);
    private float MapSpacing=>Math.Min(91*_map.Zoom,Mathf.Lerp(108,45,Mathf.SmoothStep(1.14f,4.65f,_map.Zoom)));
    private static float ScreenDistance(Vector2 a,Vector2 b)
    {
        var d=a-b;
        return d.X*d.X+1.79f*d.Y*d.Y;
    }

    private void PlanContacts()
    {
        var theatre=new List<(Engagement first,Vector2 at,List<Engagement> battles)>();
        var radius=MapSpacing*.88f;
        bool Pinned(Engagement e)=>e.Id==_engagement && _panel=="battle";
        foreach(var b in S.Battles.OrderByDescending(Pinned)
            .ThenByDescending(LocalReport).ThenBy(e=>Game.GroundBattleShared(e) && e.Unopposed)
            .ThenByDescending(e=>Map[e.To].Value).ThenBy(e=>e.Id))
        {
            var at=_map.Project(b.To);
            if(!VisibleMap.HasPoint(at) || !CanSee(b) || UnitFilter==0 && !LocalReport(b))continue;
            List<Engagement>? include=null;
            float best=radius*radius;
            if(GroupMap && _map.Zoom<3.9f && !Pinned(b))
            foreach(var (first,origin,battles) in theatre)
            {
                if(Pinned(first) || LocalReport(first)!=LocalReport(b))continue;
                var dist=ScreenDistance(origin,at);
                if(dist<best){best=dist;include=battles;}
            }
            if(include!=null)include.Add(b);
            else theatre.Add((b,at,[b]));
        }
        foreach(var (b,at,events) in theatre)
        {
            // Place the seal off the attack axis, not over the assault
            // arrow or one side's post. Keep a line to the contested cell.
            var preferred=(_map.Project(b.From)-at).Normalized().Orthogonal();
            if(preferred.Y>0)preferred=-preferred;
            float size=GroupMap?(LocalReport(b)?37:33):43;
            float width=events.Count==1?size:events.Count<10?52:61;
            var box=CounterSlot(at,width,size,preferred,6);
            if(box.Size.X>0)_flares.Add(new(b,at,box,events.ToArray()));
        }
    }

    private void ProtectFigures(List<Army> group)
    {
        if(_map.Zoom<5.2f || _map.Mode==WarTable.NavalMode)return;
        foreach(var unit in group)
        {
            if(!_field.Placement(unit,out var frame))continue;
            Vector2 Project(float x,float y)
            {
                var p=frame*new Vector3(x,y,0);
                return _map.Project(p.X,p.Z,p.Y);
            }
            var foot=Project(0,0);
            var top=Project(0,2.65f);
            bool armor=unit.Type=="armor";
            // Keep the full bounds of the charge and both flanks clear even
            // while the label pass is cached between animation frames.
            bool fighting=!armor && _field.OnLine(unit);
            float radius=Math.Clamp(frame.Basis.X.Length()*_map.Zoom*(armor?1.94f:fighting?1.64f:1.21f),12,54);
            _labels.Add(Rect(Math.Min(foot.X,top.X)-radius,Math.Min(foot.Y,top.Y)-7,
                Math.Abs(top.X-foot.X)+radius*2,Math.Abs(top.Y-foot.Y)+14+(fighting?.71f*radius:0)));
            if(armor)
            {
                // Include the whole line of the gun, including the first
                // part of a muzzle flash, even in a close pursuit.
                var turret=Project(.16f,1.91f);
                var muzzle=Project(4.34f,2.1f);
                _labels.Add(new Rect2(turret,muzzle-turret).Abs().Grow(10));
            }
        }
    }

    // Book space in priority order. Only visible, same-country formations
    // join a stack. Selectable members never include unseen troops.
    private void PlanMarkers()
    {
        _counterLinks.Clear();
        if(!_showTroops || UnitFilter==2 || _map.Zoom<.7f || _panel=="build" && _tab==2)
        {
            PlanContacts();
            return;
        }

        var contacts=new HashSet<int>();
        foreach(var battle in S.Battles)
        {
            if(!CanSee(battle) || UnitFilter==0 && !LocalReport(battle))continue;
            contacts.Add(battle.From);contacts.Add(battle.To);
            if(Game.GroundBattleShared(battle))
                foreach(var line in battle.Troops)
                    if(line.Left<0)contacts.Add(line.At);
        }
        var candidates=new List<District>();
        var posts=new HashSet<int>();
        var multinational=new HashSet<int>();
        foreach(var c in Game.Active)
        {
            bool ours=c==Player;
            if(!ours && UnitFilter==0 && !Side.Hostile(c.Tag))continue;
            if(_unitFilter<0 && !ours && !c.AtWar && _map.Mode==0 && _map.Zoom<2.28f &&
                _panel is not ("army" or "military"))continue;
            if(_unitFilter<0 && _map.Zoom<1 && !ours && !c.Def.GreatPower && !Side.Hostile(c.Tag))continue;

            // A sighting at the origin alone must not reveal an unseen
            // route. Columns with different clocks can be far apart even
            // if they are following the same road.
            (int At,int Exit,int Start,int End,bool Retreat) Post(Army u)
            {
                bool moving=VisibleMarch(c,u);
                return (u.At,moving?u.To:0,moving?u.DepartedAt:0,moving?u.ArrivesAt:0,u.Retreat!=null);
            }
            foreach(var g in c.Armies.Where(a=>!a.Afloat).GroupBy(Post))
            {
                int id=g.Key.At;
                var point=g.Key.Exit>0?MarchPoint(g.First()):_map.Project(id);
                if(!VisibleMap.HasPoint(point) || !CanLocate(c,id))continue;
                bool selected=ours && g.Any(u=>_team.Contains(u.Id));
                int weight=(selected && !AtPosts?1500:0)+(contacts.Contains(id)?700:g.Key.Retreat && ours?465:0)+
                    (ours?120:c.Hostile(S.Player)?85:0)+Math.Min(g.Sum(a=>a.Divisions),100)+Map[id].Value;
                var district=new District(c,id,point,weight,selected,g.Key.Exit);
                district.Units.AddRange(g);candidates.Add(district);
                if(g.Key.Exit==0 && !g.Key.Retreat && !posts.Add(id))multinational.Add(id);
                if(!AtPosts)
                {
                    float radius=selected && _team.Count<=8?Math.Clamp(16+_map.Zoom*2.05f,18,39):5;
                    _labels.Add(Rect(point.X-radius,point.Y-radius,2*radius,2*radius));
                }
                if(_map.Zoom>=5.2f)ProtectFigures(district.Units);
            }
        }

        PlanContacts();
        var groups=new List<District>();
        foreach(var next in candidates.OrderByDescending(x=>x.Rank).ThenBy(x=>x.Tile).ThenBy(x=>x.Units[0].Id))
        {
            District? chosen=null;
            float best=MapSpacing*MapSpacing;
            if(GroupMap && Groupable(next))
            foreach(var group in groups)
            {
                if(group.Side!=next.Side || !Groupable(group))continue;
                var dist=ScreenDistance(group.Anchor,next.Anchor);
                if(dist<best){chosen=group;best=dist;}
            }
            if(chosen==null)groups.Add(next);
            else {chosen.Places++;chosen.Units.AddRange(next.Units);}
        }
        bool Groupable(District d)=>!d.Highlighted && d.Destination==0 && d.Units[0].Retreat==null &&
            !multinational.Contains(d.Tile) && !contacts.Contains(d.Tile);

        // Do not let a high-priority stack occupy the ground another
        // formation will need. Reserve the point, not the whole card:
        // a departing column can still sit beside the stationary one.
        int pins=_labels.Count;
        bool reserve=AtPosts && _map.Zoom>=2.55f;
        if(reserve)
            foreach(var district in groups)
            {
                district.Pin=_labels.Count;
                _labels.Add(new Rect2(district.Anchor-Vector2.One*4,Vector2.One*8));
            }
        void Release(District district)
        {
            if(district.Pin>=0)_labels[district.Pin]=default;
        }
        var placed=new HashSet<int>();
        foreach(var group in groups)
        {
            if(multinational.Contains(group.Tile) && group.Destination==0 && group.Units[0].Retreat==null)
            {
                if(!placed.Add(group.Tile))continue;
                var column=groups.Where(g=>g.Tile==group.Tile && g.Destination==0 && g.Units[0].Retreat==null).ToArray();
                foreach(var post in column)Release(post);
                if(PlaceColumn(column))continue;
                foreach(var post in column)PlaceStack(post);
            }
            else {Release(group);PlaceStack(group);}
        }
        if(reserve)_labels.RemoveRange(pins,groups.Count);
        AlignNeighbours();
    }

    // A dense cluster can leave a later card on the wrong side of an
    // earlier one. Exchange equal, ungrouped boxes only if both leaders
    // become shorter. The units and the world anchors stay paired.
    private void AlignNeighbours()
    {
        for(int i=0;i<_stacks.Count;i++)
        {
            var a=_stacks[i];
            if(a.Box!=a.Column || a.Places!=1)continue;
            for(int j=i+1;j<_stacks.Count;j++)
            {
                var b=_stacks[j];
                if(a.Country!=b.Country || b.Box!=b.Column || b.Places!=1 || a.Box.Size!=b.Box.Size ||
                   a.Point.DistanceSquaredTo(b.Point)>140*140)continue;
                float DistanceTo(Vector2 pt,Rect2 r)=>pt.DistanceSquaredTo(pt.Clamp(r.Position,r.End));
                if(DistanceTo(a.Point,b.Box)+4>=DistanceTo(a.Point,a.Box) ||
                   DistanceTo(b.Point,a.Box)+4>=DistanceTo(b.Point,b.Box))continue;
                _stacks[j]=b with {Box=a.Box,Column=a.Box};
                _stacks[i]=a=a with {Box=b.Box,Column=b.Box};
            }
        }
    }

    // Foreign formations sharing a billet keep independent flags, hit
    // rectangles and orders. A single stem joins the table to the town.
    private bool PlaceColumn(District[] groups)
    {
        int n=groups.Length;
        bool compact=n>3 || _map.Zoom<3.55f;
        int columns=n<=4?1:n<=10?2:Mathf.RoundToInt(Mathf.Sqrt(n));
        int rows=(n+columns-1)/columns;
        float w=(compact?54:82)+(groups.Any(g=>g.Units.Sum(u=>u.Divisions)>=100)?12:0);
        float h=compact?27:35;
        const float gap=4;
        var area=CounterSlot(groups[0].Anchor,(w+gap)*columns-gap,(h+gap)*rows-gap,Vector2.Up,6);
        if(area.Size.X==0)return false;
        for(int i=0;i<groups.Length;i++)
        {
            var group=groups[i];
            var rc=new Rect2(area.Position+new Vector2(i%columns*(w+gap),i/columns*(h+gap)),new(w,h));
            _stacks.Add(new(group.Side,group.Tile,group.Units.ToArray(),group.Anchor,rc,compact,1,0,i==0?area:default,i==0?n:0));
        }
        return true;
    }

    private void PlaceStack(District group)
    {
        var c=group.Side;var pt=group.Anchor;
        int tile=group.Tile;
        var troops=group.Units.ToArray();
        int count=troops.Sum(u=>u.Divisions);
        if(_unitFilter<0 && _map.Zoom<1.2f && c!=Player && !Side.Hostile(c.Tag) && count<6 && group.Rank<700)return;
        Vector2 away=Vector2.Zero;
        foreach(int adj in Map[tile].Adjacent)
            if(c.Hostile(Game.R(adj).Control))away+=(pt-_map.Project(adj)).Normalized();
        if(group.Destination>0)away=_map.Project(tile)-_map.Project(group.Destination);
        away=away.LengthSquared()<.12f?Vector2.Up:(away.Normalized()+Vector2.Up*.15f).Normalized();

        bool contested=AtPosts && _flares.Any(f=>Math.Abs(f.Point.X-pt.X)<88 && Math.Abs(f.Point.Y-pt.Y)<54);
        bool small=AtPosts && (_map.Zoom<4.05f || contested) || GroupMap && group.Places>1 && !group.Highlighted;
        float extra=(count>=100?12:0)+(group.Destination>0?14:group.Places>1?10:0);
        bool symbol=small && group.Places==1 && group.Destination==0 && _map.Zoom>=2.55f;
        float w=(small?symbol?68:54:82)+extra,h=small?27:35;
        Rect2 marker=AtPosts?AtPost(pt,w,h,away):default;
        if(marker.Size.X==0 && AtPosts && _map.Zoom>=2.55f)
        {
            // Preserve the branch symbol or movement arrow while looking
            // for a gap between adjacent posts. Only then draw a long lead.
            bool branch=group.Places==1 && group.Destination==0;
            marker=BesidePost(pt,(branch?68:54)+extra,away);
            if(marker.Size.X==0 && branch)marker=BesidePost(pt,54+extra,away);
            if(marker.Size.X>0)small=true;
        }
        if(marker.Size.X==0)marker=CounterSlot(pt,w,h,away,AtPosts?2:group.Rank>=700 || _map.Zoom>5?6:3,tile);
        if(marker.Size.X==0 && (!small || symbol))
        {
            small=true;
            if(AtPosts)marker=AtPost(pt,54+extra,27,away);
            if(marker.Size.X==0)marker=CounterSlot(pt,54+extra,27,away,AtPosts?3:5,tile);
        }
        // Even the smallest fallback shows its flag. A number alone is
        // ambiguous at a coalition front.
        if(marker.Size.X==0)
        {
            small=true;
            float flag=count>=100?57:45;
            if(AtPosts && _map.Zoom>=2.55f)marker=BesidePost(pt,flag,away,23);
            if(marker.Size.X==0)marker=CounterSlot(pt,flag,23,away,7);
            if(marker.Size.X==0)return;
        }
        if(group.Destination>0)tile=MarchTile(c,troops[0]);
        _stacks.Add(new(c,tile,troops,pt,marker,small,group.Places,group.Destination,marker));
    }

    // Most usable gaps are bounded by a town, another card, or a battle
    // marker. Their edges give us a few candidate rows and columns without
    // scanning a grid of pixels. Keep this pass local and allocation-free.
    private Rect2 BesidePost(Vector2 at,float width,Vector2 away,float height=27)
    {
        bool tight=height<26;
        float reach=tight?52:38;
        var size=new Vector2(width,height);
        var origin=at-size*.5f;
        var search=new Rect2(at-size,size*2).Grow(reach+4);
        int options=tight?24:12;
        Span<float> xs=stackalloc float[options],ys=stackalloc float[options];
        Span<Rect2> nearby=stackalloc Rect2[32];
        int obstacles=0;
        int nx=1,ny=1;
        xs[0]=MathF.Round(origin.X);ys[0]=MathF.Round(origin.Y);
        static void Edge(Span<float> values,ref int n,float x,float limit)
        {
            if(n==values.Length || Math.Abs(x-values[0])>limit || values[..n].Contains(x))return;
            values[n++]=x;
        }
        Edge(xs,ref nx,MathF.Ceiling(_paper.Position.X+3),width*.5f+reach);
        Edge(xs,ref nx,MathF.Floor(_paper.End.X-width-3),width*.5f+reach);
        Edge(ys,ref ny,MathF.Ceiling(_paper.Position.Y+3),height*.5f+reach);
        Edge(ys,ref ny,MathF.Floor(_paper.End.Y-height-3),height*.5f+reach);
        int windows=_mapWindows.Count;
        for(int k=0;k<windows+_labels.Count;k++)
        {
            var r=k<windows?_mapWindows[k]:_labels[k-windows];
            if(!search.Intersects(r))continue;
            if(k>=windows)
            {
                // In an exceptionally dense pile, use the ordinary outer
                // placement pass rather than ignoring unseen obstacles.
                if(obstacles==nearby.Length)return default;
                nearby[obstacles++]=r;
            }
            Edge(xs,ref nx,MathF.Floor(r.Position.X-width-3),width*.5f+reach);
            Edge(xs,ref nx,MathF.Ceiling(r.End.X+3),width*.5f+reach);
            Edge(ys,ref ny,MathF.Floor(r.Position.Y-height-3),height*.5f+reach);
            Edge(ys,ref ny,MathF.Ceiling(r.End.Y+3),height*.5f+reach);
        }
        Rect2 best=default;
        float cost=float.MaxValue;
        for(int j=0;j<ny;j++)
        for(int i=0;i<nx;i++)
        {
            var box=new Rect2(new Vector2(xs[i],ys[j]),size);
            var end=at.Clamp(box.Position,box.End);
            float gap=at.DistanceTo(end);
            if(gap>reach)continue;
            var drift=box.Position-origin;
            float value=gap+.26f*drift.Length()-.12f*away.Dot(drift);
            if(value>=cost)continue;
            var safe=box.Grow(3);
            if(!OnPaper(safe,true))continue;
            bool blocked=false;
            foreach(var r in nearby[..obstacles])
                if(r.Intersects(safe)){blocked=true;break;}
            if(blocked)continue;
            foreach(var line in _counterLinks)
            {
                if(CrossesBox(safe,line.A,line.B) || CrossesBox(line.Box,at,end))value+=tight?4:16;
                if(value>=cost || value>reach+9)break;
            }
            if(value>=cost || value>reach+9)continue;
            best=box;cost=value;
        }
        if(best.Size.X>0)
        {
            _labels.Add(best.Grow(3));
            if(!best.HasPoint(at))_counterLinks.Add((at,at.Clamp(best.Position,best.End),best));
        }
        return best;
    }

    private Rect2 AtPost(Vector2 at,float width,float height,Vector2 away)
    {
        var size=new Vector2(width,height);
        // Try to keep the painted rectangle over its own anchor. Small
        // shifts clear a neighbouring sign without drawing long leader lines.
        ReadOnlySpan<Vector2> offsets=[Vector2.Zero,away*7,Vector2.Up*10,Vector2.Down*10,
            Vector2.Left*16,Vector2.Right*16,Vector2.Up*(height*.5f+8),Vector2.Down*(height*.5f+8)];
        foreach(var delta in offsets)
        {
            var box=new Rect2((at+delta-size*.5f).Round(),size);
            var safe=box.Grow(3);
            if(!OnPaper(safe,true))continue;
            bool crossed=false;
            foreach(var prior in _labels)
                if(prior.Intersects(safe)){crossed=true;break;}
            if(crossed)continue;
            foreach(var link in _counterLinks)
                if(CrossesBox(safe,link.A,link.B)){crossed=true;break;}
            if(crossed)continue;
            _labels.Add(safe);
            if(!box.HasPoint(at))_counterLinks.Add((at,at.Clamp(box.Position,box.End),box));
            return box;
        }
        return default;
    }

    private readonly List<(Vector2 A,Vector2 B,Rect2 Box)> _counterLinks=[];
    private static readonly int[] CounterGaps=[11,24,40,58,79,104,133];
    private static readonly Vector2[] CounterDirections=[
        Vector2.Up,Vector2.Left,Vector2.Right,Vector2.Down,
        new(-.62f,-1),new(.62f,-1),new(-.62f,1),new(.62f,1),
        new(-1,-.65f),new(1,-.65f),new(-1,.65f),new(1,.65f),
        new(-1,-1),new(1,-1),new(-1,1),new(1,1)];

    private static bool CrossesBox(Rect2 area,Vector2 a,Vector2 b)
    {
        if(Math.Max(a.X,b.X)<area.Position.X || Math.Min(a.X,b.X)>area.End.X ||
           Math.Max(a.Y,b.Y)<area.Position.Y || Math.Min(a.Y,b.Y)>area.End.Y)return false;
        var normal=(b-a).Orthogonal();
        return Math.Abs((area.GetCenter()-a).Dot(normal))<=normal.Abs().Dot(area.Size)*.5f;
    }

    private Rect2 CounterSlot(Vector2 at,float w,float h,Vector2 axis,int rings,int tile=0)
    {
        // Score the actual end of the leader, not just the centre of
        // the card. Penalize crossings and covered leaders.
        var half=new Vector2(w,h)*.5f;
        Rect2 best=default;
        float min=float.MaxValue;
        for(int ring=0;ring<rings;ring++)
        {
            int gap=CounterGaps[ring];
            if(gap>=min)break;
            foreach(var dir in CounterDirections)
            {
                var delta=dir*(half+Vector2.One*gap);
                var box=new Rect2((at+delta-half).Round(),half*2);
                var end=at.Clamp(box.Position,box.End);
                float cost=at.DistanceTo(end)+.23f*delta.Length()+16*(1-axis.Dot(delta.Normalized()));
                if(cost>=min)continue;
                var safe=box.Grow(3);
                if(!OnPaper(safe,true))continue;
                bool busy=false;
                foreach(var prior in _labels)
                    if(prior.Intersects(safe)){busy=true;break;}
                if(busy)continue;
                if(tile>0 && _map.Zoom<4 && Full.HasPoint(box.GetCenter()))
                {
                    int beneath=_map.Pick(box.GetCenter());
                    if(beneath==0 || Game.R(beneath).Control!=Game.R(tile).Control)cost+=21;
                    if(cost>=min)continue;
                }
                foreach(var link in _counterLinks)
                {
                    if(CrossesBox(link.Box,at,end) || CrossesBox(safe,link.A,link.B))cost+=84;
                    var a=end-at;
                    var b=link.B-link.A;
                    if(a.Cross(link.A-at)*a.Cross(link.B-at)<0 && b.Cross(at-link.A)*b.Cross(end-link.A)<0)cost+=78;
                    if(cost>=min)break;
                }
                if(cost>=min)continue;
                min=cost;best=box;
            }
        }
        if(best.Size.X>0)
        {
            _labels.Add(best.Grow(2));
            _counterLinks.Add((at,at.Clamp(best.Position,best.End),best));
        }
        return best;
    }

    private Rect2 Slot(Vector2 anchor,float w,float h,Vector2 axis,int rings)
    {
        Rect2 best=default;
        float min=float.PositiveInfinity;
        for(int ring=0;ring<rings;ring++)
        {
            for(int i=0;i<12;i++)
            {
                var dir=Vector2.Up.Rotated(i*Mathf.Tau/12);
                var delta=new Vector2(dir.X*(w*.5f+13+ring*(w*.47f+5)),dir.Y*(h*.5f+13+ring*(h*.75f+5)));
                float cost=delta.Length()+26*(1-axis.Dot(dir));
                if(cost>=min)continue;
                var rc=new Rect2((anchor+delta-new Vector2(w/2,h/2)).Round(),new Vector2(w,h));
                bool overlaps=false;
                var safe=rc.Grow(3);
                if(!OnPaper(safe,true))continue;
                foreach(var prior in _labels)if(prior.Intersects(safe)){overlaps=true;break;}
                if(overlaps)continue;
                min=cost;best=rc;
            }
            if(min<46+ring*23)break;
        }
        if(best.Size.X>0)_labels.Add(best.Grow(1));
        return best;
    }

    private void MapLeader(Vector2 pt,Rect2 area,Color ink,float inset=4)
    {
        var end=pt.Clamp(area.Position,area.End);
        var start=pt.MoveToward(end,inset);
        if(pt.DistanceTo(end)<inset+3)return;
        _pen.DrawLine(start,end,Op(Black,.89f),3.2f,true);
        _pen.DrawLine(start,end,Op(ink,.88f),1.3f,true);
        Dot(start.X,start.Y,2.9f,Black);Dot(start.X,start.Y,1.8f,ink);
    }
    private void ReportCounters()
    {
        var boxes=_stacks.Where(s=>s.Places==1 && s.Column==s.Box && Full.HasPoint(s.Point) &&
            OnPaper(new Rect2(s.Point-Vector2.One*10,Vector2.One*20))).ToArray();
        if(boxes.Length==0)return;
        var distances=boxes.Select(s=>s.Point.DistanceTo(s.Point.Clamp(s.Box.Position,s.Box.End))).Order().ToArray();
        if(Has("counter-details"))
            foreach(var s in boxes.OrderByDescending(s=>s.Point.DistanceTo(s.Point.Clamp(s.Box.Position,s.Box.End))))
                GD.Print($"Post {s.Tile} {s.Country.Tag} {s.Troops.Length} columns   anchor {s.Point}   card {s.Box}   gap {s.Point.DistanceTo(s.Point.Clamp(s.Box.Position,s.Box.End)):0.0}");
        int overlaps=0;
        for(int i=0;i<boxes.Length;i++)
            for(int j=0;j<i;j++)if(boxes[i].Box.Intersects(boxes[j].Box))overlaps++;
        GD.Print($"Counters {boxes.Length} on post {distances.Count(d=>d<=1)} median {distances[boxes.Length/2]:0.0} px "+
            $"p90 {distances[9*boxes.Length/10]:0.0} px overlaps {overlaps}");
    }
    private void DrawMarkers()
    {
        foreach(var m in _stacks)
        {
            if(m.Column.Size.X==0)continue;
            bool selected=m.Troops.Any(u=>_team.Contains(u.Id));
            var ink=selected?Gold:m.Destination>0?Blue:m.Country==Player?Paper:Side.Hostile(m.Country.Tag)?Red:Tan;
            float inset=0;
            if(m.Destination==0 && _showNames)
            {
                if(_seatMarks.Contains(m.Tile))inset=11;
                else if(Map[m.Tile].IsHub && _map.Zoom>1.26f && Map[m.Tile].Value>=TownThreshold)inset=5;
            }
            MapLeader(m.Point,m.Column,ink,inset);
            if(m.ColumnCount>1)DrawBillet(m);
        }
        foreach(var m in _flares)MapLeader(m.Point,m.Box,Gold);
        foreach(var m in _stacks)FormationCounter(m);
        foreach(var m in _flares)ContactSeal(m);
    }

    private void DrawBillet(StackMarker first)
    {
        var area=first.Column;
        _pen.DrawRect(area.Grow(3),Op(Ink,.94f));
        _pen.DrawRect(area.Grow(2),Brass,false,1);
        string heading=$"{AtName(first.Tile)} · {first.ColumnCount} 国驻军";
        int columns=Mathf.RoundToInt((area.Size.X+4)/(first.Box.Size.X+4));
        int last=first.ColumnCount%columns;
        if(last!=0)
        {
            float width=(columns-last)*(first.Box.Size.X+4)-4;
            CenterText(area.End.X-width,area.End.Y-first.Box.Size.Y+3,width,
                width>=120?heading:first.ColumnCount+" 国",14,Gold,_bold);
        }
        HitArea(area,"共同驻军",()=>Select(first.Tile),heading+"\n点击对应旗帜查看该国部队",()=>Alternate(first.Tile),first.Tile);
    }

    // Hover belongs to the live cursor layer. Do not rebuild a cached
    // chart just to trace a sign to its underlying town(s) or column.
    private bool HighlightCounter(Hit hit)
    {
        if(hit.Units==null && hit.Battle==0 && hit.Label!="展开战斗")return false;
        if(_moving || _selecting || _drawingLine)return true;
        var offset=UseChart?_chartOffset-_startOffset:Vector2.Zero;
        var area=hit.Rect;
        var center=area.GetCenter();
        var source=area;
        bool circle=hit.Battle>0;
        void Trace(Vector2 at)
        {
            if(!OnPaper(new Rect2(at-Vector2.One*10,Vector2.One*20)))return;
            var join=circle?center.MoveToward(at,area.Size.X*.5f+2):at.Clamp(source.Position,source.End);
            float r=at.DistanceTo(join)<16?6:9;
            if(at.DistanceTo(join)>r+1)
            {
                var start=at.MoveToward(join,r);
                _pen.DrawLine(start,join,Op(Black,.88f),4,true);
                _pen.DrawLine(start,join,Gold,2,true);
            }
            Ring(at.X,at.Y,r,Ink,3.8f);
            Ring(at.X,at.Y,r,Gold,1.9f);
        }
        if(hit.Units!=null)
        {
            var stack=_stacks.Find(m=>(m.Box.GetCenter()+offset).DistanceSquaredTo(center)<.25f);
            if(stack==null)return false;
            if(stack.Column!=stack.Box && _stacks.Find(m=>m.ColumnCount>1 && m.Column.Encloses(stack.Box)) is {} head)
                source=new(head.Column.Position+offset,head.Column.Size);
            if(stack.Places>1)
                foreach(int tile in stack.Troops.Select(a=>a.At).Distinct())Trace(_map.Project(tile));
            else Trace(stack.Point+offset);
        }
        else
        {
            var seal=_flares.Find(m=>(m.Box.GetCenter()+offset).DistanceSquaredTo(center)<.25f);
            if(seal==null)return false;
            foreach(var battle in seal.Events)Trace(_map.Project(battle.To));
        }
        if(circle)
        {
            Ring(center.X,center.Y,area.Size.X*.5f+1,Black,4);
            Ring(center.X,center.Y,area.Size.X*.5f+1,Gold,2.2f);
        }
        else
        {
            _pen.DrawRect(area.Grow(1),Black,false,4);
            _pen.DrawRect(area.Grow(1),Gold,false,2);
        }
        return true;
    }

    private void UnitMark(string type,float x,float y,float scale,Color ink)
    {
        float w=scale,h=.63f*scale;
        float ax=x-w/2,bx=x+w/2,top=y-h/2,bottom=y+h/2;
        Frame(ax,top,w,h,ink,1.4f);
        if(type=="armor")
        {
            _pen.DrawArc(new(x-w*.17f,y),h*.32f,Mathf.Pi/2,3*Mathf.Pi/2,9,ink,1.3f,true);
            _pen.DrawArc(new(x+w*.17f,y),h*.32f,-Mathf.Pi/2,Mathf.Pi/2,9,ink,1.3f,true);
            foreach(int d in new[]{-1,1})Stroke(x-w*.17f,y+h*.32f*d,x+w*.17f,y+h*.32f*d,ink,1.3f);
        }
        else
        {
            Stroke(ax,top,bx,bottom,ink,1.3f);Stroke(ax,bottom,bx,top,ink,1.3f);
            if(type=="motor"){Dot(x-w*.3f,bottom+2,1.8f,ink);Dot(x+w*.3f,bottom+2,1.8f,ink);}
            if(type=="militia")Stroke(ax,top-3,bx,top-3,ink);
            if(type=="marines")Stroke(x,top-2,x,bottom+3,ink);
        }
    }

    private void FormationCounter(StackMarker m)
    {
        var c=m.Country;var g=m.Troops;
        bool shared=Game.SharesGround(c);
        int tile=m.Tile,total=0;double org=0,hp=0,stock=0;
        foreach(var army in g)
        {
            total+=army.Divisions;
            if(!shared)continue;
            org+=army.Divisions*army.Org;
            hp+=army.Divisions*army.Strength;stock+=army.Divisions*army.Supply;
        }
        org/=total;hp/=total;stock/=total;
        bool selected=g.Any(a=>_team.Contains(a.Id));
        var main=g.FirstOrDefault(u=>u.Id==_army)??g[0];
        bool own=c==Player,enemy=Side.Hostile(c.Tag);
        var rc=m.Box;
        bool rally=shared && main.Retreat==null && g.All(u=>u.Regrouping(S.Day));
        CounterFace(m,main,total,(float)org,(float)hp,(float)stock,shared,selected,rally);
        string duty=!shared?"":main.Duty switch {"bunker"=>" · 防线驻守","mission"=>" · 协定驻军","returning"=>" · 向港口集结归航","guard"=>" · 要地守军","reserve"=>" · 二线待命","recover"=>" · 轮换休整","relief"=>" · 正在增援",_=>""};
        string action=own?(g.Length>1?"左键全选   Shift 增减   Ctrl 轮选":"左键选中   Shift 增减选择"):
            enemy && _team.Count>0?"右键进攻   Ctrl + 右键支援":"点击查看控制国";
        string condition=shared?$"组织度 {org:P0}   兵力 {hp:P0}   补给 {stock:P0}":"目视接触   斜纹表示战备不明";
        string identified=shared?$"{g.Length} 支部队 / {total} 师{duty}":$"目视 {total} 师";
        string place=$"{AtName(tile)}  #{tile}";
        if(m.Destination>0)
            place=shared?$"{AtName(main.At)} → {AtName(m.Destination)}   #{tile}\n预计 {Format(main.Arrive,main.ArriveHour)} 到达":place+"   行军中";
        string tip=$"{c.Name} · {place}\n{identified}    {condition}\n"+action;
        int[] units=own?g.Select(a=>a.Id).ToArray():[];
        if(main.Retreat is {} retreat)
        {
            bool valid=shared;
            string end=valid?AtName(retreat.To):"后方";
            var report=S.Battles.Find(e=>e.Id==retreat.Battle)??S.BattleReports.FindLast(e=>e.Id==retreat.Battle);
            bool canInspect=report!=null && LocalReport(report);
            string when=valid?$"\n预计 {Format(retreat.Arrival)} 到达   掩护 {retreat.Cover:P0}"+
                (retreat.Caught>0?"   已遭追击":retreat.Pursuer>0?"   正被追击":""):"";
            tip=$"{c.Name} · 撤往{end}   {total} 师"+when+
                (own?"\n左键选中撤退部队":"")+(canInspect?"\n右键打开追击战报":"");
            void InspectColumn()
            {
                if(!canInspect){Notify("部队正在撤离。无法对行军中的队列直接下达攻击命令");return;}
                BattleView(retreat.Battle,false);OpenSupport(3);
            }
            HitArea(rc,(shared?main.Name:c.Name+"部队")+"撤退中",()=>{if(own)SelectStack(units);else InspectColumn();},
                tip,InspectColumn,units:units);return;
        }
        if(rally && own)tip+=$"\n正在整编，最早 {Format(g.Min(a=>a.RegroupUntil))} 恢复";
        if(m.Places>1)
        {
            var places=g.GroupBy(a=>a.At).OrderByDescending(row=>row.Sum(a=>a.Divisions)).ToArray();
            var detail=string.Join("\n",places.Take(4).Select(row=>$"{AtName(row.Key)}   {row.Sum(a=>a.Divisions)} 师"));
            if(places.Length>4)detail+=$"\n另有 {places.Length-4} 处驻地";
            tip=$"{c.Name}   {m.Places} 处驻地 / {total} 师\n{detail}\n{condition}\n"+
                (own?"点击展开   Shift 加选整组   Ctrl 单选":"点击展开并定位各处驻军");
            void Zoom()=>ExpandSector(places.Select(p=>p.Key));
            HitArea(rc,"展开驻军",()=>
            {
                if(own && (_singleClick || _extend))SelectStack(units);else Zoom();
            },tip,Zoom,tile,units);
            return;
        }
        HitArea(rc,shared?main.Name:c.Name+"目视部队",()=>
        {
            if(_order!=""){Select(tile);return;}
            if(own){SelectStack(units);return;}
            if(_team.Count>0 && enemy && !S.Battles.Any(b=>b.To==tile)){InspectTarget(tile);return;}
            var active=S.Battles.Find(b=>m.Destination==0 && (b.To==tile || b.From==tile) && b.Involves(c.Tag) && CanSee(b));
            if(active!=null)BattleView(active.Id);
            else if(_team.Count>0 && enemy)InspectTarget(tile);
            else {_foreign=c.Tag;_area=tile;Panel("diplomacy");}
        },tip,()=>Alternate(tile),tile,units);
    }
    private void ExpandSector(IEnumerable<int> sites)
    {
        // Aim near the middle of the visible group. Map coordinates wrap at
        // the dateline, so compute the centre using screen coordinates.
        var ids=sites.Distinct().ToArray();
        var extent=new Rect2(_map.Project(ids[0]),Vector2.Zero);
        foreach(var id in ids)extent=extent.Expand(_map.Project(id));
        var center=extent.GetCenter();
        float maxDistance=ids.Max(id=>_map.Project(id).DistanceTo(center));
        var goal=Math.Clamp(235*_map.Zoom/Math.Max(maxDistance,1),7.15f,10.5f);
        float pitch=_map.Flat?_map.Tilt:Math.Max(54,_map.Tilt);
        _followVessel=false;
        FocusLens(_map.Unproject(center),new(_panel==""?745:WideDesk?1070:927,436),goal,pitch,_map.Yaw,.38f);
        RequestRedraw();
    }
    private void ContactGroup(ContactMarker mark)
    {
        var rc=mark.Box;float x=rc.Position.X,y=rc.Position.Y,w=rc.Size.X,h=rc.Size.Y;
        var battles=mark.Events;
        bool ours=Player!=null && LocalReport(mark.Battle);
        double Balance(Engagement b)=>TakingOffense(b,S.Player)?b.Forecast:1-b.Forecast;
        int pressed=ours?battles.Count(b=>!b.Unopposed && Balance(b)<.42):0;
        int underway=battles.Count(b=>Game.GroundBattleShared(b) && b.Unopposed);
        var shade=!ours?new Color("554736"):pressed>0?new Color("80362c"):new Color("3a5843");
        Box(x+2,y+3,w,h,Op(Black,.71f));
        Bevel(x,y,w,h,shade,Black);Frame(x+1,y+1,w-2,h-2,ours?Gold:Brass);
        Icon(underway==battles.Length?"next":"army",x+14,y+h*.5f,18,Paper);
        CenterText(x+21,y+(h-22)*.5f,w-23,battles.Length.ToString(),16,White,_mono,1);
        string text=string.Join("\n",battles.Take(5).Select(e=>$"{AtName(e.To)}   {e.Attacker} → {e.Defender}   "+
            (Game.GroundBattleShared(e)?(e.Unopposed?"推进 ":"交战 ")+e.Progress.ToString("P0"):"目视")));
        if(battles.Length>5)text+=$"\n另有 {battles.Length-5} 处行动";
        string note=ours && pressed>0?$"   本方火力吃紧 {pressed} 处":"";
        void Zoom()=>ExpandSector(battles.Select(e=>e.To));
        HitArea(rc,"展开战斗",Zoom,$"{battles.Length} 处行动{note}\n{text}\n点击放大查看各处行动",Zoom,mark.Battle.To);
    }
    private void ContactSeal(ContactMarker mark)
    {
        if(mark.Events.Length>1){ContactGroup(mark);return;}
        var b=mark.Battle;
        var rc=mark.Box;var center=rc.GetCenter();
        float x=center.X,y=center.Y,r=rc.Size.X/2-1;
        if(!Game.GroundBattleShared(b))
        {
            Dot(x,y,r+1,Black);Dot(x,y,r-1,Steel);Ring(x,y,r,Brass,1.5f);
            Icon("army",x,y,r*1.25f,Paper);
            HitArea(rc,"目视交战",()=>{if(_order!="")Select(b.To);else BattleView(b.Id);},ContactHint(b),()=>Alternate(b.To),b.To,null,b.Id);
            return;
        }
        bool attacking=TakingOffense(b,S.Player);
        double fraction=attacking?b.Forecast:1-b.Forecast;
        var tone=b.Unopposed?attacking?new Color("294f65"):new Color("79382c"):
            fraction>=.58?new Color("426447"):fraction<.42?new Color("903b30"):new Color("886433");
        Dot(x+1,y+2,r+2,Op(Black,.56f));
        Dot(x,y,r+1,Black);Dot(x,y,r-1,tone);
        Ring(x,y,r,Brass,1.5f);
        Ring(x,y,r-3,Op(Black,.5f),2.7f);
        if(b.Progress>0)_pen.DrawArc(center,r-3,-Mathf.Pi/2,(float)b.Progress*Mathf.Tau-Mathf.Pi/2,34,White,2.7f,true);
        var attack=_map.Project(b.From).DirectionTo(_map.Project(b.To));
        if(attack.LengthSquared()>.5f)
        {
            var basePoint=center+attack*(r-1);
            var cross=attack.Orthogonal();
            Tri(basePoint+attack*8,basePoint+cross*6,basePoint-cross*6,Black);
            Tri(basePoint+attack*6,basePoint+cross*4,basePoint-cross*4,attacking?PlanGreen:Red);
        }
        if(b.Unopposed)
        {
            var dir=attack.LengthSquared()>.5f?attack:Vector2.Right;
            var edge=dir.Orthogonal();
            for(int n=-1;n<=1;n+=2)
            {
                var tip=center+dir*(n*3+2);
                _pen.DrawLine(tip-dir*5+edge*6,tip,White,2.5f,true);
                _pen.DrawLine(tip,tip-dir*5-edge*6,White,2.5f,true);
            }
        }
        else
        {
            string label=Math.Round(fraction*100).ToString();
            int size=label.Length==3 || r<17?14:17;
            CenterText(x-r,y-_mono.GetHeight(size)*.5f,r*2,label,size,White,_mono,2);
        }
        if(_panel=="battle" && _engagement==b.Id)Ring(x,y,r+3,Gold,1.7f);
        HitArea(rc,"战斗",()=>{if(_order!="")Select(b.To);else BattleView(b.Id);},ContactHint(b),()=>Alternate(b.To),b.To,null,b.Id);
    }
}
