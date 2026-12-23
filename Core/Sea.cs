using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    public double FleetPower(Country c) => c.Ships*(.48+.52*FuelReadiness(c,8))*(c.Has("carrier")?1.19:1)
        *(c.Has("operations")?1.1:1)*(c.Has("radar")?1.08:1)*(c.Has("sonar")?1.08:1)
        *(c.SeaMission switch {"supremacy"=>1.22,"reserve"=>.19,"raid"=>.78,_=>1});
    private double FleetScreen(Country c,Country enemy)
    {
        double allied=Active.Where(t=>t!=c && Allies(c,t) && t.Hostile(enemy.Tag)).Sum(FleetPower);
        return FleetPower(c)+Math.Min(allied*.32,Math.Max(6,c.Ships*.6));
    }
    private void AirAndSea(List<Theatre> fronts)
    {
        if(D%12!=0)return;
        DeployFleets();
        S.SeaBattles.RemoveAll(b=>D-b.Day>90);
        foreach(var c in Active)WarImports(c);
        foreach(var t in fronts)
        {
            var w=t.War;
            var a=C(w.A);var b=C(w.B);
            double x=FleetScreen(a,b),y=FleetScreen(b,a);
            if(x+y>5 && (a.Ships>3 || b.Ships>3))
            {
                int zone=ContestedZone(a,b);
                if(zone>=0)
                {
                    if(a.Ships>3 && b.Ships>3 && Roll()<.23 && a.SeaMission!="reserve" && b.SeaMission!="reserve")
                        SeaBattle(a,b,w,zone,x,y);
                }
            }
        }
        AirOperations();
    }

    public static double AmphibiousRange(Country side)
    {
        double endurance=380+side.Ships*19+Math.Min(900,side.Convoys*3);
        double maximum=side.Doctrine=="制海"?3400:2200;
        if(side.Has("landing"))maximum+=520;
        if(side.Has("carrier"))maximum+=710;
        return Math.Min(endurance,maximum);
    }

}
