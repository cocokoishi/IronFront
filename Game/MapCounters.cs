using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private sealed record StackMarker(Country Country,int Tile,Army[] Troops,Vector2 Point,Rect2 Box,bool Compact);
    private sealed record ContactMarker(Engagement Battle,Vector2 Point,Rect2 Box);
    private readonly List<StackMarker> _stacks=[];
    private readonly List<ContactMarker> _flares=[];

    private bool CanLocate(Country c,int tile)
    {
        if(Player==null || !S.Fog || Game.Allies(Side,c))return true;
        foreach(int i in Map[tile].Adjacent)if(Game.Controller(i)==Side)return true;
        foreach(var unit in Side.Armies)if(Distance(unit.At,tile)<200)return true;
        return false;
    }
    private bool CanSee(Engagement e)=>Player==null || !S.Fog || e.Involves(S.Player) ||
        CanLocate(Game.C(e.Defender),e.To) || CanLocate(Game.C(e.Attacker),e.From);

    // Give battle markers and counters first choice of space before the town
    // labels. Actual orders still point to the underlying cell, at every zoom.
    private void PlanMarkers()
    {
        _stacks.Clear();_flares.Clear();
        foreach(var c in Game.Active)
        {
            var p=_map.Project(c.Capital);
            if(VisibleMap.HasPoint(p))_labels.Add(Rect(p.X-12,p.Y-12,24,24));
        }
        foreach(var b in S.Battles.OrderByDescending(e=>e.Id==_engagement && _panel=="battle")
            .ThenByDescending(LocalReport).ThenByDescending(e=>Map[e.To].Value))
        {
            var at=_map.Project(b.To);
            if(!VisibleMap.HasPoint(at) || !CanSee(b))continue;
            var bearing=(_map.Project(b.From)-at).Normalized();
            var preferred=new Vector2(bearing.X*.9f,bearing.Y*.9f-.4f).Normalized();
            float size=_map.Zoom>=2.15f || LocalReport(b)?39:31;
            var box=Slot(at,size,size,preferred,4);
            if(box.Size.X>0)_flares.Add(new(b,at,box));
        }
        if(!_showTroops || _map.Zoom<.7f || _panel=="build" && _tab==2)return;
        var candidates=new List<(Country side,int tile,Vector2 anchor,Army[] units,int rank)>();
        foreach(var c in Game.Active)
        {
            bool ours=c==Player;
            if(_map.Zoom<1 && !ours && !c.Def.GreatPower)continue;
            if(!ours && _map.Mode==0 && !Side.Hostile(c.Tag) && _map.Zoom<2.28f &&
                _panel is not ("army" or "military") && (Player!=null || !c.AtWar))continue;
            foreach(var g in c.Armies.GroupBy(a=>a.At))
            {
                int id=g.Key;
                var point=_map.Project(id);
                if(!VisibleMap.HasPoint(point) || !CanLocate(c,id))continue;
                int count=g.Sum(a=>a.Divisions);
                if(_map.Zoom<1.2f && !ours && count<6)continue;
                bool selected=ours && g.Any(u=>_team.Contains(u.Id));
                bool engaged=S.Battles.Any(e=>e.To==id || e.From==id);
                int weight=(selected?1500:0)+(engaged?700:0)+(ours?120:c.Hostile(S.Player)?85:0)+
                    Math.Min(count,100)+Map[id].Value;
                candidates.Add((c,id,point,g.ToArray(),weight));
                if(_map.Zoom>1.3f)_labels.Add(Rect(point.X-5,point.Y-5,10,10));
            }
        }
        foreach(var group in candidates.OrderByDescending(x=>x.rank))
        {
            var (c,tile,pt,troops,rank)=group;
            Vector2 away=Vector2.Zero;
            foreach(int adj in Map[tile].Adjacent)
                if(c.Hostile(Game.R(adj).Control))away+=(_map.Project(tile)-_map.Project(adj)).Normalized();
            away=away.LengthSquared()<.12f?Vector2.Up:(away.Normalized()+Vector2.Up*.15f).Normalized();
            bool small=_map.Zoom<1.82f && rank<700;
            float w=small?48:74;
            var marker=Slot(pt,w,small?23:31,away,rank>=700?4:2);
            if(marker.Size.X==0)
            {
                small=true;marker=Slot(pt,44,21,away,rank>=700?5:3);
            }
            if(marker.Size.X==0)
            {
                // Keep the stack selectable without obscuring the unit that
                // already occupies this screen position.
                marker=Slot(pt,21,19,away,2);
                if(marker.Size.X==0)continue;
            }
            _stacks.Add(new(c,tile,troops,pt,marker,small));
        }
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
                var safe=rc.Grow(2);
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
        int tile=m.Tile,total=0;double org=0,hp=0,stock=0;
        foreach(var army in g)
        {
            total+=army.Divisions;org+=army.Divisions*army.Org;
            hp+=army.Divisions*army.Strength;stock+=army.Divisions*army.Supply;
        }
        org/=total;hp/=total;stock/=total;
        bool selected=g.Any(a=>_team.Contains(a.Id));
        var main=g.FirstOrDefault(u=>u.Id==_army)??g[0];
        bool own=c==Player,enemy=Side.Hostile(c.Tag);
        var rc=m.Box;
        float x=rc.Position.X,y=rc.Position.Y,w=rc.Size.X,h=rc.Size.Y;
        bool over=!UseChart && rc.HasPoint(_pointer);
        var shade=own?new Color("324c3e"):enemy?new Color("682f28"):new Color("324450");
        var hue=own?Ribbon(main.Leader):_map.Tint(c.Tag);
        if(selected)Frame(x-2,y-2,w+4,h+4,Black,3);
        Box(x+2,y+3,w,h,Op(Black,.65f));
        Bevel(x,y,w,h,over || selected?shade.Lightened(.14f):shade,selected?Gold:over?Paper:Black);
        if(selected)Frame(x-1,y-1,w+2,h+2,Gold,2);
        if(w<30)CenterText(x,y,w,total.ToString(),13,White,_mono,1);
        else
        {
            Box(x+2,y+1,w-4,2,hue);
            Flag(c.Tag,x+4,y+4,m.Compact?19:23,m.Compact?12:15);
            if(!m.Compact)UnitMark(main.Type,x+38,y+12,16,Paper);
            CenterText(x+w-26,y+2,24,total.ToString(),m.Compact?13:16,White,_mono,2);
            Box(x+2,y+h-5,w-4,4,Black);
            Box(x+3,y+h-4,(float)(w-6)*Math.Clamp((float)org,0,1),2,stock<.4?Red:Green);
            if(!m.Compact)
            {
                Box(x+2,y+h-9,w-4,4,Black);
                Box(x+3,y+h-8,(float)(w-6)*Math.Clamp((float)hp,0,1),2,Gold);
            }
            if(g.Length>1){Box(x+w-6,y-3,5,5,Black);Box(x+w-5,y-2,3,3,Gold);}
            if(stock<.4){Dot(x+1,y+2,6,Rust);CenterText(x-5,y-7,12,"!",13,White,_bold);}
        }
        string duty=main.Duty switch {"guard"=>" · 要地守军","reserve"=>" · 二线待命","recover"=>" · 轮换休整","relief"=>" · 正在增援",_=>""};
        string action=own?"左键选中全部   Shift 加选   Ctrl 单选":
            enemy && _team.Count>0?"右键进攻   Ctrl + 右键支援":"点击查看控制国";
        string tip=$"{c.Name} · {AtName(tile)}   {g.Length} 支部队 / {total} 师{duty}\n组织度 {org:P0}   兵力 {hp:P0}   补给 {stock:P0}\n"+action;
        int[] units=own?g.Select(a=>a.Id).ToArray():[];
        HitArea(rc,main.Name,()=>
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
    private void ContactSeal(ContactMarker mark)
    {
        var b=mark.Battle;
        var rc=mark.Box;var center=rc.GetCenter();
        float x=center.X,y=center.Y,r=rc.Size.X/2-1;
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
