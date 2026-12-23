using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private void ShowInvoice(Country c,string partner,string item)
    {
        var list=S.Agreements.Where(r=>r.A==c.Tag || r.B==c.Tag).ToArray();
        int n=Array.FindIndex(list,r=>r.Kind=="trade" && r.A==c.Tag && r.B==partner && r.Goods==item);
        _tab=2;_page=Math.Max(0,n/6);_agreement=n<0?null:list[n];
    }
    private void ExchangeDetails(Country c)
    {
        Box(458,180,1,678,Line);
        if(_tab==1)OrderSheet(c);
        if(_tab==2)Invoice(c);
        if(_tab==3)CommoditySheet(c);
    }
    private void FreightRow(float y,string key,string value,Color? color=null)
    {
        LabelAt(481,y,key,16,Muted,144);
        Right(798,y-1,value,17,color??White,_bold,170);
    }
    private void OrderSheet(Country c)
    {
        string item=Simulation.Goods(_goods);
        double domestic=Simulation.Extraction(c,_goods),demand=Simulation.Demand(c,_goods);
        double trading=Game.ContractBalance(c,_goods),net=domestic+trading-demand;
        int slots=Simulation.FreeContracts(c);
        Section(476,185,325,"进口试算","每日 · "+item);
        FreightRow(232,"现有库存",c.Stock(_goods).ToString("N1"));
        FreightRow(266,"上日净到货",trading.ToString("+0.0;-0.0;0"));
        FreightRow(300,"原日结余",net.ToString("+0.0;-0.0;0"),net>=0?Green:Red);
        FreightRow(334,"可用民厂额度",$"{slots}  /  {Simulation.ContractSlots(c)}",slots>0?White:Red);
        HitArea(Rect(476,223,325,142),"贸易收支",null,"每日结余按本土可用产出、昨日进出口和援助、当前需求计算。\n贸易最多使用约 55% 的民用工厂，每座可签 8 单位燃料、钢铁、煤炭或 4 单位橡胶。");
        if(_supplier is not {} s)
        {
            Para(479,435,318,"暂无通道。可检查本国港口、运输船、外交关系，或切换其他物资。",16,Muted,4);
            Button(476,798,325,50,"查看国内产出",()=>_tab=3,glyph:"factory");return;
        }
        int limit=Simulation.MaxPurchase(c,s,_goods,S.FreeDiplomacy);
        var preview=s.Existing?null:Quote(new Relation{A=c.Tag,B=s.Tag,Kind="trade",Goods=_goods,Amount=_quantity,Start=S.Day},false);
        var delivered=preview?.Received??_quantity*s.Efficiency;
        double next=net+delivered;
        int aim=Math.Clamp((int)Math.Ceiling(Math.Max(0,-net)/Math.Max(.0001,s.Efficiency)),0,limit);
        Bevel(476,382,325,90,Inset,Line);
        Flag(s.Tag,490,395,48,30);Flag(c.Tag,740,395,48,30);
        CenterText(541,400,197,$"{s.Route}   {s.Efficiency:P0}  ›",16,Gold,_bold);
        LabelAt(490,435,s.Name,16,Bone,144,_bold);
        Right(788,435,c.Name,16,Bone,_bold,145);
        if(s.Existing)
        {
            var r=S.Agreements.First(t=>t.Kind=="trade" && t.A==c.Tag && t.B==s.Tag && t.Goods==_goods);
            FreightRow(504,"每日订货",Rate(r.Amount));
            FreightRow(540,"上日实收",Rate(r.Delivered));
            Para(478,621,320,"双方已有同种物资合同。可查阅到货率与近期平均收货量，再决定是否终止并重新签订。",16,Muted,4);
            Button(476,798,325,50,"查阅现有合同",()=>ShowInvoice(c,s.Tag,_goods),active:true,glyph:"trade");return;
        }
        FreightRow(490,"当前可签上限",limit.ToString("N0"),limit>=_quantity?Paper:Red);
        FreightRow(524,"预计每日到货",Rate(delivered));
        FreightRow(558,"预计每日付款",(delivered*Simulation.ImportPrice).ToString("N3"));
        FreightRow(592,"签后日结余",next.ToString("+0.0;-0.0;0"),next>=-.001?Green:Red);
        HitArea(Rect(476,481,325,141),"试算",null,$"按当前库存、可用资金、既有合同、铁路、港口及军需之外的剩余船只试算。\n每到货 1 单位支付 {Simulation.ImportPrice:N3}，当前资金 {c.Bank:N1}。");
        Button(476,646,158,44,"按缺口填写",aim>0?()=>_quantity=aim:null,
            aim==0?"当前没有缺口或可用额度":$"考虑运输损耗，填写 {aim} 单位，最多不超过当前可签上限。",size:16);
        Button(643,646,158,44,"填至上限",limit>0?()=>_quantity=limit:null,"按闲置民厂额度和卖方余量填写",size:16);
        string caution=limit<_quantity?"当前数量超出民厂额度或供货余量。":
            preview!=null && preview.Constraint!=""?$"{preview.Status}，当前只能发出 {preview.Loaded:0.##}。":c.Bank<delivered*Simulation.ImportPrice?"资金不足，可能无法按约收货。":
            net>=0?"当前收支平衡，增购将用于储备。":next<0?"仍有缺口，可从其他国家补足。":"预计能覆盖目前缺口。";
        Para(479,714,318,caution,16,_quantity>limit?Red:Bone,3);
        Button(476,798,325,50,"查看国内产出",()=>_tab=3,glyph:"factory");
    }

    private void Invoice(Country c)
    {
        Section(476,185,325,"协定明细","CONTRACT");
        if(_agreement is not {} r)
        {
            Para(478,258,320,"从进出口页签订贸易合同，或通过外交部门安排援助。协定生效后在此核对交付情况。",16,Muted,5);
            Button(476,795,325,50,"选择供应方",()=>{_tab=1;_page=0;},glyph:"trade");return;
        }
        bool trade=r.Kind=="trade",goods=trade || r.Kind=="aid";
        var from=Game.C(trade?r.B:r.A);var to=Game.C(trade?r.A:r.B);
        Bevel(476,230,325,104,Inset,Black);
        Flag(from.Tag,492,244,58,36);Flag(to.Tag,726,244,58,36);
        CenterText(552,251,171,goods?Simulation.Goods(r.Goods)+"  ›":"缔约双方",17,Gold,_bold);
        LabelAt(491,292,from.Name,17,White,143,_bold);
        Right(785,292,to.Name,17,White,_bold,143);
        FreightRow(359,"签署日期",Format(r.Start));
        if(!goods)
        {
            FreightRow(396,"有效期",r.Until>=0?Format(r.Until):"长期");
            Para(478,457,321,r.Kind switch{
                "access"=>"双方可相互借道，不能从中立领土发起攻击。",
                "pact"=>"互不侵犯协定生效中。双方无法直接发起战争。",
                "truce"=>"双方正处于停战期。查阅外交页了解当前关系。",
                _=>"双方已订立协定。"},16,Muted,5);
            Button(476,797,325,50,"查看对方外交",()=>{_foreign=c.Tag==r.A?r.B:r.A;Panel("diplomacy");},glyph:"world");
            return;
        }
        var route=Game.Transport(from,to);
        FreightRow(393,"当前通道",$"{route.Route}  {route.Efficiency:P0}",route.Efficiency<.6?Red:Green);
        FreightRow(427,"贸易额度",!trade?"援助免占用":$"{Simulation.SlotCost(r.Goods,r.Amount)} 座民厂");
        Section(476,491,325,"实际交付",r.Route==""?"尚未结算":r.Route);
        float y=538;
        foreach(var (name,value,color) in new[]{("每日约定",r.Amount,Bone),("上日发运",r.Shipped,Brass),("上日签收",r.Delivered,Green),("近期平均",r.Average,Blue)})
        {
            FreightRow(y,name,value.ToString("N2"),color);
            Meter(481,y+25,316,6,r.Amount>0?value/r.Amount:0,color);y+=49;
        }
        string status=r.Route==""?"次日开始结算。":r.Route=="中断"?"运输中断，请检查通道。":$"未发出 {r.Amount-r.Shipped:N2}   途中损失 {r.Shipped-r.Delivered:N2}";
        bool shorted=r.Freight is {} bill && bill.Constraint!="";
        Small(480,738,shorted?r.Freight!.Status:status,shorted?Red:Muted,318);
        if(trade)Small(480,764,$"上日货款 {r.Delivered*Simulation.ImportPrice:N3}  ·  按签收结算",Muted,320);
        Button(476,809,159,45,"查阅货单",()=>OpenWaybill(r),"查看实际线路、占用船只和收货预测。",active:true,glyph:"world",size:16);
        Button(643,809,158,45,trade?"其他供应方":"物资库存",()=>{_goods=r.Goods;_tab=trade?1:3;_page=0;_source="";},glyph:"trade",size:16);
    }

    private void CommoditySheet(Country c)
    {
        Section(476,185,325,"每日物资收支","RESOURCES");
        int index=0;
        foreach(string item in Simulation.Raw)
        {
            float y=227+index++*131;
            var source=Simulation.SourceOutput(c,item);
            double trade=Game.ContractBalance(c,item),need=Simulation.Demand(c,item);
            double net=source.Net+trade-need;
            double days=net<-.001?c.Stock(item)/-net:double.PositiveInfinity;
            string left=net>=-.001?"无缺口":days>=999?"可用 999+ 天":$"可用 {days:0.#} 天";
            var color=net>=-.001?Green:days<14?Red:Gold;
            bool hover=HitArea(Rect(476,y,325,124),"采购"+Simulation.Goods(item),()=>{
                _goods=item;_page=0;_source="";_tab=1;_quantity=Math.Clamp((int)Math.Ceiling(-net),1,200);
            },$"本地资源 {source.Fields:N2}   工厂产出 {source.Plants:N2}\n技术加工增产 {source.Processing:N2}\n"+
                (item=="coal"?$"每座燃料厂每日需煤 {Simulation.CoalPerPlant}。供煤不足会降低合成油和合成橡胶产出。\n":"")+
                "进出口与援助按上日实际收发量计算。点击安排进口。");
            Bevel(476,y,325,124,hover?Steel:Gun,hover?Brass:Line);
            LabelAt(489,y+9,Simulation.Goods(item),18,Paper,77,_bold);
            Right(708,y+10,left,15,color,_zh,142);
            Right(788,y+9,"进口 ›",16,Gold,_bold,75);
            Small(488,y+41,"本地 / 净到货",Muted,129);
            Right(787,y+40,$"{source.Net:N1} / {trade:+0.0;-0.0;0}",16,Bone,_bold,167);
            Small(488,y+70,"需求 / 日结余",Muted,129);
            Right(787,y+69,$"{need:N1} / {net:+0.0;-0.0;0}",16,color,_bold,167);
            Meter(490,y+103,297,7,need>0?(source.Net+trade)/need:1,color);
        }
        var coal=Game.PreviewIndustry(c).Coal;
        string warning=coal.FirstShortage>0?$"预计第 {coal.FirstShortage} 天缺煤，燃料厂将减产。":
            c.Refineries>0?$"燃料厂日产油 {c.StoredOil:0.#}，耗煤 {coal.Demand*c.CoalSupply:0.#}。":"悬停查看产地与工厂分项，点击卡片采购。";
        Small(478,758,warning,coal.FirstShortage>0?Red:Muted,324);
        Button(476,801,325,50,$"弹药库    {c.Ordnance.Stock:N1} 份",OpenAmmunition,glyph:"target");
    }
}
