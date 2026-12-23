using static IronFront.Core.Catalog;
namespace IronFront.Core;

public readonly record struct Sounding(double X,double Y,double Km);
public readonly record struct SeaPosition(double X,double Y,double Bearing,int Zone);

// The two port approaches and all navigable segments share a distance axis.
// Both the simulation and renderer interpolate along this same water track.
public sealed class SeaCourse
{
    public readonly Sounding[] Points;
    public readonly int[] Waters;
    private readonly double[] _changes;
    public double Length=>Points[^1].Km;
    public SeaCourse(int from,int to,int[] route,bool diverted=false)
    {
        if(route.Length==0 || !Map[to].Port)throw new ArgumentException("航线不可用");
        Waters=route;
        _changes=new double[route.Length-1];
        var points=new List<Sounding>();
        void Add(IEnumerable<int[]> path)
        {
            foreach(var v in path)
            {
                double x=v[0],y=v[1];
                double km=0;
                if(points.Count>0)
                {
                    var last=points[^1];
                    if(last.X==x && last.Y==y)continue;
                    km=last.Km+Oceans.Km(last.X*360/Width-180,84-last.Y/32,x*360/Width-180,84-y/32);
                }
                points.Add(new(x,y,km));
            }
        }
        if(!diverted && route.Length==1 && from!=to && Oceans.Harbor[from]==route[0] && Oceans.Harbor[to]==route[0])
        {
            Add(Oceans.InshoreTrack(from,to).shape);
            Points=points.ToArray();
            return;
        }
        if(!diverted && route.Length==2 && Oceans.Harbor[from]==route[0] && Oceans.Harbor[to]==route[1] &&
            Oceans.Coast(from,to) is {} coastal)
        {
            Add(coastal.Shape);
            Points=points.ToArray();
            _changes[0]=(Points[coastal.Change-1].Km+Points[coastal.Change].Km)*.5;
            return;
        }
        if(!diverted && Oceans.Harbor[from]==route[0])Add(Oceans.Approaches[from]);
        for(int i=1;i<route.Length;i++)
        {
            int a=route[i-1],b=route[i];
            var leg=Oceans.Lanes.First(p=>(p.From==a && p.To==b)||(p.To==a && p.From==b));
            double start=points.Count>0?points[^1].Km:0;
            Add(leg.From==a?leg.Track:leg.Track.Reverse());
            _changes[i-1]=(start+points[^1].Km)*.5;
        }
        var lastPier=Oceans.Approaches[to];
        if(route.Length==1 && points.Count>0)
        {
            // Two neighbouring ports often share the approach to open sea.
            // Turn at their junction instead of doubling back from the centre.
            int cut=lastPier.Length;
            for(int i=0;i<lastPier.Length;i++)
            {
                var node=lastPier[i];
                int overlap=points.FindIndex(v=>v.X==node[0] && v.Y==node[1]);
                if(overlap<0)continue;
                points.RemoveRange(overlap+1,points.Count-overlap-1);cut=i;break;
            }
            Add(lastPier.Take(cut).Reverse());
        }
        else Add(lastPier.Reverse());
        Points=points.ToArray();
    }

    // A recalled assault retraces only water it already crossed. The
    // fractional start is the exact position of the outbound convoy.
    private SeaCourse(SeaCourse outward,double progress)
    {
        var start=outward.Position(progress);
        int index=Array.IndexOf(outward.Waters,start.Zone);
        Waters=outward.Waters.Take(index+1).Reverse().ToArray();
        double offset=outward.Length*progress;
        _changes=outward._changes.Take(index).Reverse().Select(km=>Math.Max(0,offset-km)).ToArray();
        List<Sounding> points=[new(start.X,start.Y,0)];
        for(int i=outward.Points.Length-1;i>=0;i--)
        {
            var point=outward.Points[i];
            if(point.Km<offset-.000001)points.Add(new(point.X,point.Y,offset-point.Km));
        }
        Points=[..points];
    }
    public SeaCourse TurnBack(double progress)=>new(this,Math.Clamp(progress,0,1));

    public int Sector(double progress)
    {
        int index=0;
        while(index<_changes.Length && progress*Length>=_changes[index])index++;
        return Waters[index];
    }

    public SeaPosition Position(double progress)
    {
        if(Points.Length==1)return new(Points[0].X,Points[0].Y,0,Waters[0]);
        double km=Math.Clamp(progress,0,1)*Length;
        int low=0,high=Points.Length-1;
        while(high-low>1)
        {
            int half=(low+high)/2;
            if(Points[half].Km<=km)low=half;
            else high=half;
        }
        var a=Points[low];var b=Points[high];
        double t=(km-a.Km)/Math.Max(.000001,b.Km-a.Km);
        double dx=b.X-a.X;
        if(Math.Abs(dx)>Width*.5)dx-=Math.Sign(dx)*Width;
        return new((a.X+dx*t+Width)%Width,a.Y+(b.Y-a.Y)*t,Math.Atan2(b.Y-a.Y,dx),Sector(progress));
    }
}
