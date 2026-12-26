using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // A passing column and a relief column have different orders. Only a
    // friendly road march which ends here in time can reserve the post.
    private bool DueAt(Country side,Army u,int at)
    {
        if(u.Route.Count==0 || u.Route[^1]!=at || u.Withdrawing(D) || u.Afloat)return false;
        int eta=Math.Max(TotalHours,u.RestUntil*24),place=u.At;
        foreach(int step in u.Route)
        {
            if(!Map[place].Adjacent.Contains(step) || !Friendly(side,step) || step!=at && Pinned(step))return false;
            eta=step==u.To && place==u.At?Math.Max(eta,u.ArrivesAt):eta+LegHours(side,u,place,step);
            if(eta>TotalHours+7*24)return false;
            place=step;
        }
        return true;
    }

    private bool ReserveCandidate(Army u,Country foe)=>u.Order=="auto" && u.Theatre==foe.Tag &&
        u.Host=="" && !InTransit(u) && !u.Regrouping(D) && u.RestUntil<=D && FreshColumn(u) &&
        !Pinned(u.At) && !InAction(u.Id) && (!Posted(u,D) || u.Duty=="reserve");

    // A rear formation at the opposite end of the country cannot replace
    // the last nearby reserve protecting several field positions.
    private bool LastReserve(Country side,Country foe,Army candidate)
    {
        var front=Border(side,foe).Select(e=>e.From).ToHashSet();
        var held=new HashSet<int>();
        foreach(var u in side.Armies)
        {
            if(u==candidate || u.Afloat || u.Withdrawing(D) || u.Theatre!=foe.Tag)continue;
            if(front.Contains(u.At))
            {
                if(u.To==0)held.Add(u.At);
                continue;
            }
            if(!ReserveCandidate(u,foe) || Map[u.At].Adjacent.Any(n=>side.Hostile(Controller(n).Tag)))continue;
            foreach(int n in Map[u.At].Adjacent)
                if(front.Contains(n) || Friendly(side,n) && !Pinned(n) && Map[n].Adjacent.Any(front.Contains))return false;
        }
        return held.Count>=3;
    }

    // A breach left behind by marching troops does not change the title
    // of the tile. Look for a missing post between defended positions,
    // giving precedence to a road just vacated by our assault column.
    private void CoverGap(Country side,Country foe,List<Edge> edges,Offensive op)
    {
        var held=new HashSet<int>();
        foreach(var u in side.Armies)
            if(!u.Afloat && !u.Withdrawing(D))held.Add(u.At);
        var vacant=edges.Select(e=>e.From).Distinct().Where(i=>Controller(i)==side &&
            D-R(i).LastChange>12 && !held.Contains(i) && !Pinned(i)).ToArray();
        if(vacant.Length==0)return;
        var recent=S.BattleReports.Where(e=>e.Attacker==side.Tag && e.Defender==foe.Tag &&
            e.Outcome=="taken" && D-e.Finish<=12).Select(e=>e.From).ToHashSet();
        var gaps=vacant.Select(i=>(tile:i,posts:Map[i].Adjacent.Count(held.Contains)))
            .Where(g=>g.posts>=2 || g.posts>0 && (recent.Contains(g.tile) || ValuablePost(g.tile)))
            .OrderByDescending(g=>Math.Min(3,g.posts)*3+Map[g.tile].Value+R(g.tile).Rail+
                (recent.Contains(g.tile)?8:0)+(ValuablePost(g.tile)?6:0)).ThenBy(g=>g.tile);
        foreach(var gap in gaps.Take(3))
        {
            if(side.Armies.Any(u=>DueAt(side,u,gap.tile)))continue;
            if(SendReserve(side,foe,op,gap.tile,2,false))return;
        }
    }

    // A mobile attack can clear a post before the next four-day review.
    // If a hostile flank remains, start the infantry on the road at the
    // signal. The detachment only provides cover when physically present.
    private void CoverDeparture(Country side,Country foe,Offensive op,Army lead,int objective,ref HashSet<int>? tasked)
    {
        int post=lead.At;
        if(!Map[post].Adjacent.Any(n=>n!=objective && side.Hostile(_holder[n].Tag)) ||
            !CanSupply(side,post) || Pinned(post))return;
        foreach(var u in side.Armies)
            if(u!=lead && (u.At==post && StandingGuard(u) || DueAt(side,u,post)))return;
        // Some axes are still waiting for daylight. Their support may not
        // appear in an engagement until the first assessment after H-hour.
        if(tasked==null)
        {
            tasked=[];
            foreach(var front in op.Fronts)
            foreach(var order in front.Orders)
            {
                if(order.State is not ("queued" or "active"))continue;
                tasked.Add(order.Lead);
                tasked.UnionWith(order.Support);
            }
        }
        SendReserve(side,foe,op,post,2,false,true,tasked);
    }

    // The field staff may use an adjoining road or one intermediate
    // station, provided the original position remains protected.
    private bool SendReserve(Country side,Country foe,Offensive op,int target,int missing,bool staging,bool infantryOnly=false,HashSet<int>? tasked=null)
    {
        if(missing<=0 || Pinned(target) || !HostileBase(side,foe,target))return false;
        Army? pick=null;
        int via=0,eta=0;
        double best=double.NegativeInfinity;
        foreach(var u in side.Armies)
        {
            if(u.At==target || !ReserveCandidate(u,foe) || infantryOnly && (Mobile(u) || u.Divisions<2))continue;
            if(tasked!=null && (tasked.Contains(u.Id) || u.FieldPlan>0 || u.ReturnPlan>0 ||
                u.BeachLift>0 || u.ExecuteAt>0 || u.Executing))continue;
            bool near=op.Active && op.Staging>0 && (u.At==op.Staging || Map[op.Staging].Adjacent.Contains(u.At));
            // Do not take a second count of a column already in the muster,
            // or consume its only assault force to reinforce a remote flank.
            if(near && op.Preparation>=.4 && (!staging || Map[u.At].Adjacent.Any(n=>Controller(n)==foe)))continue;
            int mid=0,hours=7*24+1;
            if(Map[target].Adjacent.Contains(u.At))hours=LegHours(side,u,u.At,target);
            else
            {
                foreach(int step in Map[target].Adjacent)
                {
                    if(!Map[step].Adjacent.Contains(u.At) || !Friendly(side,step) || Pinned(step))continue;
                    int travel=LegHours(side,u,u.At,step)+LegHours(side,u,step,target);
                    if(travel>=hours)continue;
                    mid=step;hours=travel;
                }
            }
            if(hours>7*24 || !CanRelieve(side,u,target))continue;
            if(Map[u.At].Adjacent.Any(i=>side.Hostile(Controller(i).Tag)))
            {
                if(!side.Armies.Any(v=>v!=u && v.At==u.At && StandingGuard(v) && tasked?.Contains(v.Id)!=true))continue;
            }
            else if(target!=side.Capital && LastReserve(side,foe,u))continue;
            // Quote the actual transfer. Counting the unit both here and
            // at its origin would overbook their common trunk railway.
            var traffic=new TrafficEstimate(this,side,[u]);
            double demand=u.Divisions*u.Demand;
            double delivery=traffic.Forecast(target,demand);
            if(delivery<(staging?.50:.42) || mid>0 && traffic.Forecast(mid,demand)<.30)continue;
            double quality=Math.Min(missing,u.Divisions)*3.5-Math.Max(0,u.Divisions-missing)*1.9+
                FieldWeight(side,u)+delivery*8-hours*(1.8/24)+(u.Duty=="reserve"?2:0)+
                (Mobile(u)?staging?1.5:-4:0);
            if(quality<=best)continue;
            pick=u;best=quality;via=mid;eta=(Hour+hours)/24;
        }
        if(pick==null)return false;
        pick.Route=via==0?[target]:[via,target];
        // Assembly reserves must be eligible to lead on the first review
        // after arrival. A relief column holds the new post for two pulses.
        if(!PostUnit(side,pick,foe.Tag,target,staging?"reserve":"relief",staging?Math.Max(0,eta-1):eta+2*Pulse))
        {pick.Route.Clear();return false;}
        StartMarch(side,pick,pick.Route[0]);
        return true;
    }

    private void FillAssembly(Country side,Country foe,Offensive op,int missing,bool atPoint)
    {
        int at=op.Staging;
        var posts=Map[at].Adjacent.Where(i=>HostileBase(side,foe,i) && !Pinned(i) &&
            Map[i].Adjacent.Any(n=>Controller(n)==foe)).Prepend(at).ToArray();
        var booked=new Dictionary<int,int>();
        foreach(var u in side.Armies)
        {
            if(u.Afloat || u.Withdrawing(D))continue;
            int post=u.Route.LastOrDefault(u.At);
            if(!posts.Contains(post))continue;
            if(u.Route.Count>0)
            {
                if(!DueAt(side,u,post))continue;
                if(u.Theatre==foe.Tag && u.Order=="auto")
                {
                    missing-=u.Divisions;
                    if(post==at)atPoint=true;
                }
            }
            booked[post]=booked.GetValueOrDefault(post)+u.Divisions;
        }
        if(missing<=0 && atPoint)return;
        int next=op.Path.FirstOrDefault();
        int Rank(int i)=>booked.GetValueOrDefault(i)+(i==at?-2:
            next>0 && Map[next].Adjacent.Contains(i)?0:4);
        foreach(int post in posts.OrderBy(Rank))
        {
            if(post!=at && !atPoint)continue;
            int room=BaseWidth(post)/18+1-booked.GetValueOrDefault(post);
            if(room>0 && SendReserve(side,foe,op,post,Math.Min(room,Math.Max(1,missing)),true))return;
        }
    }
}
