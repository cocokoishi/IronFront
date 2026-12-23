using static IronFront.Core.Catalog;
namespace IronFront.Core;

public readonly record struct Delivery(string Route,double Efficiency);

// A national frontier may have several ordinary rail crossings. The best
// crossing is the dispatch point shown on the map, the approaches share
// capacity in BOTH directions. A port has the same station at both ends.
internal readonly record struct FreightStop(int From,int To,double Capacity)
{
    internal (int,int) Key=>From<To?(From,To):(To,From);
    internal FreightStop Reverse()=>new(To,From,Capacity);
}

internal sealed record FreightPath(string Name,double Efficiency,double Km,FreightStop[] Stations,int[] Seas)
{
    internal static readonly FreightPath Closed=new("中断",0,0,[],[]);
    internal bool Sea=>Seas.Length>0;
    internal string RelayName { get; init; }="";
    internal int[] RelayTrack { get; init; }=[];
    internal int[] RelayStops { get; init; }=[];
    internal double RoadKm { get; init; }
    internal double RelayCapacity { get; init; }
    internal int BlockedAt { get; init; }
    internal string Failure { get; init; }="通道中断";
    internal double HullsPerLoad=>Sea?Simulation.VoyageCycles(Km-RoadKm)*.58:0;
}

// Compress by connected, controlled land area, not country tag. A coastal
// colony cannot open up a landlocked capital. Each crossing remembers the
// actual railheads in order to price damage and upgrades without rebuilding
// the graph. Occupation changes still rebuild the physical connections.
internal sealed class FreightGraph
{
    public int Revision { get; }
    private sealed class District(Country country,int id)
    {
        internal readonly Country Side=country;
        internal readonly int Id=id;
        internal readonly List<Line> Next=[];
        internal readonly List<int> Ports=[];
        internal District? Via;
        internal FreightStop Gate;
        internal double Cost;
        internal long Visited;
    }
    private sealed class Line(District a,District b)
    {
        internal readonly District A=a,B=b;
        internal readonly List<(int,int)> Crossings=[];
        private int _day=-1,_revision=-1;
        private FreightStop _gate;
        internal FreightStop Quote(Simulation sim,District from,bool refresh)
        {
            if(refresh || _day!=sim.D || _revision!=sim.S.Revision)
            {
                double all=0,best=0;
                int near=0,far=0;
                foreach(var (i,j) in Crossings)
                {
                    var x=sim.R(i);var y=sim.R(j);
                    double rail=Math.Min(x.Rail,y.Rail);
                    double access=(1-.92*Math.Max(x.Damage,y.Damage))*(1-.007*Math.Max(x.Resistance,y.Resistance));
                    double amount=(1.6+2.95*rail)*access/Math.Max(Map[i].Difficulty,Map[j].Difficulty);
                    all+=amount;
                    if(amount>best || amount==best && (i<near || i==near && j<far))
                    {best=amount;near=i;far=j;}
                }
                // Secondary roads help move goods but all still rely on the
                // common trunk leading away from the customs district.
                _gate=new(near,far,Math.Min(best*3.6,best+(all-best)*.41));
                _day=sim.D;_revision=sim.S.Revision;
            }
            return from==A?_gate:_gate.Reverse();
        }
    }
    private readonly Simulation _sim;
    private readonly Dictionary<int,District> _at=[];
    private readonly PriorityQueue<District,(double cost,int tie)> _queue=new();
    private long _visit;

    public FreightGraph(Simulation sim)
    {
        Revision=sim.ControlChanges;_sim=sim;
        foreach(var port in Ports)if(Oceans.Harbor[port.Id]>=0)Locate(port.Id).Ports.Add(port.Id);
        var connections=new Dictionary<(int,int),Line>();
        foreach(var (a,b) in sim.Frontiers())
        {
            var start=Locate(a);var end=Locate(b);
            if(!connections.TryGetValue((start.Id,end.Id),out var line))
            {
                line=new(start,end);connections.Add((start.Id,end.Id),line);
                start.Next.Add(line);end.Next.Add(line);
            }
            line.Crossings.Add((a,b));
        }
    }
    private District Locate(int location)
    {
        int key=_sim.Landmass(location);
        if(!_at.TryGetValue(key,out var district))_at[key]=district=new(_sim.Controller(location),key);
        return district;
    }

    private FreightPath? Land(District start,District end,bool refresh)
    {
        _queue.Clear();_queue.Enqueue(start,(0,start.Id));
        start.Visited=++_visit;start.Cost=0;start.Via=null;
        var from=start.Side;var to=end.Side;
        while(_queue.TryDequeue(out var here,out var key))
        {
            if(key.cost>here.Cost)continue;
            if(here==end)
            {
                var list=new List<FreightStop>();
                for(var cur=end;cur.Via!=null;cur=cur.Via)list.Add(cur.Gate);
                list.Reverse();
                double distance=0;int previous=from.Capital;
                foreach(var gate in list)
                {
                    distance+=Distance(previous,gate.From)+Distance(gate.From,gate.To);
                    previous=gate.To;
                }
                distance+=Distance(previous,to.Capital);
                double efficiency=1-Math.Clamp((distance-1700)/16000,0,.55);
                return new("陆运",efficiency,distance,[..list],[]);
            }
            int origin=here.Via==null?from.Capital:here.Gate.To;
            foreach(var route in here.Next)
            {
                var next=here==route.A?route.B:route.A;
                if(!next.Side.Active || next.Side.Hostile(from.Tag) || next.Side.Hostile(to.Tag))continue;
                if(next.Visited==_visit && next.Cost<=key.cost)continue;
                var link=route.Quote(_sim,here,refresh);
                if(link.Capacity<.01)continue;
                double step=Distance(origin,link.From)+Distance(link.From,link.To)+95+420/Math.Max(1,link.Capacity);
                if(next==end)step+=Distance(link.To,to.Capital);
                double cost=here.Cost+step;
                if(next.Visited==_visit && next.Cost<=cost)continue;
                next.Visited=_visit;next.Via=here;next.Gate=link;next.Cost=cost;
                _queue.Enqueue(next,(cost,next.Id));
            }
        }
        return null;
    }

    internal FreightPath Path(Country from,Country to,bool refresh)
    {
        if(from==to)return new("境内",1,0,[],[]);
        if(from.Hostile(to.Tag) || !from.Active || !to.Active || from.Capital<=0 || to.Capital<=0)
            return FreightPath.Closed;
        var start=Locate(from.Capital);var end=Locate(to.Capital);
        double distance=Distance(from.Capital,to.Capital);
        bool coast=start.Ports.Count>0 && end.Ports.Count>0 && from.Convoys+to.Convoys>.001;
        FreightPath? rail=null;
        if(distance<3800 || !coast)
        {
            rail=Land(start,end,refresh);
            if(rail!=null && (!coast || rail.Km<=1.55*distance+530))return rail;
        }
        if(!coast)return rail??FreightPath.Closed;
        var sea=_sim.CoastalPath(from,to,start.Ports,end.Ports);
        if(sea!=null)return sea;
        return rail??Land(start,end,refresh)??FreightPath.Closed;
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
    internal static double VoyageCycles(double km)=>Math.Max(1,(4+2*km/355)/10);

    // Choose among the home ports on both sides. A blocked strait can force
    // a different rail connection, another port, or a longer sea voyage.
    internal FreightPath? CoastalPath(Country from,Country to,List<int> origins,List<int> targets)
    {
        int mask=ClosedLanes(from)|ClosedLanes(to);
        var chart=Shipping(mask);var open=Shipping(0);
        int first=0,last=0;
        double miles=0,detour=0,best=double.PositiveInfinity;
        double PortSize(int i)
        {
            var dock=R(i);
            return dock.Port*7.7*(1-.9*dock.Damage)*(1-.006*dock.Resistance);
        }
        foreach(int a in origins)
        {
            double load=PortSize(a);
            if(load<=.01)continue;
            double head=Distance(from.Capital,a)+6400/load;
            if(head>best)continue;
            int x=Oceans.Harbor[a];
            foreach(int b in targets)
            {
                int y=Oceans.Harbor[b];
                double travel=chart.Cost[x,y];
                if(!double.IsFinite(travel))continue;
                double unload=PortSize(b);
                if(unload<=.01)continue;
                double extra=Math.Max(0,travel-open.Cost[x,y]);
                double direct=chart.Voyage(a,b,open);
                double score=head+Distance(to.Capital,b)+6400/unload+direct*.38;
                if(score>=best)continue;
                first=a;last=b;best=score;miles=direct;detour=extra;
            }
        }
        if(first==0)return null;
        double safety=Math.Min(from.SeaAccess,to.SeaAccess)/(1+detour/8500);
        var path=chart.Path(Oceans.Harbor[first],Oceans.Harbor[last]);
        return new(detour>1?"绕航":"海运",safety,miles,
            [new(first,first,PortSize(first)),new(last,last,PortSize(last))],path);
    }
    public Delivery Transport(Country from,Country to)
    {
        var lane=Freight.Path(from,to,false);
        return new(lane.Name,lane.Efficiency);
    }
}
