using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Desk
{
    private Reply AidDesk(bool preview)
    {
        if(_args.Length>(preview?4:5))return Reply.No(preview?"relays TAG [物资 数量]":"aid TAG 物资 数量 [线路]");
        var side=Me;var target=NationAt(1);
        string goods=preview && _args.Length==2?"guns":One(2,"guns","oil","trucks","tanks","planes");
        int amount=Number(3,1,5000,preview?12:null);
        if(preview)
        {
            var options=Game.AidOptions(side,target,goods,amount);
            return Reply.Yes($"{side.Tag} → {target.Tag}  {Simulation.Goods(goods)}  ·  库存 {side.Stock(goods):N1}\n"+
                string.Join("\n",options.Select(r=>$"{r.Code}  {r.Name}  {(r.Existing?"已安排":"试算")} {r.Amount:0.##}  "+
                    (r.Forecast is {} q?$"预计到货 {q.Received:N2} · {q.Status}\n{q.Itinerary()}":r.Block)+
                    (r.Block!="" && r.Forecast!=null && r.Forecast.Status!=r.Block?"  "+r.Block:""))),options);
        }
        string code=Key(4,"direct");
        if(code=="direct")return Game.Lend(side,target,goods,amount);
        var route=Game.RegionalAidRoutes(side,target).FirstOrDefault(r=>r.Code==code);
        return route==null?Reply.No($"未获准使用这条线路，输入 relays {target.Tag} 查看可用线路"):
            Game.RelayAid(side,target,goods,amount,route);
    }

    private Reply FreightDesk()
    {
        Country? side=Game.Player;
        var active=S.Agreements.Where(r=>side==null || r.A==side.Tag || r.B==side.Tag).ToArray();
        if(_args.Length==1)
        {
            var records=active.Select((deal,i)=>new{number=i+1,deal}).Where(x=>x.deal.Kind is "trade" or "aid")
                .Select(x=>new{x.number,x.deal.A,x.deal.B,x.deal.Kind,x.deal.Goods,x.deal.Amount,x.deal.Relay,x.deal.Freight}).ToArray();
            return Reply.Yes(records.Length==0?"暂无货运。输入 freight ROM oil 4 试算进口。":
                string.Join("\n",records.Select(w=>$"#{w.number} {w.A} / {w.B} · {Simulation.Goods(w.Goods)} {w.Amount:0.##}   "+
                    (w.Relay!=""?w.Relay+"  ":"")+(w.Freight is {} f?$"{f.Route}  {f.Received:N2}  {f.Status}":"待发运"))),records);
        }
        Relation deal;int id=0;
        if(_args.Length==2)
        {
            id=Number(1,1);if(id>active.Length)return Reply.No("请输入 deals 所列合同序号");
            deal=active[id-1];
            if(deal.Kind is not ("trade" or "aid"))return Reply.No("协议不涉及物资运输");
        }
        else if(_args.Length==4)
        {
            var seller=NationAt(1);
            string goods=One(2,Simulation.Raw);
            var supplier=Game.Suppliers(Me,goods).FirstOrDefault(s=>s.Tag==seller.Tag);
            if(supplier==null || supplier.Existing)return Reply.No("无法向该国订立新合同，请查看 suppliers 或 deals");
            int quantity=Number(3,1,200);
            if(quantity>Simulation.MaxPurchase(Me,supplier,goods,S.FreeDiplomacy))return Reply.No("可用民用工厂或出口余量不足");
            deal=new(){Kind="trade",A=Me.Tag,B=seller.Tag,Goods=goods,Amount=quantity,Start=S.Day};
        }
        else return Reply.No("freight [合同序号] 或 freight TAG 原料 数量");
        string from=deal.Kind=="trade"?deal.B:deal.A;
        string to=deal.Kind=="trade"?deal.A:deal.B;
        var next=Game.QuoteFreight(deal);
        static string Show(Waybill q)=>(q.RelayName!=""?q.RelayName+"  ":"")+$"{q.Route} {q.Km:N0} 千米 · 发 {q.Loaded:N2} 收 {q.Received:N2}   "+
            $"运力 {q.Hulls:N2}  货款 {q.Payment:N3}  {q.Status}\n"+q.Itinerary();
        return Reply.Yes($"{from} → {to} · {Simulation.Goods(deal.Goods)}   每日约定 {deal.Amount:0.##}\n"+
            (deal.Freight is {} f?"上日  "+Show(f)+"\n":"")+(next==null?"次日暂停运输":"预计  "+Show(next)),
            new{number=id,from,to,deal.Relay,deal.Goods,deal.Amount,previous=deal.Freight,forecast=next});
    }
}
