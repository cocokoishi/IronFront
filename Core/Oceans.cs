using System.Globalization;
using System.Text.Json;
using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed record Water(int Id,string Code,string Name,double Longitude,double Latitude);
public readonly record struct Passage(int From,int To,int Lock,int Mask,double Km,int[][] Track);

// A compact sea graph shared by convoy, patrol and amphibious orders.
// Great-circle distance wraps at the date line. Political access is checked
// at straits each time a route is requested.
public static class Oceans
{
    public static readonly Water[] Waters;
    public static readonly Passage[] Lanes;
    public static readonly int[] Harbor;
    public static readonly int[][][] Approaches;
    private sealed record Inshore(int start,int end,int[][] track);
    private static readonly Dictionary<(int,int),(int[][] shape,double km)> _coasts=[];
    public static (int[][] shape,double km) InshoreTrack(int from,int to)=>_coasts[(from,to)];
    private sealed record CoastalPair(int start,int end,int change,int[][] track);
    public sealed record CoastalLeg(int[][] Shape,int Change,double Km);
    private static readonly Dictionary<(int,int),CoastalLeg> _neighbours=[];
    public static CoastalLeg? Coast(int from,int to)=>_neighbours.GetValueOrDefault((from,to));
    private sealed record PortLink(string zone,int[][] track);
    private static readonly Dictionary<string,Water> _codes;
    public static readonly int[] Gates;

    static Oceans()
    {
        var rows=Rows("Waters").ToArray();
        Waters=rows.Select((p,i)=>new Water(i,p[0],p[1],double.Parse(p[2],CultureInfo.InvariantCulture),
            double.Parse(p[3],CultureInfo.InvariantCulture))).ToArray();
        _codes=Waters.ToDictionary(w=>w.Code);
        var geometry=JsonSerializer.Deserialize<Dictionary<string,int[][]>>(Text("Shipping.json"))!;
        var paths=new List<Passage>();
        var gates=new List<int>();
        for(int i=0;i<rows.Length;i++)
        {
            var left=Waters[i];
            foreach(string entry in rows[i][4].Split(' ',StringSplitOptions.RemoveEmptyEntries))
            {
                var parts=entry.Split(':');
                var right=_codes[parts[0]];
                int control=0,bit=0;
                if(parts.Length>1)
                {
                    control=Find(parts[1]);
                    if(control==0)throw new InvalidDataException("无效的海峡 "+entry);
                    bit=1<<gates.Count;
                    gates.Add(control);
                }
                var points=geometry[left.Code+"-"+right.Code];
                double km=0;
                for(int k=1;k<points.Length;k++)
                    km+=Km(points[k-1][0]*360.0/Width-180,84-points[k-1][1]/32.0,
                           points[k][0]*360.0/Width-180,84-points[k][1]/32.0);
                paths.Add(new(i,right.Id,control,bit,km,points));
            }
        }
        Lanes=paths.ToArray();
        Gates=gates.ToArray();
        var piers=JsonSerializer.Deserialize<Dictionary<int,PortLink>>(Text("Harbours.json"))!;
        Harbor=Enumerable.Repeat(-1,Map.Length).ToArray();
        Approaches=new int[Map.Length][][];
        foreach(var p in Ports)
        {
            var entry=piers[p.Id];
            if(entry.track.Length==0 || !_codes.TryGetValue(entry.zone,out var water))
                throw new InvalidDataException("缺少港口航道 "+p.Name);
            Harbor[p.Id]=water.Id;Approaches[p.Id]=entry.track;
        }
        foreach(var link in JsonSerializer.Deserialize<Inshore[]>(Text("Coasting.json"))!)
        {
            if(Harbor[link.start]!=Harbor[link.end] || link.track.Length==0 ||
                !link.track[0].SequenceEqual(Approaches[link.start][0]) ||
                !link.track[^1].SequenceEqual(Approaches[link.end][0]))
                throw new InvalidDataException("近岸航迹与港口不符");
            double km=0;
            for(int i=1;i<link.track.Length;i++)
            {
                var p=link.track[i-1];var q=link.track[i];
                km+=Km(p[0]*360.0/Width-180,84-p[1]/32.0,q[0]*360.0/Width-180,84-q[1]/32.0);
            }
            _coasts.Add((link.start,link.end),(link.track,km));
            _coasts.Add((link.end,link.start),(link.track.Reverse().ToArray(),km));
        }
        var links=Lanes.Where(p=>p.Mask==0).SelectMany(p=>new[]{(p.From,p.To),(p.To,p.From)}).ToHashSet();
        foreach(var pair in JsonSerializer.Deserialize<CoastalPair[]>(Text("CoastalLinks.json"))!)
        {
            var shape=pair.track;
            if(pair.change<=0 || pair.change>=shape.Length || !links.Contains((Harbor[pair.start],Harbor[pair.end])) ||
                !shape[0].SequenceEqual(Approaches[pair.start][0]) || !shape[^1].SequenceEqual(Approaches[pair.end][0]))
                throw new InvalidDataException("近岸跨区航迹异常");
            double length=0;
            for(int i=1;i<shape.Length;i++)
            {
                var a=shape[i-1];var b=shape[i];
                length+=Km(a[0]*360.0/Width-180,84-a[1]/32.0,b[0]*360.0/Width-180,84-b[1]/32.0);
            }
            _neighbours.Add((pair.start,pair.end),new(shape,pair.change,length));
            _neighbours.Add((pair.end,pair.start),new(shape.Reverse().ToArray(),shape.Length-pair.change,length));
        }
    }
    public static Water? Zone(string query)=>_codes.GetValueOrDefault(query.ToUpperInvariant())??
        Array.Find(Waters,w=>w.Name==query);

    public static double Km(double lon,double lat,double endLon,double endLat)
    {
        const double deg=Math.PI/180;
        double dLat=Math.Sin((endLat-lat)*deg*.5);
        double dLon=Math.Sin((endLon-lon)*deg*.5);
        double v=dLat*dLat+Math.Cos(lat*deg)*Math.Cos(endLat*deg)*dLon*dLon;
        return 12742*Math.Asin(Math.Min(1,Math.Sqrt(v)));
    }
    public static Water Nearest(double longitude,double latitude)=>
        Waters.MinBy(w=>Km(longitude,latitude,w.Longitude,w.Latitude))!;

    internal sealed class Routes
    {
        internal readonly double[,] Cost;
        private readonly int[,] _next;
        internal Routes(int mask)
        {
            int n=Waters.Length;
            Cost=new double[n,n];_next=new int[n,n];
            for(int i=0;i<n;i++)
                for(int j=0;j<n;j++)
                {
                    Cost[i,j]=i==j?0:double.PositiveInfinity;
                    _next[i,j]=-1;
                }
            foreach(var p in Lanes)
            {
                if((mask&p.Mask)!=0)continue;
                Cost[p.From,p.To]=Cost[p.To,p.From]=p.Km;
                _next[p.From,p.To]=p.To;
                _next[p.To,p.From]=p.From;
            }
            for(int k=0;k<n;k++)
            for(int i=0;i<n;i++)
            for(int j=0;j<n;j++)
            {
                double via=Cost[i,k]+Cost[k,j];
                if(via>=Cost[i,j])continue;
                Cost[i,j]=via;
                _next[i,j]=_next[i,k];
            }
        }
        // The harbour pair can bypass the district centres only when this
        // exact route traverses one shared and unrestricted water boundary.
        internal double Voyage(int origin,int target,Routes open)
        {
            if(origin==target)return 0;
            int a=Harbor[origin],b=Harbor[target];
            if(a<0 || b<0)return double.PositiveInfinity;
            if(a==b)return Math.Max(Distance(origin,target),InshoreTrack(origin,target).km);
            if(_next[a,b]==b && Coast(origin,target) is {} direct)
                return Math.Max(Distance(origin,target),direct.Km);
            double shortest=open.Cost[a,b];
            return Math.Max(Distance(origin,target),shortest*.7)+Math.Max(0,Cost[a,b]-shortest);
        }
        internal int[] Path(int a,int b)
        {
            if(!double.IsFinite(Cost[a,b]))return [];
            var path=new List<int>{a};
            while(a!=b)
            {
                a=_next[a,b];
                path.Add(a);
            }
            return path.ToArray();
        }
    }
}

public sealed partial class Simulation
{
    private readonly Dictionary<int,Oceans.Routes> _shipping=[];
    private int ClosedLanes(Country c)
    {
        int mask=0;
        if(c.AtWar)
        {
            for(int i=0;i<Oceans.Gates.Length;i++)
                if(c.Hostile(R(Oceans.Gates[i]).Control) || Oceans.Gates[i]==Suez && CanalClosedTo(c))
                    mask|=1<<i;
        }
        return mask;
    }
    private Oceans.Routes Shipping(int mask)
    {
        if(!_shipping.TryGetValue(mask,out var routes))_shipping[mask]=routes=new(mask);
        return routes;
    }
    public int[] SeaRoute(Country c,int source,int destination)=>
        Shipping(ClosedLanes(c)).Path(source,destination);

    public double SailingKm(Country c,int origin,int target)=>
        Shipping(ClosedLanes(c)).Voyage(origin,target,Shipping(0));

    public string MaritimeName(int id)=>Oceans.Waters[id].Name;
    public Water? TargetSea(Country c)=>c.Patrol>=0?Oceans.Waters[c.Patrol]:
        c.SeaTarget>0 && Oceans.Harbor[c.SeaTarget]>=0?Oceans.Waters[Oceans.Harbor[c.SeaTarget]]:
        c.SeaTarget>0?Oceans.Nearest(Map[c.SeaTarget].Longitude,Map[c.SeaTarget].Latitude):null;
}
