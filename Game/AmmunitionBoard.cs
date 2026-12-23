using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private int _shellDraft=-1;
    private int _shellPage;
    private void OpenAmmunition()
    {
        if(_panel!="industry")Panel("industry");
        _tab=4;_shellDraft=-1;_shellPage=0;
        RequestInterface();
    }
    private void AmmunitionBoard(Country c)
    {
        var store=c.Ordnance;
        int choice=_shellDraft<0?store.Share:_shellDraft;
        var plan=Simulation.Munitions(c,choice);
        Picture(34,Rect(Left,234,Pane,112));
        Box(Left,234,Pane,112,Op(Black,.57f));
        LabelAt(Left+16,244,"中央弹药库",18,White,192,_bold,outline:2);
        Right(End-13,245,store.Automatic?"自动调配":"手动定额",16,store.Automatic?Green:Gold,_bold,122);
        LabelAt(Left+14,278,store.Stock.ToString("N1")+" 份",27,Bone,216,_bold,outline:2);
        Right(End-15,292,$"随军 {plan.Carried:N1} 份",17,Paper,_bold,173);
        double required=Math.Max(1,plan.FullDay*9);
        Meter(Left+16,325,Pane-32,9,store.Stock/required,store.Stock>required*.3?Green:Gold);
        HitArea(Rect(Left,234,Pane,112),"弹药库存",null,
            $"一份是一个普通步兵师高强度战斗一天的参考用量。\n全军一天约需 {plan.FullDay:N1} 份。条形图以九天用量为满格。\n各军另有最多约四天的随军弹药，断路时仍能使用。");
        Section(Left,355,Pane,"上个作战日","标准份");
        KeyValue(394,"工厂入库 / 发往部队",$"{store.Produced:N1}  /  {store.Issued:N1}");
        KeyValue(424,"实际开火 / 近期平均",$"{store.Expended:N1}  /  {store.Tempo:N1}");
        KeyValue(454,"前线领弹满足率",store.Requested<.001?"无需补发":(store.Issued/store.Requested).ToString("P0"),
            store.Requested<=store.Issued+.01?Green:Red);
        HitArea(Rect(Left,390,Pane,95),"领弹情况",null,$"已到货列车可配发 {store.Requested:N2} 份。中央库存不足时按需求同比例发放。\n线路中断时没有送达列车，请另查部队运输。");
        Section(Left,495,Pane,"弹药占军工比例",$"现行 {store.Share}%   建议 {plan.Suggested}%");
        Button(Left,539,43,41,"",choice<=0?null:()=>_shellDraft=choice-1,"降低 1 个百分点",glyph:"minus");
        CenterText(Left+48,544,104,$"{choice}%",20,Gold,_mono);
        Button(Left+156,539,43,41,"",choice>=Simulation.AmmunitionLimit?null:()=>_shellDraft=choice+1,"提高 1 个百分点",glyph:"plus");
        Button(Left+211,539,199,41,"填入建议",()=>_shellDraft=plan.Suggested,
            "根据兵力、近期射耗、战备库存和钢铁供应试算。确认后固定为该比例。",glyph:"target",size:16);
        for(int n=0;n<=12;n++)
        {
            int mark=n*5;
            float x=Left+n*31.75f;
            bool over=HitArea(Rect(x,590,30,29),"弹药 "+mark+"%",()=>_shellDraft=mark,$"试算使用军工的 {mark}% 生产弹药");
            Bevel(x,590,30,29,over?Worn:choice>=mark?Olive:Gun,choice==mark?Gold:Black);
            CenterText(x,595,30,mark.ToString(),13,choice==mark?Gold:White,_mono);
        }
        KeyValue(638,"估计日产 / 射耗后净增",$"{plan.Output:N1}  /  {plan.Balance:+0.0;-0.0;0}",plan.Balance<0?Red:Green);
        KeyValue(669,"军工与船坞每日需钢",$"{plan.ExpectedSteel:N1}");
        string line=plan.Horizon<0?"按近期射耗估算，日产能覆盖消耗。":$"若按近期射耗继续生产，中央库存约够 {plan.Horizon} 天。";
        Para(Left+3,712,Pane-6,line+$"另有 {100-choice}% 军工按生产线配比分配。",16,Muted,3);
        bool apply=Player!=null && (store.Automatic || _shellDraft>=0 && choice!=store.Share);
        Button(Left,802,196,50,store.Automatic?"自动调配中":"恢复自动",Player==null || store.Automatic?null:()=>
        {
            if(Send("ammoquota auto").Ok)_shellDraft=-1;
        },"交战期间每周检查射耗与库存，和平时期每 35 天评估",active:store.Automatic,size:16);
        Button(Left+205,802,205,50,"固定为 "+choice+"%",apply?()=>
        {
            if(Send("ammoquota "+choice).Ok)_shellDraft=-1;
        }:null,"手动定额后，不会随消耗变化自动调整",active:apply,glyph:"check",size:16);
        Box(458,180,1,678,Line);
        Section(476,185,325,"随军弹药",plan.Short>0?plan.Short+" 师不足一天":plan.Total+" 师");
        Small(477,227,"按全军齐射用量排序，点击查看补给线。",Muted,323);
        var units=c.Armies.OrderBy(u=>u.FireDays).ThenByDescending(u=>u.LastCombat).ThenBy(u=>u.Id).ToArray();
        _shellPage=Math.Clamp(_shellPage,0,Math.Max(0,(units.Length-1)/7));
        for(int n=0;n<7 && n+7*_shellPage<units.Length;n++)
        {
            var u=units[n+7*_shellPage];
            float y=259+n*75;
            string place=u.Afloat?"海运中":u.Distance>=39999?"运输中断":AtName(u.At);
            string tip=$"{u.Name}  ·  {u.Divisions} 师\n随军携行 {u.Carried:N1} 份    当日领弹 {u.LastIssue*u.Divisions:N1} 份\n"+
                $"齐射一天约需 {u.DailyRounds*u.Divisions:N1} 份。按投入正面和战术实际扣减。\n"+
                (u.Afloat?"点击查看运输船":"左键查看补给线，右键选择部队");
            bool hover=HitArea(Rect(476,y,325,69),u.Name+"弹药",()=>{
                if(u.Afloat)ShippingDesk(u.Id,true);else OpenSupplies(u.At,true);
            },tip,Player==null?null:()=>SelectArmy(u.Id,true));
            Bevel(476,y,325,69,hover?Worn:Gun,hover?Brass:Black);
            UnitMark(u.Type,499,y+24,21,Paper);
            LabelAt(523,y+5,u.Name,16,White,173,_bold);
            Right(788,y+5,$"{u.FireDays:0.0} 天",16,u.FireDays<1?Red:u.FireDays<2?Gold:Green,_bold,90);
            Small(522,y+29,place,u.Distance>=39999?Red:Muted,143);
            Right(788,y+29,"领弹 "+(u.LastIssue*u.Divisions).ToString("N1"),14,Muted,_zh,113);
            Meter(489,y+54,299,7,u.FireDays/Simulation.Magazines,u.FireDays<1?Red:u.FireDays<2?Gold:Green);
        }
        if(units.Length==0)CenterText(478,385,320,"没有在役陆军",17,Muted);
        Pager(477,811,323,_shellPage,units.Length,7,p=>_shellPage=p);
    }
}
