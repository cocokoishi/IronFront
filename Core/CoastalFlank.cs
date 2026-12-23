using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    // An existing army has to be tying down the same land front. A remote
    // colony, or units still at sea, cannot support a mainland operation.
    private bool CoastalFront(Country side,Country enemy,int port=0,double km=0)
    {
        if(km>Math.Min(1900,AmphibiousRange(side)) || side.VictoryLoss>.09 ||
            side.SeaAccess<.46 || side.Fatigue>52 || side.Fuel<Math.Max(60,side.Consumption*16))return false;
        int needed=Math.Clamp(side.Divisions/10,4,10);
        double range=Math.Min(1200,SupplyReach(side)*1.2);
        foreach(var u in side.Armies)
        {
            if(u.Theatre!=enemy.Tag || InTransit(u) || u.Regrouping(D) || u.Org<.3 ||
                u.Strength<.45 || u.Supply<.41 || u.FireDays<.8 || !HostileBase(side,enemy,u.At) ||
                port!=0 && Distance(u.At,port)>range)continue;
            if(!Map[u.At].Adjacent.Any(i=>Controller(i)==enemy && (port==0 || Connected(port,i))))continue;
            needed-=u.Divisions;
            if(needed<=0)return true;
        }
        return false;
    }

    // The scale of one shore detachment is bounded by the same harbour
    // and formation limits as AssembleLanding. Fleet, landing craft and air
    // readiness still control how fast this work can actually be done.
    private static double FlankWork(int target,double km)=>
        30+3.5*Math.Clamp(2*ChartedPort(target),2,8)+km/95;
}
