using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    // Normalising theatre weights would commit almost the entire army
    // when a single landing is the only active land front. A landing can
    // instead be contained in proportion to its perimeter, visible forces
    // and local unloading capacity. The estimate grows with the lodgement.
    private int Containment(Country side,Country enemy,List<Edge> edges,double lift,int visitors)
    {
        var coast=edges.Select(e=>e.To).ToHashSet();
        int width=edges.Select(e=>e.From).Distinct().Count();
        int seen=visitors;
        foreach(var u in enemy.Armies)
            if(!u.Afloat && u.Retreat==null && coast.Contains(u.At) && InSight(side,enemy,u.At))
                seen+=u.Divisions;
        return (int)Math.Ceiling(4+width*1.8+Math.Max(seen*1.65,lift));
    }

    private void KeepReserve(Country side,List<Army> free,Dictionary<string,int> demand,
        Dictionary<string,int> axes,Dictionary<string,double> assigned)
    {
        if(!AI(side) || free.Count==0)return;
        var called=new HashSet<Army>();
        foreach(var (tag,limit) in demand.OrderByDescending(pair=>pair.Value))
        {
            double gap=limit-assigned[tag];
            if(gap<=0)continue;
            int at=axes[tag];
            double Cost(Army u)=>Distance(u.At,at)*(Mobile(u)?.78:1)+
                (u.Theatre==tag?-135:0)+(FreshColumn(u)?0:125);
            foreach(var u in free.Where(u=>!called.Contains(u)).OrderBy(Cost))
            {
                called.Add(u);gap-=u.Divisions;
                if(gap<=0)break;
            }
        }
        foreach(var u in free)
        {
            if(called.Contains(u))continue;
            // Preserve existing staging orders for the other borders when
            // a temporary threat has suspended the cabinet's war proposal.
            if(u.Theatre!="" && !demand.ContainsKey(u.Theatre) || InTransit(u))continue;
            string enemy=u.Theatre==""?demand.First().Key:u.Theatre;
            PostUnit(side,u,enemy,u.At,"reserve",11);
        }
        free.RemoveAll(u=>!called.Contains(u));
    }

    // A division detached from a corps takes its share of the men, existing
    // stocks, commander and orders. No country gains extra strength by splitting.
    private Army Detach(Country c,Army parent,int number)
    {
        var unit=parent.Draft();
        unit.Id=S.NextArmy++;unit.Divisions=number;
        unit.Name=$"第 {unit.Id} {UnitName(unit.Type)}支队";
        parent.Divisions-=number;
        c.Armies.Add(unit);
        return unit;
    }

    private void CoverFrontage(Country c,Theatre[] fronts)
    {
        if(!AI(c) || c.Divisions<4)return;
        int contact=0;
        foreach(var t in fronts)contact+=t.Edges(c.Tag).Count;
        if(contact==0)return;
        int strength=c.Divisions;
        int desired=Math.Min(Math.Max(2,(int)Math.Ceiling(strength/2.45)),contact/2+4);
        int max=c.Doctrine=="机动" && c.Posture=="rapid"?4:3;
        if(c.Armies.Count>=desired)return;
        foreach(var u in c.Armies.OrderByDescending(u=>u.Divisions).ThenBy(u=>u.Id).ToArray())
        {
            if(u.Order!="auto" || InTransit(u) || u.Regrouping(D) || u.RestUntil>D || Posted(u,D) || InAction(u.Id))continue;
            while(u.Divisions>max && c.Armies.Count<desired)
                Detach(c,u,Math.Min(max,u.Divisions/2));
            if(c.Armies.Count==desired)break;
        }
    }

    private static bool Posted(Army a,int day)=>a.Post>0 && a.Until>=day;
    private static void CancelPost(Army a)
    {
        a.Post=0;a.Duty="";a.Until=0;
    }
    private bool KeepPost(Country c,Army u)
    {
        if(u.Post==0)return false;
        if(u.Duty=="expedition" && !InTransit(u)){CancelPost(u);return false;}
        bool pending=u.At==u.Post || u.Route.LastOrDefault()==u.Post;
        if(u.Order=="auto" && c.Hostile(u.Theatre) && Friendly(c,u.Post) && pending && u.Until>=D)
            return true;
        CancelPost(u);
        return false;
    }
    private bool PostUnit(Country c,Army a,string enemy,int tile,string duty,int days)
    {
        if(a.Afloat || a.Withdrawing(D) || a.To!=0 && a.Route.LastOrDefault()!=tile)return false;
        if(a.At!=tile && a.Route.LastOrDefault()!=tile)
        {
            if(a.To!=0)return false;
            var route=Map[a.At].Adjacent.Contains(tile) && Friendly(c,tile)?
                new List<int>{tile}:Route(c,a.At,tile,false,false);
            if(route.Count==0)return false;
            a.Route=route;
        }
        if(a.At==tile)
        {
            a.Route.Clear();a.To=a.From=a.Arrive=a.Depart=0;
        }
        a.Front=tile;a.Theatre=enemy;a.Post=tile;a.Duty=duty;a.Until=D+days;
        return true;
    }
    private readonly record struct PostRequest(int Tile,string Enemy,double Value,int Need);
    private void SecureHubs(Country c,Theatre[] conflicts)
    {
        var own=new List<PostRequest>();
        var present=new Dictionary<int,int>();
        foreach(var a in c.Armies)
        {
            if(a.Afloat || a.Retreat!=null || !KeepPost(c,a) && a.Order=="auto")continue;
            int tile=a.Route.Count==0?a.At:a.Route[^1];
            present[tile]=present.GetValueOrDefault(tile)+a.Divisions;
        }
        int max=Math.Max(1,(int)Math.Round(c.Divisions*(c.Doctrine=="纵深"?.28:c.Doctrine=="筑垒"?.32:.18)));
        foreach(int tile in Lands(c.Tag))
        {
            var p=Map[tile];
            if(p.Tag!=c.Tag || tile!=c.Capital && p.Value<6 && R(tile).Fort<3 || IsOverseas(c,tile))continue;
            bool central=tile==c.Capital;
            int risk=central?625:p.Value>7?370:R(tile).Fort>2?140:216;
            double nearest=risk;string threat="";
            foreach(var t in conflicts)
            {
                foreach(var e in t.Edges(c.Tag))
                {
                    double away=tile==e.From?0:Distance(e.From,tile);
                    if(away>=nearest)continue;
                    nearest=away;threat=t.War.Other(c.Tag);
                    if(nearest<1)break;
                }
                if(nearest<1)break;
            }
            if(threat=="")continue;
            int need=central?5:p.Value>=8?4:2;
            int gap=need-present.GetValueOrDefault(tile);
            if(gap<=0)continue;
            double value=(central?38:0)+p.Value*2+R(tile).Fort*3+R(tile).Rail*.7+
                15*(1-nearest/risk)+(Pinned(tile)?14:0)+Math.Min(9,Passing(tile).Oil*.3);
            own.Add(new(tile,threat,value,gap));
        }
        int locked=c.Armies.Where(a=>Posted(a,D) && a.Duty=="guard").Sum(a=>a.Divisions);
        foreach(var site in own.OrderByDescending(s=>s.Value).ThenBy(s=>s.Tile))
        {
            int gap=site.Need;
            while(gap>0 && (locked<max || site.Tile==c.Capital))
            {
                Army? best=null;double price=double.PositiveInfinity;
                foreach(var u in c.Armies)
                {
                    if(u.Afloat || u.Withdrawing(D) || u.Order!="auto" ||
                        u.Strength<.16 || Posted(u,D) || InAction(u.Id))continue;
                    if(u.At!=site.Tile && (u.RestUntil>D || Pinned(u.At) || u.To!=0 && u.Route.LastOrDefault()!=site.Tile))continue;
                    double distance=Distance(u.At,site.Tile);
                    if(distance>880)continue;
                    double cost=distance+(u.Type is "motor" or "armor"?115:0)+
                        (Map[u.At].Value>=7 && u.At!=site.Tile?66:0)+(u.At==site.Tile?-250:0)+
                        Math.Abs(gap-u.Divisions)*4-u.Org*29;
                    if(cost>=price)continue;
                    best=u;price=cost;
                }
                if(best==null || !PostUnit(c,best,site.Enemy,site.Tile,"guard",28))break;
                gap-=best.Divisions;locked+=best.Divisions;
            }
        }
    }

    // Between the twelve-day deployment reviews, use one real marching
    // leg to bring infantry up behind a thrust. A reserve must stay on its
    // own side of the front and must not strip the neck it is reinforcing.
    private void FollowAdvance(Country side,Country foe,List<Edge> edges,Offensive op)
    {
        if(!AI(side) || edges.Count==0)return;
        var targets=edges.Select(e=>e.From).Distinct().Where(id=>Controller(id)==side &&
            D-R(id).LastChange<=12 && !ValuablePost(id) && !Pinned(id))
            .OrderByDescending(id=>Sector(op,id)).ThenByDescending(id=>R(id).LastChange);
        TrafficEstimate? movement=null;
        foreach(int id in targets)
        {
            int threats=Map[id].Adjacent.Count(i=>side.Hostile(Controller(i).Tag));
            if(threats<2 || !double.IsFinite(TransitKm(side,id)))continue;
            int here=0;bool pending=false,foot=false;
            foreach(var u in side.Armies)
            {
                if(u.Afloat || u.Retreat!=null)continue;
                if(u.To==id || u.Route.LastOrDefault()==id){pending=true;break;}
                if(u.At!=id || !StandingGuard(u))continue;
                here+=u.Divisions;
                if(!Mobile(u) && FreshColumn(u))foot=true;
            }
            if(pending || here>=Math.Max(3,BaseWidth(id)/18) || foot && threats<4)continue;
            Army? escort=null;
            double best=double.NegativeInfinity;
            int duration=0;
            foreach(var u in side.Armies)
            {
                if(u.Order!="auto" || u.Theatre!=foe.Tag || u.Host!="" || InTransit(u) || u.Regrouping(D) ||
                    u.RestUntil>D || !FreshColumn(u) || Posted(u,D) && u.Duty!="reserve" ||
                    !Map[id].Adjacent.Contains(u.At) || Pinned(u.At) || InAction(u.Id) ||
                    !CanRelieve(side,u,id))continue;
                int days=LegDays(side,u,u.At,id);
                if(days>7)continue;
                movement??=new TrafficEstimate(this,side,[]);
                double delivery=movement.Forecast(id,u.Divisions*u.Demand);
                if(delivery<.42)continue;
                double priority=FieldWeight(side,u)+delivery*5-days+(u.Duty=="reserve"?4:0)-
                    (Mobile(u)?6:0)-Math.Max(0,here+u.Divisions-BaseWidth(id)/18);
                if(priority<=best)continue;
                best=priority;escort=u;duration=days+8;
            }
            if(escort==null || !PostUnit(side,escort,foe.Tag,id,"relief",duration))continue;
            StartMarch(side,escort,id);
            movement!.Add(escort.At,escort,-1);
            movement.Add(id,escort);
        }
    }

    private bool CanRelieve(Country side,Army u,int tile)
    {
        if(side.Armies.Any(v=>v!=u && v.At==u.At && StandingGuard(v)))return true;
        if(ValuablePost(u.At))return false;
        int threats=Map[u.At].Adjacent.Count(i=>side.Hostile(Controller(i).Tag));
        // Let reserves move up, but do not trade a hole in one line for
        // another. A capital in immediate danger warrants greater risks.
        return threats==0 || threats==1 && (tile==side.Capital || ValuablePost(tile));
    }

    private void Respond(Engagement battle)
    {
        if(!battle.Active || battle.Garrison.Reserve>0 || battle.Garrison.Divisions>=battle.Assault.Divisions+1)return;
        var c=C(battle.Defender);
        if(!S.GlobalAI || !c.Active || !c.Auto && c.Tag!=S.Player)return;
        // Do not order a fresh column into a position the garrison is
        // already abandoning. The retreating formation needs its exit.
        if(battle.Progress>.6 && battle.Retreats.Any(r=>r.Tag==c.Tag && r.Outcome=="marching"))return;
        int tile=battle.To;var place=Map[tile];
        int need=Math.Max(1,Math.Min(battle.Width/18,1+battle.Assault.Divisions))-
                 battle.Garrison.Divisions;
        foreach(var unit in c.Armies)
            if(unit.Retreat==null && (unit.To==tile || unit.Route.LastOrDefault()==tile))need-=unit.Divisions;
        if(need<=0)return;
        Army? reserve=null;
        double value=double.NegativeInfinity;
        foreach(var u in c.Armies)
        {
            if(u.At==tile || InTransit(u) || u.Regrouping(D) || u.RestUntil>D || u.Order!="auto" || u.Org<.32 ||
                u.Strength<.2 || InAction(u.Id) || Pinned(u.At) || !Map[u.At].Adjacent.Contains(tile))continue;
            if(Posted(u,D) && u.Duty!="reserve" || u.At==c.Capital || Map[u.At].Value>=Math.Max(6,place.Value))continue;
            if(!CanRelieve(c,u,tile))continue;
            int days=LegDays(c,u,u.At,tile);
            if(days>5 && place.Value<5)continue;
            if(battle.Progress>.54 && battle.LastChange>0 &&
                battle.Progress+battle.LastChange*Math.Max(0,days-1)>=1.1)continue;
            double score=FieldWeight(c,u)+u.Org*2-days*1.6-Map[u.At].Value*.54+
                (u.Duty=="reserve"?3:0)+(u.Theatre==battle.Attacker?1:0)-Map[u.At].Adjacent.Count(i=>c.Hostile(R(i).Control))*.75;
            if(score<=value)continue;
            value=score;reserve=u;
        }
        if(reserve==null || !PostUnit(c,reserve,battle.Attacker,tile,"relief",10))return;
        StartMarch(c,reserve,tile);
    }
}

