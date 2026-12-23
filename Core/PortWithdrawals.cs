using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed record PortExit(int From,int To,int Divisions,int Ships,double Fuel,int Days,double Danger,string Issue)
{
    public bool Available=>Issue=="" && To>0;
    public string Summary=>Available?
        $"{Map[From].Name} → {Map[To].Name}   {Divisions} 师   {Ships} 艘   燃料 {Fuel:0}   约 {Days} 天   最高风险 {Danger:P0}":Issue;
}

public sealed partial class Simulation
{
    public PortExit SeaExit(Country side,int from,int to=0)=>SeaExit(side,from,to,
        side.Armies.Where(a=>a.At==from && !a.Afloat && !a.Withdrawing(D) && a.Strength>.00001).ToArray());
    private PortExit SeaExit(Country side,int from,int to,Army[] units)
    {
        PortExit No(string why)=>new(from,to,units.Sum(u=>u.Divisions),0,0,0,0,why);
        if(from<=0 || from>=Map.Length || !Map[from].Port || R(from).Port<=0 || !Friendly(side,from))
            return No("没有可用的撤离港口");
        if(units.Length==0)return No("港内没有可撤出的陆军");
        int ships=units.Sum(HullsRequired);
        if(side.Convoys+1e-6<ships)return No($"需要 {ships} 艘运输船，尚缺 {Math.Ceiling(ships-side.Convoys)} 艘");
        if(side.SeaAccess<.18)return No("海上封锁未解除");
        string obstacle="找不到有开放航线的接收港";
        PortExit? best=null;
        double price=double.PositiveInfinity;
        foreach(var port in Ports)
        {
            int tile=port.Id;
            if(tile==from || to!=0 && tile!=to || R(tile).Port==0 || !Allies(side,_holder[tile]) ||
                Map[from].Adjacent.Contains(tile) || Pinned(tile))continue;
            double km=SailingKm(side,from,tile);
            if(!double.IsFinite(km))continue;
            // Avoid putting the landing party on the other side of the
            // same pocket. Reject another active line unless ordered.
            if(to==0 && Map[tile].Adjacent.Any(n=>side.Hostile(_holder[n].Tag)))continue;
            double lower=km/370;
            if(lower>price)continue;
            var lift=InspectPassage(side,units[0],from,tile,evacuating:true);
            if(lift.Issue!=""){obstacle=lift.Issue;continue;}
            double cost=0;int days=0;
            foreach(var unit in units)
            {
                cost+=ShipFuel(HullsRequired(unit),km);
                days=Math.Max(days,SeaDays(side,unit,from,tile));
            }
            if(cost>side.Fuel){obstacle=$"没有足够燃料，前往{At(tile)}需 {cost:0}";continue;}
            double score=days+lift.Danger*24+(Controller(tile)==side?0:1.2)+(Connected(tile,side.Capital)?0:3);
            if(score>=price)continue;
            price=score;
            best=new(from,tile,units.Sum(a=>a.Divisions),ships,cost,days,lift.Danger,"");
        }
        return best??No(obstacle);
    }

    private void DepartUnderFire(Engagement e,Country side,Army unit,PortExit route,bool forced)
    {
        var record=e.Troops.Find(t=>t.Unit==unit.Id && t.Left<0);
        if(record!=null)record.Left=D;
        ResetOrder(unit);
        unit.Order=AI(side)?"auto":"hold";
        unit.Theatre=e.Attacker;unit.Prepared=0;
        unit.RegroupUntil=0;unit.LastRetreat=D;unit.LastMoved=D;unit.Route=[route.To];
        unit.Org=Limit(unit.Org-(forced?.27:.15),.04,1);
        // Store the passage before the enemy takes control of the quay.
        // Once at sea it follows the same route, losses and diversions as
        // every other troop convoy, even if the departure port is gone.
        var lift=InspectPassage(side,unit,route.From,route.To,evacuating:true);
        if(lift.Issue!="")throw new InvalidOperationException("撤离途中运输资源不一致");
        BoardShips(side,unit,lift,true);
        StartMarch(side,unit,route.To);
        e.Withdrawal+=unit.Divisions;
        e.Embarked+=unit.Divisions;
        e.Hulls+=lift.Ships;
        CargoChanged(side);
    }

    private Result SailOut(Engagement e,Country side,Army[] defenders,int port)
    {
        var route=SeaExit(side,e.To,port,defenders);
        if(!route.Available)return Result.No(route.Issue);
        foreach(var unit in defenders)DepartUnderFire(e,side,unit,route,false);
        RetireOrders();
        return Result.Yes("已登船撤出   "+route.Summary);
    }
}
