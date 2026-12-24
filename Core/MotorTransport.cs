using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed class Haulage
{
    public int Companies,Due,TravelDays,LastBusy;
    public bool Returning,Arrived;
    public double Vehicles;
}

public sealed record MotorPost(int At,string Place,int Companies,int Trucks,int Days,string Stage,
    double Capacity,double Fuel,bool Connected);

public sealed record LiftEstimate(int At,int Days,int Available,double ExtraCapacity,double Fuel,string Reason);

public sealed partial class Simulation
{
    public const int LorriesPerCompany=120;
    private static int MotorFleet(Country c)
    {
        int count=0;
        foreach(var p in c.Columns.Values)count+=(int)Math.Round(p.Vehicles);
        return count;
    }
    private static double LorryFuel(Country c)=>c.Has("motorpool")?.00169:.00215;
    public static double TransportFuel(Country c)=>MotorFleet(c)*LorryFuel(c);

    // A truck company ferries loads around the handling bottleneck at one
    // station. It cannot replace any upstream yard, port or sea crossing.
    private double RoadHandling(Country c,int at,int parent)
    {
        if(parent==BySea || !c.Columns.TryGetValue(at,out var column) || column.Returning || !column.Arrived || !Connected(c.Capital,at))return 0;
        return column.Vehicles*HaulRate(c,at);
    }
    private double HaulRate(Country c,int at)
    {
        var cell=R(at);
        double terrain=1/Math.Sqrt(Math.Max(1,Map[at].Difficulty));
        double road=(.89+.02*cell.Rail)*(1-.45*cell.Damage)*(.45+.55*WeatherFactor(c,at));
        double fuel=Limit((FuelReadiness(c,7)-.06)/.94);
        return .087*road*terrain*fuel*(c.Has("motorpool")?1.16:1);
    }
    public LiftEstimate EstimateLift(Country c,int at)
    {
        int days=2+(int)Math.Ceiling(Distance(c.Capital,at)/(c.Has("motorpool")?195:155));
        int count=(int)Math.Min(3,Math.Min(c.Trucks/LorriesPerCompany,c.Fuel/3));
        string reason=Controller(at)!=c?"需要控制该站":!Connected(c.Capital,at)?"缺少通往总仓库的陆路":
            c.Columns.ContainsKey(at)?"该站已有车队":c.Trucks<LorriesPerCompany?"库存卡车不足":
            c.Fuel<3 || FuelReadiness(c,7)<.22?"缺少运输燃料":"";
        return new(at,days,reason.Length==0?count:0,LorriesPerCompany*HaulRate(c,at),LorriesPerCompany*LorryFuel(c),reason);
    }
    public MotorPost? PostStatus(Country c,int at)
    {
        if(!c.Columns.TryGetValue(at,out var post))return null;
        bool linked=Connected(c.Capital,at);
        int days=Math.Max(0,post.Due-D);
        string stage=!linked?"交通中断":post.Returning?"返程":days>0?"调往车站":"疏运中";
        int count=(int)Math.Round(post.Vehicles);
        double work=linked?RoadHandling(c,at,0):0;
        return new(at,At(at),post.Companies,count,days,stage,work,count*LorryFuel(c),linked);
    }

    public Result Dispatch(Country c,int at,int companies)
    {
        if(at<=0 || at>=Map.Length || Controller(at)!=c)return Result.No("只能向本国控制的地块调派车队");
        if(companies is <0 or >3)return Result.No("请输入 1 至 3 个运输连，0 为撤回");
        if(!Connected(c.Capital,at))return Result.No("车队需要通往总仓库的本国陆路");
        if(c.Columns.TryGetValue(at,out var existing))
        {
            if(companies>0)return Result.No("该处已有命令。请先撤回原车队");
            if(existing.Returning)return Result.No("车队已经在返程途中");
            existing.Returning=true;
            int spent=existing.TravelDays-Math.Max(0,existing.Due-D);
            existing.Due=D+Math.Max(1,existing.Arrived?existing.TravelDays:spent);
            CargoChanged(c);
            return Result.Yes($"{At(at)}车队开始返程，约 {existing.Due-D} 天后入库");
        }
        if(companies==0)return Result.No("该站没有车队");
        int trucks=companies*LorriesPerCompany;
        if(c.Trucks<trucks)return Result.No($"需要 {trucks} 辆库存卡车");
        if(c.Fuel<companies*3 || FuelReadiness(c,7)<.22)return Result.No("没有足够燃料派出运输连");
        int days=EstimateLift(c,at).Days;
        c.Trucks-=trucks;c.Fuel-=companies*3;
        // Reuse the same dispatch order after reloading a dictionary with
        // removed entries. A recycled slot must not move today's lorries
        // ahead of older calls for fuel.
        if(c.Columns.Count>0)c.Columns=new(c.Columns);
        c.Columns.Add(at,new(){Companies=companies,Due=D+days,TravelDays=days,LastBusy=D+days,Vehicles=trucks});
        return Result.Yes($"{At(at)} · {companies} 个运输连已出发，约 {days} 天后抵达");
    }

    private void DriveColumns(Country c)
    {
        if(c.Columns.Count==0)return;
        List<int>? complete=null;
        foreach(var (at,group) in c.Columns)
        {
            if(!Connected(c.Capital,at))
            {
                if(group.Returning || !group.Arrived)group.Due++;
                c.Ledger.Wear+=new EquipmentLot(Trucks:group.Vehicles*.002);
                group.Vehicles*=.998;
                continue;
            }
            if(group.Due>D)continue;
            if(group.Returning)
            {
                c.Trucks+=group.Vehicles;
                (complete??=[]).Add(at);continue;
            }
            group.Arrived=true;
            double wear=(.00053+.0015*R(at).Damage+.001*(1-WeatherFactor(c,at)))*(c.Has("repair")?.68:1);
            c.Ledger.Wear+=new EquipmentLot(Trucks:group.Vehicles*wear);
            group.Vehicles*=1-wear;
        }
        if(complete!=null)foreach(int at in complete)c.Columns.Remove(at);
    }
    private void LoseColumns(Country from,int at,Country next)
    {
        if(!from.Columns.Remove(at,out var group))return;
        if(!group.Arrived)from.Trucks+=group.Vehicles;
        else if(from.Hostile(next.Tag))
        {
            if(from.Ledger.Recording)from.Ledger.Combat+=new EquipmentLot(Trucks:group.Vehicles);
            next.Trucks+=group.Vehicles*.22;
        }
        else from.Trucks+=group.Vehicles;
    }

    private void RouteColumns(Country c)
    {
        if(!AI(c) || !Every(c,12) || c.Columns.Count==0 && (c.Trucks<LorriesPerCompany ||
            !c.AtWar && (c.Aim=="" || c.Pressure<.4)))return;
        bool active=c.AtWar || c.Aim!="" && c.Pressure>.4;
        var stops=StaffFreight(c).ToArray();
        foreach(var node in stops)
        {
            if(c.Columns.TryGetValue(node.At,out var column) &&
                node.Demand>(node.Capacity-node.MotorCapacity)*.8)column.LastBusy=D;
        }
        foreach(var (at,column) in c.Columns)
            if(!column.Returning && (!active || D-column.LastBusy>35 || FuelReadiness(c,12)<.25 ||
               column.Vehicles<column.Companies*LorriesPerCompany*.63))Dispatch(c,at,0);
        if(!active || FuelReadiness(c,14)<.55 || c.FuelFulfilled<.89)return;
        double stock=c.Trucks-Math.Max(170,c.Divisions*10+Missing(c.Armies).Trucks*.66);
        int allowance=Math.Min((int)(stock/LorriesPerCompany),
            (int)((c.Divisions*48+240-MotorFleet(c))/LorriesPerCompany));
        int actions=0;
        foreach(var stop in stops)
        {
            if(stop.Share>.9 || allowance<=0 || actions>=5)break;
            if(stop.At==0 || c.Columns.ContainsKey(stop.At) || stop.Shortage<2.2 || !Connected(c.Capital,stop.At))continue;
            int teams=Math.Min(allowance,Math.Clamp((int)Math.Ceiling(stop.Shortage/10.0),1,3));
            if(!Dispatch(c,stop.At,teams).Ok)continue;
            allowance-=teams;actions++;
        }
    }
}
