using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    // Shipping orders for a day are divided between the actual formations on
    // each connected shore. An ally across a sea doesn't open up a national
    // warehouse inland. Its harbour still needs shipping from our home coast.
    private sealed class BerthRoster
    {
        public readonly Dictionary<int,double> Demand=[];
        public double Total;
    }
    private readonly Dictionary<int,BerthRoster> _berths=[];
    private readonly HashSet<int>?[] _foreignQuays=new HashSet<int>?[Nations.Count];
    private int _berthDay=-1;

    private void ScheduleBerths()
    {
        _berthDay=D;
        _berths.Clear();
        foreach(var assigned in _foreignQuays)assigned?.Clear();
        foreach(var side in S.Countries.Values)
        {
            if(!side.Active || side.Convoys<1 && !side.Armies.Any(a=>a.Afloat))continue;
            // Treaty ports can be assessed for embarkation before the first
            // formation departs. BerthShare still accounts for actual use.
            foreach(var treaty in S.Agreements)
                if(treaty.Kind=="base" && treaty.A==side.Tag && C(treaty.B).Active)
                {
                    var ports=_foreignQuays[side.Index]??=[];
                    foreach(int pier in Harbors(C(treaty.B)))if(InGrant(treaty,pier))ports.Add(Landmass(pier));
                }
            foreach(var unit in side.Armies)
            {
                if(unit.Retreat!=null)continue;
                int site=unit.Afloat?unit.To:unit.At;
                int goal=unit.Route.LastOrDefault(site);
                if(Controller(goal)!=side && (Allies(side,Controller(goal)) || HasStation(side,Controller(goal),goal)) &&
                    Connected(side.Capital,site))site=goal;
                var host=Controller(site);
                if((!Allies(side,host) && !HasStation(side,host,site)) || Connected(side.Capital,site))continue;
                int area=Landmass(site);
                if(host!=side)
                {
                    var quays=_foreignQuays[side.Index]??=[];
                    quays.Add(area);
                }
                if(!_berths.TryGetValue(area,out var berth))_berths.Add(area,berth=new());
                double freight=unit.Divisions*unit.Demand;
                berth.Demand[side.Index]=berth.Demand.GetValueOrDefault(side.Index)+freight;
                berth.Total+=freight;
            }
        }
    }

    private double BerthShare(Country c,int port)
    {
        if(_berthDay!=D)ScheduleBerths();
        bool home=_holder[port]==c;
        if(!_berths.TryGetValue(Landmass(port),out var roster))return home?1:.5;
        double quota=roster.Demand.GetValueOrDefault(c.Index);
        if(quota<=0)return home?1/(1+roster.Total):0;
        return quota/Math.Max(.001,roster.Total);
    }

    private IEnumerable<int> PartnerHarbours(Country side)
    {
        if(_berthDay!=D)ScheduleBerths();
        if(_foreignQuays[side.Index] is not {Count:>0} places)yield break;
        foreach(int region in places)
        {
            var owner=_holder[region];
            if(!owner.Active || owner==side || !Allies(owner,side) && !HasStation(side,owner))continue;
            foreach(int pier in Harbors(owner))
                if(R(pier).Port>0 && Connected(region,pier) &&
                    (Allies(side,owner) || HasStation(side,owner,pier)))yield return pier;
        }
    }

    private int HomeTerminal(Country c)
    {
        int best=0;double cost=double.PositiveInfinity;
        foreach(int dock in Harbors(c))
        {
            if(!Connected(c.Capital,dock) || R(dock).Port<=0 || Pinned(dock))continue;
            double distance=Distance(dock,c.Capital)-R(dock).Port*24;
            if(distance<cost){best=dock;cost=distance;}
        }
        return best;
    }

    private double BerthDistance(Country c,int terminal,int id)=>BerthDistance(c,terminal,id,out _);

    private double BerthDistance(Country c,int terminal,int id,out double cycles)
    {
        cycles=0;
        if(terminal==0 || c.SeaAccess<=.12 || c.Convoys<2 || R(id).Port<=0)return double.PositiveInfinity;
        double km=SailingKm(c,terminal,id);
        if(!double.IsFinite(km))return km;
        var host=Controller(id);
        var region=R(id);
        double access=Math.Min(c.SeaAccess,host.SeaAccess);
        // A ship must come back before it can load again. Each nominal
        // cargo slot covers ten ship-days including four days alongside.
        // Charge the crossing to the hull pool. Only transfer delays and
        // a smaller sea loss enter the subsequent inland delivery curve.
        cycles=VoyageCycles(km);
        double handling=80+km*.011+215*(1-access)+210*region.Damage;
        if(host!=c)handling+=73;
        if(region.Owner!=host.Tag)
        {
            double delay=c.Doctrine=="制海" || c.Has("landing")?340:450;
            handling+=Math.Max(0,delay-(D-region.LastChange)*3.5);
        }
        return handling;
    }
}
