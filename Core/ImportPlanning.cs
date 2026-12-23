using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    // A buyer can see its own waybills and request a quote. Nominal
    // exports in a third country say nothing about the marginal amount
    // that can cross an already oversubscribed transit station.
    private bool DiversifyFuel(Country buyer,List<Relation> contracts,double shortage)
    {
        if(!buyer.AtWar || buyer.Fuel>=buyer.Consumption*25 || shortage<.5)return false;
        var delayed=contracts.Where(r=>D-r.Start>=52 && r.Average<r.Amount*.67 &&
            r.Freight is { Constraint:"铁路拥堵" or "港口拥堵" or "运力不足" } && S.Agreements.Contains(r)).ToArray();
        if(delayed.Length==0)return false;
        var crowded=delayed.Where(r=>r.Freight!.At>0).Select(r=>r.Freight!.At).ToHashSet();
        double freed=0;
        var reductions=new List<(Relation Deal,double Original,double Rate)>();
        foreach(var deal in delayed)
        {
            // Keep enough headroom for the observed flow. An invoice
            // already settled for today can never exceed its order.
            double floor=Math.Max(deal.Shipped,deal.Average*1.25);
            double rate=Math.Max(8,8*SlotCost("oil",floor));
            if(rate>=deal.Amount)continue;
            reductions.Add((deal,deal.Amount,rate));
            freed+=SlotCost("oil",deal.Amount)-SlotCost("oil",rate);
        }
        double ceiling=Math.Min(ContractSlots(buyer),Math.Ceiling(buyer.Factories*.42));
        double room=ceiling-buyer.TradeSlots+freed;
        if(room<1)return false;
        var quotes=new List<(Country Source,double Rate,double Worth)>();
        double cap=Math.Min(32,Math.Min(room*8,shortage*1.1));
        foreach(var seller in Active)
        {
            if(seller==buyer || Refuses(seller,buyer,"oil") || contracts.Any(d=>d.B==seller.Tag))continue;
            double amount=Math.Floor(10*Math.Min(cap,Offered(seller,"oil")))/10;
            if(amount<.5)continue;
            var path=Freight.Path(seller,buyer,false);
            if(path.Efficiency<.20 || path.Stations.Any(g=>crowded.Contains(g.From) || crowded.Contains(g.To)))continue;
            double space=path.Stations.Length==0?amount:Math.Min(amount,path.Stations.Min(g=>g.Capacity)/CargoWeight("oil"));
            double trust=(Allies(seller,buyer)?1.14:1)*(.94+seller.Opinion(buyer.Tag)*.002);
            double score=space*path.Efficiency*trust/(1+path.Km/32000);
            quotes.Add((seller,amount,score));
        }
        Country? source=null;
        double best=0,quantity=0;
        // Limit full shared-infrastructure quotations to the best few
        // feasible bids. They consume no goods, hulls, money or time.
        foreach(var offer in quotes.OrderByDescending(q=>q.Worth).Take(3))
        {
            var probe=new Relation{A=buyer.Tag,B=offer.Source.Tag,Goods="oil",Kind="trade",Amount=offer.Rate};
            var receipt=QuoteFreight(probe);
            if(receipt==null || receipt.Received<Math.Max(.5,offer.Rate*.45))continue;
            double score=offer.Worth*receipt.Received/offer.Rate;
            if(score<=best)continue;
            best=score;source=offer.Source;
            quantity=Math.Min(offer.Rate,8*SlotCost("oil",receipt.Loaded));
        }
        if(source==null)return false;
        foreach(var change in reductions)change.Deal.Amount=change.Rate;
        buyer.TradeSlots-=freed;
        if(Buy(buyer,source,"oil",quantity).Ok)return true;
        foreach(var change in reductions)change.Deal.Amount=change.Original;
        buyer.TradeSlots+=freed;
        return false;
    }
}
