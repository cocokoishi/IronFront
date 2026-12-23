using static IronFront.Core.Catalog;
namespace IronFront.Core;

// One site's throughput may depend on several independent corridors. Only
// the assigned fraction is at risk. Losing two nodes in the same corridor
// cannot remove the same cargo twice.
public sealed record Corridor(string Tag,string Name,string Goods,int Source,double Share,int[] Hubs)
{
    public double Gross=>Deposits[Source].Get(Goods)*Share;

    public static Corridor[] Load()
    {
        var paths=Rows("Corridors").Select(row=>
        {
            int Locate(string name)=>Origins[row[0]].Single(i=>Map[i].Name==name);
            return new Corridor(row[0],row[1],row[2],Locate(row[3]),int.Parse(row[4])*.01,
                row[5].Split(',').Select(Locate).ToArray());
        }).ToArray();
        if(paths.Any(p=>p.Gross<=0 || p.Hubs.Length==0 || p.Hubs.Contains(p.Source)) ||
            paths.GroupBy(p=>(p.Source,p.Goods)).Any(g=>g.Sum(p=>p.Share)>1.000001))
            throw new InvalidDataException("运输通道或份额无效");
        return paths;
    }
    public static Corridor[][] Index(Corridor[] paths,bool sources)
    {
        var groups=Map.Select(_=>new List<Corridor>()).ToArray();
        foreach(var path in paths)
            if(sources)groups[path.Source].Add(path);
            else foreach(int i in path.Hubs)groups[i].Add(path);
        return groups.Select(g=>g.ToArray()).ToArray();
    }
}

public sealed partial class Simulation
{
    public double Throughput(Corridor route)
    {
        if(R(route.Source).Control!=route.Tag)return 0;
        double flow=1;
        foreach(int i in route.Hubs)
        {
            var r=R(i);
            if(r.Control!=route.Tag && !Allies(C(route.Tag),Controller(i)))return 0;
            flow=Math.Min(flow,(1-.68*r.Damage)*Limit(1-r.Resistance*.006));
        }
        return flow;
    }

    private Yield RouteLoss(int id)
    {
        double oil=0,steel=0,rubber=0,coal=0;
        foreach(var path in Departures[id])
        {
            double amount=path.Gross*(1-Throughput(path));
            switch(path.Goods)
            {
                case "oil":oil+=amount;break;
                case "steel":steel+=amount;break;
                case "rubber":rubber+=amount;break;
                case "coal":coal+=amount;break;
            }
        }
        return new(oil,steel,rubber,coal);
    }

    public Yield Passing(int id)
    {
        double oil=0,steel=0,rubber=0,coal=0;
        foreach(var path in Junctions[id])
        {
            double amount=path.Gross*Throughput(path);
            switch(path.Goods)
            {
                case "oil":oil+=amount;break;
                case "steel":steel+=amount;break;
                case "rubber":rubber+=amount;break;
                case "coal":coal+=amount;break;
            }
        }
        return new(oil,steel,rubber,coal);
    }
}
