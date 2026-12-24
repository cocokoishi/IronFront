using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private sealed record StackMarker(Country Country,int Tile,Army[] Troops,Vector2 Point,Rect2 Box,bool Compact,int Places);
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

    private sealed class District(Country country,int tile,Vector2 anchor,int rank,bool highlighted)
    {
        public readonly Country Side=country;
        public readonly int Tile=tile,Rank=rank;
        public readonly Vector2 Anchor=anchor;
        public readonly bool Highlighted=highlighted;
        public readonly List<Army> Units=[];
        public int Places;
    }

    // Screen distances follow projection and roll, without joining a chain
    // of adjacent markers into a single group extending along the whole front.
    // Target designation retains the original one-tile markers.
    private bool GroupMap=>_map.Zoom<6.85f && _order=="" && S.Exercise==null;
    private float MapSpacing=>Mathf.Lerp(113,49,Mathf.SmoothStep(.68f,6.85f,_map.Zoom));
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
            .ThenByDescending(LocalReport).ThenByDescending(e=>Map[e.To].Value).ThenBy(e=>e.Id))
        {
            var at=_map.Project(b.To);
            if(!VisibleMap.HasPoint(at) || !CanSee(b) || UnitFilter==0 && !LocalReport(b))continue;
            List<Engagement>? include=null;
            float best=radius*radius;
            if(GroupMap && !Pinned(b))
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
            var bearing=(_map.Project(b.From)-at).Normalized();
            var preferred=new Vector2(bearing.X*.9f,bearing.Y*.9f-.4f).Normalized();
            float size=GroupMap?(LocalReport(b)?33:29):39;
            float width=events.Count==1?size:events.Count<10?49:58;
            var box=GroupMap?Centered(at,width,size):default;
            if(box.Size.X==0)box=Slot(at,width,size,preferred,4);
            if(box.Size.X>0)_flares.Add(new(b,at,box,events.ToArray()));
        }
    }
    private Rect2 Centered(Vector2 at,float w,float h)
    {
        var rect=Rect(Mathf.Round(at.X-w/2),Mathf.Round(at.Y-h/2),w,h);
        return BookLabel(rect.Grow(4))?rect:default;
    }

    private void ProtectFigures(Army[] group)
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
        _stacks.Clear();_flares.Clear();
        foreach(var c in Game.Active)
        {
            var p=_map.Project(c.GovernmentAt);
            if(VisibleMap.HasPoint(p))_labels.Add(Rect(p.X-12,p.Y-12,24,24));
        }
        if(!_showTroops || UnitFilter==2 || _map.Zoom<.7f || _panel=="build" && _tab==2)
        {
            PlanContacts();
            return;
        }
        var candidates=new List<(Country side,int tile,Vector2 anchor,Army[] units,int rank,bool selected)>();
        foreach(var c in Game.Active)
        {
            bool ours=c==Player;
            if(_map.Zoom<1 && !ours && !c.Def.GreatPower)continue;
            if(!ours && UnitFilter==0 && !Side.Hostile(c.Tag))continue;
            if(_unitFilter<0 && !ours && !c.AtWar && _map.Mode==0 && _map.Zoom<2.28f &&
                _panel is not ("army" or "military"))continue;
            // A column on its way out no longer defends the place it left.
            // Keep its counter separate until the survivors have assembled.
            int KnownExit(Army u)=>u.Retreat==null?0:CanLocate(c,u.To)?u.To:-1;
            foreach(var g in c.Armies.Where(a=>!a.Afloat).GroupBy(a=>(At:a.At,Exit:KnownExit(a))))
            {
                int id=g.Key.At;
                var first=g.First();
                bool withdrawing=g.Key.Exit!=0;
                var point=_map.Project(id);
                bool visibleCourse=first.To==0 || CanLocate(c,first.To);
                if(withdrawing && visibleCourse)
                {
                    var here=_field.Seat(first);
                    point=_map.Project(here.X,here.Y,_map.Ground(here.X,here.Y));
                }
                if(!VisibleMap.HasPoint(point) || !CanLocate(c,id))continue;
                int count=g.Sum(a=>a.Divisions);
                bool selected=ours && g.Any(u=>_team.Contains(u.Id));
                bool engaged=S.Battles.Any(e=>(e.To==id || e.From==id) && CanSee(e));
                int weight=(selected?1500:0)+(engaged?700:withdrawing && ours?465:0)+(ours?120:c.Hostile(S.Player)?85:0)+
                    Math.Min(count,100)+Map[id].Value;
                var units=g.ToArray();
                candidates.Add((c,id,point,units,weight,selected));
                if(!GroupMap)_labels.Add(Rect(point.X-5,point.Y-5,10,10));
                ProtectFigures(units);
            }
        }
        PlanContacts();
        var groups=new List<District>();
        foreach(var (c,tile,pt,troops,rank,selected) in candidates.OrderByDescending(x=>x.rank).ThenBy(x=>x.tile))
        {
            District? chosen=null;
            float best=MapSpacing*MapSpacing;
            if(GroupMap && troops[0].Retreat==null && (!selected || _team.Count>5))
            foreach(var group in groups)
            {
                if(group.Side!=c || group.Highlighted!=selected || group.Units[0].Retreat?.To!=troops[0].Retreat?.To)continue;
                var dist=ScreenDistance(group.Anchor,pt);
                if(dist<best){chosen=group;best=dist;}
            }
            if(chosen==null)groups.Add(chosen=new(c,tile,pt,rank,selected));
            chosen.Places++;
            chosen.Units.AddRange(troops);
        }
        foreach(var group in groups)PlaceStack(group);
    }

    private void PlaceStack(District group)
    {
        var c=group.Side;var pt=group.Anchor;
        int tile=group.Tile,rank=group.Rank;
        var troops=group.Units.ToArray();
        int count=troops.Sum(u=>u.Divisions);
        if(_map.Zoom<1.2f && c!=Player && count<6 && rank<700)return;
        Vector2 away=Vector2.Zero;
        foreach(int adj in Map[tile].Adjacent)
            if(c.Hostile(Game.R(adj).Control))away+=(pt-_map.Project(adj)).Normalized();
        away=away.LengthSquared()<.12f?Vector2.Up:(away.Normalized()+Vector2.Up*.15f).Normalized();
        bool small=GroupMap && (group.Places>1 || _map.Zoom<3.85f) && !group.Highlighted;
        float w=(small?50:74)+(count>=100?11:0)+(group.Places>1?10:0),h=small?25:31;
        var marker=GroupMap && !group.Highlighted && (group.Places>1 || _map.Zoom<3.28f)?Centered(pt,w,h):default;
        if(marker.Size.X==0)marker=Slot(pt,w,h,away,rank>=700 || _map.Zoom>=6.85f?5:2);
        if(marker.Size.X==0)
        {
            small=true;marker=Slot(pt,count>=100?57:46,22,away,rank>=700?5:3);
        }
        if(marker.Size.X==0)
        {
            marker=Slot(pt,count>=100?31:24,19,away,2);
            if(marker.Size.X==0)return;
        }
        _stacks.Add(new(c,tile,troops,pt,marker,small,group.Places));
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

    private void MapLeader(Vector2 pt,Rect2 area,Color ink)
    {
        var end=pt.Clamp(area.Position,area.End);
        var start=pt.MoveToward(end,4);
        if(pt.DistanceTo(end)<7)return;
        _pen.DrawLine(start,end,Op(Black,.89f),3.2f,true);
        _pen.DrawLine(start,end,Op(ink,.88f),1.3f,true);
        Dot(start.X,start.Y,2.9f,Black);Dot(start.X,start.Y,1.8f,ink);
    }
    private void DrawMarkers()
    {
        foreach(var m in _stacks)MapLeader(m.Point,m.Box,m.Troops.Any(u=>_team.Contains(u.Id))?Gold:Tan);
        foreach(var m in _flares)MapLeader(m.Point,m.Box,Gold);
        foreach(var m in _stacks)FormationCounter(m);
        foreach(var m in _flares)ContactSeal(m);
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
        float x=rc.Position.X,y=rc.Position.Y,w=rc.Size.X,h=rc.Size.Y;
        bool over=!UseChart && rc.HasPoint(_pointer);
        var (finish,shade)=CounterFinishes[own?0:enemy?1:2];
        bool withdrawing=main.Retreat!=null;
        bool rally=shared && !withdrawing && g.All(u=>u.Regrouping(S.Day));
        var hue=withdrawing?new Color("ed934e"):rally?Blue:own?Ribbon(main.Leader):_map.Tint(c.Tag);
        if(selected)Frame(x-2,y-2,w+4,h+4,Black,3);
        if(over || selected || !Stamp(finish,(int)w,x,y))
            PaintCounter(x,y,w,h,over || selected?shade.Lightened(.14f):shade,selected?Gold:over?Paper:Black);
        if(selected)Frame(x-1,y-1,w+2,h+2,Gold,2);
        if(w<37)CenterText(x,y,w,total.ToString(),13,White,_mono,1);
        else
        {
            Box(x+2,y+1,w-4,2,hue);
            int banner=m.Compact?19:23;
            if(!Stamp(c.Tag,banner,x+4,y+4))Flag(c.Tag,x+4,y+4,banner,m.Compact?12:15);
            if(!m.Compact)
            {
                if(withdrawing || rally)CenterText(x+27,y+1,22,withdrawing?"撤":"整",15,hue,_bold,2);
                else if(!Stamp(main.Type,16,x+28,y+4))UnitMark(main.Type,x+38,y+12,16,Paper);
            }
            int digits=total>=100?34:24;
            if(m.Places>1 && w>digits+32)Icon("next",x+w-digits-8,y+11,12,Gold);
            CenterText(x+w-digits-2,y+2,digits,total.ToString(),m.Compact?14:16,White,_mono,2);
            if(shared)
            {
                Box(x+2,y+h-5,w-4,4,Black);
                Box(x+3,y+h-4,(w-6)*Math.Clamp((float)org,0,1),2,stock<.4?Red:Green);
                if(!m.Compact)
                {
                    Box(x+2,y+h-9,w-4,4,Black);
                    Box(x+3,y+h-8,(w-6)*Math.Clamp((float)hp,0,1),2,Gold);
                }
            }
            else
            {
                // Diagonal hatching denotes an unreported condition. An
                // empty strength bar would suggest a depleted formation.
                float band=m.Compact?4:7;
                Box(x+2,y+h-1-band,w-4,band,Ink);
                for(float i=3;i<w-2-band;i+=7)Stroke(x+i,y+h-2,x+i+band-2,y+h-band,Muted,1);
            }
            if(m.Places>1)
            {
                Box(x+3,y-4,w-6,4,Black);Box(x+4,y-3,w-8,2,Brass);
            }
            else if(g.Length>1){Box(x+w-6,y-3,5,5,Black);Box(x+w-5,y-2,3,3,Gold);}
            if(shared && stock<.4){Dot(x+1,y+2,6,Rust);CenterText(x-5,y-7,12,"!",13,White,_bold);}
        }
        string duty=!shared?"":main.Duty switch {"bunker"=>" · 防线驻守","mission"=>" · 协定驻军","returning"=>" · 向港口集结归航","guard"=>" · 要地守军","reserve"=>" · 二线待命","recover"=>" · 轮换休整","relief"=>" · 正在增援",_=>""};
        string action=own?"左键选中全部   Shift 加选   Ctrl 单选":
            enemy && _team.Count>0?"右键进攻   Ctrl + 右键支援":"点击查看控制国";
        string condition=shared?$"组织度 {org:P0}   兵力 {hp:P0}   补给 {stock:P0}":"目视接触   斜纹表示战备不明";
        string identified=shared?$"{g.Length} 支部队 / {total} 师{duty}":$"目视 {total} 师";
        string tip=$"{c.Name} · {AtName(tile)}   {identified}\n{condition}\n"+action;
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
            var active=S.Battles.Find(b=>b.To==tile || b.From==tile);
            if(active!=null && CanSee(active))BattleView(active.Id);
            else if(_team.Count>0 && enemy)InspectTarget(tile);
            else {_foreign=c.Tag;_area=tile;Panel("diplomacy");}
        },tip,()=>Alternate(tile),tile,units);
    }
    private void ExpandSector(IEnumerable<int> sites)
    {
        // Aim near the middle of the visible group. Map coordinates wrap at
        // the dateline, so compute the centre using screen coordinates.
        var ids=sites.Distinct().ToArray();
        Vector2 center=Vector2.Zero;
        foreach(var id in ids)center+=_map.Project(id);
        center/=ids.Length;
        float maxDistance=ids.Max(id=>_map.Project(id).DistanceTo(center));
        var goal=Math.Clamp(235*_map.Zoom/Math.Max(maxDistance,1),Math.Min(7.45f,_map.Zoom*7),10.5f);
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
        int pressed=ours?battles.Count(b=>Balance(b)<.42):0;
        var shade=!ours?new Color("554736"):pressed>0?new Color("80362c"):new Color("3a5843");
        Box(x+2,y+3,w,h,Op(Black,.71f));
        Bevel(x,y,w,h,shade,Black);Frame(x+1,y+1,w-2,h-2,ours?Gold:Brass);
        Icon("army",x+14,y+h*.5f,18,Paper);
        CenterText(x+21,y+(h-22)*.5f,w-23,battles.Length.ToString(),16,White,_mono,1);
        string text=string.Join("\n",battles.Take(5).Select(e=>$"{AtName(e.To)}   {e.Attacker} → {e.Defender}   "+
            (Game.GroundBattleShared(e)?e.Progress.ToString("P0"):"目视")));
        if(battles.Length>5)text+=$"\n另有 {battles.Length-5} 处交战";
        string note=ours && pressed>0?$"   本方火力吃紧 {pressed} 处":"";
        void Zoom()=>ExpandSector(battles.Select(e=>e.To));
        HitArea(rc,"展开战斗",Zoom,$"{battles.Length} 处交战{note}\n{text}\n点击放大查看每一场战斗",Zoom,mark.Battle.To);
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
        var tone=fraction>=.58?new Color("426447"):fraction<.42?new Color("903b30"):new Color("886433");
        Dot(x+1,y+2,r+2,Op(Black,.56f));
        Dot(x,y,r+1,Black);Dot(x,y,r-1,tone);
        Ring(x,y,r,Brass,1.5f);
        if(b.Progress>0)_pen.DrawArc(center,r-2,-Mathf.Pi/2,(float)b.Progress*Mathf.Tau-Mathf.Pi/2,34,White,2.3f,true);
        CenterText(x-r,y-10,r*2,Math.Round(b.Progress*100).ToString(),r<17?13:15,White,_mono,2);
        if(_panel=="battle" && _engagement==b.Id)Ring(x,y,r+3,Gold,1.7f);
        HitArea(rc,"战斗",()=>{if(_order!="")Select(b.To);else BattleView(b.Id);},ContactHint(b),()=>Alternate(b.To),b.To,null,b.Id);
    }
}
