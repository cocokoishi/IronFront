using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    private readonly PriorityQueue<int,double> _freightRail=new();
    private readonly double[] _railFare=new double[Map.Length];
    private readonly ushort[] _railOrigin=new ushort[Map.Length];

    // A working depot dispatches through trains from a real harbour.
    // Only the actual feeder arcs get the faster transit rate. The rest
    // of the supply graph still has to pay for the crossing, the quay
    // and every station on that railway.
    private static double RailFreight(double road,int level)=>Math.Max(16,road*(.58-.038*Math.Min(5,level)));
    private bool IntactLine(Country c,int id)=>_holder[id]==c && R(id).Rail>0 && R(id).Damage<.70;
    private void ConnectOverseasYards(Country c,SupplyTree tree,double[] prices,int serial,bool gauge)
    {
        if(tree.Overseas.Count==0 || tree.Cycles.Count==0)return;
        var queue=_freightRail;queue.Clear();
        Array.Fill(_railFare,double.PositiveInfinity);
        foreach(int port in tree.Cycles.Keys)
        {
            if(!IntactLine(c,port) || Pinned(port))continue;
            _railOrigin[port]=BySea;
            queue.Enqueue(port,_railFare[port]=prices[port]);
        }
        int remaining=tree.Overseas.Count;
        while(queue.TryDequeue(out int at,out double cost))
        {
            if(cost>_railFare[at])continue;
            if(tree.Overseas.Contains(at) && --remaining==0)break;
            foreach(var leg in Roads[at])
            {
                int to=leg.To;
                if(_railFare[to]<=cost+16 || !IntactLine(c,to))continue;
                double price=cost+RailFreight(SupplyCost(c,leg,serial,gauge),R(to).Rail);
                if(price>=_railFare[to])continue;
                _railOrigin[to]=(ushort)at;
                queue.Enqueue(to,_railFare[to]=price);
            }
        }
        foreach(int yard in tree.Overseas)
        {
            if(!double.IsFinite(_railFare[yard]))continue;
            int stop=yard;
            while(_railOrigin[stop]!=BySea && tree.Feeders.TryAdd(stop,_railOrigin[stop]))
                stop=_railOrigin[stop];
        }
    }

    private static bool ActiveRelay(SupplyTree tree,int id)=>tree.Overseas.Contains(id) &&
        tree.Feeders.ContainsKey(id);

    // A staff estimate follows the existing corridor back to its port.
    // Do not budget a railway shortcut through missing or hostile track.
    private double PortProjection(Country c,SupplyTree tree,double[] network,int yard,int rail)
    {
        double saving=0;
        int stop=yard;
        while(tree.Parent[stop] is >0 and <BySea)
        {
            int prior=tree.Parent[stop];
            if(!IntactLine(c,prior))return double.PositiveInfinity;
            if(tree.Feeders.GetValueOrDefault(stop)!=prior)
            {
                double cost=network[stop]-network[prior];
                saving+=Math.Max(0,cost-RailFreight(cost,stop==yard?rail:R(stop).Rail));
            }
            stop=prior;
        }
        return tree.Parent[stop]==BySea && !Pinned(stop)?network[yard]-saving:double.PositiveInfinity;
    }
}
