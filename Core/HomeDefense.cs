using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    // Foreign manifests and available convoys are private. The staff only
    // uses the location, capacity and repair time of ports in the enclave.
    private double EstimateLift(Country enemy,List<Edge> exits)
    {
        if(exits.Count==0 || exits.Any(e=>Connected(enemy.Capital,e.From) ||
            Controller(e.From)!=enemy || Map[e.From].Tag==enemy.Tag))return double.PositiveInfinity;
        double estimate=1.2;
        foreach(int id in Harbors(enemy))
        {
            if(R(id).Port==0 || !exits.Any(e=>Connected(id,e.From)))continue;
            double open=Limit((D-R(id).LastChange+14)/120d);
            estimate+=R(id).Port*(.86+4.6*open)*(1-.72*R(id).Damage);
        }
        return estimate;
    }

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
        Dictionary<string,int> axes)
    {
        if(!AI(side) || free.Count==0)return;
        var available=free.ToHashSet();
        var called=new HashSet<Army>();
        foreach(var (tag,limit) in demand.OrderByDescending(pair=>pair.Value))
        {
            int at=axes[tag];
            double gap=limit;
            foreach(var sent in side.Armies)
            {
                if(sent.Theatre!=tag || sent.Afloat || sent.Withdrawing(D) || available.Contains(sent))continue;
                int destination=sent.Route.LastOrDefault(sent.At);
                // A corps being relieved still eats from the same railway.
                // Count arriving, resting and second-line troops until they
                // actually leave this theatre, not just front-line sentries.
                if(Map[destination].Adjacent.Any(i=>Controller(i).Tag==tag) ||
                    Distance(destination,at)<430 && sent.Duty is not ("guard" or "bunker") ||
                    !Connected(side.Capital,destination) && sent.Duty is "recover" or "reserve" or "relief")
                    gap-=sent.Divisions;
            }
            if(gap<=0)continue;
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
            if(InTransit(u) || u.Theatre!="" && !demand.ContainsKey(u.Theatre) && !side.Hostile(u.Theatre))continue;
            StandDown(side,u);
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
        if(u.Duty=="recover" && u.At==u.Post && !InTransit(u) && RecallAfterRest(c,u))
        {CancelPost(u);return false;}
        bool pending=u.At==u.Post || u.Route.LastOrDefault()==u.Post;
        bool holding=u.Duty=="reserve" && u.Theatre=="" && c.AtWar && c.VictoryLoss<.06 &&
            (InTransit(u) || !Map[u.At].Adjacent.Any(i=>c.Hostile(R(i).Control)));
        bool mission=u.Duty=="mission" && HasStation(c,Controller(u.Post),u.Post) ||
            u.Duty=="returning" && u.Theatre=="" && InTransit(u) && IndochinaPort(u.At);
        bool bunker=u.Duty=="bunker" && u.Theatre!="" && AlertAtFrontier(c,C(u.Theatre)) && c.VictoryLoss<.32 && c.Besieged==0;
        if(u.Order=="auto" && (u.Duty=="bunker"?bunker:c.Hostile(u.Theatre) || mission || holding) && Friendly(c,u.Post) && pending && u.Until>=D)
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
        GuardCoast(c,conflicts,max-locked);
        ReviewLineRotation(c,conflicts);
    }

    // A threatened coast gets a small share of the existing infantry.
    // Estimate risk from observed fleets, nearby enemy harbours and the
    // ports' usefulness for unloading. No enemy invasion plan is read.
    private void GuardCoast(Country side,Theatre[] fronts,int allowance)
    {
        if(!AI(side) || !S.InvasionAI || D%24!=0 || allowance<=0 || side.Divisions<15 ||
            side.VictoryLoss>.14 || side.CapitalLostDay>=0)return;
        int assigned=side.Armies.Where(u=>u.Duty=="guard" && Posted(u,D) && Map[u.Post].Port)
            .Sum(u=>u.Divisions);
        int budget=Math.Min(allowance,Math.Min(14,(int)Math.Ceiling(side.Divisions*.06))-assigned);
        if(budget<=0)return;
        var docks=Harbors(side).Where(i=>R(i).Port>=2 && Connected(side.Capital,i) && !Pinned(i) &&
            !Map[i].Adjacent.Any(j=>side.Hostile(Controller(j).Tag))).ToArray();
        if(docks.Length==0)return;
        var requests=new Dictionary<int,PostRequest>();
        foreach(var front in fronts)
        {
            var enemy=C(front.War.Other(side.Tag));
            var report=StaffEstimate(side,enemy);
            if(report.Fleet.Estimate<8 || report.Divisions.Estimate<5 ||
                report.Fleet.Estimate<side.Ships*.68 && side.SeaAccess>.72)continue;
            var bases=Harbors(enemy).Where(i=>R(i).Port>0).ToArray();
            if(bases.Length==0)continue;
            double scale=Limit(report.Fleet.Estimate/(side.Ships+12),.25,1);
            foreach(int dock in docks)
            {
                int source=bases.MinBy(i=>Distance(i,dock));
                double km=Distance(source,dock);
                if(km>1030 || SailingKm(side,dock,source)>1520)continue;
                double value=scale*(1-km/1350)*(5+Map[dock].Value+R(dock).Port*2+R(dock).Rail*.6);
                if(value<3 || requests.TryGetValue(dock,out var prior) && prior.Value>=value)continue;
                requests[dock]=new(dock,enemy.Tag,value,value>=10?2:1);
            }
        }
        foreach(var request in requests.Values.OrderByDescending(v=>v.Value).ThenBy(v=>v.Tile))
        {
            int at=request.Tile;
            if(side.Armies.Any(u=>u.Retreat==null && (u.Route.LastOrDefault()==at ||
                u.At==at && StandingGuard(u) && (Posted(u,D) || u.Order!="auto"))))continue;
            Army? best=null;
            double least=double.PositiveInfinity;
            foreach(var u in side.Armies)
            {
                if(u.Order!="auto" || u.Type is not ("infantry" or "militia") || u.Host!="" ||
                    u.RestUntil>D || Posted(u,D) || !StandingGuard(u) || Pinned(u.At) ||
                    !Connected(u.At,at) || u.Front>0 && u.Theatre==side.Aim ||
                    Map[u.At].Adjacent.Any(j=>side.Hostile(Controller(j).Tag)))continue;
                if(u.At==side.Capital && u.At!=at && u.Divisions<=request.Need+2 && !LocalScreen(side,u.At,u))continue;
                double km=Distance(u.At,at);
                if(km>970)continue;
                double price=km+Math.Abs(u.Divisions-request.Need)*13-(u.At==at?250:0);
                if(price>=least)continue;
                best=u;least=price;
            }
            if(best==null)continue;
            int take=Math.Min(request.Need,budget);
            if(best.Divisions>take)best=Detach(side,best,take);
            if(PostUnit(side,best,request.Enemy,at,"guard",71))budget-=best.Divisions;
            if(budget<=0)break;
        }
    }

    // Newly taken ground is especially vulnerable from three or more
    // directions. Follow the point while it is still holding the field.
    private void FollowAdvance(Country side,Country foe,List<Edge> edges,Offensive op)
    {
        if(!AI(side) || edges.Count==0)return;
        var targets=edges.Select(e=>e.From).Distinct().Where(id=>Controller(id)==side &&
                D-R(id).LastChange<=12 && !Pinned(id))
            .Select(id=>(id,open:Map[id].Adjacent.Count(i=>side.Hostile(Controller(i).Tag))))
            .Where(t=>t.open>=2).OrderByDescending(t=>t.open+Sector(op,t.id))
            .ThenByDescending(t=>R(t.id).LastChange).ThenBy(t=>t.id);
        foreach(var (id,open) in targets)ReinforceGain(side,foe,op,id,open);
        CoverGap(side,foe,edges,op);
    }

    private void ReinforceGain(Country side,Country foe,Offensive op,int id,int open=0)
    {
        // The next review may already find the post under counterattack.
        // Very exposed gains request relief as soon as the battle closes.
        if(open==0)
        {
            if(!AI(side) || Controller(id)!=side || Pinned(id))return;
            open=Map[id].Adjacent.Count(i=>side.Hostile(Controller(i).Tag));
            if(open<3)return;
        }
        if(!CanSupply(side,id))return;
        int here=0,posts=0;
        bool foot=false,armour=false;
        foreach(var u in side.Armies)
        {
            if(u.Afloat || u.Withdrawing(D))continue;
            if(DueAt(side,u,id))return;
            if(u.At!=id || !StandingGuard(u))continue;
            here+=u.Divisions;posts++;
            if(!Mobile(u) && FreshColumn(u))foot=true;
            if(Mobile(u) && u.Duty=="screen" && u.Post==id && u.Order=="auto" &&
                u.FieldPlan==0 && u.Host=="" && u.Org>=.45 && u.Strength>=.5)armour=true;
        }
        int need=Math.Max(3,BaseWidth(id)/18)+(open>=3?1:0);
        // Even an intact tank corps needs infantry to hold an important
        // road when it moves on. Send a real second echelon only if its
        // former post, route and supply line can spare that formation.
        if(armour && !foot && posts==1 && side!=Player && side.Posture is not ("hold" or "cautious") &&
            ValuablePost(id) && FuelReadiness(side,7)>.55)
        {
            if(SendReserve(side,foe,op,id,Math.Max(2,need/2),false,true))return;
        }
        if(here>=need || posts>=2 || open<3 && foot)return;
        SendReserve(side,foe,op,id,need-here,false);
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
            double days=LegHours(c,u,u.At,tile)/24d;
            if(days>5 && place.Value<5)continue;
            if(battle.Progress>.54 && battle.LastChange>0 &&
                battle.Progress+battle.LastChange*days>=1.1)continue;
            double score=FieldWeight(c,u)+u.Org*2-days*1.6-Map[u.At].Value*.54+
                (u.Duty=="reserve"?3:0)+(u.Theatre==battle.Attacker?1:0)-Map[u.At].Adjacent.Count(i=>c.Hostile(R(i).Control))*.75;
            if(score<=value)continue;
            value=score;reserve=u;
        }
        if(reserve==null || !PostUnit(c,reserve,battle.Attacker,tile,"relief",10))return;
        StartMarch(c,reserve,tile);
    }
}

