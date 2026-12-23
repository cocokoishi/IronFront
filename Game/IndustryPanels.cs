using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;
public partial class IronFront
{
    private int _quantity=4;
    private Simulation.Seller? _supplier;
    private Relation? _agreement;
    private void IndustryPane()
    {
        var c=Side;
        IndustryTabs();
        if(_tab==1){TradePane(false);return;}
        if(_tab==2){Deals();return;}
        if(_tab==3)
        {
            Section(Left,239,Pane,"军需仓库","STOCKPILES");
            int row=0;
            foreach(string g in new[]{"guns","tanks","trucks","planes","ships","convoys","oil","steel","rubber","coal"})
            {
                int index=row++,y=283+index*33;
                bool equipment=index<Simulation.EquipmentItems.Length;
                string title=Simulation.Goods(g);
                bool over=HitArea(Rect(Left,y-4,Pane,31),title+"库存",()=>
                {
                    if(equipment)InspectEquipment(index);
                    else {_tab=1;_goods=g;_source="";_page=0;}
                },equipment?"点开生产、发放、损耗和补充明细。":"查看供应方和采购报价。");
                if(over)Box(Left,y-4,Pane,31,Worn);
                KeyValue(y,title+"  ›",K(c.Stock(g)),over?Gold:White);
            }
            Section(Left,625,Pane,"生产约束","RESOURCES");
            KeyValue(666,"钢铁到位率",c.SteelSupply.ToString("P0"),c.SteelSupply>.8?Green:Red);
            KeyValue(699,"橡胶到位率",c.RubberSupply.ToString("P0"),c.RubberSupply>.8?Green:Red);
            KeyValue(732,"燃料厂供煤率",c.Refineries<=0?"无在产工厂":c.CoalSupply.ToString("P0"),c.Refineries<=0?Muted:c.CoalSupply>.8?Green:Red);
            KeyValue(765,"燃料每日消耗",c.Consumption.ToString("0.0"));
            Button(Left,806,Pane,47,"安排进口",()=>{_tab=1;_page=0;},active:true,glyph:"trade");
            return;
        }
    }
    private void TradePane(bool aid)
    {
        var c=Side;
        var raw=aid?new[]{"guns","oil","trucks","tanks","planes"}:Simulation.Raw;
        if(!raw.Contains(_goods))_goods=raw[0];
        var names=raw.Select(Simulation.Goods).ToArray();
        Selector(246,names,t=>{_goods=raw[Array.IndexOf(names,t)];_page=0;},Simulation.Goods(_goods),5);
        bool eligible=Player is {Active:true};
        if(!aid)
        {
            KeyValue(302,"国内每日产出",Simulation.Extraction(c,_goods).ToString("0.0"));
            KeyValue(336,"日均需求",Simulation.Demand(c,_goods).ToString("0.0"));
            Section(Left,386,Pane,"选择供应方","SUPPLIERS");
            var sources=Sources(c);
            int first=LimitPage(sources.Length,4);
            var visible=sources.Skip(first).Take(4).ToArray();
            _supplier=visible.FirstOrDefault(n=>n.Tag==_source)??visible.FirstOrDefault();
            _source=_supplier?.Tag??"";
            eligible&=_supplier!=null && Simulation.MaxPurchase(c,_supplier,_goods,S.FreeDiplomacy)>=_quantity;
            if(sources.Length==0)Small(Left,444,"没有可达且愿意出口的供应方。");
            for(int i=0;i<4 && first+i<sources.Length;i++)
            {
                var seller=sources[first+i];
                int y=430+i*48;
                bool hover=HitArea(Rect(Left,y,Pane,43),seller.Name,()=>_source=seller.Tag,
                    $"{seller.Route}  ·  预计到货率 {seller.Efficiency:P0}\n按当前运力每日最多收货 {seller.Offered*seller.Efficiency:0.0}");
                Bevel(Left,y,Pane,43,seller.Tag==_source?Olive:hover?Steel:Gun,seller.Tag==_source?Gold:Line);
                Flag(seller.Tag,Left+12,y+9,38,24);
                LabelAt(Left+64,y+7,seller.Name,17,Paper,127,_bold);
                LabelAt(Left+196,y+10,$"{seller.Route} {seller.Efficiency:P0}",14,seller.Efficiency>.8?Green:Gold,102);
                Right(End-14,y+9,seller.Existing?"合同中":$"可供 {seller.Offered:0.0}",15,seller.Existing?Brass:White,_zh,108);
            }
            Pager(Left,635,Pane,_page,sources.Length,4,v=>_page=v);
        }
        else
        {
            Picture(4,Rect(Left,308,Pane,161));
            KeyValue(502,"受援方",Selected.Name);
            KeyValue(540,"现有库存",K(c.Stock(_goods)));
            Para(Left,590,Pane,"援助将每天从我方库存中扣除。缺货时只发出可用数量，海运途中还可能发生损失。",16,Muted,3);
        }
        Section(Left,684,Pane,"每日数量",aid?"AID":"TRADE");
        Button(Left,726,44,36,"",()=>_quantity=Math.Max(1,_quantity-1),"减少 1，右键减少 10",glyph:"minus",secondary:()=>_quantity=Math.Max(1,_quantity-10));
        CenterText(Left+48,731,85,_quantity.ToString(),19,Paper,_mono);
        Button(Left+137,726,44,36,"",()=>_quantity=Math.Min(200,_quantity+1),"增加 1，右键增加 10",glyph:"plus",secondary:()=>_quantity=Math.Min(200,_quantity+10));
        Right(End,732,aid?"持续发运":"占用 "+Simulation.SlotCost(_goods,_quantity)+" 座民用厂",15,Muted);
        string action=Player==null?"观察模式":aid?"确认援助 "+Selected.Name:_supplier==null?"暂无可用通道":_supplier.Existing?"已有合同，点击右侧查看":
            Simulation.FreeContracts(c)==0?"没有空闲贸易额度":!eligible?"订购量超出可用额度":"从"+Name(_source)+"进口"+Simulation.Goods(_goods);
        Button(Left,795,Pane,53,action,eligible?()=>
        {
            if(aid){RunFor($"aid {_foreign} {_goods} {_quantity}");return;}
            if(Send($"trade {_source} {_goods} {_quantity}").Ok)ShowInvoice(c,_source,_goods);
        }:null,active:eligible,glyph:"trade");
    }
    private void Deals()
    {
        var c=Side;
        var list=S.Agreements.Where(x=>x.A==c.Tag || x.B==c.Tag).ToArray();
        Section(Left,243,Pane,"协定与运输","CONTRACTS");
        int first=LimitPage(list.Length,6);
        var visible=list.Skip(first).Take(6);
        if(_agreement==null || !visible.Contains(_agreement))_agreement=visible.FirstOrDefault();
        for(int i=0;i<6 && i+first<list.Length;i++)
        {
            int n=first+i;
            var r=list[n];int y=293+i*83;
            string label=r.Kind switch{"trade"=>"贸易","pact"=>"互不侵犯","truce"=>"停战","access"=>"通行权","base"=>"驻军协定","aid"=>"援助",_=>r.Kind};
            bool rate=r.Kind is "trade" or "aid";
            bool hot=HitArea(Rect(Left,y,Pane,76),"查阅协定 "+(n+1),()=>_agreement=r,"查看协议条款和履约进度");
            Bevel(Left,y,Pane,76,_agreement==r?Olive:hot?Steel:Gun,_agreement==r?Gold:Line);
            LabelAt(Left+10,y+8,label+"    "+Name(r.A==c.Tag?r.B:r.A),17,Paper,292,_bold);
            string direction=r.Kind=="trade"?r.A==c.Tag?"进口":"出口":r.A==c.Tag?"援出":"接收";
            Small(Left+10,y+40,rate?$"{direction}{Simulation.Goods(r.Goods)} · {(r.Route==""?"待发运":r.Route)}   {r.Delivered:0.#} / {r.Amount:0.#}":r.Kind=="base"?Simulation.BaseClause(r):"生效于 "+Format(r.Start),Muted,280);
            if(rate || r.Kind is "access" or "base")Button(End-93,y+19,81,35,"终止",()=>RunFor($"cancel deal {n+1}"),size:15);
        }
        if(list.Length==0)Small(Left,325,"尚无有效协定。");
        PageControls(list.Length,6);
    }
}
