using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private bool NationOpen=>_screen==Screen.Campaign && _panel=="nation" && !_atlasOnly;
    private int _billLevel=-1,_partyIndex=-1,_ledgerMeasure;
    private bool _levy=true;
    private static readonly Color[] Benches=[new("538ba6"),new("ae5746"),new("98754c"),new("839673")];

    private void NationalBoard()
    {
        var c=Side;
        Plate(14,104,806,781);
        HitArea(Rect(14,104,806,781),"");
        Casting(22,112,790,54,Iron,true);
        Badge(0,51,139,36);
        Flag(c.Tag,79,121,56,34);
        LabelAt(149,120,c.Name+"内阁",22,Paper,230,_bold);
        Badge(0,425,139,25);
        LabelAt(447,126,$"政治点 {c.Power:0}",16,Bone,140,_bold);
        Right(736,125,c.AtWar?"战时政府":"和平时期",17,c.AtWar?Gold:Green,_bold,145);
        Button(760,122,39,33,"",()=>Panel(""),"关闭内阁   "+Binding("Q","F2"),glyph:"close");
        CabinetPane();
        Box(458,179,1,682,Black);Box(459,179,1,682,Op(Copper,.39f));
        switch(_tab)
        {
            case 0:Assembly(c);break;
            case 1:CouncilDetail(c);break;
            case 2:BillDetails(c);break;
            case 3:CabinetReports(c);break;
            case 4:DomesticFront(c);break;
            case 5:HospitalCalendar(c);break;
        }
    }

    private void Assembly(Country c)
    {
        int party=Simulation.RulingParty(c);
        if(_partyIndex<0)_partyIndex=party;
        Section(476,183,325,"国内政治",c.Government);
        Small(479,224,"在任",Muted);
        LabelAt(478,249,Simulation.PartyNames[party],19,Bone,145,_bold);
        LabelAt(478,279,$"{c.Popularity[party]:0.0}%",25,Gold,130,_mono);
        Small(478,325,c.Overlord==""?"独立政权":"自治度 "+c.Autonomy.ToString("0")+"%",Muted,144);
        var center=new Vector2(714,286);
        float angle=-Mathf.Pi/2;
        _pen.DrawCircle(center,69,Ink);
        for(int n=0;n<4;n++)
        {
            float to=angle+Mathf.Tau*(float)c.Popularity[n]/100;
            if(to>angle+.02f)_pen.DrawArc(center,n==_partyIndex?55:53,angle+.014f,to-.014f,55,
                Benches[n].Lightened(n==_partyIndex?.16f:0),n==_partyIndex?24:18,true);
            angle=to;
        }
        Icon("policy",center.X,center.Y,40,Brass);
        HitArea(Rect(479,220,317,136),"派别支持",null,
            "各派支持率合计 100%。每月受稳定、战争支持、伤亡疲劳和失地影响。\n这是战局模拟数值，不代表历史民调。");
        for(int n=0;n<4;n++)
        {
            int id=n,y=371+49*n;
            string label=Simulation.PartyNames[id];
            bool chosen=id==_partyIndex;
            bool over=HitArea(Rect(476,y,325,44),label,()=>_partyIndex=id,"选择"+label+"开展政治活动或组建新政府");
            Bevel(476,y,325,44,chosen?Worn:over?Steel:Gun,chosen?Brass:Black);
            Box(479,y+2,6,39,Benches[id]);
            LabelAt(493,y+9,label,16,chosen?Gold:White,105,_bold);
            if(id==party)Small(595,y+10,"执政",Gold,46);
            Right(786,y+9,$"{c.Popularity[id]:0.0}%",17,Paper,_mono,92);
        }
        string faction=Simulation.Factions[_partyIndex];
        string selected=Simulation.PartyNames[_partyIndex];
        int wait=S.Timers.TryGetValue("canvass/"+c.Tag,out int prior)?Math.Max(0,prior+30-S.Day):0;
        Section(476,582,325,"政治活动",selected);
        bool reach=c.Power>=22 && c.Popularity[_partyIndex]<99.95 && wait==0;
        Button(477,621,324,46,wait>0?$"还需 {wait} 天才能再开展活动":"争取支持    ·    22 政治点",Player==null || !reach?null:
            ()=>RunFor("campaign "+faction),$"支持率提高约 {3.5+.02*c.Stability:0.0} 个百分点，间隔 30 天。",glyph:"person",size:16);
        bool reform=Player!=null && party!=_partyIndex && c.Power>=75 && c.Popularity[_partyIndex]>=51 && c.Overlord=="";
        Button(477,676,324,46,party==_partyIndex?"现任政府":"和平改组    ·    75 政治点",
            reform?()=>RunFor("reform "+faction):null,"独立政权可以由支持率达到 51% 的派别组阁",active:reform,glyph:"policy",size:16);
        string note=party==_partyIndex?"支持率低于 30% 会降低每月稳定度。":
            c.Overlord!=""?"须先取得独立地位才能改组政府。":
            c.Popularity[_partyIndex]<51?$"距离和平改组的门槛还差 {51-c.Popularity[_partyIndex]:0.0} 个百分点。":
            c.Power<75?"已经达到组阁门槛，仍需积累政治点。":"改组会改变各国对本届政府的看法。";
        Para(479,746,317,note,16,Muted,3);
        Button(477,817,324,40,"审阅兵役与经济法令",()=>{_tab=2;_page=0;},glyph:"policy",size:16);
    }

    private void LawPanel()
    {
        var c=Side;
        if(_billLevel<0)_billLevel=_levy?c.Conscription:c.Economy;
        void Rows(int y,bool draft)
        {
            string[] names=draft?Simulation.DraftNames:Simulation.EconomyNames;
            int current=draft?c.Conscription:c.Economy;
            Section(Left,y,Pane,draft?"兵役制度":"经济动员","点选查看影响");
            for(int n=0;n<names.Length;n++)
            {
                int id=n,top=y+36+n*42;
                string label=names[id];
                bool signed=current==id,chosen=draft==_levy && id==_billLevel;
                var quote=Game.Bill(c,draft,id);
                bool hot=HitArea(Rect(Left,top,Pane,38),label,()=>{_levy=draft;_billLevel=id;},
                    signed?"现行法令":quote.Available?$"查看实施效果，需 {quote.Cost} 政治点":quote.Restriction);
                Bevel(Left,top,Pane,38,chosen?Olive:hot?Steel:Gun,chosen?Brass:Black);
                if(signed)Icon("check",Left+19,top+19,18,Green);
                else CenterText(Left+3,top+8,32,(id+1).ToString("00"),14,Muted,_mono);
                LabelAt(Left+42,top+7,label,16,chosen?Gold:White,135,_bold);
                string metric=draft?$"{Simulation.DraftRates[id]:0.#%} 人口":$"军工 ×{.61+id*.17:0.00}";
                LabelAt(Left+180,top+9,metric,15,Bone,127);
                Right(End-11,top+8,signed?"现行":quote.Available?quote.Cost+" 点":"受限",15,signed?Green:quote.Available?Gold:Muted,_bold,98);
            }
        }
        Rows(235,true);Rows(536,false);
        Small(Left+1,810,"选中项目查看变化，在右侧签署后生效。",Muted,Pane);
        Small(Left+1,836,"降低兵役等级不会直接解散已部署的师。",Muted,Pane);
    }

    private void BillDetails(Country c)
    {
        var bill=Game.Bill(c,_levy,_billLevel);
        var people=Game.Personnel(c);
        var current=Game.Bill(c,_levy,_levy?c.Conscription:c.Economy);
        Section(476,182,325,"兵员登记",c.Tag);
        void Metric(int y,string label,string text,Color? ink=null,string tip="")
        {
            LabelAt(479,y,label,15,Muted,150);
            Right(792,y-1,text,16,ink??Paper,_bold,172);
            if(tip!="")HitArea(Rect(477,y-3,324,30),label,null,tip);
        }
        Metric(220,"可用后备",K(people.Reserves)+" 人",Gold);
        Metric(252,"已划入训练",K(people.Training)+" 人",Paper,"排入训练时已扣除，取消训练可退回可用名额。");
        Metric(284,"现役缺员",K(people.Needed)+" 人",people.Needed>people.Reserves?Red:Paper);
        Metric(316,people.OverQuota>0?"超出兵役名额":"待报到",K(people.OverQuota>0?people.OverQuota:people.Pending)+" 人",
            people.OverQuota>0?Red:Paper,"降低兵役等级后，超出新名额的人员会抵扣以后的征召。");
        Metric(348,"今天报到",K(people.Today)+" 人",Green);
        Meter(477,382,323,7,people.Ordered>0?1-people.Pending/people.Ordered:0,Brass);
        Small(478,397,people.Pending>0?$"每天可登记 {people.Intake:N0} 人   ·   约 {people.Days} 天到齐":
            people.OverQuota>0?"可用名额不足，新增登记将先抵扣超额人数。":"当前没有征召计划",Muted,319);
        Section(476,439,325,bill.Name,bill.Cost==0?"现行":bill.Cost+" 政治点");
        LabelAt(478,477,"影响",15,Muted,105);
        Right(662,477,"当前",15,Paper,_bold,80);Right(792,477,"签署后",15,Gold,_bold,99);
        void Compare(int y,string title,double before,double after,string shown,string next,string note)
        {
            bool over=HitArea(Rect(476,y-4,325,36),title,null,note);
            Bevel(476,y-4,325,36,over?Worn:Gun,Black);
            LabelAt(485,y+2,title,15,Muted,92);
            Right(663,y+2,shown,15,White,_mono,98);
            Right(792,y+2,next,15,after>before+.001?Green:after<before-.001?Red:Paper,_mono,112);
        }
        Compare(510,"稳定度",current.Stability,bill.Stability,$"{current.Stability:0.0}%",$"{bill.Stability:0.0}%","动员速度和产出会随稳定度变化。");
        Compare(550,"民用工时",current.Civil,bill.Civil,$"{current.Civil:N1}",$"{bill.Civil:N1}","每日可用工时，扣除贸易占用。");
        Compare(590,"军工产能",current.Military,bill.Military,$"{current.Military:N1}",$"{bill.Military:N1}","装备生产的基础产能，实际产量还受原料和转产影响。");
        Compare(630,"后备人力",current.Reserves,bill.Reserves,K(current.Reserves),K(bill.Reserves),"法令生效时可立即使用的人员。");
        Compare(670,"待报到",current.Pending,bill.Pending,K(current.Pending),K(bill.Pending),"本批实际报到会分多日完成。");
        string text=!bill.Available && bill.Cost>0?bill.Restriction:bill.OverQuota>0?
            $"仍有 {bill.OverQuota:N0} 人超出新名额。":bill.Pending>0?$"按当前条件约 {bill.Days} 天到齐。\n预计完成日   {Format(S.Day+bill.Days)}":
            bill.Cost==0?"选择左侧法令查看调整后的结果。":"根据现有设备、稳定度和贸易合同估算。";
        Para(480,721,318,text,16,bill.Available || bill.Cost==0?Muted:Red,3,3);
        Button(476,804,325,53,bill.Cost==0?"现行法令":"签署"+bill.Name,Player!=null && bill.Available?
            ()=>RunFor($"law {(_levy?"draft":"economy")} {_billLevel}"):null,text,bill.Available,"policy",17);
    }
}
