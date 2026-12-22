using static IronFront.Core.Catalog;
namespace IronFront.Core;

public readonly record struct Delivery(string Route,double Efficiency);

// Compress contiguous territory once per map revision. A neutral country may
// carry freight for either side, but a belligerent cannot route supplies through
// its enemy. A coastal colony does not connect a landlocked capital to the sea.
internal sealed class FreightGraph
{
    public int Revision { get; }
    private sealed class District(Country country)
    {
        public readonly Country Side=country;
        public readonly List<District> Next=[];
        public bool Port;
        public long Visited;
    }
    private readonly Simulation _sim;
    private readonly Dictionary<int,District> _at=[];
    private readonly Queue<District> _queue=new();
    private long _visit;

    public FreightGraph(Simulation sim)
    {
        Revision=sim.ControlChanges;_sim=sim;
        foreach(var port in Ports)Locate(port.Id).Port=true;
        foreach(var (a,b) in sim.Frontiers())
        {
            var start=Locate(a);
            var end=Locate(b);
            if(start.Next.Contains(end))continue;
            start.Next.Add(end);end.Next.Add(start);
        }
    }
    private District Locate(int location)
    {
        int key=_sim.Landmass(location);
        if(!_at.TryGetValue(key,out var district))_at[key]=district=new(_sim.Controller(location));
        return district;
    }

    public Delivery Assess(Country from,Country to)
    {
        if(from==to)return new Delivery("境内",1);
        if(from.Hostile(to.Tag) || !from.Active || !to.Active || from.Capital<=0 || to.Capital<=0)
            return new Delivery("中断",0);
        var start=Locate(from.Capital);
        var end=Locate(to.Capital);
        double distance=Distance(from.Capital,to.Capital);
        bool canShip=start.Port && end.Port;
        if(distance<3800 || !canShip)
        {
            _queue.Clear();_queue.Enqueue(start);
            start.Visited=++_visit;
            while(_queue.TryDequeue(out var here))
            {
                foreach(var next in here.Next)
                {
                    if(next.Visited==_visit || next.Side.Hostile(from.Tag) || next.Side.Hostile(to.Tag))continue;
                    if(next==end)
                    {
                        double delivery=1-Math.Clamp((distance-1500)/14000,0,.5);
                        return new Delivery("陆运",delivery);
                    }
                    next.Visited=_visit;_queue.Enqueue(next);
                }
            }
        }
        if(!canShip)return new Delivery("中断",0);
        double safety=Math.Min(from.SeaAccess,to.SeaAccess);
        safety*=Math.Min(1,(from.Convoys+to.Convoys)/(15+distance*.002));
        if(to.Has("contacts"))safety=Math.Min(1,safety*1.08);
        return new Delivery("海运",safety);
    }
}

public sealed partial class Simulation
{
    private FreightGraph? _freight;
    private FreightGraph Freight
    {
        get
        {
            if(_freight==null || _freight.Revision!=ControlChanges)_freight=new(this);
            return _freight;
        }
    }
    private int HomePort(Country c)
    {
        int capital=c.Capital;
        if(capital>0 && Oceans.Harbor[capital]>=0)return capital;
        return Harbors(c).Where(i=>Connected(capital,i))
            .MinByOrDefault(i=>Distance(capital,i)-5*R(i).Port);
    }

    public Delivery Transport(Country from,Country to)
    {
        var lane=Freight.Assess(from,to);
        if(lane.Route!="海运")return lane;
        int mask=ClosedLanes(from)|ClosedLanes(to);
        if(mask==0)return lane;
        int a=Oceans.Harbor[HomePort(from)],b=Oceans.Harbor[HomePort(to)];
        if(a<0 || b<0)return new Delivery("中断",0);
        double detour=Shipping(mask).Cost[a,b]-Shipping(0).Cost[a,b];
        if(!double.IsFinite(detour))return new Delivery("中断",0);
        return detour>1?new Delivery("绕航",lane.Efficiency/(1+detour/8500)):lane;
    }
}
