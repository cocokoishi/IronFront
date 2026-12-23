using Godot;
using IronFront.Core;

namespace IronFront.Game;

public partial class IronFront
{
    private int _engineers=-1;
    private int[] _factoryOrder=[];
    private int _yardOrder;
    private void OpenRequirements()
    {
        _engineers=-1;_tab=6;_page=0;
    }

    private void SynchronizeShifts(Country side)
    {
        if(_factoryOrder.Length==0 || _factoryOrder.SequenceEqual(side.Production) && _yardOrder==side.MerchantShare)return;
        // A live staff decision should neither erase the player's edits
        // nor turn a view-only visit into an obsolete draft.
        if(_mix.SequenceEqual(_factoryOrder) && _shipping==_yardOrder)
        {
            _mix=[..side.Production];_shipping=side.MerchantShare;
            _lastAdjusted=-1;
        }
        _factoryOrder=[..side.Production];_yardOrder=side.MerchantShare;
    }

    private void ProcurementPanel(Country side)
    {
        var plan=Game.Procurement(side);
        bool canOrder=Player is {Active:true};
        int engineers=_engineers<0?side.Engineering:_engineers;
        Right(798,185,side.AutoIndustry?"军需处托管  ·  三周复核一次":"手动分配",17,side.AutoIndustry?Green:Gold,_bold,320);
        void Header(int x,string text)=>Right(x,234,text,15,Muted,_zh,93);
        LabelAt(41,234,"装备采购",15,Muted,120);
        Header(248,"现有");Header(340,"待补");Header(437,"拟征训");Header(536,"预备量");
        Header(635,"目标");Header(795,"当前 › 建议");
        for(int i=0;i<4;i++)
        {
            var row=plan.Needs[i];
            int y=264+65*i;
            string item=Simulation.Goods(row.Item);
            string info=$"日均损耗 {row.LossRate:N2}    每日净援出 {row.Aid:+0.00;-0.00;0}\n"+
                $"需求目标 {row.Target:N1}    建议日产 {row.NeededDaily:N2}\n"+
                (i==3?"全国总量包含现役飞机。目标取决于机场、机组和损失储备。":"待补按现役编制缺额计算，拟征训只计还没入队的新兵。")+
                "\n点击查看实际收支。";
            int index=i;
            bool hover=HitArea(Rect(29,y,776,60),item+"需求",()=>InspectEquipment(index),info);
            Bevel(29,y,776,60,hover?Steel:Gun,hover?Brass:Line);
            ProjectArt(EquipmentArt[i],Rect(37,y+7,46,46));
            LabelAt(92,y+15,item,16,Paper,76,_bold);
            void Number(int x,double value,Color ink)=>Right(x,y+14,value<.05?"—":value<10?Rate(value):K(value),16,ink,_mono,91);
            Number(248,row.Stock,White);Number(340,row.Missing,row.Missing>row.Stock?Red:Bone);
            Number(437,row.Training,Muted);Number(536,row.Reserve,Bone);Number(635,row.Target,White);
            Right(794,y+12,$"{side.Production[i]}%  ›  {row.Share}%",17,row.Share>side.Production[i]?Green:Gold,_bold,144);
            double cover=row.Target<=.01?1:row.Stock/row.Target;
            Meter(178,y+44,456,5,cover,cover<.25?Rust:cover<1?Brass:Green);
        }
        Section(29,533,776,"军需处评估",side.Mills==0?"无可用军工厂":$"弹药 {side.Ordnance.Share}%  ·  余下工时按需分配");
        LabelAt(34,577,plan.Reason,17,Bone,749,_zh);
        string benefit=plan.Engineering==0?"全部余量用于装备。":side.Building.Count==0?"暂无工程，调出的车间待命。":$"预计增加建设能力 {plan.Construction:0.0}。";
        Small(35,607,plan.Engineering==0?"扣除弹药生产后，剩余工时全部用于装备。":$"建议调出 {plan.Engineering}% 支援工程。{benefit}",Muted,760);
        string hint="立即采用上方四项配比和工程支援建议。保留船坞和弹药指令。";
        Button(33,645,189,45,"采用一次",canOrder?()=>RunFor("procure apply"):null,hint,active:!side.AutoIndustry,glyph:"check");
        Button(232,645,215,45,side.AutoIndustry?"停止托管":"持续托管",canOrder?
            ()=>RunFor(side.AutoIndustry?"procure manual":"procure auto"):null,
            side.AutoIndustry?"保留当前配比，停止自动调整。":hint+"\n每三周和开战时复核。援助、征兵和建设命令仍由你下达。",active:side.AutoIndustry,glyph:"factory");
        Button(457,645,149,45,"查看收支",()=>InspectEquipment(_ledgerRow),glyph:"truck");
        Button(616,645,183,45,"返回生产线",()=>_tab=0,glyph:"factory");
        Section(29,705,776,"手动支援工程",$"现行 {side.Engineering}%     装备车间保留 {100-engineers}%");
        Button(34,758,41,38,"",canOrder && engineers>0?()=>_engineers=Math.Max(0,engineers-5):null,"调回 5% 工时",glyph:"minus");
        CenterText(83,762,81,$"{engineers}%",19,Paper,_mono);
        Button(171,758,41,38,"",canOrder && engineers<100?()=>_engineers=Math.Min(100,engineers+5):null,"调出 5% 工时",glyph:"plus");
        Button(223,758,150,38,"全部调回",canOrder?()=>_engineers=0:null,"将工程支援调到 0%，确认后生效。",size:16);
        var capacity=Simulation.EngineeringCapacity(side,engineers);
        LabelAt(395,763,$"建设能力 +{capacity:N1}",16,capacity>0?Green:Muted,207);
        Button(605,753,194,50,"确认支援比例",canOrder && (engineers!=side.Engineering || side.AutoIndustry)?
            ()=>RunFor("procure works "+engineers):null,"保留四条装备产线的相对配比，停止托管。",active:engineers!=side.Engineering,glyph:"check");
        Small(35,824,"调出工时可节省部分钢材和橡胶。工人重回装备线时需要磨合。",Muted,761);
    }
}
