using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    // Attrition is assessed on a completed land leg. Split long legs into
    // equal pieces under the same conditions and the retained share stays
    // identical. No charge for idle formations, a changed order or sea lift.
    public GearLoss MarchAttrition(Country side,Army unit,int from,int to,string kind="march",GearLoss incurred=default)
    {
        if(from<=0 || to<=0 || from>=Map.Length || to>=Map.Length ||
            kind is not ("march" or "retreat" or "advance") || !Map[from].Adjacent.Contains(to))
            return default;
        double road=Distance(from,to)/100d*Map[to].Difficulty;
        var end=R(to);var start=R(from);
        double access=1.13-.047*Math.Min(start.Rail,end.Rail);
        double damage=.5*(start.Damage+end.Damage);
        double weather=1+1.7*(1-WeatherFactor(side,to));
        double parts=1+.67*(1-Limit(unit.Issued))+.24*(1-Limit(unit.Supply));
        double pressure=kind=="retreat"?1.35:kind=="advance"?1.22:1;
        double stress=road*access*(1+damage*.82)*weather*parts*pressure;
        double shop=side.Has("repair")?.65:1;
        double batch=side.Has("tooling")?.84:1;
        double exposure=1-.19*unit.Experience;
        var spec=unit.Needs;
        int n=unit.Divisions;
        double Cost(double stock,double removed,double rate)=>Math.Max(0,n*stock-removed)*(1-Math.Exp(-stress*rate*exposure));
        return new(Cost(spec.Guns*unit.Rifles,incurred.Guns,.00058*batch),
            Cost(spec.Tanks*unit.ArmorFleet,incurred.Tanks,.0092*shop),
            Cost(spec.Trucks*unit.MotorPool,incurred.Trucks,.0048*shop));
    }

    private void MarchWear(Country side,Army unit,int from,int to,string kind)
    {
        if(!side.Ledger.Recording)return;
        var loss=MarchAttrition(side,unit,from,to,kind);
        var spec=unit.Needs;
        if(loss.Guns>0)unit.Rifles=Limit(unit.Rifles-loss.Guns/(unit.Divisions*spec.Guns));
        if(loss.Tanks>0)unit.ArmorFleet=Limit(unit.ArmorFleet-loss.Tanks/(unit.Divisions*spec.Tanks));
        if(loss.Trucks>0)unit.MotorPool=Limit(unit.MotorPool-loss.Trucks/(unit.Divisions*spec.Trucks));
        side.Ledger.Wear+=EquipmentLot.For(loss);
    }

    // Retire damaged airframes that survived a real sortie but cannot
    // economically return to service. Ground crews recover the aircrew.
    // Posting at day's end keeps the same air allocation across all battles.
    private void LogFlightHours(Country side,double returned,int from,int to)
    {
        if(returned<=0 || !side.Ledger.Recording)return;
        double distance=from>0 && to>0?Distance(from,to):0;
        double weather=to>0?2-FlyingWeather(Weather(to)):1;
        double airfield=from>0?1+R(from).Damage*.72:1;
        double stress=returned*(.65+Math.Min(2,distance/500))*weather*airfield;
        side.Ledger.FlightWear+=stress*.00089*(side.Has("tooling")?.75:1);
    }

    private static void ServiceAircraft(Country side)
    {
        double wear=Math.Min(side.Ledger.FlightWear,side.Aircraft);
        if(wear<=0)return;
        side.Aircraft-=wear;
        side.Ledger.Wear+=new EquipmentLot(Planes:wear);
    }
}
