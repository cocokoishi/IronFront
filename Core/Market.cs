using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    public static readonly string[] Raw = ["oil","steel","rubber"];
    public static string Goods(string g) => g switch
    {
        "oil" or "fuel"=>"燃料","steel"=>"钢铁","rubber"=>"橡胶","guns"=>"步兵装备","trucks"=>"卡车",
        "tanks"=>"坦克","planes"=>"战机","ships"=>"军舰","convoys"=>"运输船",_=>g
    };
    private bool Refuses(Country exporter,Country buyer) =>
        exporter.Hostile(buyer.Tag) || exporter.Opinion(buyer.Tag)<-77 ||
        (buyer.Embargoed && (exporter.Bloc=="同盟" || exporter.Tag is "USA" or "INS" or "HOL")) ||
        (exporter.AtWar && exporter.Rivals.Any(t=>C(t).Bloc!="" && C(t).Bloc==buyer.Bloc));
    public double Offers(Country seller,string item) => Math.Max(0,Offered(seller,item));
    private double Offered(Country seller,string item) =>
        Extraction(seller,item)-Demand(seller,item)-S.Agreements.Where(r=>r.Kind=="trade" && r.B==seller.Tag && r.Goods==item).Sum(r=>r.Amount);
    public static double SlotCost(string item,double amount) => Math.Ceiling(amount/(item=="rubber"?4:8));

    public Result Buy(Country c,Country seller,string item,double rate)
    {
        if(!Raw.Contains(item) || !double.IsFinite(rate) || rate<=0 || rate>200)return Result.No("每日进口量需在 0 至 200 之间");
        if(seller==c || !seller.Active || Refuses(seller,c))return Result.No("该国目前拒绝这项交易");
        if(!S.FreeDiplomacy && Offered(seller,item)<rate-.01)return Result.No($"供货方可承诺余量 {Math.Max(0,Offered(seller,item)):0.#}");
        if(c.TradeSlots+SlotCost(item,rate)>Math.Max(1,c.Factories*.55))return Result.No("超过可用民用工厂额度");
        var old=S.Agreements.Find(r=>r.Kind=="trade" && r.A==c.Tag && r.B==seller.Tag && r.Goods==item);
        if(old!=null)return Result.No("已有相同合同，请先终止旧合同");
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
        if(S.Agreements.Count==0)return;
        foreach(var c in Active)c.Imports=c.Exports=c.AidGuns=c.AidFuel=0;
        for(int n=S.Agreements.Count-1;n>=0;n--)
        {
            var r=S.Agreements[n];
            Country a=C(r.A),b=C(r.B);
            if(!a.Active || !b.Active || a.Hostile(b.Tag) || r.Until>=0 && D>=r.Until){Cancel(r);continue;}
            if(r.Kind!="aid" && r.Kind!="trade")continue;
            var from=r.Kind=="aid"?a:b;
            var to=r.Kind=="aid"?b:a;
            if(r.Kind=="trade" && Refuses(from,to)){Cancel(r);continue;}
            double stock=from.Stock(r.Goods);
            double reserve=r.Kind=="aid"?0:Demand(from,r.Goods)*5;
            double amount=Math.Min(r.Amount,Math.Max(0,stock-reserve));
            // Rail delivery over a short land frontier does not consume convoys.
            double distance=Distance(from.Capital,to.Capital);
            double safety=distance<1200?1:Math.Min(from.SeaAccess,to.SeaAccess);
            if(distance>1200)
            {
                safety*=Math.Min(1,(from.Convoys+to.Convoys)/(15+distance*.002));
                if(to.Has("contacts"))safety=Math.Min(1,safety*1.08);
            }
            double delivered=amount*Limit(safety);
            from.AddStock(r.Goods,-amount);
            to.AddStock(r.Goods,delivered);
            r.Delivered=delivered;
            if(r.Kind=="trade")
            {
                double payment=Math.Min(to.Bank,.018*delivered);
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
            double need=(item=="oil"?Burn(c):Demand(c,item))-Extraction(c,item);
            var deals=S.Agreements.Where(r=>r.Kind=="trade" && r.A==c.Tag && r.Goods==item).ToList();
            foreach(var deal in deals)
                if(D-deal.Start>120 && (need<.25 || deal.Delivered<deal.Amount*.05))Cancel(deal);
                else need-=deal.Amount;
            if(need<.5 || c.TradeSlots>=Math.Max(1,c.Factories*.34))continue;
            if(c.Stock(item)>need*180 && !c.AtWar)continue;
            Country? best=null;
            double value=0,qty=0;
            foreach(var exporter in Active)
            {
                if(exporter==c || Extraction(exporter,item)<.6 || Refuses(exporter,c) || deals.Any(d=>d.B==exporter.Tag))continue;
                double share=Math.Min(Offered(exporter,item),need*1.15);
                if(share<.5)continue;
                double score=share*(Allies(c,exporter)?1.5:1)*(.8+exporter.Opinion(c.Tag)*.003)/
                    (1+Distance(c.Capital,exporter.Capital)/10000);
                if(score>value){best=exporter;value=score;qty=share;}
            }
            if(best!=null)Buy(c,best,item,Math.Min(32,Math.Round(qty,1)));
        }
    }
}

