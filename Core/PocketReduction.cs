using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // Retaking the shoulders does not reclaim the ground behind them.
    // Check the public map for a small, stable ring on home soil. Do not
    // consult the opponent's route to supply, stocks, orders or readiness.
    private void ClosePocket(War war,Country side,Country foe,List<Edge> edges)
    {
        if(!AI(side) || side==Player || S.Exercise!=null || war.Type is "civil" or "limited" ||
            side.Supply<.48 || side.Readiness<.46 || Pinned(side.Capital) || D-war.Start<3*Pulse)return;
        string stamp="cordon/"+side.Tag+"/"+foe.Tag;
        if(!Ready(stamp,4*Pulse))return;
        HashSet<int>? checkedAreas=null;
        foreach(var edge in edges)
        {
            if(R(edge.To).Owner!=side.Tag || !IsCore(side.Tag,edge.To) ||
                D-R(edge.To).LastChange<3*Pulse || Connected(edge.To,foe.Capital))continue;
            checkedAreas??=[];
            if(!checkedAreas.Add(Landmass(edge.To)))continue;
            var body=new List<int>(7){edge.To};
            var ring=new HashSet<int>();
            if(!ObserveRing(side,foe,body,ring))continue;
            if(!NeedsInfantry(side,foe,ring,body) || !MarchToRing(side,foe,war.For(side.Tag),ring,body))continue;
            Mark(stamp,4*Pulse);
            return;
        }
    }

    private bool ObserveRing(Country side,Country foe,List<int> body,HashSet<int> ring)
    {
        var survey=new FlankSurvey(this,side,foe);
        int seen=0;
        for(int i=0;i<body.Count;i++)
        {
            int at=body[i];
            if(!IsCore(side.Tag,at) || R(at).Owner!=side.Tag || Map[at].Port || Pinned(at) ||
                D-R(at).LastChange<3*Pulse)return false;
            int present=survey.Strength(at);
            if(present<0)return false;
            seen+=present;
            foreach(int next in Map[at].Adjacent)
            {
                if(_holder[next]==side)
                {
                    if(Pinned(next) || D-R(next).LastChange<3*Pulse)return false;
                    ring.Add(next);
                    continue;
                }
                // Any outside power could become a supplier or an escape
                // route. Do not count a third-party border as a seal.
                if(_holder[next]!=foe)return false;
                if(body.Contains(next))continue;
                if(body.Count>=6)return false;
                body.Add(next);
            }
        }
        return seen>0;
    }

    // A guard must already be on the ground. A free column at the ring
    // or reinforcements due there leave the job to the ordinary staff.
    private bool NeedsInfantry(Country side,Country foe,HashSet<int> ring,List<int> body)
    {
        bool guarded=false;
        foreach(var u in side.Armies)
        {
            if(u.Afloat || u.Withdrawing(D))continue;
            if(u.Route.Count>0 && (ring.Contains(u.Route[^1]) || body.Contains(u.Route[^1])))return false;
            if(!ring.Contains(u.At) || u.Order is not ("auto" or "hold") ||
                u.ExecuteAt>0 || u.Executing || !StandingGuard(u))continue;
            if(ReserveCandidate(u,foe))return false;
            guarded=true;
        }
        return guarded;
    }

    // Reinforce the cordon from the inside, without stripping the outer
    // front. Only allocate the road march. Once the troops arrive the
    // usual sector review, local odds and field assessment govern attacks.
    private bool MarchToRing(Country side,Country foe,Offensive plan,HashSet<int> ring,List<int> body)
    {
        bool Exposed(int i)=>Map[i].Adjacent.Any(j=>side.Hostile(_holder[j].Tag) && !body.Contains(j));
        var approaches=ring.Where(i=>Connected(side.Capital,i) && CanSupply(side,i) &&
            !Exposed(i)).Order().ToArray();
        if(approaches.Length==0)return false;
        Army? selected=null;
        List<int>? path=null;
        int eta=0;
        double best=double.NegativeInfinity;
        foreach(var u in side.Armies)
        {
            if(u.Type!="infantry" || u.Divisions<2 || u.FieldPlan!=0 || u.ReturnPlan!=0 ||
                u.Post!=0 && u.Duty!="reserve" || u.Stance=="cautious" ||
                u.BeachLift>0 || u.ExecuteAt>0 || u.Executing || !ReserveCandidate(u,foe) ||
                u.LastCombat>=D || u.FireDays<1.4 || u.Stocks<1.8 || _holder[u.At]!=side ||
                u.At==side.Capital || ring.Contains(u.At) || !Connected(side.Capital,u.At))continue;
            if(plan.Active && (u.At==plan.Staging || Map[u.At].Adjacent.Contains(plan.Staging)))continue;
            if(!CoversRoad(side,u.At,u) && (ValuablePost(u.At) ||
                Map[u.At].Adjacent.Any(i=>side.Hostile(_holder[i].Tag))))continue;
            TrafficEstimate? flow=null;
            foreach(int at in approaches.OrderBy(i=>Distance(i,u.At)).Take(3))
            {
                if(Distance(u.At,at)>425)continue;
                var route=Route(side,u.At,at,false,false);
                if(route.Count==0 || route.Any(i=>_holder[i]!=side || Pinned(i) || Exposed(i) && !CoversRoad(side,i)))continue;
                int hours=0,from=u.At;
                foreach(int step in route){hours+=LegHours(side,u,from,step);from=step;}
                if(hours>10*24)continue;
                flow??=new TrafficEstimate(this,side,[u]);
                double weight=u.Demand*u.Divisions,delivery=flow.Forecast(at,weight);
                if(delivery<.58 || route.Any(i=>flow.Forecast(i,weight)<.42))continue;
                double score=delivery*8-hours/16d-Math.Abs(3-u.Divisions);
                if(score<=best)continue;
                selected=u;path=route;best=score;eta=(Hour+hours)/24;
            }
        }
        if(selected==null || path==null)return false;
        selected.Route=path;
        if(!PostUnit(side,selected,foe.Tag,path[^1],"reserve",Math.Max(0,eta-1)))
        {selected.Route.Clear();return false;}
        StartMarch(side,selected,path[0]);
        return true;
    }
}
