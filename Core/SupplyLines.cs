using static IronFront.Core.Catalog;
namespace IronFront.Core;

// Quantities are the daily cargo of a full infantry division. The rail
// graph is a shortest-path forest. A shipment consumes unloading capacity
// at the root and handling capacity once at each field on its last leg.
public sealed partial class Simulation
{
    private const ushort BySea=ushort.MaxValue;
    private sealed class SupplyTree
    {
        // Only read parents with a finite distance in the current network.
        // Zero terminates a land source. BySea terminates a maritime source.
        public readonly DistanceBands Queue=new();
        public readonly bool[] Access=new bool[Nations.Count],Partial=new bool[Nations.Count];
        public double Settled;
        public bool Complete;
        public readonly ushort[] Parent=new ushort[Map.Length];
        public readonly Dictionary<int,double> Loads=[],Demand=[],Depots=[];
        public readonly Dictionary<int,FreightRun> Detours=[];
        public readonly Dictionary<int,double> Cycles=[];
        public readonly HashSet<int> Overseas=[];
        public readonly Dictionary<int,int> Feeders=[];
        public double ShippingWork(int port,double amount)=>Cycles[port]*amount;
        public double Shipped;
        public bool Dirty=true;
    }
    private readonly SupplyTree?[] _routesByNation=new SupplyTree?[Nations.Count];

    private void CargoChanged(Country c)
    {
        if(_routesByNation[c.Index] is {} trunk)trunk.Dirty=true;
    }
    private SupplyTree LoadLines(Country c,double[] network)
    {
        var tree=_routesByNation[c.Index]!;
        if(!tree.Dirty)return tree;
        if(!tree.Complete)Network(c,-1);
        tree.Loads.Clear();tree.Demand.Clear();tree.Detours.Clear();tree.Shipped=0;
        foreach(var unit in c.Armies)
        {
            if(unit.Afloat || unit.Retreat!=null || !double.IsFinite(network[unit.At]))continue;
            double load=unit.RequestedCargo;
            int id=unit.At;
            tree.Demand[id]=tree.Demand.GetValueOrDefault(id)+load;
            while(id is >0 and <BySea)
            {
                tree.Loads[id]=tree.Loads.GetValueOrDefault(id)+load;
                if(tree.Parent[id]==BySea)tree.Shipped+=tree.ShippingWork(id,load);
                id=tree.Parent[id];
            }
        }
        if(tree.Demand.Count>=2 && tree.Loads.Count>=4)RelieveTraffic(c,tree,network);
        tree.Dirty=false;
        return tree;
    }

    private double ConvoyCapacity(Country c)=>Math.Max(0,c.Convoys*.83*c.SeaAccess)*(c.Has("landing")?1.21:1);
    // Read today's existing military manifest. Troop transports have
    // already left c.Convoys. Planned movement consumes no actual ships.
    public double MilitaryConvoys(Country c)
    {
        if(!c.Active || c.Convoys<2 || c.SeaAccess<=.12)return 0;
        if(!_networks.TryGetValue(c.Tag,out var network))
        {
            if(!c.Armies.Exists(a=>!a.Afloat && a.Retreat==null && !Connected(c.Capital,a.At)))return 0;
            network=Network(c,-1);
        }
        var tree=LoadLines(c,network);
        if(tree.Shipped<=0)return 0;
        double capacity=ConvoyCapacity(c);
        double share=Math.Min(1,capacity/tree.Shipped),work=0;
        foreach(var (port,cycle) in tree.Cycles)
        {
            if(tree.Parent[port]!=BySea || !tree.Loads.TryGetValue(port,out double load))continue;
            work+=cycle*Math.Min(load*share,Handling(c,port,BySea));
        }
        return c.Convoys*Math.Min(1,work/capacity);
    }

    private double Handling(Country c,int id,int parent)
    {
        var r=R(id);
        double recovery=Limit((D-r.LastChange+14)/110.0);
        double throughput;
        if(parent==BySea)
        {
            double access=Math.Min(c.SeaAccess,_holder[id].SeaAccess);
            throughput=r.Port*(1.6+4.35*recovery)*(.51+.49*access)*(c.Has("landing")?1.16:1)*BerthShare(c,id);
        }
        else
        {
            double branch=9+3.85*r.Rail;
            if(parent==0 || _routesByNation[c.Index]!.Depots.ContainsKey(id))
            {
                // A repaired railhead or national depot can sort freight for
                // multiple outgoing branches. Only one offload at this hub.
                double yard=3+Map[id].Value*1.15+2*r.Rail;
                branch+=yard*(Map[id].Tag==c.Tag?1:.66);
                if(id==c.Capital)branch+=12;
            }
            else
            {
                branch/=Math.Sqrt(Math.Max(1,Map[id].Difficulty));
                if(r.Rail<4 && Rivers.Crossing(parent,id) is {} river)branch*=river.Throughput;
            }
            throughput=branch*(r.Owner==c.Tag?1:.70+.25*recovery);
        }
        if(r.Depot>0 && parent!=BySea && _holder[id]==c && r.Rail>=3 &&
            (Connected(c.Capital,id) || ActiveRelay(_routesByNation[c.Index]!,id)))
            throughput+=14+1.7*r.Rail;
        double line=Math.Max(.01,throughput*(1-.73*r.Damage)*(1-.004*r.Resistance)*(c.Has("logistics")?1.10:1));
        if(parent!=BySea && r.Rail>=2 && _holder[id]==c)line*=1-c.Home.TrainShare;
        return c.Columns.Count>0?line+RoadHandling(c,id,parent):line;
    }

    // The current battlefield and the staff's deployment estimate share
    // the same rail tree. Never let a planned move reserve real freight.
    private sealed class TrafficEstimate
    {
        private readonly Simulation _world;
        private readonly Country _country;
        private readonly SupplyTree _tree;
        private readonly double[] _km;
        private readonly Dictionary<int,double> _load;
        private readonly Dictionary<int,double> _limits=[],_delivery=[];
        public TrafficEstimate(Simulation world,Country c,List<Army> waiting,bool fullOrders=false)
        {
            _world=world;_country=c;
            _km=world.Network(c);_tree=world.LoadLines(c,_km);
            if(fullOrders)
            {
                _load=new(){[BySea]=0};
                foreach(var u in c.Armies)
                {
                    int destination=u.At;
                    foreach(int next in u.Route)
                    {
                        if(!double.IsFinite(_km[next]))break;
                        destination=next;
                    }
                    Add(destination,u);
                }
                return;
            }
            _load=new(_tree.Loads);
            _load[BySea]=_tree.Shipped;
            foreach(var u in c.Armies)
            {
                if(u.Route.Count==0)continue;
                if(!u.Afloat && u.Retreat==null)Add(u.At,u,-1);
                Add(u.Route[^1],u);
            }
            foreach(var u in waiting)Add(u.At,u,-1);
        }
        public IEnumerable<SupplyStop> Manifests()
        {
            foreach(var (at,amount) in _load)
            {
                if(amount<=0)continue;
                var station=at==BySea?_world.ShippingPool(_country,_tree):_world.Station(_country,_tree,at);
                yield return station with {Demand=amount};
            }
        }
        public void Add(int place,Army unit,int direction=1)
        {
            if(!double.IsFinite(_km[place]))return;
            // Remove the current allocation, reserve full loads in the
            // staff estimate for troops entering a combat sector.
            double weight=direction<0?-unit.RequestedCargo:unit.Demand*unit.Divisions;
            if(_tree.Detours.TryGetValue(place,out var alt))
            {
                foreach(int i in alt.Stops)_load[i]=_load.GetValueOrDefault(i)+weight;
                if(alt.Sea)_load[BySea]+=_tree.ShippingWork(alt.Stops[^1],weight);
                return;
            }
            for(int i=place;i>0;i=_tree.Parent[i])
            {
                _load[i]=_load.GetValueOrDefault(i)+weight;
                if(i==BySea)break;
                if(_tree.Parent[i]==BySea)weight=_tree.ShippingWork(i,weight);
            }
        }
        public IEnumerable<int> Upstream(int tile)
        {
            if(!double.IsFinite(_km[tile]))yield break;
            if(_tree.Detours.TryGetValue(tile,out var alt))
            {
                for(int n=1;n<Math.Min(13,alt.Stops.Length);n++)yield return alt.Stops[n];
                yield break;
            }
            int id=_tree.Parent[tile];
            for(int step=0;step<12 && id is >0 and <BySea;step++)
            {
                yield return id;
                id=_tree.Parent[id];
            }
        }
        public double Forecast(int place,double weight)
        {
            if(!double.IsFinite(_km[place]))return 0;
            if(!_delivery.TryGetValue(place,out var maximum))
            {
                double km=_tree.Detours.TryGetValue(place,out var alt)?alt.Km:_km[place];
                _delivery[place]=maximum=_world.DeliveredFraction(_country,place,km,1);
            }
            return maximum*Share(place,weight);
        }
        public double Share(int place,double weight)
        {
            if(!double.IsFinite(_km[place]))return 0;
            double ratio=1;
            if(_tree.Detours.TryGetValue(place,out var alt))
            {
                foreach(int i in alt.Stops)
                {
                    double amount=weight+_load.GetValueOrDefault(i);
                    if(amount>0)ratio=Math.Min(ratio,_world.Handling(_country,i,_tree.Parent[i])/amount);
                }
                if(alt.Sea)
                {
                    double ships=_load[BySea]+_tree.ShippingWork(alt.Stops[^1],weight);
                    if(ships>0)ratio=Math.Min(ratio,_world.ConvoyCapacity(_country)/ships);
                }
                return ratio;
            }
            for(int i=place;i>0;i=_tree.Parent[i])
            {
                if(!_limits.TryGetValue(i,out var space))
                    _limits[i]=space=i==BySea?_world.ConvoyCapacity(_country):_world.Handling(_country,i,_tree.Parent[i]);
                double total=_load.GetValueOrDefault(i)+weight;
                if(total>space)ratio=Math.Min(ratio,space/total);
                if(i==BySea)break;
                if(_tree.Parent[i]==BySea)weight=_tree.ShippingWork(i,weight);
            }
            return ratio;
        }
    }
    // Schedule against the busier of the current and projected duties.
    // A moving formation is counted once in each scenario, never twice.
    private IEnumerable<SupplyStop> StaffFreight(Country c)
    {
        var rush=new TrafficEstimate(this,c,[],true).Manifests().ToDictionary(s=>s.At);
        foreach(var s in BusyStations(c))
            if(!rush.TryGetValue(s.At,out var plan) || plan.Demand<s.Demand)rush[s.At]=s;
        return rush.Values.OrderBy(s=>s.Share).ThenByDescending(s=>s.Shortage).ThenBy(s=>s.At);
    }
    private void ClearBottlenecks(Country c,int slots)
    {
        // Spend part of the building budget on keeping field routes open.
        // Work on damaged infrastructure before adding track at that site.
        int assigned=c.Building.Count(b=>b.Kind is "port" or "repair" or "rail");
        int budget=Math.Max(1,(slots+1)/3);
        if(assigned>=budget || c.Building.Count>=slots || !c.AtWar && (c.Aim=="" || c.Pressure<.35))return;
        foreach(var stop in StaffFreight(c))
        {
            if(stop.Share>.9)break;
            int at=stop.At;
            if(at==0 || Controller(at)!=c || c.Building.Any(b=>b.At==at))continue;
            string kind=stop.Damage>=.13?"repair":_routesByNation[c.Index]!.Parent[at]==BySea?"port":"rail";
            if(!Construct(c,kind,at).Ok)continue;
            if(++assigned>=budget || c.Building.Count==slots)break;
        }
    }

    // Return the tightest share along the route. Multiplying shares at
    // successive stations would ration the same shipment more than once.
    private double AvailableFraction(Country c,int at,SupplyTree tree)
    {
        if(tree.Detours.TryGetValue(at,out var alt))return FlowShare(c,tree,alt.Stops,alt.Sea,0);
        double share=1;
        for(int id=at;id>0;id=tree.Parent[id])
        {
            if(id==BySea)
            {
                if(tree.Shipped>0)share=Math.Min(share,ConvoyCapacity(c)/tree.Shipped);
                break;
            }
            if(tree.Loads.TryGetValue(id,out double load))
                share=Math.Min(share,Handling(c,id,tree.Parent[id])/load);
        }
        return share;
    }

    public sealed record SupplyStop(int At,string Name,string Role,int Rail,int Port,double Damage,double Demand,double Capacity)
    {
        public double MotorCapacity { get; init; }
        public double Share=>Demand<=0?1:Math.Min(1,Capacity/Demand);
        public double Shortage=>Math.Max(0,Demand-Capacity);
    }
    public sealed record SupplyLine(int Destination,string Country,double Delivery,double? Distance,SupplyStop[] Stations)
    {
        public double ExtraKm { get; init; }
        public bool Linked=>Distance.HasValue;
        public int Source=>Linked?Stations.First(s=>s.At>0).At:0;
        public SupplyStop? Bottleneck=>Stations.Where(s=>s.Shortage>0).MinBy(s=>s.Share);
        public double Share=>!Linked?0:Bottleneck?.Share??1;
    }
    private SupplyStop Station(Country c,SupplyTree tree,int id)
    {
        var r=R(id);
        int next=tree.Parent[id];
        string name=next==BySea?"海运接卸":next>0 && !tree.Depots.ContainsKey(id)?"沿线转运":id==c.Capital?"总仓库":Map[id].Tag==c.Tag?"本土仓库":"前进仓库";
        if(next==BySea && _holder[id]!=c)name="盟港接卸";
        if(next is >0 and <BySea && ThroughTrains(c,next,id))name="干线直运";
        if(r.Depot>0 && next!=BySea && _holder[id]==c)
            name=ActiveRelay(tree,id)?"港口铁路接力":next==0?"补给仓库":"中转仓库";
        return new(id,At(id),name,r.Rail,r.Port,r.Damage,tree.Loads.GetValueOrDefault(id),Handling(c,id,next))
            {MotorCapacity=RoadHandling(c,id,next)};
    }
    public SupplyLine TraceSupply(Country c,int at)
    {
        double distance=TransitKm(c,at);
        if(!double.IsFinite(distance))return new(at,c.Tag,SupplyAt(c,at),null,[]);
        var tree=LoadLines(c,Network(c));
        var list=new List<SupplyStop>();
        if(tree.Detours.TryGetValue(at,out var detour))
        {
            if(detour.Sea)list.Add(ShippingPool(c,tree));
            for(int n=detour.Stops.Length-1;n>=0;n--)list.Add(Station(c,tree,detour.Stops[n]));
            return new(at,c.Tag,SupplyAt(c,at),distance,list.ToArray()){ExtraKm=detour.Km-Network(c)[at]};
        }
        int id=at;
        while(id is >0 and <BySea)
        {
            list.Add(Station(c,tree,id));
            id=tree.Parent[id];
        }
        list.Reverse();
        if(id==BySea)list.Insert(0,ShippingPool(c,tree));
        return new(at,c.Tag,SupplyAt(c,at),distance,list.ToArray());
    }
    private SupplyStop ShippingPool(Country c,SupplyTree tree)=>
        new(0,"全国海运","海运船团",0,0,0,tree.Shipped,ConvoyCapacity(c));
    public SupplyStop[] BusyStations(Country c,bool fullOrders=false)
    {
        if(fullOrders)return new TrafficEstimate(this,c,[],true).Manifests()
            .OrderBy(s=>s.Share).ThenByDescending(s=>s.Demand/s.Capacity).ThenBy(s=>s.At).ToArray();
        var tree=LoadLines(c,Network(c));
        var stops=tree.Loads.Keys.Select(i=>Station(c,tree,i)).ToList();
        if(tree.Shipped>0)stops.Add(ShippingPool(c,tree));
        return stops.OrderBy(s=>s.Share).ThenByDescending(s=>s.Demand/s.Capacity).ThenBy(s=>s.At).ToArray();
    }
}
