using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    private void InvalidateFreight(Country c)
    {
        _networks.Clear();
        _trunkLines.Remove(c.Tag);
    }

    private sealed record Trunk(int Day,int Revision,int Capital,HashSet<int> Connected);
    private readonly Dictionary<string,Trunk> _trunkLines=[];
    private readonly Queue<int> _trunkQueue=new();
    private bool YardConnection(Country c,int id)
    {
        if(!Connected(c.Capital,id))return false;
        if(R(id).Depot==0)return true;
        if(!_trunkLines.TryGetValue(c.Tag,out var trunk) || trunk.Day!=D ||
            trunk.Revision!=S.Revision || trunk.Capital!=c.Capital)
        {
            var reach=trunk?.Connected??[];reach.Clear();reach.Add(c.Capital);
            var open=_trunkQueue;open.Clear();
            open.Enqueue(c.Capital);
            while(open.TryDequeue(out int at))
                foreach(int next in Map[at].Adjacent)
                    if(_holder[next]==c && R(next).Rail>0 && R(next).Damage<.70 && reach.Add(next))
                        open.Enqueue(next);
            _trunkLines[c.Tag]=trunk=new(D,S.Revision,c.Capital,reach);
        }
        return trunk.Connected.Contains(id);
    }

    public sealed record WarehouseSite(int At,string Name,int RailNeeded,double Demand,double Capacity,
        double CurrentKm,double ProjectedKm,bool Exposed,double Value);

    public WarehouseSite[] WarehouseOptions(Country c)
    {
        var network=Network(c);
        var tree=LoadLines(c,network);
        var options=new List<WarehouseSite>();
        var sites=StaffFreight(c).Where(s=>s.At>0 && Controller(s.At)==c).ToArray();
        foreach(var s in sites)
        {
            int i=s.At;
            var r=R(i);
            if(i==c.Capital || r.Depot>0 || s.Demand<3 ||
                tree.Parent[i]==BySea || c.Building.Any(job=>job.At==i && job.Kind=="depot"))continue;
            int pending=c.Building.Count(job=>job.At==i && job.Kind=="rail");
            int gap=Math.Max(0,3-r.Rail-pending);
            double km=TransitKm(c,i);
            if(!double.IsFinite(km))continue;
            bool abroad=!Connected(c.Capital,i);
            int rail=Math.Max(3,r.Rail+pending);
            double quote=abroad?PortProjection(c,tree,network,i,rail):YardDistance(c,i,rail,true);
            if(!double.IsFinite(quote) || abroad && r.Damage>.48)continue;
            double projected=Math.Min(km,quote);
            double shortage=Limit(1-s.Share);
            double saving=Limit((km-projected)/440);
            if(shortage<.08 && saving<.20)continue;
            // A domestic trunk can release capacity on its approach.
            // An overseas relay still shares every upstream station.
            double shift=Limit(s.Demand/24);
            bool exposed=Map[i].Adjacent.Any(j=>c.Hostile(_holder[j].Tag));
            double value=(saving*(.6+shift)*20+shortage*(abroad?10:19)+shift*6)/
                (1+.46*gap)*(exposed?.41:1)*(1-.72*r.Damage);
            if(Map[i].IsHub)value+=1;
            options.Add(new(i,At(i),gap,s.Demand,s.Capacity,km,projected,exposed,value));
        }
        return options.OrderByDescending(s=>s.Value).ThenBy(s=>s.At).ToArray();
    }

    public Result BuildWarehouse(Country c,int at)
    {
        if(at<=0 || at>=Map.Length || Controller(at)!=c)return Result.No("需要控制仓库所在的地块");
        var r=R(at);
        if(r.Depot>0 || c.Building.Any(b=>b.At==at && b.Kind=="depot"))return Result.No("已经建有或正在修建补给仓库");
        int levels=Math.Max(0,3-r.Rail-c.Building.Count(b=>b.Kind=="rail" && b.At==at));
        if(c.Building.Count+levels+1>60)return Result.No($"队列需留出 {levels+1} 个位置");
        var before=CanBuild(c,"depot",at);
        if(!before.Ok)return before;
        if(levels>0)
        {
            var prep=Construct(c,"rail",at,levels);
            if(!prep.Ok)return prep;
        }
        c.Building.Add(new(){At=at,Kind="depot"});
        return Result.Yes($"{At(at)} · "+(levels>0?$"铺轨 ×{levels}，":"")+"补给仓库已加入队列");
    }

    // A stockless expedition can exhaust a whole army even when the
    // ports are open. Count only men ashore on a particular landmass.
    // A congested home front cannot justify yards on a different coast.
    private Dictionary<int,int> StrandedDistricts(Country side)
    {
        var distressed=new Dictionary<int,int>();
        if(!side.AtWar)return distressed;
        foreach(var unit in side.Armies)
        {
            if(unit.Afloat || unit.Withdrawing(D) || unit.Stocks>.60 || unit.Issued>=.56 ||
                Controller(unit.At)!=side || Connected(unit.At,side.Capital))continue;
            int district=Landmass(unit.At);
            distressed[district]=distressed.GetValueOrDefault(district)+unit.Divisions;
        }
        return distressed;
    }

    private void PlanWarehouse(Country c,int slots)
    {
        if(c.Building.Count>=slots || CivilCapacity(c)<9 || !c.AtWar && (c.Aim=="" || c.Pressure<.32) ||
            c.Building.Count(b=>b.Kind=="depot")>=Math.Max(1,slots/4))return;
        int limit=1+c.Divisions/22;
        int built=Lands(c.Tag).Count(i=>R(i).Depot>0);
        var stranded=StrandedDistricts(c);
        int extra=Math.Min(3,stranded.Values.Sum(x=>x/8));
        if(built>=limit+extra)return;
        foreach(var candidate in WarehouseOptions(c))
        {
            bool inlandShortage=stranded.GetValueOrDefault(Landmass(candidate.At))>=8 &&
                candidate.CurrentKm-candidate.ProjectedKm>=170 && !candidate.Exposed;
            if(candidate.Value<(inlandShortage?5.3:8) || built>=limit && !inlandShortage)continue;
            if(candidate.Exposed && candidate.RailNeeded>0)continue;
            if(candidate.RailNeeded+c.Building.Count>=slots)
            {
                // Concentrate the affordable portion of a relief project
                // here. Later decisions still have to pay for the yard.
                if(Connected(c.Capital,candidate.At) || candidate.RailNeeded==0 ||
                    c.Building.Any(job=>job.At==candidate.At))continue;
                int levels=inlandShortage?Math.Min(candidate.RailNeeded,slots-c.Building.Count):1;
                if(Construct(c,"rail",candidate.At,levels).Ok)break;
                continue;
            }
            if(BuildWarehouse(c,candidate.At).Ok)break;
        }
    }
}
