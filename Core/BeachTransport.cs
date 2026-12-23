using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Army
{
    // Offloading craft remain reserved throughout contact. They cannot be
    // borrowed by another formation or a trader before the landing ends.
    public double BeachLift;
}

public sealed partial class Engagement
{
    public int LandingDeparture;
    public double LandingTonnage,LandingLost;
}

public sealed partial class Simulation
{
    public static int AssaultHulls(Army unit)=>Math.Max(2*unit.Divisions,HullsRequired(unit));
    public int AssaultDays(Country c,int from,int to)
    {
        double km=SailingKm(c,from,to);
        return !double.IsFinite(km)?0:Math.Max(1,(int)Math.Ceiling(km/(Weather(to) is "严寒" or "季风"?295:352)));
    }

    private void SailAssault(Country side,Country opponent,Army unit,int from,int target)
    {
        int ships=AssaultHulls(unit);double km=SailingKm(side,from,target);
        int[] route=SeaRoute(side,Oceans.Harbor[from],Oceans.Harbor[target]);
        if(route.Length==0 || !double.IsFinite(km) || side.Convoys<ships || !side.Hostile(opponent.Tag))return;
        double cost=ShipFuel(ships,km);
        if(side.Fuel<cost)return;
        side.Convoys-=ships;side.Fuel-=cost;
        unit.From=unit.At;unit.To=target;unit.Depart=D;
        unit.Arrive=D+AssaultDays(side,from,target);unit.Route=[target];unit.Dig=0;
        unit.Convoy=new(){Hulls=ships,Zone=route[0],Track=route,Started=D,Beach=opponent.Tag,PaidFuel=cost};
        CargoChanged(side);
        if(side.Tag==S.Player || Mark("sailing/"+side.Tag,40))
            Report("trooplift",side.Tag,opponent.Tag,from,
                $"{unit.Name}从{At(from)}启航，{ships} 艘运输船预计于 {Format(unit.Arrive)} 抵达{At(target)}外海。",unit.Divisions.ToString());
    }

    private bool ApproachOpen(Country side,Army unit,TroopConvoy lift)
    {
        var enemy=Controller(unit.To);
        return lift.Beach==enemy.Tag && side.Hostile(enemy.Tag) && HostileBase(side,enemy,unit.At) &&
            R(unit.At).Port>0 && R(unit.To).Port>0 && Conflict(side.Tag,enemy.Tag)!=null;
    }

    private void UnloadAssault(Country side,Army unit,TroopConvoy lift)
    {
        int from=unit.At,to=unit.To;
        var enemy=Controller(to);var war=Conflict(side.Tag,enemy.Tag);
        // Do not strand a second formation on an occupied assault frontage
        // or turn an armistice into an unopposed seizure of an enemy port.
        if(war==null || Pinned(to) || Pinned(from) || unit.Org<.12 || unit.Strength<.10 ||
            SeaControl(side,from,to).control<.27)
        {
            Divert(side,unit,lift);
            return;
        }
        unit.BeachLift=lift.Hulls-lift.Lost;
        unit.Convoy=null;unit.To=unit.From=unit.Depart=unit.Arrive=0;unit.Route.Clear();
        unit.Theatre=enemy.Tag;
        var e=Begin(war,side,enemy,from,to,unit,true);
        e.LandingDeparture=lift.Started;e.LandingTonnage=lift.Hulls;e.LandingLost=lift.Lost;
        CargoChanged(side);
    }

    private void ReleaseCraft(Country side,Army unit)
    {
        if(unit.BeachLift<=0)return;
        side.Convoys+=unit.BeachLift;unit.BeachLift=0;
        _networks.Remove(side.Tag);
    }

    private void LandingDamage(Engagement battle,Country side,Army lead)
    {
        if(!battle.Landing || lead.BeachLift<=0)return;
        var port=R(battle.To);
        double denial=1-SeaControl(side,battle.From,battle.To).control;
        double coastal=battle.Garrison.Divisions>0?.007+.002*port.Fort:0;
        double lost=lead.BeachLift*Limit(coastal+denial*.038)*(side.Has("landing")?.76:1);
        lead.BeachLift-=lost;battle.LandingLost+=lost;
        LostTransport(side,lost);
    }

    // These vessels have already been deducted from the idle pool at
    // embarkation. Losing them changes the number that can return.
    private static void LostTransport(Country c,double count)
    {
        if(!c.Ledger.Recording || count<=0)return;
        c.Ledger.Combat+=new EquipmentLot(Convoys:count);
        c.Ledger.AfloatLoss+=count;
    }
}
