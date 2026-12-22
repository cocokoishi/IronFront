using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;
public partial class IronFront
{
    private int _quantity=4;
    private static readonly string[] Lines=["步兵装备","装甲车辆","后勤卡车","战斗机"];
    private static readonly string[] LineIcons=["army","tank","trade","air"];
    private void AdjustMix(int index,int diff)
    {
        int amount=Math.Clamp(_mix[index]+diff,0,100)-_mix[index];
        if(amount==0)return;
        int direction=amount>0?-1:1;
        for(int k=0;k<Math.Abs(amount);k++)
        {
            int other=Enumerable.Range(0,4).Where(j=>j!=index).MaxBy(j=>-direction*_mix[j]);
            _mix[other]+=direction;
        }
        _mix[index]+=amount;
    }
    private void IndustryPane()
    {
        var c=Side;
        Tabs("生产线","进出口","合同","库存");
        if(_tab==1){TradePane(false);return;}
        if(_tab==2){Deals();return;}
        if(_tab==3)
        {
            Section(Left,239,Pane,"军需仓库","STOCKPILES");
            int row=0;
            foreach(string g in new[]{"guns","tanks","trucks","planes","ships","convoys","oil","steel","rubber"})
                KeyValue(287+row++*35,Simulation.Goods(g),K(c.Stock(g)));
            Section(Left,625,Pane,"生产约束","RESOURCES");
            KeyValue(676,"钢铁到位率",c.SteelSupply.ToString("P0"),c.SteelSupply>.8?Green:Red);
            KeyValue(713,"橡胶到位率",c.RubberSupply.ToString("P0"),c.RubberSupply>.8?Green:Red);
            KeyValue(750,"燃料每日消耗",c.Consumption.ToString("0.0"));
            Button(Left,806,Pane,47,"安排进口",()=>{_tab=1;_page=0;},active:true,glyph:"trade");
            return;
        }
        Section(Left,236,Pane,"军工厂分配",c.Mills+" MIL");
        Small(Left,276,"调整一条生产线时，其余产线会自动平衡。",Muted,Pane);
        double[] output=Simulation.Output(c);
        for(int i=0;i<4;i++)
        {
            int line=i;float y=315+i*91;
            Bevel(Left,y,Pane,83,Gun,Line);
            Icon(LineIcons[i],Left+25,y+27,23,Brass);
            LabelAt(Left+50,y+12,Lines[i],18,Paper,175,_bold);
            LabelAt(Left+51,y+43,$"当前 +{output[i]:0.0} / 日",14,Green,152,_zh);
            Button(End-177,y+13,41,36,"",()=>AdjustMix(line,-5),"减少 5 个百分点",glyph:"minus");
            CenterText(End-133,y+20,74,_mix[i]+"%",17,White,_mono);
            Button(End-56,y+13,41,36,"",()=>AdjustMix(line,5),"增加 5 个百分点",glyph:"plus");
            Meter(Left+15,y+68,Pane-30,6,_mix[i]/100.0,Brass);
        }
        KeyValue(690,"生产效率",$"{c.Efficiency:P0}  /  {c.IndustryHealth:P0} 完好率",Green);
        KeyValue(730,"可用船坞",$"{c.Yards:0} 座 · 自动造舰");
        bool changed=!_mix.SequenceEqual(c.Production);
        Small(Left,772,changed?"调整产线有磨合成本，比例确认后生效。":"当前配比已经生效。",changed?Gold:Muted,Pane);
        Button(Left,812,125,45,"还原",changed?()=>_mix=[..c.Production]:null);
        Button(Left+135,812,Pane-135,45,"确认生产配比",changed?()=>RunFor("production "+string.Join(' ',_mix)):null,active:changed,glyph:"check");
    }
    private void TradePane(bool aid)
    {
        var c=Side;
        var raw=aid?new[]{"guns","oil","trucks","tanks","planes"}:Simulation.Raw;
        if(!raw.Contains(_goods))_goods=raw[0];
        var names=raw.Select(Simulation.Goods).ToArray();
        Selector(246,names,t=>{_goods=raw[Array.IndexOf(names,t)];_page=0;},Simulation.Goods(_goods),5);
        bool eligible=true;
        if(!aid)
        {
            KeyValue(302,"国内每日产出",Simulation.Extraction(c,_goods).ToString("0.0"));
            KeyValue(336,"日均需求",Simulation.Demand(c,_goods).ToString("0.0"));
            Section(Left,386,Pane,"选择供应方","SUPPLIERS");
            var sources=Game.Suppliers(c,_goods).ToArray();
            int first=LimitPage(sources.Length,4);
            if(sources.Length>0 && sources.All(n=>n.Tag!=_source))_source=sources.First().Tag;
            eligible=sources.Any(n=>n.Tag==_source && !n.Existing && n.Offered+.01>=_quantity);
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
        Button(Left,795,Pane,53,aid?"确认援助 "+Selected.Name:!eligible?"请选择可足额供应的新合同":"从"+Name(_source)+"进口"+Simulation.Goods(_goods),
            eligible?()=>RunFor(aid?$"aid {_foreign} {_goods} {_quantity}":$"trade {_source} {_goods} {_quantity}"):null,active:eligible,glyph:"trade");
    }
    private void Deals()
    {
        var c=Side;
        var list=S.Agreements.Where(x=>x.A==c.Tag || x.B==c.Tag).ToArray();
        Section(Left,243,Pane,"协定与运输","CONTRACTS");
        int first=LimitPage(list.Length,6);
        for(int i=0;i<6 && i+first<list.Length;i++)
        {
            int n=first+i;
            var r=list[n];int y=293+i*83;
            string label=r.Kind switch{"trade"=>"贸易","pact"=>"互不侵犯","truce"=>"停战","access"=>"通行权","aid"=>"援助",_=>r.Kind};
            bool rate=r.Kind is "trade" or "aid";
            Bevel(Left,y,Pane,76,Gun,Line);
            LabelAt(Left+10,y+8,label+"    "+Name(r.A==c.Tag?r.B:r.A),17,Paper,292,_bold);
            string direction=r.Kind=="trade"?r.A==c.Tag?"进口":"出口":r.A==c.Tag?"援出":"接收";
            Small(Left+10,y+40,rate?$"{direction}{Simulation.Goods(r.Goods)} · {r.Route}   {r.Delivered:0.#} / {r.Amount:0.#}":"生效于 "+Format(r.Start),Muted,280);
            if(rate || r.Kind=="access")Button(End-93,y+19,81,35,"终止",()=>RunFor($"cancel deal {n+1}"),size:15);
        }
        if(list.Length==0)Small(Left,325,"尚无有效协定。");
        PageControls(list.Length,6);
    }

    private void BuildPane()
    {
        var c=Side;
        Tabs("新建工程","施工队列");
        if(_tab==1)
        {
            Section(Left,246,Pane,"可用建设产能",Game.CivilCapacity(c).ToString("0.0"));
            int first=LimitPage(c.Building.Count,6);
            for(int i=0;i<6 && i+first<c.Building.Count;i++)
            {
                int index=i+first;
                var job=c.Building[index];
                float y=290+i*86;
                var spec=Simulation.Buildings[job.Kind];
                Bevel(Left,y,Pane,77,Gun,Line);
                HitArea(Rect(Left,y,310,77),spec.Name,()=>CenterOn(job.At),"定位工地");
                LabelAt(Left+13,y+6,spec.Name+"  ·  "+AtName(job.At),17,White,276,_bold);
                Small(Left+13,y+34,$"{job.Done:0} / {spec.Cost} 工时",Muted,233);
                Meter(Left+13,y+62,270,6,job.Done/spec.Cost,Green);
                Button(End-105,y+19,42,37,"↑",index==0?null:()=>RunFor("prioritize "+(index+1)),"调至队首");
                Button(End-55,y+19,42,37,"",()=>RunFor("cancel build "+(index+1)),"取消工程，已用工时无法返还",glyph:"close");
            }
            if(c.Building.Count==0)Small(Left,326,"没有在建项目，民用厂可用于新工程。");
            PageControls(c.Building.Count,6);return;
        }
        if(_area<=0 || Game.R(_area).Control!=c.Tag)_area=c.Capital;
        var r=Game.R(_area);
        Section(Left,237,Pane,"工程位置","SELECT PROVINCE");
        Button(Left,276,Pane,46,Map[_area].Name+"   /   点击地图更换",()=>CenterOn(_area),glyph:"target");
        int slot=0;
        foreach(var spec in Simulation.Buildings.Values)
        {
            int column=slot%2,row=slot/2;
            float x=Left+column*208,y=342+row*55;
            bool hot=HitArea(Rect(x,y,201,49),spec.Name,()=>_build=spec.Id,spec.Hint);
            bool picked=_build==spec.Id;
            Bevel(x,y,201,49,picked?Olive:hot?Steel:Gun,picked?Brass:Line);
            LabelAt(x+12,y+11,spec.Name,16,White,134,_bold);
            Right(x+189,y+13,Simulation.Level(r,spec.Id)+"/"+spec.Max,14,Muted,_mono,60);
            slot++;
        }
        var current=Simulation.Buildings[_build];
        Small(Left,630,current.Hint,Gold,Pane);
        double rate=Math.Min(20,Game.CivilCapacity(c)*1.38);
        KeyValue(667,"预计独立施工",$"{Math.Ceiling(current.Cost/rate)} 天 · {current.Cost} 工时");
        KeyValue(707,"队列长度",c.Building.Count+" 项");
        Button(Left,770,Pane,43,"在"+AtName(_area)+"开工",()=>RunFor($"build {_build} {_area}"),active:true,glyph:"build");
        Button(Left,824,Pane,38,"查看施工队列",()=>{_tab=1;_page=0;},size:16);
    }
}

