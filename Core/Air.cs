using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    public static double AirCapacity(Country c)
    {
        double decks=c.Has("carrier")?c.Ships*3.1:0;
        return Math.Max(0,c.AirStations*215+decks);
    }

    public static double ReadyPlanes(Country c)
        =>Math.Max(0,Math.Min(c.Aircraft,Math.Min(AirCapacity(c),c.Crews))-(c.Drop?.Planes??0));

    private double Stations(Country c)
    {
        double total=0;
        foreach(int i in Lands(c.Tag))
        {
            var r=R(i);
            if(r.Airfield==0)continue;
            double service=r.Owner==c.Tag?1:Limit(.25+(D-r.LastChange)/100.0);
            total+=r.Airfield*(1-.82*r.Damage)*service;
        }
        return total;
    }

    public static double CrewIntake(Country c)
    {
        double instruction=(.61+.47*c.Training);
        double funding=.018*c.Factories+.063*c.Mills+.034*c.AirStations;
        double demand=Limit((AirCapacity(c)*1.35-c.Crews)/Math.Max(60,funding*90));
        return demand*funding*instruction*(.56+.44*FuelReadiness(c));
    }

    private void PrepareAir(Country c)
    {
        RecoverWings(c);
        if(c.Crews<0)c.Crews=c.Def.Air;
        c.Crews+=CrewIntake(c);
    }

    private void AirLoss(Country c,double lost,bool home)
    {
        lost=Math.Clamp(lost,0,c.Aircraft);
        c.Aircraft-=lost;
        if(c.Ledger.Recording)c.Ledger.Combat+=new EquipmentLot(Planes:lost);
        // Recovering trained crews is easier over friendly territory.
        c.Crews=Math.Max(0,c.Crews-lost*(home?.24:.54));
        c.AirLosses+=lost;
    }
}
