using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // An alternative is a single complete consignment from an active
    // depot to its destination. Keep the actual road km distinct from
    // congestion penalties so a delay is never charged twice.
    private sealed record FreightRun(double Km,int[] Stops,bool Sea);
    private readonly double[] _quote=new double[Map.Length],_miles=new double[Map.Length],_delay=new double[Map.Length];
    private readonly ushort[] _via=new ushort[Map.Length];
    private readonly int[] _searchFor=new int[Map.Length];
    private int _shipmentSearch,_pricedStations;
    private readonly int[] _upstream=new int[Map.Length],_gates=new int[Map.Length];
    private readonly List<int> _behind=[];
    private readonly List<int> _oldLane=[],_newLane=[],_delayed=[];

    private double FlowShare(Country c,SupplyTree tree,ReadOnlySpan<int> stations,bool sea,double extra)
    {
        double ratio=1;
        foreach(int station in stations)
        {
            double demand=tree.Loads.GetValueOrDefault(station)+extra;
            if(demand<=0)continue;
            ratio=Math.Min(ratio,Handling(c,station,tree.Parent[station])/demand);
        }
        if(sea)
        {
            double ships=tree.Shipped+tree.ShippingWork(stations[^1],extra);
            if(ships>0)ratio=Math.Min(ratio,ConvoyCapacity(c)/ships);
        }
        return ratio;
    }

    private static void LoadCargo(SupplyTree tree,List<int> route,bool sea,double amount)
    {
        foreach(int id in route)
        {
            double total=tree.Loads.GetValueOrDefault(id)+amount;
            if(total<1e-7)tree.Loads.Remove(id);
            else tree.Loads[id]=total;
        }
        if(sea)tree.Shipped=Math.Max(0,tree.Shipped+tree.ShippingWork(route[^1],amount));
    }
    private static bool TraceRoute(ushort[] parent,int destination,List<int> route)
    {
        int id=destination;
        route.Clear();
        while(id is >0 and <BySea)
        {
            route.Add(id);
            id=parent[id];
        }
        return id==BySea;
    }

    private void RelieveTraffic(Country c,SupplyTree tree,double[] km)
    {
        // A single saturated unloading point at the destination cannot
        // be bypassed. Find meaningful upstream overloads first.
        double reach=SupplyReach(c);
        int serial=++_networkSerial;
        for(int pass=0;pass<3;pass++)
        {
            double worst=1;
            foreach(var (id,load) in tree.Loads)
            {
                if(load<=tree.Demand.GetValueOrDefault(id)+.0001)continue;
                double ratio=load/Handling(c,id,tree.Parent[id]);
                if(ratio>worst)worst=ratio;
            }
            if(worst<1.16)return;
            if(!tree.Complete)Network(c);
            bool gauge=c.Has("gauge");
            var q=_railQueue;q.Clear();
            int mark=++_shipmentSearch;
            // Stations with a surcharge precede their descendants in
            // this list. Untouched districts already have a zero delay.
            for(int i=0;i<_pricedStations;i++)_delay[_behind[i]]=0;
            _behind.Clear();
            foreach(var (id,load) in tree.Loads)
            {
                double usage=load/Handling(c,id,tree.Parent[id]);
                if(usage<=.73)continue;
                _delay[id]=Math.Min(400,(usage-.73)*115);
                _upstream[id]=mark;_behind.Add(id);
            }
            _pricedStations=_behind.Count;
            // Only descendants of a newly delayed station can acquire a
            // higher price. All other shortest paths are still feasible at
            // their old cost. Keep them as exact prefixes into the search.
            for(int k=0;k<_behind.Count;k++)
            {
                int from=_behind[k];
                foreach(var leg in Roads[from])
                {
                    int next=leg.To;
                    if(_upstream[next]==mark || tree.Parent[next]!=from || !double.IsFinite(km[next]))continue;
                    _upstream[next]=mark;_behind.Add(next);
                }
            }
            _delayed.Clear();
            double horizon=0;
            foreach(var (id,amount) in tree.Demand)
            {
                int parent=tree.Parent[id];
                if(parent is 0 or BySea || _upstream[parent]!=mark || tree.Detours.ContainsKey(id))continue;
                double fraction=AvailableFraction(c,id,tree);
                if(fraction>.91)continue;
                // Even a completely empty route must unload here. If that
                // best case cannot beat the current shipment, a diversion
                // cannot help this post.
                double cap=Math.Min(1,Handling(c,id,tree.Parent[id])/amount);
                if(cap-fraction<=.035*(1+Math.Pow(km[id]/reach,2.08)*.77))continue;
                horizon=Math.Max(horizon,km[id]);_delayed.Add(id);_searchFor[id]=mark;
            }
            if(_delayed.Count==0)return;
            int needed=_delayed.Count;
            horizon+=Math.Min(1250,reach);
            foreach(int id in _behind)
            {
                int parent=tree.Parent[id];
                if(parent is 0 or BySea || _upstream[parent]!=mark)
                {
                    _via[id]=(ushort)parent;_miles[id]=km[id];
                    q.Enqueue(id,_quote[id]=km[id]+_delay[id]);
                    continue;
                }
                _quote[id]=double.PositiveInfinity;
                if(tree.Depots.TryGetValue(id,out double price))
                {
                    _via[id]=0;_miles[id]=price;
                    q.Enqueue(id,_quote[id]=price+_delay[id]);
                }
                // Enter from an undelayed branch. Queue the predecessor,
                // not the destination, so directed rail charges stay intact.
                foreach(var leg in Roads[id])
                {
                    int next=leg.To;
                    if(_upstream[next]==mark || _gates[next]==mark || km[next]>horizon)continue;
                    _gates[next]=mark;
                    _miles[next]=km[next];
                    q.Enqueue(next,_quote[next]=km[next]);
                }
            }
            while(q.TryDequeue(_quote,out int here,out double toll))
            {
                if(toll>horizon+15)break;
                // A positive edge spans at least one distance band. Once
                // every requested unloading point has left its band, no
                // unsettled vertex can improve any of these routes.
                if(_searchFor[here]==mark)
                {
                    _searchFor[here]=0;
                    if(--needed==0)break;
                }
                foreach(var link in Roads[here])
                {
                    int there=link.To;
                    if(_upstream[there]!=mark)continue;
                    bool trunk=tree.Feeders.Count>0 && tree.Feeders.GetValueOrDefault(there)==here;
                    if(_quote[there]<=toll+(trunk || link.Trunk?16:link.Base*.56))continue;
                    double arc=SupplyCost(c,link,serial,gauge);
                    if(trunk)arc=RailFreight(arc,R(there).Rail);
                    else if(link.Trunk)arc=RailArc(c,here,link,arc);
                    double total=toll+arc+_delay[there];
                    if(total>=_quote[there])continue;
                    _via[there]=(ushort)here;_quote[there]=total;
                    _miles[there]=_miles[here]+arc;
                    q.Enqueue(there,total);
                }
            }

            int moved=0;
            foreach(int at in _delayed)
            {
                if(!double.IsFinite(_quote[at]) || _miles[at]>km[at]+reach*.64)continue;
                double load=tree.Demand[at];
                double previous=AvailableFraction(c,at,tree);
                if(previous>.91)continue;
                bool before=TraceRoute(tree.Parent,at,_oldLane);
                _newLane.Clear();
                int station=at;
                while(station is >0 and <BySea)
                {
                    _newLane.Add(station);
                    station=_upstream[station]==mark?_via[station]:tree.Parent[station];
                }
                bool after=station==BySea;
                if(before==after && _oldLane.SequenceEqual(_newLane))continue;
                LoadCargo(tree,_oldLane,before,-load);
                double alternate=FlowShare(c,tree,System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_newLane),after,load);
                double original=previous/(1+Math.Pow(km[at]/reach,2.08)*.77);
                double forecast=alternate/(1+Math.Pow(_miles[at]/reach,2.08)*.77);
                if(forecast<=original+.035)
                {
                    LoadCargo(tree,_oldLane,before,load);
                    continue;
                }
                LoadCargo(tree,_newLane,after,load);
                tree.Detours[at]=new(_miles[at],_newLane.ToArray(),after);
                moved++;
            }
            if(moved==0)return;
        }
    }
}
