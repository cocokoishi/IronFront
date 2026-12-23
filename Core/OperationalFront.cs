using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    // The war ledger measures both armies exactly for the observer.
    // A commander knows his own return and has only a bounded estimate of
    // the enemy in this sector. National strength alone tells us neither
    // the whereabouts nor the readiness of their unobserved reserves.
    private double Opposition(Country observer,Country foe,List<Edge> edges)
    {
        if(edges.Count==0)return 1;
        var line=edges.Select(e=>e.To).ToHashSet();
        var behind=new HashSet<int>();
        foreach(int at in line)
            foreach(int j in Map[at].Adjacent)
                if(!line.Contains(j) && Controller(j)==foe)behind.Add(j);
        double local=0;
        int identified=0;
        void Count(Country army)
        {
            foreach(var u in army.Armies)
            {
                if(u.Afloat || u.Retreat!=null || !line.Contains(u.At) && !behind.Contains(u.At))continue;
                if(army!=foe && !SharesDefence(army,foe,observer,u.At) || !InSight(observer,army,u.At))continue;
                if(army==foe)identified+=u.Divisions;
                double type=u.Type switch{"militia"=>.68,"armor"=>1.24,"motor"=>1.10,_=>1};
                local+=u.Divisions*type;
            }
        }
        Count(foe);
        foreach(string tag in observer.Rivals)
            if(tag!=foe.Tag && SharesDefence(C(tag),foe,observer))Count(C(tag));
        double possible=Math.Max(0,StaffEstimate(observer,foe).Divisions.Estimate-identified);
        double reserve=Math.Min(possible,2+line.Count*1.15)*.61;
        return Math.Max(.52,local+reserve);
    }

    // Count a post only while a column can actually stay there. Transiting
    // troops are visible on the map but will not hold the road behind a push.
    private bool StandingGuard(Army u)=>!InTransit(u) && !u.Regrouping(D) && u.Order!="attack" &&
        u.Strength>.25 && u.Org>.23 && u.Usable>.33 && u.Supply>.26 && !InAction(u.Id);

    private static bool Mobile(Army u)=>u.Type is "armor" or "motor";

    private static bool Sustained(Army u)=>u.Issued>=.38 || u.Stocks>=1.7;

    private static bool FreshColumn(Army u)=>u.Strength>=.49 && u.Usable>=.52 &&
        u.Org>=.49 && u.Supply>=.48 && u.FireDays>=.9 && Sustained(u);

    // Supplies, an exit, and covering fire are separate questions. A field
    // may have three friendly neighbours but only a single usable road back.
    private readonly record struct Prospect(int Open,int Roads,int Covered,int Relief,int Sealed,int Shields,bool Rear,bool OnAxis);

    private Prospect InspectAdvance(Country side,Country foe,Edge edge,Army group,Offensive plan,
        ILookup<int,Army> posts,Dictionary<int,double> guards)
    {
        int open=0,roads=0,covered=0,relief=0,sealedOff=0,shields=0;
        foreach(int n in Map[edge.To].Adjacent)
        {
            var host=Controller(n);
            if(side.Hostile(host.Tag))
            {
                open++;
                // Only troops identified at the contact line are considered.
                // Closing their last exit can be worth crossing open ground.
                if(host==foe && guards.ContainsKey(n))
                {
                    int exits=0;
                    foreach(int j in Map[n].Adjacent)
                        if(j!=edge.To && HostileBase(foe,side,j) && ++exits>1)break;
                    if(exits<=1)sealedOff+=2-exits;
                }
                continue;
            }
            if(!HostileBase(side,foe,n))continue;
            if(!double.IsFinite(TransitKm(side,n)))
            {
                if(host==side)
                    foreach(var u in side.Armies)
                        if(u.At==n && !u.Afloat && u.Retreat==null)relief+=u.Divisions;
                continue;
            }
            if(Pinned(n))continue;
            roads++;
            if(n!=edge.From && posts.Contains(n))
            {
                covered++;
                // Taking this field protects the shoulder of a neighbouring
                // occupied position. No report of enemy strength is required.
                if(Map[n].Adjacent.Count(i=>side.Hostile(Controller(i).Tag))>=3)shields++;
            }
        }
        bool rear=posts[edge.From].Any(u=>u!=group);
        bool onAxis=plan.Active && (plan.Path.FirstOrDefault()==edge.To || edge.To==plan.Goal);
        return new(open,roads,covered,relief,sealedOff,shields,rear,onAxis);
    }

    // A short step that secures an existing lodgement or closes an enemy
    // route is useful even if it makes little progress towards the capital.
    private bool Supportable(Country side,Edge edge,Army group,Prospect p,
        bool liberation,bool counter,int goal,bool lost,Offensive plan,out double value)
    {
        int exposed=Map[edge.From].Adjacent.Count(i=>i!=edge.To && side.Hostile(Controller(i).Tag));
        bool objective=goal==edge.To || edge.To==side.Capital;
        bool urgent=p.Relief>0 || p.Sealed>=2 || objective || liberation && ValuablePost(edge.To);
        bool supported=p.Rear || p.Covered>0;
        bool thrust=FreshColumn(group) && group.Org>=.61 && group.Supply>=.61 &&
            (Mobile(group) && FuelReadiness(side,12)>=.55 || p.OnAxis || p.Roads>=3);
        bool salient=p.Open>=4 || p.Roads<=1 && p.Open>=3;
        value=Math.Min(38,p.Relief*5)+Math.Min(26,p.Sealed*9)+Math.Min(3,p.Covered)*2.4+
            Math.Min(3,p.Roads)*1.8+Math.Clamp(3-p.Open,-3,3)*2.2+(p.Rear?2:0);
        if(p.Roads==0 && p.Relief==0)return false;
        if(exposed>0 && !p.Rear)
        {
            if(ValuablePost(edge.From) && !(objective && p.Roads>=3))return false;
            if(exposed>=2 && p.Roads<2 && !urgent)return false;
            value-=Math.Min(10,exposed*2.4);
        }
        if(!urgent)
        {
            // Keep an assembly area from exhausting its only ready column
            // on side actions while the second echelon is still arriving.
            if(plan.Active && !plan.Advancing && !liberation && !p.OnAxis &&
                (edge.From==plan.Staging || Map[plan.Staging].Adjacent.Contains(edge.From)) && !p.Rear)
                return false;
            // We have already taken this ground and lost it again. Re-open
            // a stronger approach first, or commit real flank protection.
            if(lost)
            {
                if(p.Open>=3 && (!p.Rear || p.Covered==0) || !FreshColumn(group))return false;
                value-=11;
            }
            // A stalled march at the end of a single road is particularly
            // hard to reinforce. Wait for an adjacent column to move up.
            if(salient && (!thrust || !supported && p.Roads<3) &&
                !(counter && liberation && !lost && CoveredCounter(side,edge,group,p)))return false;
            if(!supported && p.Open>=3 && !FreshColumn(group))return false;
            if(!Sustained(group) && (p.Open>=2 || !liberation))return false;
            if(group.Org<(counter?.52:salient?.58:.38) || group.Strength<.29 || group.Usable<.35)return false;
        }
        // Favor gains which widen a salient. An exposed single column
        // needs another route back or a genuine operational reason to risk it.
        if(p.Open>=3 && !urgent && !p.OnAxis && !p.Rear && p.Covered<2 && p.Shields==0)value-=7;
        value+=Math.Min(2,p.Shields)*8;
        if(salient)value-=urgent?4:8;
        if(p.Open<=2 && p.Roads>=2)value+=4;
        if(thrust && p.OnAxis)value+=8;
        return true;
    }
}
