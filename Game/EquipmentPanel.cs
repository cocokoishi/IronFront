using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private int _ledgerRow;
    private void IndustryTabs()=>Tabs("生产线","进出口","合同","库存","弹药","收支");
    private void InspectEquipment(int index)
    {
        _tab=5;_ledgerRow=index;_page=0;
    }
    private void EquipmentPanel(Country c)
    {
        var rows=Simulation.Statements(c);
        var selected=rows[_ledgerRow];
        Button(462,180,159,37,"军需建议",OpenRequirements,"按缺额、近期损失和拟征训数量安排生产。",glyph:"factory",size:16);
        Right(798,185,c.Ledger.Day>=0?$"结算 {Format(c.Ledger.Day)}":"待首次结算",16,Muted,_bold,174);
        void Column(int x,string text)=>Right(x,236,text,15,Muted,_zh,103);
        LabelAt(44,236,"装备",15,Muted,118);
        Column(265,"现有");Column(359,"生产");Column(463,"净援入");
        Column(568,"征训补充");Column(677,"日结余");Column(790,"待补");
        for(int i=0;i<rows.Length;i++)
        {
            int y=267+48*i,index=i;
            var r=rows[i];
            string name=Simulation.Goods(r.Item);
            string hint=r.InField?"库存只计未配发装备。前线损失增加待补量，真正补发时才会出库。":
                i==3?"现有量包括在役战机。待补量以可用机场和机组为限。":
                i==4?"现有量包括在役舰艇，均以吨位当量计。":"现有量为当前能调度的运输船，在途运兵船另计。";
            bool hot=HitArea(Rect(29,y,776,45),name+"收支",()=>_ledgerRow=index,
                hint+$"\n期初 {r.Opening:N2}    期末 {r.Closing:N2}    结算后调整 {r.SinceClose:+0.00;-0.00;0}\n选择以查看出入库与实际损失。");
            bool picked=_ledgerRow==i;
            Bevel(29,y,776,45,picked?Olive:hot?Steel:Gun,picked?Gold:Line);
            ProjectArt(i<4?EquipmentArt[i]:i==4?"escorts":"shipyard",Rect(37,y+5,35,35));
            LabelAt(82,y+9,name,16,picked?Gold:Paper,88,_bold);
            void Figure(int x,string number,Color ink)=>Right(x,y+10,number,16,ink,_mono,98);
            string Delta(double quantity)=>Math.Abs(quantity)<.005?"—":Math.Abs(quantity)>9999?
                (quantity>0?"+":"")+K(quantity):quantity.ToString("+0.00;-0.00;0");
            Figure(265,r.Current<10?Rate(r.Current):K(r.Current),White);
            Figure(359,r.Made>.005?Rate(r.Made):"—",r.Made>.005?Paper:Muted);
            Figure(463,Delta(r.Inward-r.Outward),r.Inward>r.Outward?Green:r.Outward>r.Inward?Gold:Muted);
            double sent=r.Recruits+r.Replacements;
            Figure(568,sent>.005?Rate(sent):"—",sent>.005?Bone:Muted);
            Figure(677,Delta(r.Net),r.Net<-.005?Red:r.Net>.005?Green:Muted);
            Figure(790,r.Missing>.005?(r.Missing<10?Rate(r.Missing):K(r.Missing)):"—",r.Missing>r.Current?Red:r.Missing>.005?Gold:Muted);
        }
        Section(29,568,380,Simulation.Goods(selected.Item)+"收支","DEPOT");
        Section(425,568,378,"使用与损耗","SERVICE");
        void Item(int x,int y,string heading,string value,Color? ink=null)
        {
            LabelAt(x+3,y,heading,16,Muted,148);
            Right(x+368,y,value,16,ink??White,_mono,218);
        }
        string Pair(double a,double b,int digits=1)
        {
            var text=a.ToString("N"+digits)+" / "+b.ToString("N"+digits);
            if(text.Length>22)text=a.ToString("0")+" / "+b.ToString("0");
            return text.Length>22?K(a)+" / "+K(b):text;
        }
        var p=selected;
        Item(29,610,"期初 / 期末",Pair(p.Opening,p.Closing));
        Item(29,644,"援入 / 援外",Pair(p.Inward,p.Outward,2));
        Item(29,678,"征训 / 补充",Pair(p.Recruits,p.Replacements,2));
        Item(29,712,"其他调拨",p.Other.ToString("+0.00;-0.00;0"));
        Item(29,746,"结算后调整",p.SinceClose.ToString("+0.00;-0.00;0"));
        Item(425,610,"战斗损失",p.Combat.ToString("N2"),p.Combat>.005?Red:Paper);
        Item(425,644,"非战斗折损",p.Wear.ToString("N2"),p.Wear>.005?Gold:Paper);
        Item(425,678,"近期日均损失",p.AverageLoss.ToString("N2"));
        Item(425,712,"近期日均发放",p.AverageIssued.ToString("N2"));
        Item(425,746,"现有 / 待补",Pair(p.Current,p.Missing),p.Missing>p.Current?Red:White);
        HitArea(Rect(29,602,380,176),"结算范围",null,"其他调拨包括车队领用、改编、运兵、缴获和归还。结算后调整反映暂停时下达的命令。");
        HitArea(Rect(425,602,378,176),"近期平均",null,"先按有记录的天数平均，满 30 天后按每天 1/30 的权重更新。发放计入征训、补充和援外。");
        Para(32,802,405,p.InField?"战损先记入部队缺额，补充送达才扣库存。":"舰机损失直接扣数，运兵船返航后归队。",16,Bone,2);
        Button(448,800,154,53,"查看库存",()=>_tab=3,glyph:"truck");
        Button(611,800,192,53,"调配生产",()=>{_tab=0;_page=0;},"返回现有草案，保留此前调整。",active:true,glyph:"factory");
    }
}
