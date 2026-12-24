using System.Collections.Frozen;
using System.Globalization;
using static IronFront.Core.Catalog;

namespace IronFront.Core;

/// <summary>Map class, not a measurement of channel width or discharge.</summary>
public sealed record RiverInfo(string Name,int Rank)
{
    public bool Major=>Rank==1;
}

/// <summary>Undirected crossing of the direct route between two adjacent map anchors.</summary>
public sealed record RiverCrossing(int A,int B,string Name,int Rank,float X,float Y)
{
    public bool Major=>Rank==1;
    // Game balance coefficients by map class. Improved railway bridges
    // bypass the freight bottleneck, but not the time spent on the crossing.
    public double RoadFactor=>Rank switch {1=>1.21,2=>1.12,_=>1.06};
    public double Throughput=>Rank switch {1=>.74,2=>.84,_=>.92};
    public double Obstacle(bool bridging)=>1+(Rank switch {1=>.36,2=>.22,_=>.12})*(bridging?.54:1);
}

/// <summary>Survey data shared by the GUI and the simulator. No mutable campaign state.</summary>
public static class Rivers
{
    private static readonly IReadOnlyList<RiverInfo>?[] Cells;
    private static readonly FrozenDictionary<uint,RiverCrossing> Routes;
    public static IReadOnlyList<RiverCrossing> Edges {get;}

    static Rivers()
    {
        Cells=new IReadOnlyList<RiverInfo>?[Map.Length];
        var names=new List<RiverInfo>();
        var edges=new List<RiverCrossing>();
        foreach(var row in Rows("RiverCrossings"))
        {
            switch(row[0])
            {
                case "R":
                    int rank=int.Parse(row[1]);
                    if(rank is <1 or >3 || string.IsNullOrWhiteSpace(row[2]))
                        throw new InvalidDataException("河名或河道等级无效");
                    names.Add(new(row[2],rank));
                    break;
                case "T":
                    int tile=int.Parse(row[1]);
                    if(tile<=0 || tile>=Map.Length || Cells[tile]!=null)
                        throw new InvalidDataException("河道地块编号无效");
                    var water=new RiverInfo[row.Length-2];
                    for(int i=0;i<water.Length;i++)water[i]=names[int.Parse(row[i+2])];
                    Cells[tile]=Array.AsReadOnly(water);
                    break;
                case "E":
                    int a=int.Parse(row[1]),b=int.Parse(row[2]);
                    var river=names[int.Parse(row[3])];
                    float x=float.Parse(row[4],CultureInfo.InvariantCulture);
                    float y=float.Parse(row[5],CultureInfo.InvariantCulture);
                    if(a<=0 || a>=b || b>=Map.Length || !Map[a].Adjacent.Contains(b) ||
                        !(x>=0 && x<Width && y>=0 && y<Height))
                        throw new InvalidDataException("渡河位置与地块邻接表不符");
                    edges.Add(new(a,b,river.Name,river.Rank,x,y));
                    break;
                default:throw new InvalidDataException("无法识别的河网记录");
            }
        }
        Edges=edges.AsReadOnly();
        Routes=edges.ToFrozenDictionary(e=>Key(e.A,e.B));
    }

    // Atlas IDs are unsigned 16-bit words. Reserve zero for the sea and
    // invalid arguments. A reversed movement reads the very same record.
    private static uint Key(int a,int b)
    {
        if((uint)(a-1)>=(uint)(Map.Length-1) || (uint)(b-1)>=(uint)(Map.Length-1))return 0;
        return a<b?(uint)a<<16|(uint)b:(uint)b<<16|(uint)a;
    }

    public static double Cost(int from,int to)=>Crossing(from,to)?.RoadFactor??1;
    public static IEnumerable<RiverCrossing> Exits(int tile)
    {
        if(tile<=0 || tile>=Map.Length)yield break;
        foreach(int neighbour in Map[tile].Adjacent)
            if(Crossing(tile,neighbour) is {} river)yield return river;
    }

    public static bool Crosses(int from,int to)=>Routes.ContainsKey(Key(from,to));

    public static RiverCrossing? Crossing(int from,int to)=>
        Routes.TryGetValue(Key(from,to),out var result)?result:null;

    /// <summary>Rivers traversing land in this cell. Use Crossing for a specific road.</summary>
    public static IReadOnlyList<RiverInfo> At(int tile)=>
        (uint)tile<(uint)Cells.Length && Cells[tile] is {} rivers?rivers:Array.Empty<RiverInfo>();
}
