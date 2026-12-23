using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    // Only completed expeditions qualify. An active local frontier
    // takes priority over repatriation.
    private void ReviewOverseasRelief()
    {
        ReviewThreatenedCoasts();
        var districts=new Dictionary<Country,HashSet<int>>();
        foreach(var war in S.Wars)
        {
            if(war.Active || war.Winner=="" || !war.Involves(war.Winner))continue;
            var side=C(war.Winner);var former=C(war.Other(war.Winner));
            if(!side.Active || !AI(side) || side==Player || !former.Occupied || !former.Defeated)continue;
            int seat=former.OriginalCapital;
            if(seat==0 || Controller(seat)!=side || R(seat).Owner!=former.Tag ||
                Connected(side.Capital,seat))continue;
            if(!districts.TryGetValue(side,out var set))districts.Add(side,set=[]);
            set.Add(Landmass(seat));
        }
        foreach(var (side,regions) in districts)
        {
            double available=side.Convoys-MilitaryConvoys(side);
            double fuel=side.Fuel-side.Consumption*3;
            foreach(var booked in TroopPassages(side))
            {
                if(booked.AtSea)continue;
                available-=booked.Ships;fuel-=booked.Fuel;
            }
            foreach(int zone in regions)
                ReviewOccupiedDistrict(side,zone,ref available,ref fuel);
        }
    }

    private bool Recallable(Country side,Army u)=>u.Order=="auto" && u.FieldPlan==0 && u.Host=="" &&
        u.Theatre=="" && !u.Executing && !InTransit(u) && !Posted(u,D) && !u.Regrouping(D) &&
        u.RestUntil<=D && u.BeachLift==0 && !InAction(u.Id) && !Pinned(u.At) &&
        !Map[u.At].Adjacent.Any(i=>side.Hostile(R(i).Control));

    private bool Stationed(Army u,int at)=>u.At==at && !InTransit(u) && !u.Regrouping(D) &&
        u.Order is "auto" or "hold" && u.Org>.24 && u.Strength>.4 && u.Usable>.33 && !InAction(u.Id);

    private bool ReliefDepartureSafe(Country side,Army unit)
    {
        // Check actual guard positions and local threats on sailing day.
        int seat=unit.Post;
        if(seat<=0 || Controller(seat)!=side ||
            side.Rivals.Any(t=>Border(side,C(t)).Any(e=>Connected(e.From,seat))))return false;
        if(!side.Armies.Any(u=>u!=unit && Stationed(u,seat)))return false;
        return Controller(unit.At)!=side || side.Armies.Any(u=>u!=unit && Stationed(u,unit.At));
    }

    private void ReviewOccupiedDistrict(Country side,int zone,ref double lift,ref double fuel)
    {
        var units=side.Armies.Where(u=>!u.Afloat && !u.Withdrawing(D) && Connected(u.At,zone) &&
            Connected(u.Route.LastOrDefault(u.At),zone)).ToArray();
        int strength=units.Sum(u=>u.Divisions);
        if(strength<=4 || !units.Any(u=>Recallable(side,u)) ||
            side.Priority!=0 && (Connected(side.Priority,zone) ||
                Map[side.Priority].Adjacent.Any(i=>Connected(i,zone))))return;

        int risks=0;
        foreach(var other in Active)
        {
            if(other==side || Allies(side,other) || !Border(side,other).Any(e=>Connected(e.From,zone)))continue;
            if(side.Hostile(other.Tag) || side.Aim==other.Tag && side.Pressure>=.28)return;
            bool aligned=other.Rivals.Any(t=>Allies(side,C(t)));
            if(aligned || other.Def.GreatPower && other.Opinion(side.Tag)<0 || other.Opinion(side.Tag)<-30)risks++;
        }
        var ports=Harbors(side).Where(i=>R(i).Port>0 && Connected(i,zone))
            .OrderByDescending(i=>R(i).Port).ThenBy(i=>i).Take(3).ToArray();
        var seats=S.Countries.Values.Where(c=>c.Defeated && c.Occupied && Connected(c.OriginalCapital,zone))
            .Select(c=>c.OriginalCapital).ToArray();
        if(seats.Length==0)return;
        var posts=ports.Concat(seats).Distinct().ToArray();
        int instability=Lands(side.Tag).Count(i=>Connected(i,zone) && R(i).Resistance>28);
        int guard=2+ports.Length+posts.Length+Math.Min(6,risks*2)+Math.Min(4,instability/8);
        int release=Math.Min(12,strength-guard);
        if(release<=0)return;

        var free=units.Where(u=>Recallable(side,u)).ToList();
        bool guarded=true;
        foreach(int post in posts)
        {
            if(Pinned(post))return;
            var keeper=units.Where(u=>u.Route.LastOrDefault(u.At)==post && u.Strength>.40 &&
                u.Org>.24 && u.Order is "auto" or "hold").OrderByDescending(u=>Stationed(u,post)).ThenBy(free.Contains).FirstOrDefault();
            if(keeper!=null)
            {
                free.Remove(keeper);
                if(!Stationed(keeper,post))guarded=false;
                continue;
            }
            var reserve=free.Where(u=>u.Strength>.50 && u.Org>.3).MinBy(u=>Distance(u.At,post)+
                (Mobile(u)?240:0)-u.Org*85);
            if(reserve==null || !PostUnit(side,reserve,"",post,"guard",42))return;
            free.Remove(reserve);guarded=false;
        }

        // The route finder checks bases, military access and sea gates.
        // A foreign transit city need not be part of our own landmass.
        var paths=new Dictionary<int,List<int>>();
        foreach(var unit in free.OrderByDescending(Mobile).ThenByDescending(u=>u.Org).ThenBy(u=>u.Id))
        {
            if(unit.Divisions>release || unit.Org<.19 || unit.Strength<.30)continue;
            if(!paths.TryGetValue(unit.At,out var path))
                paths[unit.At]=path=Route(side,unit.At,side.Capital);
            if(path.Count==0)continue;
            double due=0;
            int ships=0,last=unit.At;
            bool open=true;
            foreach(int next in path)
            {
                if(!Friendly(side,next) || Pinned(next)){open=false;break;}
                if(!Map[last].Adjacent.Contains(next))
                {
                    var leg=InspectPassage(side,unit,last,next);
                    if(leg.Route.Length==0 || leg.Danger>.48 || side.SeaAccess<.36){open=false;break;}
                    ships=Math.Max(ships,leg.Ships);
                    due+=leg.Fuel;
                }
                last=next;
            }
            if(!open || ships>0 && (ships>lift || due>fuel))continue;
            if(ships==0 && !guarded)continue;
            ResetOrder(unit);
            unit.Route=[..path];
            if(ships>0)
            {
                unit.Duty="returning";
                unit.Post=seats[0];
            }
            lift-=ships;fuel-=due;release-=unit.Divisions;
            if(release==0)break;
        }
    }
}
