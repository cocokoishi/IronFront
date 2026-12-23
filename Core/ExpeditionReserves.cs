using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    private bool HomelandAtStake(Country side,Country opponent)=>
        Harbors(opponent).Any(i=>IsCore(side.Tag,i) && Distance(i,side.OriginalCapital)<1050);

    private bool SeaDispute(Country side,Country opponent)
    {
        if(Contact(side,opponent) || Harbors(opponent).Count==0)return false;
        var claim=Goals.GetValueOrDefault(side.Tag)?.FirstOrDefault(g=>g.Target==opponent.Tag);
        return claim?.Kind is "ore" or "oil" or "protector" or "rival";
    }

    // A second cabinet proposal cannot promise the same landing force
    // and covering fleet while the first expedition still lacks a foothold.
    private Country? OutstandingExpedition(Country side)
    {
        foreach(string tag in side.Rivals)
        {
            var war=Conflict(side.Tag,tag);
            if(war==null)continue;
            var plan=war.Crossing(side.Tag);
            var opponent=C(tag);
            if(plan.Unit!=0 || side.Armies.Any(u=>u.Convoy?.Beach==tag || u.BeachLift>0 && u.Theatre==tag))
                return opponent;
            if(war.A==side.Tag && war.Type=="sea" && war.Occupied<=0 && SeaDispute(side,opponent))
                return opponent;
        }
        return null;
    }

    private int MaritimeReserve(Country side)
    {
        if(!S.InvasionAI || !AI(side) || !side.AtWar || side.SeaMission=="reserve" ||
            side.VictoryLoss>.015 || side.Besieged!=0 || side.Ships<9 || side.Convoys<12 ||
            side.Rivals.Any(t=>Border(side,C(t)).Any(e=>Connected(side.Capital,e.From))))return 0;
        var foe=OutstandingExpedition(side);
        if(foe==null)
            foreach(string tag in side.Rivals)
            {
                var enemy=C(tag);
                if(Conflict(side.Tag,tag)?.Crossing(side.Tag) is not {Unit:0,From:>0,To:>0,Preparation:>0} plan ||
                    Controller(plan.To)!=enemy || !HostileBase(side,enemy,plan.From) ||
                    !CoastalFront(side,enemy,plan.To,SailingKm(side,plan.From,plan.To)))continue;
                foe=enemy;
                break;
            }
        if(foe==null && side.Aim!="" && side.Pressure>=.24 && SeaDispute(side,C(side.Aim)))foe=C(side.Aim);
        if(foe==null || Conflict(side.Tag,foe.Tag)?.Crossing(side.Tag).Unit>0)return 0;
        return Math.Clamp((int)Math.Ceiling(side.Divisions*.045),2,5);
    }

    // Count only troops still present and staying at home. A returning
    // convoy cannot replace a guard before it actually reaches the quay.
    private int HomeExcess(Country side,bool assault)
    {
        int home=0;
        foreach(var u in side.Armies)
            if(!u.Afloat && !u.Withdrawing(D) && u.Duty!="landing" && u.Order!="land" &&
                Connected(side.Capital,u.At) && Connected(side.Capital,u.Route.LastOrDefault(u.At)))
                home+=u.Divisions;
        int guard=Math.Max(2,(int)Math.Ceiling(side.Divisions*(side.VictoryLoss>.02?.52:.29)));
        return Math.Max(0,home-guard-(assault?0:MaritimeReserve(side)));
    }

    private int RearDetachment(Country side,Army u)
    {
        if(Controller(u.At)!=side || Pinned(u.At) ||
            Map[u.At].Adjacent.Any(i=>Pinned(i) || side.Hostile(_holder[i].Tag)))return 0;
        int guards=0;
        foreach(var other in side.Armies)
            if(other!=u && other.At==u.At && StandingGuard(other))guards+=other.Divisions;
        int minimum=Map[u.At].Port || Map[u.At].IsHub?2:1;
        return Math.Max(0,u.Divisions-Math.Max(0,minimum-guards));
    }

    private Army? AssembleLanding(Country side,Country enemy,InvasionLanding plan)
    {
        int home=HomeExcess(side,true);
        int limit=Math.Clamp(2*ChartedPort(plan.To),2,8);
        int minimum=Math.Clamp(ChartedPort(plan.To)/2,1,3);
        var candidates=new List<(Army Army,int Count,double Rank)>();
        foreach(var candidate in side.Armies)
        {
            if(!LandingReserve(side,candidate,enemy.Tag))continue;
            bool domestic=Connected(side.Capital,candidate.At);
            int spare=domestic?home:RearDetachment(side,candidate);
            int count=Math.Min(Math.Min(limit,spare),candidate.Divisions);
            if(count<minimum)continue;
            double value=UnitWeight(candidate)/candidate.Divisions*count*(candidate.Type=="marines"?2:1);
            if(candidate.Theatre==enemy.Tag)value*=1.2;
            if(!domestic)value*=.84;
            candidates.Add((candidate,count,value/(1+Distance(candidate.At,plan.From)/2500)));
        }
        Reception? berths=new(this,side,true);
        foreach(var (source,count,_) in candidates.OrderByDescending(item=>item.Rank))
        {
            // Verify all of the travel and unloading orders before a real
            // detachment is formed. The home guard floor applies equally
            // to direct departures and staging by way of a forward base.
            int seats=count;
            if(!Connected(side.Capital,plan.From) && !Connected(source.At,plan.From))
                seats=Math.Min(seats,berths!.Seats(source,plan.From));
            if(seats<minimum)continue;
            var trial=source;
            if(seats<source.Divisions){trial=source.Draft();trial.Divisions=seats;}
            if(AssaultHulls(trial)>side.Convoys)continue;
            var path=TransferRoute(side,trial,plan.From,ref berths);
            if(source.At!=plan.From && (path.Count==0 || !HasLift(side,trial,path)))continue;
            var unit=seats<source.Divisions?Detach(side,source,seats):source;
            unit.Theatre=enemy.Tag;unit.Route=path;unit.Post=unit.Front=plan.From;
            unit.Duty="landing";unit.Until=D+240;plan.Unit=unit.Id;
            return unit;
        }
        return null;
    }
}
