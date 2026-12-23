using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed record CampaignWindow(string Actor,string Target,int Staging,int[] Approach,int Distance,
    int Ready,int Needed,int Horizon,double Delivery,double Roads,double Seasonal,double ReserveDays,
    double FuelDemand,double AssuredOil,string Wait)
{
    public bool Available=>Wait=="";
    public string Summary=>Staging==0?Wait:
        $"{Map[Staging].Name}方向   可战 {Ready}/{Needed} 师   到货 {Delivery:P0}   "+
        $"{Horizon} 天道路展望 {Seasonal:P0}   燃料 {(ReserveDays>=365?"一年以上":$"{ReserveDays:0} 天")}";
}

public sealed partial class Simulation
{
    // Seasonal probabilities only. A command on the first of the month
    // cannot know when the next storm will occur. Use the same climate
    // function used by Weather with equally likely moisture bands.
    public static double SeasonalRoads(Country side,int at,DateOnly start,int horizon)
    {
        if(horizon<=0 || horizon>365 || at<=0 || at>=Map.Length)
            throw new ArgumentOutOfRangeException(nameof(horizon));
        var day=start;
        int left=horizon;
        double total=0;
        while(left>0)
        {
            int span=Math.Min(left,DateTime.DaysInMonth(day.Year,day.Month)-day.Day+1);
            double ease=0;
            for(int wet=0;wet<=100;wet++)
                ease+=WeatherFactor(side,at,Conditions(Map[at],day.Month,wet));
            total+=span*ease/101;
            left-=span;
            if(left>0)day=day.AddDays(span);
        }
        return Limit(total/horizon);
    }

    // Use the same net fuel outlook for a land offensive or a fleet
    // sailing away from home. Future adversaries are unreliable suppliers.
    private (double demand,double assured,double days) CampaignFuel(Country actor,Country target)
    {
        var use=FuelUse(actor);
        double demand=(use.Total-use.Civil)*(actor.AtWar?1.22:4.05)+use.Civil;
        double assured=Extraction(actor,"oil");
        foreach(var deal in S.Agreements)
        {
            if(deal.Goods!="oil")continue;
            bool receiving=deal.Kind=="trade"?deal.A==actor.Tag:deal.Kind=="aid" && deal.B==actor.Tag;
            string other=deal.A==actor.Tag?deal.B:deal.A;
            if(!receiving)
            {
                if(deal.A==actor.Tag || deal.B==actor.Tag)assured-=Math.Max(0,deal.Shipped);
                continue;
            }
            if(other==target.Tag || Allies(C(other),target) || C(other).Guarantees.Contains(target.Tag))continue;
            assured+=Math.Max(0,deal.Average)*(deal.Route=="陆运"?.91:.58);
        }
        assured=Math.Max(0,assured);
        double days=assured>=demand?365:Math.Min(365,actor.Fuel/(demand-assured));
        return (demand,assured,days);
    }

    // Compare overland options from the actual assembly areas. A route is
    // provisional. No frontline is moved, foreign order inspected, fuel
    // spent, or combat outcome sampled by this report.
    public CampaignWindow StudyCampaign(Country actor,Country target)
    {
        CampaignWindow Stop(string reason)=>new(actor.Tag,target.Tag,0,[],0,0,0,0,0,0,0,0,0,0,reason);
        if(actor==target || !actor.Active || !target.Active)return Stop("请选择两个仍能独立行动的政权");
        var edges=ContactLine(actor,target);
        if(edges.Count==0)return Stop("没有相接的陆路，需要运输船与登陆基地");
        var units=actor.Armies.Where(u=>u.Strength>=.48 && u.Org>=.47 && u.Usable>=.65 &&
            u.RestUntil<=D && !InTransit(u) && !u.Regrouping(D) && !InAction(u.Id) && !Pinned(u.At) &&
            (u.Theatre==target.Tag || !actor.Hostile(u.Theatre) || !AI(actor))).ToArray();
        int start=0,next=0;
        double best=double.PositiveInfinity;
        foreach(int field in edges.Select(e=>e.From).Distinct())
        {
            if(!double.IsFinite(TransitKm(actor,field)))continue;
            double divisions=0;
            foreach(var u in units)
            {
                double km=Distance(field,u.At);
                if(km>275)continue;
                divisions+=u.Divisions*(1-km/300)*u.Supply;
            }
            double approach=double.PositiveInfinity;
            int entry=0;
            foreach(int tile in Map[field].Adjacent)
            {
                if(Controller(tile)!=target)continue;
                double resistance=BreachCost(field,tile)+Distance(tile,target.Capital);
                if(resistance>=approach)continue;
                approach=resistance;entry=tile;
            }
            double cost=approach+(1-SupplyAt(actor,field))*275-
                Math.Min(38,divisions)*5-R(field).Rail*6;
            if(cost>=best)continue;
            best=cost;start=field;
            next=entry;
        }
        if(start==0)return Stop("现有边境集结地均已断供");
        TraceAxis(target,start,3800,target.Capital);
        int[] path=AxisPath(start,target.Capital);
        if(path.Length==0)path=[next];
        int distance=(int)Math.Round(double.IsFinite(_roadDistance[target.Capital])?
            _roadDistance[target.Capital]:Distance(start,target.Capital)*1.31);
        int horizon=Math.Clamp(24+distance/14,35,110);
        double front=0,average=0;
        int samples=Math.Min(path.Length,9);
        for(int i=0;i<samples;i++)
        {
            int tile=path[i];
            front+=WeatherFactor(actor,tile);
            average+=SeasonalRoads(actor,tile,Date,horizon);
        }
        front/=samples;average/=samples;
        int ready=0;
        var staging=LandApproaches(actor,edges,250);
        double cargo=0;
        foreach(var unit in units)
        {
            if(!staging.Contains(unit.At))continue;
            if(unit.Supply<.38 || unit.Issued<.29 && unit.Stocks<2)continue;
            ready+=unit.Divisions;
            cargo+=unit.Divisions*(.70*unit.Issued+.30*Limit(unit.Stocks/4));
        }
        var enemy=Intelligence(actor,target);
        int min=(int)Math.Ceiling(Math.Min(actor.Divisions*.44,Math.Max(5,enemy.Divisions.Estimate*.59)));
        min=Math.Max(1,min);
        double supply=ready>0?cargo/ready:0;
        var (demand,assured,days)=CampaignFuel(actor,target);
        double minRoad=distance>=570?.855:.835;
        string wait=ready<min?$"集结尚缺 {min-ready} 个可战师":
            supply<.48?"集结军需不足，等待补给或改道":
            days<Math.Min(horizon*.59,46)?"预期燃料库存不足以支撑第一阶段":
            front<.80?$"前沿{Weather(path[0])}，道路暂时不利于展开":
            average<minRoad?"未来数周的泥泞、低温或季风将阻滞后续部队":"";
        return new(actor.Tag,target.Tag,start,path,distance,ready,min,horizon,supply,front,average,
            days,demand,assured,wait);
    }
}
