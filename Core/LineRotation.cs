using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    // Review the screen between coast reviews. A march to relieve a post
    // does not count as an actual replacement until the column arrives.
    private void ReviewLineRotation(Country side,Theatre[] fronts)
    {
        if(D%24!=12 || !AI(side) || side==Player || side.Divisions<4)return;
        bool exhausted=side.Armies.Any(StrandedOnLine);
        if(!exhausted && !fronts.Any(f=>CanWiden(side,f)))return;
        if(exhausted)
        {
            int limit=Math.Clamp(side.Divisions/18,1,6);
            foreach(var unit in side.Armies.Where(StrandedOnLine).OrderBy(u=>u.Org).ThenBy(u=>u.LastMoved).ToArray())
            {
                if(!side.Hostile(unit.Theatre) || !Map[unit.At].Adjacent.Any(i=>Controller(i).Tag==unit.Theatre) ||
                    side.Priority!=0 && (unit.At==side.Priority || Map[unit.At].Adjacent.Contains(side.Priority)))continue;
                var foe=C(unit.Theatre);
                if(!HostileBase(side,foe,unit.At) || Pinned(unit.At))continue;
                if(RotateScreen(side,foe,unit) && --limit<=0)break;
            }
        }
        if(side.Besieged!=0 || side.Priority!=0)return;
        // Keep every division requested by SecureHubs in the city.
        int Reserve(int city)=>city==side.Capital?5:Map[city].Value>=8?4:2;
        foreach(var group in side.Armies.Where(u=>u.Duty=="guard" && u.Order=="auto" && u.FieldPlan==0 &&
            u.Host=="" && u.Post==u.At && Posted(u,D) && !u.Executing && u.BeachLift==0 && u.RestUntil<=D &&
            !u.Withdrawing(D) && StandingGuard(u) && FreshColumn(u)).GroupBy(u=>u.At)
            .OrderByDescending(g=>g.Sum(u=>u.Divisions)-Reserve(g.Key)))
        {
            int city=group.Key;
            if(Controller(city)!=side || Pinned(city) || R(city).Fort>=3 ||
                Map[city].Adjacent.Any(i=>side.Hostile(Controller(i).Tag)) ||
                !Ready("relief/"+side.Tag+"/"+city,47))continue;
            int surplus=group.Sum(u=>u.Divisions)-Reserve(city);
            if(surplus<=0)continue;
            foreach(var donor in group.OrderByDescending(u=>Math.Min(surplus,u.Divisions)*FieldWeight(side,u)/u.Divisions))
            {
                var theatre=fronts.FirstOrDefault(f=>f.War.Other(side.Tag)==donor.Theatre);
                if(theatre==null || !DetailGuard(side,theatre,donor,Math.Min(2,surplus)))continue;
                S.Timers["relief/"+side.Tag+"/"+city]=D;
                return;
            }
        }
    }

    // No attempt to read enemy orders, magazines or organization. A
    // visible formation on a neighbouring approach can counterattack, so
    // allow for all its divisions even when the actual formation is tired.
    private bool CoveredCounter(Country side,Edge edge,Army lead,Prospect p)
    {
        if(!AI(side) || side==Player || side.Posture=="hold" || p.Roads<2 || p.Covered<1 || p.Open>2*p.Roads ||
            !Ready("rest/"+side.Tag+"/"+edge.To,68))return false;
        var enemy=Controller(edge.To);
        bool Formed(Army u)=>u.Theatre==enemy.Tag && u.Order=="auto" && u.FieldPlan==0 &&
            u.Host=="" && u.RestUntil<=D && !Posted(u,D) && StandingGuard(u) && !Pinned(u.At) &&
            FreshColumn(u) && u.Org>=.64 && u.Supply>=.59 && u.FireDays>=1.8 &&
            (u.Stocks>=2 || u.Issued>=.55) && double.IsFinite(TransitKm(side,u.At));
        if(!Formed(lead))return false;
        double cover=0;
        foreach(var column in side.Armies)
            if(column.At!=edge.From && Map[edge.To].Adjacent.Contains(column.At) &&
                Controller(column.At)==side && Formed(column))
                cover+=FieldWeight(side,column);
        if(cover<=0)return false;
        var approaches=Map[edge.To].Adjacent.Where(i=>side.Hostile(Controller(i).Tag)).ToArray();
        if(approaches.Any(i=>!InSight(side,Controller(i),i)))return false;
        double reserve=0,total=FieldWeight(side,lead)+cover;
        foreach(string tag in side.Rivals)
        {
            var other=C(tag);
            foreach(var u in other.Armies)
            {
                if(u.Afloat || u.Retreat!=null || !approaches.Contains(u.At))continue;
                if(!InSight(side,other,u.At))return false;
                reserve+=u.Divisions*(u.Type is "armor" or "motor"?1.25:1);
                if(reserve>total)return false;
            }
        }
        return true;
    }

    private bool StrandedOnLine(Army u)=>u.Order=="auto" && u.FieldPlan==0 && u.Host=="" &&
        u.BeachLift==0 && !u.Executing && u.Duty=="" && u.Theatre!="" && u.Org<.27 && u.Supply<.34 && u.Stocks<.5 &&
        D-Math.Max(u.LastCombat,u.LastMoved)>=24 && u.RestUntil<=D && !Posted(u,D) &&
        !InTransit(u) && !u.Withdrawing(D) && !InAction(u.Id);

    private bool RotateScreen(Country side,Country foe,Army unit)
    {
        int at=unit.At;
        bool Capable(Army u)=>u!=unit && Stationed(u,at) && u.Supply>=.37;
        int replacements=side.Armies.Where(Capable).Sum(u=>u.Divisions);
        var host=Controller(at);
        if(host!=side && SharesDefence(side,host,foe,at))
            replacements+=host.Armies.Where(Capable).Sum(u=>u.Divisions);
        bool relieved=replacements>=(ValuablePost(at) || R(at).Fort>=3?2:1);
        if(!relieved && (unit.Divisions<3 || at==side.Capital || ValuablePost(at) || R(at).Fort>=3 ||
            Map[at].Adjacent.Count(i=>side.Hostile(Controller(i).Tag))>1 ||
            D-Math.Max(unit.LastMoved,unit.LastCombat)<60 || !Ready("rotation/"+side.Tag+"/"+at,60)))return false;

        // March back on the actual supply corridor. Quote the extra freight
        // against every upstream link after removing this detachment's load.
        var draft=unit.Draft();
        if(!relieved)draft.Divisions=Math.Min(2,unit.Divisions/3);
        var traffic=new TrafficEstimate(this,side,[draft]);
        int best=0,days=0,previous=at;
        var route=new List<int>();
        double score=0,demand=draft.Demand*draft.Divisions*RationOrder(RestRation,StorageLimit(side,draft)-draft.Stocks);
        foreach(int step in traffic.Upstream(at))
        {
            if(!Map[previous].Adjacent.Contains(step) || !Friendly(side,step) || Pinned(step))break;
            days+=LegDays(side,draft,previous,step);
            if(days>39)break;
            previous=step;route.Add(step);
            int danger=Map[step].Adjacent.Count(i=>side.Hostile(Controller(i).Tag));
            if(danger>1 && !LocalScreen(side,step))break;
            if(danger>0 || !HostileBase(side,foe,step))continue;
            double flow=FormationIssue(side,draft,traffic.Forecast(step,demand));
            if(flow<Math.Max(.43,unit.Issued+.075))continue;
            double value=Math.Min(.74,flow)-days*.004;
            if(value<=score)continue;
            score=value;best=step;draft.Route=[..route];
        }
        if(best==0 || !OrderRecovery(side,draft,foe,best))return false;
        var column=draft.Divisions==unit.Divisions?unit:Detach(side,unit,draft.Divisions);
        column.Accept(draft);
        S.Timers["rotation/"+side.Tag+"/"+at]=D;
        return true;
    }

    private bool CanWiden(Country side,Theatre front)=>front.Land && side.Posture!="hold" &&
        !front.War.For(side.Tag).Active && D-Math.Max(front.War.LastBattle,front.War.LastAdvance)>=45 &&
        side.Readiness>=.46 && side.Fatigue<80 && side.VictoryLoss<.48;

    // A staff can commit a small excess above the city garrison to an
    // exhausted line or fill a vacant approach beside a ready formation.
    // The normal battle assessment still decides whether to attack.
    private bool DetailGuard(Country side,Theatre front,Army donor,int surplus)
    {
        var enemy=C(donor.Theatre);
        bool counter=CanWiden(side,front);
        var units=side.Armies.Where(u=>!u.Afloat && !u.Withdrawing(D)).ToLookup(u=>u.At);
        var marching=side.Armies.Where(u=>u.Route.Count>0).Select(u=>u.Route[^1]).ToHashSet();
        var draft=donor.Draft();
        draft.Divisions=Math.Min(draft.Divisions,surplus);
        var traffic=new TrafficEstimate(this,side,[draft]);
        var offers=new List<(int At,bool Relief,double Score)>();
        foreach(var edge in front.Edges(side.Tag))
        {
            int post=edge.From;
            if(Controller(post)!=side || Pinned(post) || Pinned(edge.To) ||
                Map[post].Tag!=side.Tag || Distance(donor.At,post)>580 ||
                marching.Contains(post))continue;
            bool relief=units[post].Any(StrandedOnLine) && !units[post].Any(StandingGuard);
            if(!relief)
            {
                if(!counter || units.Contains(post) || Map[edge.To].Tag!=side.Tag && R(edge.To).Owner!=side.Tag ||
                    !Map[edge.To].Adjacent.Any(i=>i!=post && Controller(i)==side && units[i].Any(u=>
                        u.Order=="auto" && u.FieldPlan==0 && u.Theatre==enemy.Tag &&
                        StandingGuard(u) && FreshColumn(u) && !Posted(u,D))) ||
                    ApproachObstacle(side,enemy,post,edge.To)>2.5)continue;
            }
            double delivery=FormationIssue(side,draft,traffic.Forecast(post,draft.Demand*draft.Divisions));
            if(delivery<(relief?.42:.55))continue;
            double value=(relief?24:0)+Map[post].Value+Map[edge.To].Value*.7+delivery*8-Distance(post,donor.At)*.012;
            offers.Add((post,relief,value));
        }
        foreach(var gap in offers.OrderByDescending(x=>x.Score).DistinctBy(x=>x.At).Take(3))
        {
            draft.Route=Route(side,donor.At,gap.At,false,false);
            if(draft.Route.Count==0 || draft.Route.Any(i=>Pinned(i) ||
                traffic.Forecast(i,draft.Demand*draft.Divisions)<.28))continue;
            int days=0,prev=donor.At;
            foreach(int next in draft.Route){days+=LegDays(side,draft,prev,next);prev=next;}
            if(days>24 || !PostUnit(side,draft,enemy.Tag,gap.At,"relief",days+(gap.Relief?DeploymentInterval:0)))continue;
            var unitsSent=draft.Divisions==donor.Divisions?donor:Detach(side,donor,draft.Divisions);
            unitsSent.Accept(draft);
            return true;
        }
        return false;
    }
}
