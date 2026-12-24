using static IronFront.Core.Catalog;

namespace IronFront.Core;

// Saved together with the invoice. Later losses, conquered hubs or a closed
// strait must not rewrite the itinerary on a completed bill of lading.
public sealed record Waybill(int Day,string Route,double Efficiency,double Km,int[] Stations,int[] Waters,
    double Loaded,double Received,double Payment,double ExporterHulls,double ImporterHulls,string Constraint,int At,int Origin=0,int Destination=0)
{
    public double Hulls=>ExporterHulls+ImporterHulls;
    public string RelayName { get; init; }="";
    public int[] RelayTrack { get; init; }=[];
    public int[] RelayStops { get; init; }=[];
    public double RoadKm { get; init; }
    [System.Text.Json.Serialization.JsonIgnore] public string Status=>Constraint!=""?Constraint+(At>0?" · "+Map[At].Name:""):
        Loaded>Received+.001?"在途损失 "+(Loaded-Received).ToString("0.##"):"足额交付";
    public string Itinerary()
    {
        string trace=RelayStops.Length>0?string.Join(" → ",RelayStops.Select(i=>Map[i].Name)):"";
        if(Waters.Length>0 && Stations.Length==2)return Map[Stations[0]].Name+" → "+
            string.Join(" → ",Waters.Select(i=>Oceans.Waters[i].Name))+" → "+(trace==""?Map[Stations[1]].Name:trace);
        if(trace!="")return trace;
        if(Stations.Length==0)return "无可用线路";
        return string.Join(" → ",Stations.Select(i=>Map[i].Name));
    }
}

public sealed partial class Simulation
{
    // Tonnage relative to one unit of raw metal. Rifles travel in crates.
    // Equipment and resources compete for exactly the same loading space.
    public static double CargoWeight(string item)=>item switch
    {
        "guns"=>.005,"tanks"=>.73,"trucks"=>.22,"planes"=>.34,"rubber"=>.56,
        "oil"=>.94,"steel"=>1,"coal"=>1.24,_=>0
    };

    private sealed class FreightQuota(double capacity,string reason,int at=0)
    {
        internal double Left=Math.Max(0,capacity),Asked;
        internal readonly string Reason=reason;
        internal readonly int At=at;
        internal double Ratio=>Asked<=Left || Asked<=0?1:Left/Asked;
    }
    private sealed class Consignment(Relation deal,Country source,Country target,FreightPath route)
    {
        internal readonly Relation Deal=deal;
        internal readonly Country Source=source,Target=target;
        internal readonly FreightPath Route=route;
        internal readonly double Space=CargoWeight(deal.Goods);
        internal readonly List<(FreightQuota quota,double unit)> Uses=new(6);
        internal FreightQuota? Outbound,Inbound;
        internal double Loaded,Added,FromHulls,ToHulls,FromBid,ToBid;
        internal double Pending=>Math.Max(0,Deal.Amount-Loaded);
        internal string Stop="";
        internal int At;

        internal void Request()
        {
            double request=Pending;
            foreach(var claim in Uses)claim.quota.Asked+=request*claim.unit;
            if(Outbound==null || Inbound==null)return;
            double total=Outbound.Left+Inbound.Left;
            if(total<1e-8){FromBid=ToBid=0;return;}
            double hulls=request*Space*Route.HullsPerLoad;
            FromBid=hulls*(Outbound.Left/total);
            ToBid=hulls-FromBid;
            Outbound.Asked+=FromBid;Inbound.Asked+=ToBid;
        }
        internal bool Load()
        {
            double amount=Pending;
            double limit=1;
            foreach(var claim in Uses)
            {
                double part=claim.quota.Ratio;
                if(part>=limit)continue;
                limit=part;Stop=claim.quota.Reason;At=claim.quota.At;
            }
            if(Outbound!=null && Inbound!=null)
            {
                double outOffer=FromBid*Outbound.Ratio,inOffer=ToBid*Inbound.Ratio;
                double needed=amount*Space*Route.HullsPerLoad;
                double fraction=needed>0?(outOffer+inOffer)/needed:0;
                if(fraction+1e-10<limit)
                {
                    limit=fraction;Stop="运力不足";At=0;
                }
                double take=Math.Min(1,limit/Math.Max(1e-12,fraction));
                FromBid=outOffer*take;ToBid=inOffer*take;
            }
            amount*=limit;
            Loaded+=amount;Added=amount;
            if(FromBid>0)FromHulls+=FromBid;
            if(ToBid>0)ToHulls+=ToBid;
            return amount>1e-8;
        }
        internal Waybill Invoice(int day)
        {
            double amount=Math.Min(Loaded,Deal.Amount);
            double received=amount*Route.Efficiency;
            double paid=Deal.Kind=="trade"?received*ImportPrice:0;
            if(amount>=Deal.Amount-.00001){Stop="";At=0;}
            int[] stations=Route.Sea?Route.Stations.Take(2).Select(s=>s.From).ToArray():
                Route.RelayStops.Length>1?[Route.RelayStops[0],Route.RelayStops[^1]]:
                Route.Stations.SelectMany(s=>new[]{s.From,s.To}).ToArray();
            return new(day,Route.Name,Route.Efficiency,Route.Km,stations,Route.Seas,amount,received,paid,FromHulls,ToHulls,Stop,At,Source.Capital,Target.Capital)
            {RelayName=Route.RelayName,RelayTrack=Route.RelayTrack,RelayStops=Route.RelayStops,RoadKm=Route.RoadKm};
        }
    }

    private bool ValidShipment(Relation r,int day)
    {
        var a=C(r.A);var b=C(r.B);
        if(!a.Active || !b.Active || a.Hostile(b.Tag) || r.Until>=0 && day>=r.Until)return false;
        if(r.Kind=="trade" && Refuses(b,a,r.Goods))return false;
        if(r.Kind=="aid" && r.Goods=="oil" && RestrictsOil(a,b))return false;
        return !r.Relief || b.AtWar && Allies(a,b) && day-r.Start<60 &&
            a.Stock(r.Goods)>=r.Amount*10 && (day-r.Start<=10 || r.Average>=r.Amount*.1);
    }

    private static int CompareCargo(Consignment x,Consignment y)
    {
        int first=x.Source.Index.CompareTo(y.Source.Index);
        if(first!=0)return first;
        int second=x.Target.Index.CompareTo(y.Target.Index);
        if(second!=0)return second;
        int product=string.CompareOrdinal(x.Deal.Goods,y.Deal.Goods);
        return product!=0?product:string.CompareOrdinal(x.Deal.Kind,y.Deal.Kind);
    }

    // Allocate against opening balances. Every constraint in a pass sees the
    // same bids, then all shipments post together. A later pass reallocates
    // space left unused by another constraint. No incoming payment or import
    // can be pledged onward until the next day.
    private List<Consignment> RouteOrders(int day,Relation? extra=null,AidRelay? trial=null)
    {
        var all=new List<Consignment>(S.Agreements.Count+1);
        var stock=new Dictionary<(int,string,bool),FreightQuota>();
        var terminals=new Dictionary<(int,int),FreightQuota>();
        var corridors=new Dictionary<string,FreightQuota>();
        var money=new FreightQuota?[Nations.Count];
        var hulls=new FreightQuota?[Nations.Count];
        FreightQuota ShippingPool(Country side)=>hulls[side.Index]??=
            new FreightQuota(side.Convoys-MilitaryConvoys(side),"运力不足");
        // All goods quoted in one clearing see the same opening network.
        // Recompute the next time, even for another preview on this day.
        var routes=new Dictionary<(int,int),FreightPath>();
        FreightPath Direct(Country from,Country to)
        {
            var key=(from.Index,to.Index);
            if(!routes.TryGetValue(key,out var path))
                routes.Add(key,path=Freight.Path(from,to,extra!=null));
            return path;
        }
        void Add(Relation deal)
        {
            if(deal.Kind is not ("trade" or "aid"))return;
            bool trade=deal.Kind=="trade";
            var from=C(trade?deal.B:deal.A);var to=C(trade?deal.A:deal.B);
            var relay=deal.Relay==""?null:deal==extra && trial!=null?trial:
                RegionalAidRoutes(from,to).FirstOrDefault(r=>r.Code==deal.Relay);
            var path=deal.Relay==""?Direct(from,to):
                relay==null?FreightPath.Closed with{Failure="中转许可或通行条件失效",
                    RelayName=deal.Freight is {RelayName.Length:>0} prior?prior.RelayName:deal.Relay}:
                RelayPath(from,to,relay);
            var job=new Consignment(deal,from,to,path);
            all.Add(job);
            if(path.Efficiency<=0){job.Stop=path.Failure;job.At=path.BlockedAt;return;}
            string item=deal.Goods;
            if(trade && from.Tag=="SWE" && to.Tag=="GER" && item=="steel" && NorthernOreShare() is <.99999 and var quotaShare)
                job.Uses.Add((new FreightQuota(deal.Amount*quotaShare,"北方矿运受阻",1072),1));
            double available=from.Stock(item);
            var key=(from.Index,item,false);
            if(!stock.TryGetValue(key,out var depot))stock.Add(key,depot=new(available,"供货不足"));
            job.Uses.Add((depot,1));
            if(trade)
            {
                // Commercial exports protect five days of home use. An
                // explicit aid order may draw on the emergency reserve.
                var commercial=(from.Index,item,true);
                if(!stock.TryGetValue(commercial,out var quota))
                    stock.Add(commercial,quota=new(available-Demand(from,item)*5,"供货不足"));
                job.Uses.Add((quota,1));
                var fund=money[to.Index]??=new(to.Bank,"货款不足");
                job.Uses.Add((fund,path.Efficiency*ImportPrice));
            }
            if(relay!=null)
            {
                if(!corridors.TryGetValue(relay.Code,out var allotment))
                    corridors.Add(relay.Code,allotment=new(path.RelayCapacity,"中转线路满载",relay.Stops[0]));
                job.Uses.Add((allotment,job.Space));
            }
            foreach(var stop in path.Stations)
            {
                if(!terminals.TryGetValue(stop.Key,out var slot))
                    terminals.Add(stop.Key,slot=new(stop.Capacity,stop.From==stop.To?"港口拥堵":"铁路拥堵",stop.From));
                job.Uses.Add((slot,job.Space));
            }
            if(!path.Sea)return;
            job.Outbound=ShippingPool(from);job.Inbound=ShippingPool(to);
        }
        foreach(var deal in S.Agreements)
            if(extra==null || ValidShipment(deal,day))Add(deal);
        if(extra!=null && !S.Agreements.Contains(extra))Add(extra);
        all.Sort(CompareCargo);
        var pending=all.Where(job=>job.Route.Efficiency>0).ToList();
        for(int round=0;pending.Count>0 && round<=all.Count+1;round++)
        {
            foreach(var job in pending)job.Request();
            bool progress=false;
            foreach(var job in pending)progress|=job.Load();
            if(!progress)break;
            foreach(var job in pending)
            {
                foreach(var claim in job.Uses)claim.quota.Asked=0;
                if(job.Outbound!=null && job.Inbound!=null)
                {
                    job.Outbound.Left=Math.Max(0,job.Outbound.Left-job.FromBid);
                    job.Inbound.Left=Math.Max(0,job.Inbound.Left-job.ToBid);
                    job.Outbound.Asked=job.Inbound.Asked=0;
                }
            }
            foreach(var job in pending)
                foreach(var claim in job.Uses)
                    claim.quota.Left=Math.Max(0,claim.quota.Left-job.Added*claim.unit);
            pending.RemoveAll(job=>job.Pending<1e-8 || job.Uses.Any(p=>p.quota.Left<1e-9) ||
                job.Outbound!=null && job.Inbound!=null && job.Outbound.Left+job.Inbound.Left<1e-9);
        }
        return all;
    }

    public Waybill? QuoteFreight(Relation proposed)
    {
        if(proposed.A==proposed.B || !S.Countries.ContainsKey(proposed.A) || !S.Countries.ContainsKey(proposed.B) ||
            proposed.Kind is not ("trade" or "aid") || proposed.Amount<=0 || !double.IsFinite(proposed.Amount) ||
            CargoWeight(proposed.Goods)==0 || !ValidShipment(proposed,D+1))return null;
        return RouteOrders(D+1,proposed).FirstOrDefault(x=>x.Deal==proposed)?.Invoice(D+1);
    }

    private void Trade()
    {
        foreach(var c in Active)c.Imports=c.Exports=c.AidGuns=c.AidFuel=0;
        if(S.Agreements.Count==0)return;
        for(int n=S.Agreements.Count-1;n>=0;n--)
            if(!ValidShipment(S.Agreements[n],D))Cancel(S.Agreements[n]);
        foreach(var job in RouteOrders(D))
        {
            var r=job.Deal;var from=job.Source;var to=job.Target;
            var bill=r.Freight=job.Invoice(D);
            r.Route=bill.Route;r.Shipped=bill.Loaded;r.Delivered=bill.Received;
            r.Average=D-r.Start<=1?r.Delivered:r.Average*.945+r.Delivered*.055;
            from.AddStock(r.Goods,-Math.Min(r.Shipped,from.Stock(r.Goods)));
            to.AddStock(r.Goods,r.Delivered);
            if(r.Kind=="trade")
            {
                to.Bank=Math.Max(0,to.Bank-bill.Payment);from.Bank+=bill.Payment;
                from.Exports+=r.Delivered;to.Imports+=r.Delivered;
            }
            else
            {
                from.Ledger.Outward+=EquipmentLot.For(r.Goods,r.Shipped);
                to.Ledger.Inward+=EquipmentLot.For(r.Goods,r.Delivered);
                if(r.Goods=="oil")to.AidFuel+=r.Delivered;
                else if(r.Goods=="guns")to.AidGuns+=r.Delivered;
            }
        }
    }
}
