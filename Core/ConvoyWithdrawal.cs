using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    private bool PauseDelivery(Country side,int coast)
    {
        if(!side.AtWar || side.SeaAccess>.48)return false;
        foreach(int pier in Harbors(side))
            if(Connected(pier,coast) && !Ready("sea-withdrawal/"+side.Tag+"/"+pier,63))return true;
        return false;
    }

    private bool UnsafeReinforcement(Country side,Army unit,PassageReport leg)
    {
        if(!AI(side) || side==Player || unit.Order!="auto" || unit.FieldPlan!=0 ||
            unit.Duty is "landing" or "returning" or "evacuating" || !side.AtWar ||
            !Connected(leg.From,side.Capital) || Connected(leg.To,side.Capital) ||
            side.SeaAccess>.46 || side.Priority==leg.To || side.SeaTarget==leg.To ||
            IsCore(side.Tag,leg.To) && Distance(leg.To,side.OriginalCapital)<1050)return false;
        if(PauseDelivery(side,leg.To))return true;
        return leg.Danger>=.68 && side.SeaAccess<.34 &&
            (side.Fuel<side.Consumption*36 || MilitaryConvoys(side)>side.Convoys*.83);
    }

    // A port under attack still uses the ordinary fighting withdrawal.
    // Here staff can reduce an overextended expedition while the quays
    // remain open. Fire support and manually ordered units stay in place.
    private void ReviewThreatenedCoasts()
    {
        foreach(var side in Active)
        {
            if(!AI(side) || side==Player || !side.AtWar || side.SeaAccess is >.42 or <.18 ||
                side.Convoys<2 || side.Divisions<9 || side.Fuel<1)continue;
            var troops=side.Armies.Where(u=>!u.Afloat && !u.Withdrawing(D) && Controller(u.At)==side &&
                !Connected(side.Capital,u.At) && side.Hostile(u.Theatre)).ToArray();
            if(troops.Length==0)continue;
            // Survivors may assemble at the quay before the next convoy
            // is free. The berth checks the real available hulls again
            // on the day of departure.
            double slack=side.Convoys-MilitaryConvoys(side);
            double hulls=Math.Max(slack,Math.Min(10,side.Convoys*.035));
            double fuel=side.Fuel;
            foreach(var trip in TroopPassages(side))
            {
                if(trip.AtSea)continue;
                hulls-=trip.Ships;fuel-=trip.Fuel;
            }
            foreach(var group in troops.GroupBy(u=>Landmass(u.At)))
            {
                int district=group.Key;
                if(side.Priority!=0 && (Connected(side.Priority,district) ||
                    Map[side.Priority].Adjacent.Any(i=>Connected(i,district))))continue;
                if(!group.Any(u=>Map[u.At].Tag!=side.Tag))continue;
                int strength=group.Sum(u=>u.Divisions);
                if(strength<5)continue;
                int drained=group.Where(u=>u.Org<.32 || u.Stocks<.8 && u.Issued<.53).Sum(u=>u.Divisions);
                var wars=group.Select(u=>u.Theatre).Distinct().Select(tag=>Conflict(side.Tag,tag))
                    .OfType<War>().Where(w=>D-Math.Max(w.LastAdvance,w.LastBattle)<=63).ToArray();
                bool yielding=wars.Any(w=>w.A==side.Tag && w.HighWater>=6 && w.Occupied<w.HighWater*.88);
                if(drained*5<strength && !yielding)continue;
                if(!yielding && (side.SeaAccess>.32 || slack>side.Convoys*.28))continue;
                // A crowded supply route alone is not a reason to strip
                // a quiet front. A starving, weakening garrison cannot wait.
                if(wars.Length==0 && group.Where(u=>u.Issued<.25 && u.Stocks<.25 && u.Strength<.7)
                    .Sum(u=>u.Divisions)*3<strength)continue;
                var ports=Harbors(side).Where(i=>Connected(i,district) && !Pinned(i) && R(i).Port>0 &&
                    Map[i].Adjacent.Count(j=>side.Hostile(R(j).Control))<2).ToArray();
                if(ports.Length==0 || Route(side,ports[0],side.Capital,false,false).Count>0)continue;
                foreach(int pier in ports)S.Timers["sea-withdrawal/"+side.Tag+"/"+pier]=D;
                if(hulls<2 || fuel<1)continue;
                int allowed=Math.Min(6,Math.Min(strength/4,Math.Max(1,drained/3)));
                RecoverExpedition(side,group.ToArray(),ports,allowed,ref hulls,ref fuel);
            }
        }
    }

    private void RecoverExpedition(Country side,Army[] units,int[] exits,int quota,ref double hulls,ref double fuel)
    {
        var homes=Harbors(side).Where(i=>Connected(side.Capital,i) && !Pinned(i) && R(i).Port>0 &&
            !Map[i].Adjacent.Any(j=>side.Hostile(R(j).Control))).ToArray();
        if(homes.Length==0)return;
        var paths=new Dictionary<int,(int To,double Price)>();
        foreach(int quay in exits)
        {
            int destination=0;double best=double.PositiveInfinity;
            foreach(int port in homes)
            {
                var trip=InspectPassage(side,units[0],quay,port);
                if(trip.Route.Length==0 || trip.Danger>.82 || trip.Days>40)continue;
                double price=trip.Days+trip.Danger*28;
                if(price>=best)continue;
                destination=port;best=price;
            }
            if(destination!=0)paths[quay]=(destination,best);
        }
        if(paths.Count==0)return;
        var strength=units.Where(u=>!InTransit(u) && !InAction(u.Id) && u.Org>.22 &&
            u.Strength>.3).GroupBy(u=>u.At).ToDictionary(g=>g.Key,g=>g.Sum(u=>u.Divisions));
        var available=units.Where(u=>u.Order=="auto" && u.FieldPlan==0 && u.Host=="" &&
            !u.Executing && u.RestUntil<=D && u.BeachLift==0 && !InTransit(u) && !Posted(u,D) && !Pinned(u.At) &&
            !InAction(u.Id) && u.Strength>.28 && u.Org>.22 && strength.ContainsKey(u.At))
            .OrderByDescending(Mobile).ThenBy(u=>exits.Min(p=>Distance(u.At,p))).ThenBy(u=>u.Id);
        foreach(var group in available)
        {
            int start=group.At;
            bool line=Map[start].Adjacent.Any(i=>side.Hostile(R(i).Control));
            int guard=line && Map[start].Port?2:line || Map[start].Port || ValuablePost(start)?1:0;
            int spare=Math.Min(group.Divisions,strength[start]-guard);
            int take=Math.Min(spare,quota);
            if(take<=0)continue;
            var draft=group.Draft();draft.Divisions=take;
            while(draft.Divisions>0 && HullsRequired(draft)>hulls)draft.Divisions--;
            if(draft.Divisions<=0)continue;
            int ships=HullsRequired(draft);
            List<int>? route=null;
            double payment=0,price=double.PositiveInfinity;
            int post=0;
            foreach(var (from,way) in paths)
            {
                if(Distance(start,from)>580)continue;
                double cost=ShipFuel(ships,SailingKm(side,from,way.To));
                if(cost>fuel)continue;
                var road=Route(side,start,from,false,false);
                if(road.Count==0 && from!=start || road.Any(Pinned))continue;
                int days=0,last=start;
                foreach(int next in road){days+=LegDays(side,group,last,next);last=next;}
                if(days>33 || days+way.Price>=price)continue;
                price=days+way.Price;payment=cost;post=way.To;
                route=road;route.Add(post);
            }
            if(route==null)continue;
            var column=draft.Divisions<group.Divisions?Detach(side,group,draft.Divisions):group;
            column.Route=route;column.Post=column.Front=post;column.Duty="evacuating";
            column.Until=D+(int)Math.Ceiling(price)+24;
            strength[start]-=column.Divisions;
            quota-=column.Divisions;hulls-=ships;fuel-=payment;
            if(quota<=0 || hulls<2 || fuel<1)break;
        }
    }
}
