using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private bool FactoryOpen=>_screen==Screen.Campaign && _panel=="industry" && _tab!=7 && !_atlasOnly;
    private static readonly string[] EquipmentArt=["automatic","armor","motorpool","fighter"];
    private static readonly string[] LineNames=["步兵装备","装甲车辆","后勤卡车","战斗机"];
    private static readonly Color[] SupplyTint=[new("bbbc79"),new("8fa889"),new("d1a568"),new("80b1c4")];
    private readonly bool[] _lockedLine=new bool[4];
    private int _shipping=50,_lastAdjusted=-1;
    private int[] _anchors=[];
    private void ResetProduction(bool clearLocks=true)
    {
        _mix=[..Side.Production];_shipping=Side.MerchantShare;
        _factoryOrder=[.._mix];_yardOrder=_shipping;_engineers=-1;
        _shellDraft=-1;_shellPage=0;_agreement=null;_supplier=null;
        _lastAdjusted=-1;
        if(clearLocks)Array.Clear(_lockedLine);
    }
    private int FreePool(int index)
    {
        int pool=0;
        for(int i=0;i<4;i++)if(i!=index && !_lockedLine[i])pool+=_mix[i];
        return pool;
    }
    // Preserve the relative weights of the other unlocked lines. Revisiting
    // the same stop on the scale must restore the same rounded allocation.
    private void SetShare(int index,int desired)
    {
        if(index==4){if(Side.Yards>0)_shipping=Math.Clamp(desired,0,100);return;}
        if(_lockedLine[index])return;
        if(_lastAdjusted!=index){_anchors=[.._mix];_lastAdjusted=index;}
        int[] other=Enumerable.Range(0,4).Where(i=>i!=index && !_lockedLine[i]).ToArray();
        if(other.Length==0){Notify("至少需要另一条未锁定的生产线",true);return;}
        int available=_mix[index]+FreePool(index);
        int share=Math.Clamp(desired,0,available);
        int former=available-_anchors[index],left=available-share;
        int denominator=former==0?other.Length:former;
        int Weight(int n)=>former==0?1:_anchors[n];
        _mix[index]=share;
        foreach(int n in other)_mix[n]=left*Weight(n)/denominator;
        foreach(int n in other.OrderByDescending(n=>left*Weight(n)%denominator).Take(100-_mix.Sum()))_mix[n]++;
    }
    private void ShiftProduction(Vector2 pt,int delta)
    {
        if(pt.Y>=222 && pt.Y<610)
        {
            int index=(int)(pt.Y-222)/97;
            SetShare(index,_mix[index]+delta);
        }
        else if(pt.Y>=614 && pt.Y<706)SetShare(4,_shipping+delta);
    }

    private void ProductionBoard()
    {
        var c=Side;
        SynchronizeShifts(c);
        bool changed=!_mix.SequenceEqual(c.Production) || _shipping!=c.MerchantShare;
        Plate(14,104,806,781);
        HitArea(Rect(14,104,806,781),"");
        Casting(22,112,790,54,Iron,true);
        Badge(4,51,139,36);
        LabelAt(80,121,_tab switch {1=>"对外贸易",2=>"协定与运输",3=>"物资库存",4=>"弹药调配",5=>"装备收支",6=>"军需建议",_=>"军工生产"},22,Paper,136,_bold);
        LabelAt(222,126,$"{c.Mills} 座军工厂    /    {c.Yards:0} 座船坞",17,Bone,233,_bold);
        Right(680,126,$"生产效率 {c.Efficiency:P0}   完好率 {c.IndustryHealth:P0}",16,c.IndustryHealth<.85?Gold:Muted,_zh,262);
        Flag(c.Tag,696,124,50,31);
        Button(760,122,39,33,"",()=>Panel(""),"关闭生产   "+Binding("Y","F3"),glyph:"close");
        if(_tab!=0)
        {
            if(_tab==4){IndustryTabs();AmmunitionBoard(c);}
            else if(_tab==5){IndustryTabs();EquipmentPanel(c);}
            else if(_tab==6){IndustryTabs();ProcurementPanel(c);}
            else {IndustryPane();ExchangeDetails(c);}
            return;
        }
        IndustryTabs();
        Button(462,180,340,37,$"{(c.AutoIndustry?"军需托管":"军需建议")}  ›   弹药 {c.Ordnance.Share}%   工程 {c.Engineering}%",OpenRequirements,
            "查看装备需求，安排按需生产和工程支援。\n军工先分配弹药，余下工时可支援工程，再按四条产线的配比分配。",glyph:"factory",size:15);
        var plan=Game.PreviewIndustry(c,_mix,_shipping);
        for(int i=0;i<4;i++)Workshop(i,222+i*97,plan.Lines[i]);
        DockyardBoard(plan);
        if(plan.Coal.Demand>0)
        {
            RawCard(29,711,plan.Steel,true);RawCard(290,711,plan.Rubber,true);RawCard(551,711,plan.Coal,true);
        }
        else {RawCard(29,711,plan.Steel);RawCard(421,711,plan.Rubber);}

        string info=changed?c.AutoIndustry?"更改装备线将停止托管。新调入的工人需要磨合。":"尚未下达。转入新产线的工人需要磨合。":
            c.Engineering==100?"工时已全部调出。点「军需建议」可调回装备线。":
            c.Engineering>0?$"弹药分配后，{c.Engineering}% 的工时支援工程，其余生产装备。":"按当前厂况、上日到货和工人熟练度估算。";
        LabelAt(34,802,changed?"调整草案":"执行中",18,changed?Gold:Green,139,_bold);
        Small(34,836,info,Muted,450);
        Button(494,805,104,51,"还原",changed?()=>ResetProduction(false):null,"放弃本次草案，恢复已下达的配比");
        Button(610,805,190,51,"确认生产配比",changed?()=>RunFor($"production {string.Join(' ',_mix)} {_shipping}"):null,
            "一次下达四条军工产线和船坞配比",active:changed,glyph:"check");
    }

    private void Workshop(int i,float y,ProductionLine row)
    {
        var c=Side;
        bool locked=_lockedLine[i],changed=row.Share!=c.Production[i];
        Color tint=SupplyTint[i];
        var rect=Rect(29,y,776,92);
        string detail=$"{LineNames[i]}  ·  已下达 {c.Production[i]}%  ·  草案 {row.Share}%\n"+
            $"当前日产 {row.Current:0.00}    调整后 {row.Daily:0.00}    30 天合计 {row.Month:0.0}\n"+
            (row.TrainingDays>0?$"转产后熟练度 {row.Tooling:P1}，持续生产约 {row.TrainingDays} 天恢复。":"按产能份额折算使用的军工厂。")+
            (i==3?"\n飞机存量包括现役，待补数按可用机场和机组计算。":"\n待补数为现役师编制缺额，仓库库存另列。");
        bool over=HitArea(rect,LineNames[i],null,detail);
        Bevel(29,y,776,92,over?new("2a383b"):Gun,changed?Brass:Line);
        Box(31,y+3,3,86,tint);
        Frame(41,y+8,76,76,Black);
        ProjectArt(EquipmentArt[i],Rect(42,y+9,74,74));
        LabelAt(128,y+8,LineNames[i],18,Paper,118,_bold);
        Small(128,y+37,$"{row.Mills:0.0} 座军工厂",Bone,122);
        Small(128,y+62,$"熟练 {row.Tooling:P0}",row.Tooling<.99?Gold:Muted,118);
        Button(249,y+10,61,34,locked?"已锁":"锁定",()=>{_lockedLine[i]=!_lockedLine[i];_lastAdjusted=-1;},
            "锁定后调配其他生产线不会动用这部分军工",active:locked,size:14);
        ShareButtons(i,320,y+10,row.Share,locked);
        ShareScale(i,249,y+53,row.Share,c.Production[i],tint,locked);
        Box(525,y+10,1,72,Op(Line,.86f));
        var delta=row.Daily-row.Current;
        LabelAt(541,y+9,"日产",15,Muted,56);
        Right(657,y+7,Rate(row.Daily),18,Paper,_mono,80);
        LabelAt(541,y+36,"30 天",15,Muted,56);
        Right(657,y+35,K(row.Month),16,Bone,_mono,74);
        Right(657,y+61,Math.Abs(delta)<.005?"日产不变":$"{delta:+0.00;-0.00} / 日",15,
            Math.Abs(delta)<.005?Dim:delta>0?Green:Red,_zh,130);
        Box(670,y+10,1,72,Op(Line,.8f));
        LabelAt(684,y+9,i==3?"机体":"库存",15,Muted,49);
        Right(794,y+8,K(row.Stock),16,Bone,_mono,72);
        LabelAt(684,y+36,"待补",15,Muted,49);
        Right(794,y+35,K(row.Missing),16,row.Missing>.5?Gold:Muted,_mono,72);
        double gap=i==3?row.Missing:Math.Max(0,row.Missing-row.Stock);
        Right(794,y+61,gap<.5?"数量充足":row.Month>=gap?"月内可补":"缺 "+K(gap),15,gap<.5?Green:row.Month>=gap?Gold:Red,_zh,115);
    }
    private static string Rate(double value)=>value==0?"0":value<.01?"<0.01":value<10?value.ToString("0.00"):value<1000?value.ToString("0.0"):K(value);

    private void ShareButtons(int i,float x,float y,int share,bool locked)
    {
        bool yards=i==4;
        int maximum=yards?100:FreePool(i)+share;
        bool plus=!locked && share<maximum,minus=!locked && share>0 && (yards || _lockedLine.Count(a=>a)<3);
        Button(x,y,39,34,"",minus?()=>SetShare(i,share-5):null,"减少 5 个百分点，右键减 1",glyph:"minus",
            secondary:minus?()=>SetShare(i,share-1):null);
        CenterText(x+41,y+4,109,$"{share}%",20,locked?Muted:Gold,_mono);
        Button(x+152,y,39,34,"",plus?()=>SetShare(i,share+5):null,
            (yards?"运输船":"")+"增加 5 个百分点，右键加 1",glyph:"plus",secondary:plus?()=>SetShare(i,share+1):null);
    }
    private void ShareScale(int i,float x,float y,int share,int current,Color color,bool locked)
    {
        const int step=13;
        Bevel(x-1,y-2,step*20+3,30,Inset,Black,true);
        int available=i==4?100:FreePool(i)+share;
        for(int j=0;j<20;j++)
        {
            int value=(j+1)*5;
            float s=x+j*step;
            bool enabled=!locked && value-5<available;
            bool over=HitArea(Rect(s,y-3,step,31),"调至 "+value+"%",enabled?()=>SetShare(i,value):null,
                locked?"配比已锁定":$"分配 {Math.Min(value,available)}%  ·  右键归零\n金色刻线为现行配比，滚轮按 1% 微调",locked?null:()=>SetShare(i,0));
            Box(s+1,y+1,11,24,enabled?Steel:Ink);
            float filled=(float)Limit((share-value+5)/5.0);
            if(filled>0)
            {
                Box(s+1,y+25-24*filled,11,24*filled,locked?Dim:color);
                Box(s+1,y+25-24*filled,11,1.5f,Op(White,.46f));
            }
            if(j%5==4)Box(s+10,y+1,2,24,Op(Black,.32f));
            if(over && enabled)Frame(s,y,13,26,White);
        }
        float stop=x+step*20*current/100f;
        Box(stop-1,y-4,2,34,Gold);
        Box(stop-3,y-4,6,4,Gold);
    }
    private void DockyardBoard(ProductionPreview plan)
    {
        var c=Side;
        bool idle=c.Yards<=0;
        var rect=Rect(29,614,776,92);
        Bevel(29,614,776,92,Gun,_shipping!=c.MerchantShare?Gold:Line);
        HitArea(rect,"船坞",null,idle?"本国没有可用的船坞。":"船坞产能与军工厂独立分配。军舰与运输船按等效吨位累计。\n调整运输船份额时，军舰产能反向变化。");
        Box(31,617,3,86,Blue);
        ProjectArt("escorts",Rect(42,623,74,74),idle);
        LabelAt(128,623,"船坞分配",18,Paper,123,_bold);
        Small(128,652,$"运输船 {_shipping}%",Blue,115);
        Small(128,676,$"军舰 {100-_shipping}%",Muted,115);
        if(!idle)
        {
            Small(249,632,"运输船",Bone,70);
            ShareButtons(4,320,624,_shipping,false);
            ShareScale(4,249,667,_shipping,c.MerchantShare,Blue,false);
        }
        else CenterText(243,644,270,"暂无船坞",17,Muted);
        Box(525,624,1,72,Op(Line,.82f));
        Small(544,622,"30 天下水",Muted,125);
        Small(544,649,"运输船",Blue,65);Right(665,648,Rate(plan.MonthConvoys),17,Blue,_mono,70);
        Small(544,676,"军舰",Bone,65);Right(665,675,Rate(plan.MonthShips),17,Bone,_mono,70);
        Small(692,622,"现有吨位",Muted,108);
        Right(791,648,K(c.Convoys),17,White,_mono,100);
        Right(791,675,K(c.Ships),17,White,_mono,100);
    }
    private void RawCard(float x,float y,MaterialFlow flow,bool compact=false)
    {
        bool risk=flow.FirstShortage>0;
        string goods=Simulation.Goods(flow.Item);
        float width=compact?254:384;
        bool hot=HitArea(Rect(x,y,width,75),goods+"进口",()=>
        {
            _tab=1;_page=0;_source="";_goods=flow.Item;
            _quantity=Math.Clamp((int)Math.Ceiling(flow.Demand-flow.Domestic-flow.Trade),1,200);
        },$"{goods}  ·  现有 {flow.Stock:0.0}    30 天后 {flow.AfterMonth:0.0}\n国内每日 {flow.Domestic:0.0}    净进口 {flow.Trade:+0.0;-0.0;0}    需求 {flow.Demand:0.0}\n点击安排进口，返回生产线继续当前草案。");
        Bevel(x,y,width,75,hot?Steel:Inset,risk?Rust:Line);
        if(compact)
        {
            LabelAt(x+13,y+9,goods,18,Paper,52,_bold);
            LabelAt(x+66,y+11,risk?$"第 {flow.FirstShortage} 天短缺":"30 天内充足",15,risk?Red:Green,123,_zh);
            Right(x+241,y+10,"进口 ›",15,hot?White:Gold,_bold,55);
            Small(x+13,y+40,$"余 {K(flow.Stock)}    日需 {flow.Demand:0.0}",Muted,230);
            return;
        }
        ProjectArt(flow.Item=="steel"?"metallurgy":"synthetic",Rect(x+9,y+9,57,57));
        LabelAt(x+77,y+9,goods,18,Paper,57,_bold);
        LabelAt(x+134,y+10,risk?$"第 {flow.FirstShortage} 天短缺":"30 天内充足",16,risk?Red:Green,150,_zh);
        Small(x+77,y+40,$"余 {K(flow.Stock)}     日需 {flow.Demand:0.0}",Muted,224);
        CenterText(x+304,y+26,73,"进口  ›",17,hot?White:Gold,_bold);
    }
}
