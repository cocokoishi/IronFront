using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // An army on a separate plan, even one with the same distant objective,
    // has its own timetable. A direct attack or support order still wins.
    private static bool SharedAdvance(Army lead,Army other)=>lead.Order=="plan" && lead.FieldPlan>0 &&
        other.FieldPlan==lead.FieldPlan && other.Order=="plan" && other.Executing &&
        other.Theatre==lead.Theatre && other.Objective==lead.Objective && other.Route.Count==0;

    // A column entering a salient needs a guard on its sole road home.
    // Count accessible friendly roads, not the number of bordering nations.
    private int ExposedRoad(Country side,int at)
    {
        int road=0,enemies=0;
        foreach(int next in Map[at].Adjacent)
        {
            if(side.Hostile(Controller(next).Tag)){enemies++;continue;}
            if(!Friendly(side,next))continue;
            if(road!=0)return 0;
            road=next;
        }
        return enemies>=2 && road!=0 && Map[road].Adjacent.Any(i=>side.Hostile(Controller(i).Tag))?road:0;
    }

    private bool GuardedRoad(Country side,int at,Army? apart=null)
    {
        if(LocalScreen(side,at,apart))return true;
        var host=Controller(at);
        return host!=side && Allies(side,host) && LocalScreen(host,at);
    }

    private enum Delay { None,CutOff,Supply,Shells,Rest,Screen,Guard }
    public string AdvanceRestraint(Country side,Army u)=>CheckAdvance(side,u) switch
    {
        Delay.CutOff=>"退路已断",Delay.Supply=>"等待补给",Delay.Shells=>"等待弹药",
        Delay.Rest=>"整顿兵力",Delay.Screen=>"掩护侧翼",Delay.Guard=>"等待接应",_=>""
    };
    public int RequiredGuard(Country side,Army u)=>CheckAdvance(side,u)==Delay.Guard?ExposedRoad(side,u.At):0;

    // A player can still issue a direct attack. These restraints apply
    // only to new attacks delegated to an executing operation.
    private Delay CheckAdvance(Country side,Army u)
    {
        if(u.FieldPlan==0 || u.Order!="plan" || !u.Executing || u.Route.Count>0 || u.To!=0 ||
            !side.Hostile(u.Theatre) || u.Afloat || u.Withdrawing(D) || InAction(u.Id))return Delay.None;
        if(!CanSupply(side,u.At))return Delay.CutOff;
        // With less than a day in the train, posture determines how much
        // of the next fighting day's consumption must actually be arriving.
        double minimum=u.Stance=="rapid"?.22:u.Stance=="cautious"?.42:.31;
        if(u.Supply<minimum && u.Stocks<1)return Delay.Supply;
        if(u.FireDays<.18)return Delay.Shells;
        if(u.Org<(u.Stance=="rapid"?.18:u.Stance=="cautious"?.36:.26) || u.Strength<.18 || u.Usable<.25)
            return Delay.Rest;
        if(!GuardedRoad(side,u.At,u) && side.Armies.Any(v=>v!=u && v.FieldPlan==u.FieldPlan &&
            v.At!=u.At && v.To==0 && !v.Withdrawing(D) && Map[u.At].Adjacent.Contains(v.At) &&
            ExposedRoad(side,v.At)==u.At))return Delay.Screen;
        int road=ExposedRoad(side,u.At);
        if(road==0 || GuardedRoad(side,road))return Delay.None;
        if(u.Stance=="rapid" && u.Org>=.55 && u.Stocks>=2 && u.FireDays>=1)return Delay.None;
        return Delay.Guard;
    }

    // Check the axis before picking a leader. Two columns on the same
    // road may have been ordered to strike in different directions.
    private bool CanAdvance(Country side,Army u,Country enemy,int to)
    {
        if(FormationPlan(u) is not {Running:true,ContactLost:false} plan || plan.ExecuteAt>TotalHours || !plan.Line.Contains(u.At) ||
            u.Objective<=0 || Controller(u.Objective)!=enemy || CheckAdvance(side,u)!=Delay.None)return false;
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
        contact.RemoveAll(i=>!goals.Any(g=>FacesObjective(i,g)));
        if(contact.Count==0)return [];
        if(plan.Kind=="thrust")return BreakthroughSector(side,other,plan,troops,contact,goal);
        if(plan.Anchors.Length==2)
        {
            // A narrow axis follows the columns posted on its two ends.
            // The original station is deliberately retained on each unit
            // so a guard left one tile behind cannot drag the arrow back.
            int End(int anchor,int prior)=>troops.Where(u=>u.Station==anchor && !u.Afloat &&
                !u.Withdrawing(D) && u.To==0 && u.Route.Count==0 && contact.Contains(u.At)).Select(u=>u.At)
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
        var network=Network(side);
        if(sites.Any(i=>double.IsFinite(network[i])))sites.RemoveWhere(i=>!double.IsFinite(network[i]));
        int root=sites.MinBy(Price);
        int size=Math.Max(3,2*troops.Length+1);
        var local=new List<int>();
        var queue=new PriorityQueue<int,(double,int)>();
        if(plan.Kind=="advance")
        {
            // A wide front can have several active axes. Keep those axes
            // even if one spearhead temporarily cuts ahead of both wings.
            foreach(var u in troops)
                if(u.To==0 && u.Route.Count==0 && sites.Remove(u.At))queue.Enqueue(u.At,(0,u.At));
        }
        if(queue.Count==0){queue.Enqueue(root,(0,root));sites.Remove(root);}
        while(queue.TryDequeue(out int at,out _) && local.Count<size)
        {
            local.Add(at);
            foreach(int n in Map[at].Adjacent)
                if(sites.Remove(n))queue.Enqueue(n,(Price(n),n));
        }
        return local;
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
            if(share<.32 || delivery<.22 && u.Stocks<2 ||
                narrow && plan.Corridor.Length>1 && !plan.Corridor.Contains(u.At) &&
                used.GetValueOrDefault(tile)>=3 && delivery<.5)
            {shortage=true;continue;}
            int mass=used.GetValueOrDefault(tile);
            bool leading=narrow && Mobile(u);
            double cost=Distance(tile,target)*(leading?1.52:1.02)+Distance(tile,u.At)*(narrow?.52:.85)+
                mass*(leading?18:34)-Map[tile].Value*3+(1-share)*110+(1-delivery)*90;
            if(narrow && plan.Corridor.Length>1)
            {
                int limit=tile==plan.Pivot?6:4;
                if(mass>=limit)cost+=140+75*(mass-limit);
                if(!leading && CriticalPost(side,plan,tile) && mass<=1)cost-=85;
            }
            posts.Add((tile,cost));
        }
        var unreachable=new HashSet<int>();
        foreach(var post in posts.OrderBy(p=>p.price).ThenBy(p=>p.tile))
        {
            int land=Landmass(post.tile);
            if(unreachable.Contains(land))continue;
            var path=Route(side,u.At,post.tile,embark:false);
            if(path.Count==0){unreachable.Add(land);continue;}
            if(!path.Take(path.Count-1).Any(Pinned))return path;
        }
        return [];
    }

    // Only formations whose orders explicitly put them in this sector can
    // be sent to a gap. Other garrisons and incoming columns reserve space
    // but never acquire a new order from this routine.
    private (int sent,int shortfall) FillVacancies(Country side,FieldPlan plan,Army[] troops,List<int> contact)
    {
        var exposed=new HashSet<int>();
        if(plan.Offensive)
            foreach(var u in troops)
            {
                if(u.To!=0 || u.Withdrawing(D))continue;
                int road=ExposedRoad(side,u.At);
                if(road>0)exposed.Add(road);
            }
        foreach(int tile in plan.Corridor)
            if(tile!=plan.Pivot && Friendly(side,tile) && CriticalPost(side,plan,tile) &&
                Map[tile].Adjacent.Any(j=>side.Hostile(R(j).Control)))exposed.Add(tile);
        if(contact.Count<2 && exposed.Count==0)return (0,0);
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
        var vacant=exposed.Concat(contact).Where(i=>!occupied.Contains(i)).Distinct().ToArray();
        if(vacant.Length==0)return (0,0);
        var shortage=new HashSet<int>();
        int sent=0;
        foreach(var u in troops.OrderByDescending(u=>u.Org*u.Strength*u.Supply/(1+.08*u.Divisions)).ThenBy(u=>u.Id))
        {
            if(u.FieldPlan!=plan.Id || u.Order is not ("front" or "plan") || u.To>0 || u.Route.Count>0 ||
                u.Withdrawing(D) || u.Afloat || u.RestUntil>D || InAction(u.Id) || Pinned(u.At) ||
                u.Org<.33 || u.Strength<.28 || u.Usable<.37 || u.Supply<.30)continue;
            bool threatened=Map[u.At].Adjacent.Any(i=>side.Hostile(Controller(i).Tag));
            if(threatened && posted.GetValueOrDefault(u.At)<=1)continue;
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
                double value=(exposed.Contains(tile)?55:0)+(Pinned(tile)?19:0)+(ValuablePost(tile)?8:0)+Map[tile].Value*1.5+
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
