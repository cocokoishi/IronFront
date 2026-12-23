using static IronFront.Core.Catalog;
namespace IronFront.Core;

// A corridor in the data names its junctions. The intervening survey must
// follow actual land adjacency, including intermediate low-value tiles.
public static class TrunkLines
{
    public sealed record Line(string Name,int[] Track);
    public static readonly List<Line> Lines=[];
    private static readonly HashSet<long> Links=[];
    private static readonly string[] Names=new string[Map.Length];
    private static long Pair(int a,int b)=>((long)Math.Min(a,b)<<32)|(uint)Math.Max(a,b);
    public static bool Joins(int a,int b)=>Links.Contains(Pair(a,b));
    public static string At(int i)=>Names[i]??"";
    static TrunkLines()
    {
        double[] cost=new double[Map.Length];int[] back=new int[Map.Length];
        var queue=new PriorityQueue<int,(double Cost,int Id)>();
        foreach(var row in Rows("TrunkLines"))
        {
            var stops=row[1].Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
            var line=new List<int>{stops[0]};
            foreach(int end in stops.Skip(1))
            {
                int start=line[^1];
                var origin=Map[start];var goal=Map[end];
                Array.Fill(cost,double.PositiveInfinity);
                cost[start]=0;queue.Clear();queue.Enqueue(start,(0,start));
                while(queue.TryDequeue(out int i,out var score))
                {
                    if(score.Cost>cost[i])continue;
                    if(i==end)break;
                    foreach(int j in Map[i].Adjacent)
                    {
                        var p=Map[j];
                        if(p.Tag!=origin.Tag && p.Tag!=goal.Tag || p.Tag!=goal.Tag && Map[i].Tag==goal.Tag)continue;
                        double km=Math.Max(20,Distance(i,j))*Math.Sqrt(p.Difficulty);
                        double next=cost[i]+km+6;
                        if(cost[j]<=next)continue;
                        cost[j]=next;back[j]=i;queue.Enqueue(j,(next,j));
                    }
                }
                if(!double.IsFinite(cost[end]))throw new InvalidDataException($"{row[0]}线路断开 {start} — {end}");
                var leg=new Stack<int>();
                for(int i=end;i!=start;i=back[i])leg.Push(i);
                foreach(int i in leg)
                {
                    Links.Add(Pair(line[^1],i));line.Add(i);
                }
            }
            foreach(int i in line.Distinct())
                Names[i]=Names[i]==null?row[0]:Names[i]+"、"+row[0];
            Lines.Add(new(row[0],line.ToArray()));
        }
    }
}

public sealed partial class Simulation
{
    private void RestoreTrunks()
    {
        if(S.SurveyedTrunks)return;
        foreach(var line in TrunkLines.Lines)
            foreach(int i in line.Track)
            {
                var r=R(i);
                if(r.LastChange<0 && r.Damage==0 && r.Rail==LocalRail(Map[i]) &&
                    r.Owner==Map[i].Tag && r.Control==r.Owner)r.Rail=SurveyRail(Map[i]);
            }
        S.SurveyedTrunks=true;
    }

    // Less time in transit never creates freight. Every intermediate
    // station still handles the cargo and can be interdicted individually.
    public bool ThroughTrains(Country c,int from,int to)=>TrunkLines.Joins(from,to) &&
        Friendly(c,from) && Friendly(c,to) && RailOpen(c,from) && RailOpen(c,to);
    private bool RailOpen(Country side,int i)
    {
        var r=R(i);
        if(r.Rail<3 || r.Damage>=.42 || r.Resistance>=46)return false;
        if(_holder[i]!=side && !Allies(side,_holder[i]) && !HasStation(side,_holder[i],i))return false;
        if(NeedsConversion(i,side))
            return _holder[i]==side && D-r.LastChange>=(side.Has("gauge")?110:225);
        return r.Owner==r.Control || D-r.LastChange>=(side.Has("repair")?14:35);
    }
    private double RailArc(Country c,int from,Link leg,double cost)
    {
        if(!leg.Trunk || !RailOpen(c,from) || !RailOpen(c,leg.To))return cost;
        var x=R(from);var y=R(leg.To);
        double rate=.60+.25*Math.Max(x.Damage,y.Damage);
        double handling=x.Control==y.Control?0:12;
        return Math.Min(cost,Math.Max(16,cost*rate+handling));
    }
}
