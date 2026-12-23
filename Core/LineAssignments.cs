using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // An army on a separate plan, even one with the same distant objective,
    // has its own timetable. A direct attack or support order still wins.
    private static bool SharedAdvance(Army lead,Army other)=>lead.Order=="plan" && lead.FieldPlan>0 &&
        other.FieldPlan==lead.FieldPlan && other.Order=="plan" && other.Executing &&
        other.Theatre==lead.Theatre && other.Objective==lead.Objective && other.Route.Count==0;

    // Check the axis before picking a leader. Two columns on the same
    // road may have been ordered to strike in different directions.
    private bool CanAdvance(Army u,Country enemy,int to)
    {
        if(FormationPlan(u) is not {Running:true,ContactLost:false} plan || !plan.Line.Contains(u.At) ||
            u.Objective<=0 || Controller(u.Objective)!=enemy)return false;
        if(Map[u.At].Adjacent.Contains(u.Objective))return to==u.Objective;
        return plan.Kind!="thrust" || Distance(to,u.Objective)<=Distance(u.At,u.Objective)+12;
    }

    private void KeepFlanks(Country side,Engagement battle,Army lead)
    {
        if(lead.FieldPlan==0 || lead.Order!="plan" || _assault.Count<2)return;
        foreach(int at in _axes)
        {
            if(!Map[at].Adjacent.Any(n=>n!=battle.To && side.Hostile(Controller(n).Tag)))continue;
            bool covered=side.Armies.Any(u=>u.At==at && !u.Afloat && !u.Withdrawing(D) &&
                u.Route.Count==0 && u.To==0 && u.Strength>.23 && u.Org>.21 &&
                (u.Order=="hold" || u.Order=="front" && !u.Executing));
            if(covered || _assault.Any(item=>item.Army.At==at && item.Role=="support"))continue;
            int choice=-1;
            double best=0;
            for(int i=1;i<_assault.Count;i++)
            {
                var u=_assault[i].Army;
                if(u.At!=at || !SharedAdvance(lead,u))continue;
                // Prefer a cohesive foot unit for the rear guard. Armor
                // can keep moving if a less mobile column can hold the road.
                double value=u.Divisions*u.Strength*u.Org*u.Usable*(.5+.5*u.Supply)*
                    (u.Type is "armor" or "motor"?.66:1)*(1+.5*u.Dig);
                if(value<=best)continue;
                best=value;choice=i;
            }
            if(choice>=0)_assault[choice]=_assault[choice] with {Role="support"};
        }
    }

    private List<int> AdvanceSector(Country side,Country other,FieldPlan plan,Army[] troops,List<int> contact,int[] goals)
    {
        if(contact.Count==0 || goals.Length==0)return [];
        int goal=goals[goals.Length/2];
        if(plan.Anchors.Length==2)
        {
            // A narrow axis follows the columns posted on its two ends.
            // The original station is deliberately retained on each unit
            // so a guard left one tile behind cannot drag the arrow back.
            int End(int anchor,int prior)=>troops.Where(u=>u.Station==anchor && !u.Afloat &&
                !u.Withdrawing(D) && u.To==0 && contact.Contains(u.At)).Select(u=>u.At)
                .OrderBy(i=>Distance(i,goal)).ThenBy(i=>i).FirstOrDefault(prior);
            int first=End(plan.Anchors[0],plan.Line[0]);
            int last=End(plan.Anchors[1],plan.Line[^1]);
            return [..SectorCells(side,other,contact,first,last,true)];
        }
        var present=troops.Select(u=>u.Route.LastOrDefault(u.At)).Distinct().ToArray();
        // Project the axis onto a reachable contact. An enclave closer to
        // the target but disconnected from the advancing corps is excluded.
        var sites=contact.Where(i=>present.Any(j=>j==i || Connected(j,i) ||
            Map[i].Adjacent.Contains(j) && Friendly(side,j))).ToHashSet();
        if(sites.Count==0)return [];
        double Price(int i)=>Distance(i,goal)+present.Min(j=>Distance(i,j))*.55-
            R(i).Rail*3+R(i).Damage*48;
        int root=sites.MinBy(Price);
        int size=plan.Kind=="thrust"?Math.Max(1,(troops.Length+2)/3):Math.Max(3,2*troops.Length+1);
        var local=new List<int>();
        var queue=new PriorityQueue<int,(double,int)>();
        queue.Enqueue(root,(0,root));sites.Remove(root);
        while(queue.TryDequeue(out int at,out _) && local.Count<size)
        {
            local.Add(at);
            foreach(int n in Map[at].Adjacent)
                if(sites.Remove(n))queue.Enqueue(n,(Price(n),n));
        }
        return [..SectorCells(side,other,local,root,0,true)];
    }

    private bool ScreenRequired(Country side,Army u,int plan)
    {
        if(!Map[u.At].Adjacent.Any(n=>side.Hostile(Controller(n).Tag)))return false;
        return !side.Armies.Any(v=>v!=u && v.At==u.At && v.To==0 && v.Route.Count==0 && !v.Afloat &&
            !v.Withdrawing(D) && v.Org>=.18 && v.Strength>=.20 && v.Usable>=.28 &&
            (v.FieldPlan==plan || v.Order=="hold" || v.Order=="front" && !v.Executing));
    }

    // A front can move beyond an old station. Check each proposed posting
    // against the same projected loads as the logistics panel. Automatic
    // realignments use friendly roads, never a surprise embarkation.
    private List<int> ReachPost(Country side,Army u,FieldPlan plan,List<int> contact,Dictionary<int,int> used,
        out bool shortage)
    {
        shortage=false;
        int target=plan.Offensive?u.Objective:u.Station;
        bool narrow=plan.Kind=="thrust";
        var supply=new TrafficEstimate(this,side,[u]);
        double load=u.Divisions*u.Demand;
        var posts=new List<(int tile,double price)>();
        foreach(int tile in contact)
        {
            if(tile==u.At || !Friendly(side,tile))continue;
            double share=supply.Share(tile,load);
            double delivery=supply.Forecast(tile,load);
            if(share<.32 || delivery<.22 && u.Stocks<2){shortage=true;continue;}
            double cost=Distance(tile,target)*(narrow?1.93:1.02)+Distance(tile,u.At)*(narrow?.45:.85)+
                used.GetValueOrDefault(tile)*(narrow?8:34)-Map[tile].Value*3+(1-share)*110+(1-delivery)*90;
            posts.Add((tile,cost));
        }
        foreach(var post in posts.OrderBy(p=>p.price).ThenBy(p=>p.tile))
        {
            var path=Route(side,u.At,post.tile,embark:false);
            if(path.Count>0 && !path.Take(path.Count-1).Any(Pinned))return path;
        }
        return [];
    }

    // Only formations whose orders explicitly put them in this sector can
    // be sent to a gap. Other garrisons and incoming columns reserve space
    // but never acquire a new order from this routine.
    private (int sent,int shortfall) FillVacancies(Country side,FieldPlan plan,Army[] troops,List<int> contact)
    {
        if(troops.Length<2 || contact.Count<2)return (0,0);
        var occupied=new HashSet<int>();
        var posted=new Dictionary<int,int>();
        foreach(var u in side.Armies)
        {
            if(u.Retreat!=null || u.Regrouping(D))continue;
            if(u.To>0 || u.Route.Count>0)
            {
                int dest=u.Route.LastOrDefault(u.To);
                if(dest>0 && Friendly(side,dest))occupied.Add(dest);
                continue;
            }
            if(u.Afloat || u.Org<.18 || u.Strength<.20 || u.Usable<.28)continue;
            occupied.Add(u.At);
            if(u.FieldPlan==plan.Id || u.Order=="hold" || u.Order=="front" && !u.Executing)
                posted[u.At]=posted.GetValueOrDefault(u.At)+1;
        }
        var vacant=contact.Where(i=>!occupied.Contains(i)).Distinct().ToArray();
        if(vacant.Length==0)return (0,0);
        var shortage=new HashSet<int>();
        int sent=0;
        foreach(var u in troops.OrderByDescending(u=>u.Org*u.Strength*u.Supply/(1+.08*u.Divisions)).ThenBy(u=>u.Id))
        {
            if(u.FieldPlan!=plan.Id || u.Order is not ("front" or "plan") || u.To>0 || u.Route.Count>0 ||
                u.Withdrawing(D) || u.Afloat || u.RestUntil>D || InAction(u.Id) || Pinned(u.At) ||
                u.Org<.33 || u.Strength<.28 || u.Usable<.37 || u.Supply<.30)continue;
            bool exposed=Map[u.At].Adjacent.Any(i=>side.Hostile(Controller(i).Tag));
            if(exposed && posted.GetValueOrDefault(u.At)<=1)continue;
            List<int>? route=null;
            TrafficEstimate? supply=null;
            double high=double.NegativeInfinity;
            foreach(int tile in vacant)
            {
                if(occupied.Contains(tile) || !Friendly(side,tile))continue;
                int via=0;
                if(!Map[u.At].Adjacent.Contains(tile))
                {
                    via=Map[u.At].Adjacent.Where(n=>Map[tile].Adjacent.Contains(n) &&
                        Friendly(side,n) && !Pinned(n)).MinByOrDefault(n=>RoadCost(u.At,n)+RoadCost(n,tile));
                    if(via==0)continue;
                }
                int days=via==0?LegDays(side,u,u.At,tile):LegDays(side,u,u.At,via)+LegDays(side,u,via,tile);
                if(days>7)continue;
                // Remove this unit's current booking before quoting the
                // receiving railhead. Previous orders reserve their new load.
                supply??=new TrafficEstimate(this,side,[u]);
                double load=u.Divisions*u.Demand;
                double delivery=supply.Forecast(tile,load);
                double share=supply.Share(tile,load);
                if(share<.32 || delivery<.22 && u.Stocks<days+1){shortage.Add(tile);continue;}
                int threat=Map[tile].Adjacent.Count(n=>side.Hostile(Controller(n).Tag));
                double value=(Pinned(tile)?19:0)+(ValuablePost(tile)?8:0)+Map[tile].Value*1.5+
                    threat*2+share*7+delivery*15-days*3;
                if(plan.Offensive)value+=(Distance(u.At,u.Objective)-Distance(tile,u.Objective))*.055;
                if(value<=high)continue;
                high=value;route=via==0?[tile]:[via,tile];
            }
            if(route==null)continue;
            occupied.Add(route[^1]);
            posted[u.At]=posted.GetValueOrDefault(u.At)-1;
            u.Front=route[^1];u.Route=route;
            sent++;
        }
        return (sent,shortage.Count(i=>!occupied.Contains(i)));
    }
}
