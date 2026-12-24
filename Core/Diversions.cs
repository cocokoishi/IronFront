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
    private int _shipmentSearch;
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
            Array.Fill(_quote,double.PositiveInfinity);
            Array.Clear(_delay);
            foreach(var (id,load) in tree.Loads)
            {
                double usage=load/Handling(c,id,tree.Parent[id]);
                _delay[id]=Math.Min(400,Math.Max(0,usage-.73)*115);
            }
            foreach(var (hub,price) in tree.Depots)
            {
                _via[hub]=0;_miles[hub]=price;
                q.Enqueue(hub,_quote[hub]=price+_delay[hub]);
            }
            foreach(int port in tree.Cycles.Keys)
            {
                if(tree.Parent[port]!=BySea)continue;
                _via[port]=BySea;_miles[port]=km[port];
                q.Enqueue(port,_quote[port]=km[port]+_delay[port]);
            }
            _delayed.Clear();
            int mark=++_shipmentSearch;
            double horizon=0;
            foreach(var (id,amount) in tree.Demand)
            {
                if(tree.Detours.ContainsKey(id))continue;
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
                    bool trunk=tree.Feeders.Count>0 && tree.Feeders.GetValueOrDefault(there)==here;
                    if(_quote[there]<=toll+(trunk || link.Trunk?16:link.Base*.56) || !double.IsFinite(km[there]))continue;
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
                bool after=TraceRoute(_via,at,_newLane);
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
