using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    public static readonly string[] Raw = ["oil","steel","rubber","coal"];
    public static string Goods(string g) => g switch
    {
        "oil" or "fuel"=>"燃料","steel"=>"钢铁","rubber"=>"橡胶","coal" or "basecoal"=>"煤炭","guns"=>"步兵装备","trucks"=>"卡车",
        "tanks"=>"坦克","planes"=>"战机","ships"=>"军舰","convoys"=>"运输船",_=>g
    };
    private bool Refuses(Country exporter,Country buyer) =>
        exporter.Hostile(buyer.Tag) || exporter.Opinion(buyer.Tag)<-77 ||
        (buyer.Embargoed && (exporter.Bloc=="同盟" || exporter.Tag is "USA" or "INS" or "HOL")) ||
        (exporter.AtWar && exporter.Rivals.Any(t=>C(t).Bloc!="" && C(t).Bloc==buyer.Bloc));
    public double Offers(Country seller,string item) => Math.Max(0,Offered(seller,item));
    private double Offered(Country seller,string item) =>
        Extraction(seller,item)-Demand(seller,item)-S.Agreements.Where(r=>r.Kind=="trade" && r.B==seller.Tag && r.Goods==item).Sum(r=>r.Amount);
    public sealed record Seller(string Tag,string Name,string Route,double Offered,double Efficiency,bool Existing);
    public IEnumerable<Seller> Suppliers(Country buyer,string item)
    {
        var result=new List<Seller>();
        foreach(var source in Active)
        {
            if(source==buyer || Refuses(source,buyer))continue;
            bool current=S.Agreements.Any(r=>r.Kind=="trade" && r.A==buyer.Tag && r.B==source.Tag && r.Goods==item);
            double amount=Offers(source,item);
            if(!current && amount<1)continue;
            var lane=Transport(source,buyer);
            if(!current && lane.Efficiency==0)continue;
            result.Add(new Seller(source.Tag,source.Name,lane.Route,amount,lane.Efficiency,current));
        }
        return result.OrderBy(s=>s.Existing).ThenByDescending(s=>Math.Min(32,s.Offered)*s.Efficiency).ThenByDescending(s=>s.Offered);
    }
    public static double SlotCost(string item,double amount) => Math.Ceiling(amount/(item=="rubber"?4:8));

    public const double ImportPrice=.018;
    public static int ContractSlots(Country buyer)=>(int)Math.Max(1,buyer.Factories*.55);
    public static int FreeContracts(Country buyer)=>Math.Max(0,ContractSlots(buyer)-(int)buyer.TradeSlots);
    public static int MaxPurchase(Country buyer,Seller exporter,string item,bool ignoreSurplus=false)
    {
        if(exporter.Existing || exporter.Efficiency<=0)return 0;
        int available=FreeContracts(buyer)*(item=="rubber"?4:8);
        return Math.Min(200,ignoreSurplus?available:Math.Min(available,(int)(exporter.Offered+.01)));
    }

    public Result Buy(Country c,Country seller,string item,double rate)
    {
        if(!Raw.Contains(item) || !double.IsFinite(rate) || rate<=0 || rate>200)return Result.No("每日进口量需在 0 至 200 之间");
        if(seller==c || !seller.Active || Refuses(seller,c))return Result.No("该国目前拒绝这项交易");
        if(!S.FreeDiplomacy && Offered(seller,item)<rate-.01)return Result.No($"供货方可承诺余量 {Math.Max(0,Offered(seller,item)):0.#}");
        if(c.TradeSlots+SlotCost(item,rate)>ContractSlots(c))return Result.No("超过可用民用工厂额度");
        var old=S.Agreements.Find(r=>r.Kind=="trade" && r.A==c.Tag && r.B==seller.Tag && r.Goods==item);
        if(old!=null)return Result.No("已有相同合同，请先终止旧合同");
        if(Transport(seller,c).Efficiency==0)return Result.No("当前没有可用的贸易通道");
        var contract=new Relation { Kind="trade",A=c.Tag,B=seller.Tag,Goods=item,Amount=rate,Start=D };
        S.Agreements.Add(contract);
        c.TradeSlots+=SlotCost(item,rate);
        if(c.Tag==S.Player || seller.Tag==S.Player)Report("trade",c.Tag,seller.Tag,note:$"每日订购 {rate:0.#} 单位{Goods(item)}。");
        return Result.Yes($"合同已建立 · {seller.Name} 每日供应 {rate:0.#} {Goods(item)}");
    }
    public Result Lend(Country c,Country target,string item,double rate)
    {
        if(!new[]{"guns","oil","tanks","trucks","planes"}.Contains(item) || !double.IsFinite(rate) || rate<=0 || rate>5000)
            return Result.No("援助品类或数量错误");
        if(target==c || c.Hostile(target.Tag) || !target.Active)return Result.No("不能向该国提供援助");
        if(Transport(c,target).Efficiency==0)return Result.No("当前没有可用的援助通道");
        if(c.Stock(item)<rate)return Result.No("本国没有足够库存");
        if(S.Agreements.Any(r=>r.Kind=="aid" && r.A==c.Tag && r.B==target.Tag && r.Goods==item))return Result.No("已有同种援助计划");
        S.Agreements.Add(new Relation{Kind="aid",A=c.Tag,B=target.Tag,Goods=item,Start=D,Amount=rate});
        target.Trust[c.Tag]=Limit(target.Opinion(c.Tag)+20,-100,100);
        Report("aid",c.Tag,target.Tag,note:$"核定每日上限 {rate:0.#} 单位{Goods(item)}。");
        return Result.Yes("援助运输开始");
    }
    public void Cancel(Relation r)
    {
        if(!S.Agreements.Remove(r))return;
        if(r.Kind=="trade")C(r.A).TradeSlots=Math.Max(0,C(r.A).TradeSlots-SlotCost(r.Goods,r.Amount));
    }
    private void Trade()
    {
        foreach(var c in Active)c.Imports=c.Exports=c.AidGuns=c.AidFuel=0;
        if(S.Agreements.Count==0)return;
        for(int n=S.Agreements.Count-1;n>=0;n--)
        {
            var r=S.Agreements[n];
            Country a=C(r.A),b=C(r.B);
            if(!a.Active || !b.Active || a.Hostile(b.Tag) || r.Until>=0 && D>=r.Until){Cancel(r);continue;}
            if(r.Kind!="aid" && r.Kind!="trade")continue;
            var from=r.Kind=="aid"?a:b;
            var to=r.Kind=="aid"?b:a;
            if(r.Kind=="trade" && Refuses(from,to)){Cancel(r);continue;}
            if(r.Kind=="aid" && r.Goods=="planes" && AI(from) &&
                (from.Aircraft<ReadyPlanes(from)*1.18 || !to.AtWar || to.Aircraft>AirCapacity(to)*1.15))
            {Cancel(r);continue;}
            double stock=from.Stock(r.Goods);
            double reserve=r.Kind=="aid"?0:Demand(from,r.Goods)*5;
            double amount=Math.Min(r.Amount,Math.Max(0,stock-reserve));
            var lane=Transport(from,to);
            r.Route=lane.Route;
            if(lane.Efficiency<=0)amount=0;
            if(r.Kind=="trade")amount=Math.Min(amount,to.Bank/ImportPrice);
            r.Shipped=amount;
            double delivered=amount*lane.Efficiency;
            r.Average=D-r.Start<=1?delivered:r.Average*.945+delivered*.055;
            from.AddStock(r.Goods,-amount);
            to.AddStock(r.Goods,delivered);
            r.Delivered=delivered;
            if(r.Kind=="aid")
            {
                from.Ledger.Outward+=EquipmentLot.For(r.Goods,amount);
                to.Ledger.Inward+=EquipmentLot.For(r.Goods,delivered);
            }
            if(r.Kind=="trade")
            {
                double payment=Math.Min(to.Bank,ImportPrice*delivered);
                to.Bank-=payment; from.Bank+=payment;
                from.Exports+=delivered; to.Imports+=delivered;
            }
            else if(r.Goods=="oil")to.AidFuel+=delivered;
            else if(r.Goods=="guns")to.AidGuns+=delivered;
        }
    }

    private void Shopping(Country c)
    {
        foreach(var item in Raw)
        {
            double demand=item=="oil"?Burn(c):Demand(c,item);
            double need=demand-Extraction(c,item);
            if(item=="oil")
            {
                double horizon=c.AtWar?80:c.Def.Expansionist?320:160;
                need+=Math.Max(0,demand*horizon-c.Fuel)/145;
            }
            var deals=S.Agreements.Where(r=>r.Kind=="trade" && r.A==c.Tag && r.Goods==item).ToList();
            // Order against receipts. A blockaded shipment is not a full
            // contract's worth of oil. Retain the most reliable suppliers.
            foreach(var deal in deals.OrderByDescending(r=>r.Average/r.Amount))
            {
                if(D-deal.Start>90 && (need<.25 || deal.Average<deal.Amount*.095))Cancel(deal);
                else need-=D-deal.Start>6?deal.Average:deal.Amount;
            }
            if(need<.5 || c.TradeSlots>=Math.Max(1,c.Factories*.34))continue;
            if(c.Stock(item)>need*180 && !c.AtWar && item!="oil")continue;
            Country? best=null;
            double value=0,qty=0;
            foreach(var exporter in Active)
            {
                if(exporter==c || Extraction(exporter,item)<.6 || Refuses(exporter,c) || deals.Any(d=>d.B==exporter.Tag))continue;
                double share=Math.Min(Offered(exporter,item),need*1.15);
                if(share<.5)continue;
                var lane=Transport(exporter,c);
                if(lane.Efficiency<.12)continue;
                double score=share*lane.Efficiency*(lane.Route=="陆运"?1.17:1)*(Allies(c,exporter)?1.5:1)*(.8+exporter.Opinion(c.Tag)*.003)/
                    (1+Distance(c.Capital,exporter.Capital)/10000);
                if(score>value){best=exporter;value=score;qty=share;}
            }
            if(best!=null)Buy(c,best,item,Math.Min(32,Math.Round(qty,1)));
        }
    }
}

