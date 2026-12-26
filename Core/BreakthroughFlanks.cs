using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // When a broad, already deployed front is given a narrow arrow, keep
    // some of its foot formations on their own posts. An independent force
    // selected from that front is free to concentrate in its entirety.
    private static int[] CoverPosts(int[] oldLine,int[] staging,Army[] troops)
    {
        if(troops.Length<6 || oldLine.Length<=staging.Length)return [];
        var foot=troops.Where(u=>!Mobile(u) && oldLine.Contains(u.Station) && !staging.Contains(u.Station))
            .Select(u=>u.Station).Distinct().OrderBy(i=>Array.IndexOf(oldLine,i)).ToArray();
        int count=Math.Min(foot.Length,Math.Min(troops.Length/3,oldLine.Length-staging.Length));
        return Enumerable.Range(0,count).Select(n=>foot[Spread(n,count,foot.Length)]).ToArray();
    }

    private void WatchFlanks(Country c,Army[] guards,List<int> border)
    {
        foreach(var u in guards)
        {
            if(u.Afloat || u.Withdrawing(D) || InAction(u.Id) || Pinned(u.At) || u.To!=0 ||
                u.RestUntil>D || u.Route.Count!=0)continue;
            int post=Friendly(c,u.Station)?u.Station:border.Where(i=>Connected(u.At,i)).MinByOrDefault(i=>Distance(i,u.Station));
            if(post==0 || u.At==post){u.Front=u.At;continue;}
            var road=Route(c,u.At,post,embark:false);
            if(road.Count==0)continue;
            u.Front=post;u.Route=road;
        }
    }

    // Use the actual route from the launch point to the current head, not
    // a straight chord across rivers, pockets and other countries.
    private void ReviewCorridor(Country side,FieldPlan plan)
    {
        if(plan.Origin==0 || plan.Origin==plan.Pivot){plan.Corridor=[];return;}
        // Keep the last known road when cut. It tells the reserves which
        // junction must be recovered before further exploitation is safe.
        if(!Friendly(side,plan.Pivot))return;
        int basePost=plan.Origin;
        if(!Friendly(side,basePost) || !CanSupply(side,basePost))
        {
            basePost=plan.Corridor.FirstOrDefault(i=>Friendly(side,i) && CanSupply(side,i));
            if(basePost==0)return;
        }
        var road=Route(side,basePost,plan.Pivot,embark:false);
        if(road.Count==0 && basePost!=plan.Pivot)return;
        plan.Corridor=[basePost,..road];
    }

    private bool CriticalPost(Country side,FieldPlan plan,int at)
    {
        int i=Array.IndexOf(plan.Corridor,at);
        if(i<0)return false;
        if(i==0 || i==plan.Corridor.Length-1)return true;
        int rear=plan.Corridor[i-1],forward=plan.Corridor[i+1];
        return !Map[rear].Adjacent.Any(n=>n!=at && Friendly(side,n) && Map[n].Adjacent.Contains(forward));
    }

    private List<int> DisperseTrains(Country side,FieldPlan plan,Army u,int present)
    {
        // A congested captured junction often feeds every post beyond it.
        // Move idle reserves back upstream, leaving the guard in place.
        if(present<=u.Divisions+2 || u.Supply>=.46 || u.At==plan.Pivot ||
            !plan.Corridor.Contains(u.At) || !GuardedRoad(side,u.At,u))return [];
        var quote=new TrafficEstimate(this,side,[u]);
        double load=u.Divisions*u.Demand;
        foreach(int place in quote.Upstream(u.At).Take(5))
        {
            if(!Friendly(side,place) || Pinned(place) || quote.Forecast(place,load)<.54)continue;
            var route=Route(side,u.At,place,embark:false);
            if(route.Count is >0 and <=5 && !route.Any(Pinned))return route;
        }
        return [];
    }

    private bool ReinforceCorridor(Country side,Country enemy,War war,FieldPlan plan)
    {
        if(plan.Corridor.Length<2)return false;
        bool cut=false;
        foreach(int post in plan.Corridor)
        {
            bool lost=Controller(post)==enemy;
            if(!lost && !S.Battles.Any(b=>b.To==post && b.Defender==side.Tag))continue;
            if(!lost && !CriticalPost(side,plan,post))continue;
            plan.Note=lost?$"{At(post)}被敌军截断，优先恢复退路。":$"{At(post)}遭到反击，先接应守军。";
            if(lost)
            {
                cut=true;
                if(Pinned(post))continue;
            }
            if(!lost && side.Armies.Any(u=>u.Route.LastOrDefault()==post))continue;
            Army? best=null;
            double value=0;
            foreach(var u in side.Armies)
            {
                if(u.FieldPlan!=plan.Id || u.Order!="plan" || !u.Executing || u.Afloat || u.Withdrawing(D) ||
                    u.RestUntil>D || u.To!=0 || u.At==post || u.Strength<.23 || u.Org<.27 ||
                    u.FireDays<.25 || InAction(u.Id) || Pinned(u.At) || !Map[u.At].Adjacent.Contains(post))continue;
                if(lost && !HostileBase(side,enemy,u.At))continue;
                double score=FieldWeight(side,u)*(GuardedRoad(side,u.At,u)?1.7:1)/(12+LegHours(side,u,u.At,post));
                if(score>value){value=score;best=u;}
            }
            if(best!=null)
            {
                if(lost)
                {
                    if(!Ready("rest/"+side.Tag+"/"+post,2))continue;
                    best.Route.Clear();best.Front=best.At;
                    Begin(war,side,enemy,best.At,post,best,false).Type="打通退路";
                }
                else {best.Route=[post];best.Front=post;}
                return true;
            }
        }
        return cut;
    }

    // Help open a parallel road next to an exposed junction. Only troops
    // on this order can participate, and only a field touching at least two
    // points on the actual supply road is considered. No enemy roster read.
    private void WidenBreach(FieldPlan p,War war,Country side,Country foe)
    {
        if(p.Corridor.Length<3 || Hour%12!=0 || S.Battles.Any(b=>b.Attacker==p.Tag &&
            b.To!=p.Breach && FieldArmy(side,b.Lead)?.FieldPlan==p.Id))return;
        Army? chosen=null;int target=0;
        double best=double.NegativeInfinity;
        foreach(var u in side.Armies)
        {
            if(u.FieldPlan!=p.Id || u.Order!="plan" || !u.Executing || u.At==p.Pivot || u.To!=0 ||
                u.Route.Count!=0 || u.Withdrawing(D) || u.Afloat || u.RestUntil>D || InAction(u.Id) || Pinned(u.At) ||
                u.Org<.48 || u.Strength<.4 || u.Supply<.45 || u.FireDays<.65 || u.LastCombat==D ||
                !CanSupply(side,u.At) || !HostileBase(side,foe,u.At) ||
                CriticalPost(side,p,u.At) && !GuardedRoad(side,u.At,u) ||
                Map[p.Pivot].Adjacent.Contains(u.At))continue;
            foreach(int at in Map[u.At].Adjacent)
            {
                if(Controller(at)!=foe || at==p.Breach || Pinned(at) || p.Goals.Contains(at))continue;
                int links=Map[at].Adjacent.Count(p.Corridor.Contains);
                if(links<2 || !Ready("rest/"+side.Tag+"/"+at,5))continue;
                double score=links*5+FieldWeight(side,u)+R(at).Rail-RoadCost(u.At,at)*.03-BreachCost(u.At,at)*.08;
                if(score<=best)continue;
                best=score;chosen=u;target=at;
            }
        }
        if(chosen!=null)Begin(war,side,foe,chosen.At,target,chosen,false).Type="扩大突破口";
    }

    // The whole attacking force can contribute fire. Sending every reserve
    // across the same damaged bridge would exhaust the spearhead's stocks
    // and leave no one to keep it connected to the railhead.
    private void StaggerAdvance(FieldPlan plan,Army lead,Engagement battle)
    {
        if(_assault.Count<2)return;
        int strength=lead.Divisions;
        bool main=battle.To==plan.Breach;
        int limit=main?lead.Stance=="rapid"?9:6:3;
        for(int i=1;i<_assault.Count;i++)
        {
            var item=_assault[i];var u=item.Army;
            if(item.Role=="support" || u.FieldPlan!=plan.Id || u.Order!="plan")continue;
            if(strength>=limit)_assault[i]=item with{Role="support"};
            else strength+=u.Divisions;
        }
    }
}
