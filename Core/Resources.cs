using static IronFront.Core.Catalog;

namespace IronFront.Core;

// Gross daily output in game units. Geography is immutable. Access, damage,
// imports, processing and the occupation penalty are applied by the simulation.
public readonly record struct Yield(double Oil, double Steel, double Rubber)
{
    public static Yield operator *(Yield y, double n) => new(y.Oil*n,y.Steel*n,y.Rubber*n);
    public static Yield operator +(Yield a, Yield b) => new(a.Oil+b.Oil,a.Steel+b.Steel,a.Rubber+b.Rubber);
    public string Summary => $"油 {Oil:0.#}   钢 {Steel:0.#}   胶 {Rubber:0.#}";
    public double Get(string item) => item switch { "oil"=>Oil, "steel"=>Steel, "rubber"=>Rubber, _=>0 };
}

// Every field and plant is already discounted for control, damage and
// disrupted access by the local industry survey. Programme yields therefore
// rise and fall with those sites. Only the scripted scenario editor can
// explicitly adjust a country’s starting endowment.
public readonly record struct CommodityOutput(double Fields,double Plants,double Projects,double Processing)
{
    public double Net=>Fields+Plants+Projects+Processing;
}

internal static class ResourceMap
{
    internal static Yield[] Load()
    {
        var sites=new Yield[Map.Length];
        var named=Rows("Sites").ToDictionary(row=>(row[0],row[1]));
        foreach(var n in Nations.Values)
        {
            int[] ids=Origins[n.Tag].Where(i=>Map[i].IsHub).ToArray();
            if(ids.Length==0)continue;
            Allocate("oil",n.Oil,'o');
            Allocate("steel",n.Steel,'s');
            Allocate("rubber",n.Rubber,'r');

            void Allocate(string item,int total,char flag)
            {
                if(total==0)return;
                double share;
                Dictionary<int,double> weights=[];
                if(named.Remove((n.Tag,item),out var row))
                {
                    share=int.Parse(row[2])*.01;
                    foreach(string pair in row.Skip(3))
                    {
                        var parts=pair.Split(',');
                        var id=ids.Single(i=>Map[i].Name==parts[0]);
                        weights.Add(id,int.Parse(parts[1]));
                    }
                    if(share is <0 or >1 || weights.Count==0 || weights.Values.Any(w=>w<=0))
                        throw new InvalidDataException("无效的资源权重 "+n.Tag+"/"+item);
                }
                else
                {
                    foreach(var i in ids)
                        if(Map[i].Flags.Contains(flag))weights.Add(i,1+Math.Sqrt(Map[i].Value));
                    share=weights.Count>0?.8:0;
                }
                double concentrated=Math.Max(1,weights.Values.Sum());
                // Small unlisted sources are distributed over inhabited areas.
                double diffuse=ids.Sum(i=>Math.Sqrt(Map[i].Value)+.6);
                foreach(int i in ids)
                {
                    double amount=total*(share*weights.GetValueOrDefault(i)/concentrated+
                        (1-share)*(Math.Sqrt(Map[i].Value)+.6)/diffuse);
                    sites[i]+=item switch {
                        "oil"=>new Yield(amount,0,0), "steel"=>new Yield(0,amount,0), _=>new Yield(0,0,amount)
                    };
                }
            }
        }
        if(named.Count>0)throw new InvalidDataException("未知的资源点 "+named.First().Key);
        return sites;
    }
}

public sealed partial class Simulation
{
    public static CommodityOutput SourceOutput(Country c,string item)
    {
        double fields,plants=0,projects=0,rate=0;
        switch(item)
        {
            case "oil":
                fields=Math.Max(0,c.BaseOil+c.OilDelta);
                plants=c.StoredOil;
                if(c.Has("oilfields"))projects=Math.Min(5,fields*.18+plants*.1);
                if(c.Has("refining"))rate=.20;
                break;
            case "steel":
                fields=Math.Max(0,c.BaseSteel+c.SteelDelta);
                if(c.Has("heavy"))projects=Math.Min(12,fields*.12);
                if(c.Has("metallurgy"))rate=.25;
                break;
            case "rubber":
                fields=Math.Max(0,c.BaseRubber+c.RubberDelta);
                if(c.Has("synthetic"))plants=c.RailStock;
                if(c.Has("investment"))projects=Math.Min(6,fields*.24);
                break;
            default:return default;
        }
        return new(fields,plants,projects,(fields+plants+projects)*rate);
    }

    public Yield Accessible(int id)
    {
        var p=Map[id];
        var r=R(id);
        bool home=IsCore(r.Control,id);
        double access=1;
        if(!home)
        {
            double repair=Limit((D-r.LastChange)/150.0);
            access=(r.Owner==r.Control?.62:.45)*(.42+.58*repair)*Limit(1-r.Resistance*.008);
        }
        var output=Deposits[id];
        if(home && Departures[id].Length!=0)output+=RouteLoss(id)*-1;
        return output*(access*Limit(1-r.Damage*.72));
    }

    // Foreign fuel dependence remains a strategic risk even with a full tank.
    // A projected offensive includes idle reserves, not just peacetime burn.
    public static double OilRisk(Country c)
    {
        double consumption=Math.Max(.1,c.Consumption*(c.AtWar?1:3.5));
        double dependency=Limit(1-Extraction(c,"oil")/consumption);
        double scarcity=1-Limit(c.Fuel/(consumption*140));
        return dependency*(.52+scarcity*.48);
    }
}
