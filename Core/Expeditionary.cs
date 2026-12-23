using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    private sealed class Foothold(int area,Country leader,int mooring,double cost,double capacity,Edge[] front)
    {
        public int Area=area,Port=mooring;
        public Country Partner=leader;
        public double Weight=cost,Capacity=capacity;
        public Edge[] Front=front;
    }

    // Only partners in the same conflict can host offensive operations.
    // Civil passage through a neutral country cannot open a second front.
    private IEnumerable<Country> CoBelligerents(Country c,Country enemy)
    {
        foreach(var ally in S.Countries.Values)
            if(ally!=c && SharesDefence(c,ally,enemy))yield return ally;
    }

    private Foothold? ChooseFoothold(Country c,Country enemy,int home)
    {
        Foothold? best=null;
        foreach(var ally in CoBelligerents(c,enemy))
        {
            if(!Contact(ally,enemy) || ally.SeaAccess<.17)continue;
            foreach(var district in Border(ally,enemy).Where(e=>HostileBase(c,enemy,e.From)).GroupBy(e=>Landmass(e.From)))
            {
                int area=district.Key;
                if(Distance(area,c.Capital)<800 && c.Doctrine!="制海")continue;
                var edges=district.ToArray();
                double capacity=0,cost=double.PositiveInfinity;
                int choice=0;
                foreach(int id in Harbors(ally))
                {
                    if(!Connected(area,id) || R(id).Port<1 || Pinned(id) || !HostileBase(c,enemy,id))continue;
                    double sea=BerthDistance(c,home,id);
                    if(!double.IsFinite(sea))continue;
                    double rail=edges.Min(x=>Distance(x.From,id));
                    double far=Distance(id,enemy.Capital);
                    if(rail>1150 || far>4550 && Distance(id,ally.Capital)>1150)continue;
                    var r=R(id);
                    double open=Limit((D-r.LastChange+9)/102.0);
                    double load=r.Port*(1.1+4.05*open)*(1-r.Damage*.78)*Math.Min(c.SeaAccess,ally.SeaAccess);
                    capacity+=load;
                    double approach=rail*.88+sea*.48+far*.12-load*6;
                    if(approach>=cost)continue;
                    cost=approach;choice=id;
                }
                if(choice==0 || capacity<2.5)continue;
                var roster=_berths.GetValueOrDefault(area);
                double competing=roster==null?0:roster.Total-roster.Demand.GetValueOrDefault(c.Index);
                double available=Math.Max(0,capacity-competing*.74)*.92;
                if(available<2)continue;
                cost+=Math.Max(0,14-available)*22;
                if(best!=null && cost>=best.Weight)continue;
                int[] path=SeaRoute(c,Oceans.Harbor[home],Oceans.Harbor[choice]);
                if(path.Length==0 || path.Max(z=>DangerAt(c,z).Risk)>=.77)continue;
                best=new(area,ally,choice,cost,available,edges);
            }
        }
        return best;
    }

    // Combat only sees edges which actually have a friendly origin. When
    // distributing reserves we must also consider reachable positions along
    // the host country's front, even when another ally landed here first.
    private List<Edge> JointStations(Country side,Country enemy,List<Edge> initial)
    {
        if(!side.Hostile(enemy.Tag) || !AI(side))return initial;
        HashSet<int>? sectors=null;
        foreach(var u in side.Armies)
        {
            if(u.Afloat || u.Retreat!=null || u.Theatre!=enemy.Tag || u.Order!="auto")continue;
            var host=_holder[u.At];
            if(host==side || !Contact(host,enemy) || !HostileBase(side,enemy,u.At))continue;
            if(!(sectors??=[]).Add(Landmass(u.At)))continue;
        }
        if(sectors==null)return initial;
        var line=new HashSet<Edge>(initial);
        foreach(int anchor in sectors)
            foreach(var edge in Border(_holder[anchor],enemy))
                if(Connected(edge.From,anchor) && HostileBase(side,enemy,edge.From))line.Add(edge);
        return line.Count==initial.Count?initial:line.OrderBy(e=>e.From).ThenBy(e=>e.To).ToList();
    }

    private static bool InTransit(Army u)=>u.Afloat || u.Retreat!=null || u.To!=0 || u.Route.Count>0;

    // Ship fresh corps in waves while a connected port and a common enemy
    // exist. Arrival grants no instant attack. The column still has to reach
    // an adjacent field before ContactLine can include it.
    private bool SupportCoast(Country c,Country foe,List<Edge> own)
    {
        if(!AI(c) || !S.InvasionAI || c.Posture=="hold" || c.Divisions<5 ||
            c.Fatigue>69 || c.VictoryLoss>.08 || c.Bloc=="" && c.Overlord=="" ||
            HomeFronts(c)>0 || own.Any(e=>Connected(c.Capital,e.From)))return false;
        if(!CoBelligerents(c,foe).Any(ally=>Contact(ally,foe)))return false;
        int home=HomeTerminal(c);
        if(home==0)return false;
        var station=ChooseFoothold(c,foe,home);
        if(station==null)return false;
        int allowance=(int)Math.Min(c.Divisions*.65,Math.Min(station.Capacity,c.Convoys*.43*c.SeaAccess));
        int foreign=0,abroad=0;
        var occupied=new Dictionary<int,int>();
        var local=new List<Army>();
        var free=new List<Army>();
        var line=JointStations(c,foe,station.Front.Concat(own).Distinct().ToList());
        foreach(var u in c.Armies)
        {
            int goal=u.Route.LastOrDefault(u.At);
            bool away=u.Afloat || !Connected(goal,c.Capital);
            if(away)abroad+=u.Divisions;
            if(u.Theatre!=foe.Tag)continue;
            if(away)
            {
                foreign+=u.Divisions;
                occupied[goal]=occupied.GetValueOrDefault(goal)+u.Divisions;
                if(u.Order=="auto" && !Posted(u,D) && !u.Afloat && !u.Withdrawing(D) &&
                    (Landmass(u.At)==station.Area || own.Any(e=>Connected(u.At,e.From))))local.Add(u);
                continue;
            }
            if(u.Order=="auto" && !Posted(u,D) && !InTransit(u) && !u.Regrouping(D) && u.Org>=.52 && u.Strength>.65 &&
                u.Usable>=.62 && u.RestUntil<=D && !Pinned(u.At) && !InAction(u.Id) &&
                !Map[u.At].Adjacent.Any(i=>c.Hostile(R(i).Control)))free.Add(u);
        }
        if(local.Count>0)Distribute(c,foe,line,local,false);
        if(foreign>0 && local.Any(a=>a.Supply<.37 && a.Org<.35 && !InTransit(a)))return true;
        int quota=Math.Min(allowance-foreign,(int)(c.Divisions*.69)-abroad);
        if(quota<1 || free.Count==0 || c.SeaAccess<.35 || c.Fuel<90 || !Ready("embark/"+c.Tag,16))return true;
        // Avoid committing faster than a landing force can unload and clear
        // the first junction. The movement layer still books each convoy.
        int wave=Math.Min(quota,Math.Clamp((int)(station.Capacity*.28),3,13));
        int dispatched=0;
        var berths=new Reception(this,c);
        var projected=foreign>0?new TrafficEstimate(this,c,[]):null;
        foreach(var u in free.OrderBy(u=>Distance(u.At,home)-UnitWeight(u)*29-(u.Type=="motor"?80:0)))
        {
            if(wave<=0 || u.Divisions>wave+1 || HullsRequired(u)>c.Convoys*.82)continue;
            Edge edge=default;
            double best=double.PositiveInfinity;
            foreach(var candidate in station.Front)
            {
                int post=candidate.From;
                int present=occupied.GetValueOrDefault(post);
                if(present>=9 || Pinned(post))continue;
                double forecast=projected?.Forecast(post,u.Divisions*u.Demand)??.65;
                if(forecast<.36)continue;
                double cost=Distance(post,station.Port)*.68+Distance(candidate.To,foe.Capital)*.26+
                    present*93-R(post).Rail*8-forecast*540;
                if(cost<best){edge=candidate;best=cost;}
            }
            if(edge.From==0)continue;
            var inland=Route(c,station.Port,edge.From,false,false);
            if(inland.Count==0 && edge.From!=station.Port)continue;
            var trip=Route(c,u.At,station.Port);
            if(trip.Count==0 || !HasLift(c,u,trip))continue;
            trip.AddRange(inland);
            if(!berths.Approve(u,trip))continue;
            u.Route=trip;u.Front=u.Post=edge.From;u.Duty="expedition";u.Until=D+220;
            projected?.Add(edge.From,u);
            dispatched+=u.Divisions;wave-=u.Divisions;
            occupied[edge.From]=occupied.GetValueOrDefault(edge.From)+u.Divisions;
        }
        if(dispatched>0)
        {
            S.Timers["embark/"+c.Tag]=D;
            if(c.Tag==S.Player || station.Partner.Tag==S.Player || Mark("overseas/"+c.Tag,140))
                Report("overseas",c.Tag,station.Partner.Tag,station.Port,
                    $"两军共同对抗{foe.Name}。先遣部队将在港口转乘铁路或沿公路前进。",dispatched.ToString());
        }
        return true;
    }
}
