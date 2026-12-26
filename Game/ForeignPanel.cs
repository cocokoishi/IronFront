using Godot;
using IronFront.Core;
namespace IronFront.Game;

public partial class IronFront
{
    private string _confirmWar="";
    private void DiplomacyPane()
    {
        var b=Selected;var a=Side;
        Tabs("外交","各国","研判","援助","协防","谈判");
        if(_tab==5){TalksPanel();return;}
        if(_tab==4){CoalitionPane();return;}
        if(_tab==1){CountryIndex(a,b);return;}
        if(_tab==3){TradePane(true);return;}
        Flag(b.Tag,Left,249,87,56);
        LabelAt(Left+106,233,b.Name,24,Paper,238,_bold);
        Small(Left+107,273,b.Government+" / "+(b.Bloc==""?"未结盟":b.Bloc),Muted,257);
        Button(End-40,255,40,36,"",()=>CenterOn(b.GovernmentAt),"定位政府",glyph:"target");
        if(_tab==2)
        {
            if(_intelligence is {Shared:false} intel){PublishedIntent(b,intel);return;}
            Section(Left,332,Pane,"内阁判断",b.Auto?"AI":"PLAYER");
            LabelAt(Left,373,b.Plan==""?"暂未作出评估":b.Plan,17,Gold,Pane,_bold);
            Para(Left,412,Pane,b.PlanReason,16,White,3);
            string aim=b.Aim==""?"暂无行动":Catalog.Name(b.Aim)+"    "+b.Pressure.ToString("P0");
            KeyValue(492,"行动准备",aim);
            Meter(Left,533,Pane,7,b.Pressure,Brass);
            var front=Game.Fighting.FirstOrDefault(w=>w.Involves(b.Tag) && w.For(b.Tag).Active);
            if(front!=null)
            {
                var operation=front.For(b.Tag);
                var requirement=Simulation.OperationFuel(b,front.Other(b.Tag),operation);
                Section(Left,567,Pane,"陆上主攻方向","OPERATIONS");
                Button(Left,613,Pane,42,AtName(operation.Staging)+"  →  "+AtName(operation.Goal),
                    ()=>{SetMode(5);CenterOn(operation.Goal);},"显示作战地区",glyph:"target");
                KeyValue(663,operation.Stage,operation.Preparation.ToString("P0"));
                Meter(Left,700,Pane,6,operation.Preparation,Brass);
                Para(Left,728,Pane,operation.Reason,16,White,3);
                Small(Left,818,$"战区 {requirement.Divisions} 师    累计追加用油 {operation.FuelCost:N1}",Muted,Pane);
                Small(Left,844,$"每 {requirement.Days} 天    集结上限 {requirement.Assembly:0.0}    突击 {requirement.Drive:0.0}",Muted,Pane);
                return;
            }
            Section(Left,567,Pane,"其他目标","ASSESSMENT");
            var options=Game.Assess(b);
            int first=LimitPage(options.Length,3);
            if(options.Length==0)Para(Left,630,Pane,"该政权以本土经济、防务和外交承诺为主，当前没有独立的扩张目标。",16,Muted);
            for(int i=0;i<3 && i+first<options.Length;i++)
            {
                var o=options[i+first];float y=608+i*67;
                LabelAt(Left,y,Catalog.Name(o.Target)+"   /   评估 "+o.Value.ToString("0.0"),16,Paper,Pane,_bold);
                Small(Left,y+28,o.Reason,Muted,Pane);
                HitArea(Rect(Left,y,Pane,61),o.Target,null,o.Reason);
            }
            PageControls(options.Length,3);return;
        }
        bool hostile=a.Hostile(b.Tag);
        KeyValue(332,"政府所在地",Catalog.Map[b.GovernmentAt].Name);
        KeyValue(369,"双边状态",a==b?"本国":hostile?"战争中":Game.Allies(a,b)?"盟友":Game.Agreement(a.Tag,b.Tag,"pact")?"互不侵犯":"和平",hostile?Red:Green);
        KeyValue(406,"对方看法",b.Opinion(a.Tag).ToString("+0;-0;0"));
        KeyValue(443,"对方独立保障",string.Join("、",Game.Active.Where(k=>k.Guarantees.Contains(b.Tag))
            .Select(k=>k.Name).Take(3).DefaultIfEmpty("无")));
        string pair=a.Tag+"/"+b.Tag;
        Section(Left,488,Pane,_confirmWar==pair?"确认战争目标":hostile?"冲突概况":"外交行动",
            Player==null?b.Tag:$"政治点  {Math.Floor(a.Power):N0}");
        if(Player==null || a==b || !b.Active)
        {
            Para(Left,541,Pane,!b.Active?"对方已失去独立指挥权。查看地图以了解占领情况。":a==b && Player!=null?"这是你正在指挥的政权。选择其他国家开展外交。":
                "观察模式可以查看各国内阁的研判，接管政权后即可下令。",16,Muted,4);
            Button(Left,674,Pane,45,"各国列表",()=>{_tab=1;_page=0;},glyph:"world");
            if(!b.Active && Player!=null)
                Button(Left,732,Pane,46,"释放本土",()=>Send("release "+b.Tag),"恢复独立行政");
        }
        else
        {
            var order=S.Orders.FirstOrDefault(o=>o.Side==a.Tag && o.Target==b.Tag);
            bool declaring=!hostile && (S.FreeDiplomacy || order!=null && order.Due<=S.Day);
            if(_confirmWar==pair && declaring && Game.MayFight(a,b))
            {
                var partners=Game.DefensePartners(a,b).Select(c=>c.Name).ToArray();
                LabelAt(Left,531,"向"+b.Name+"宣战",21,Red,Pane,_bold);
                Para(Left,571,Pane,partners.Length==0?"目前没有需要响应防御承诺的第三方。":
                    "可能应邀参战的政权有"+string.Join("、",partners)+"。",16,Paper,3);
                int rise=b.Def.GreatPower?13:9;
                Small(Left,651,$"我方稳定度 −4    对方战争支持 +16    紧张度 +{rise}",Gold,Pane);
                Button(Left,697,191,48,"暂缓",()=>_confirmWar="","返回外交事务");
                Button(Left+201,697,210,48,"确认宣战",()=>{_confirmWar="";RunFor("declare "+b.Tag);},
                    "立即开战，并向双方的防御伙伴发出通知",true,"army",17,Rust);
                return;
            }
            if(!hostile)
            {
                string[] labels=["改善关系","独立保障","缔结同盟","互不侵犯","军事通行","石油禁运"];
                for(int i=0;i<labels.Length;i++)
                {
                    string cmd=Simulation.ForeignActions[i];
                    var offer=Game.Consider(a,b,cmd);
                    bool live=offer.Available;
                    int x=Left+i%2*209,y=530+i/2*50;
                    bool over=HitArea(Rect(x,y,201,43),labels[i],live?()=>RunFor(cmd+" "+b.Tag):null,offer.Hint);
                    Bevel(x,y,201,43,over?Worn:live?Steel:Inset,over?Brass:Black);
                    LabelAt(x+9,y+10,labels[i],16,live?White:Muted,78,_bold);
                    string text=offer.Cost>0?offer.Cost+" 政治点":"免政治点";
                    Right(x+193,y+11,live?text:offer.Constraint,14,live?Gold:new Color("d2a38b"),_zh,111);
                }
                var proposal=Game.Consider(a,b,"justify");
                bool ready=declaring && Game.MayFight(a,b);
                string letter=order!=null && !declaring?$"正在准备 · 剩余 {order.Due-S.Day} 天":
                    declaring?"宣战":"准备战争理由";
                Action? act=ready?()=>_confirmWar=pair:!declaring && proposal.Available?()=>RunFor("justify "+b.Tag):null;
                Button(Left,693,Pane,45,letter,act,ready?"查看可能参战的盟国并确认":proposal.Hint,true,"army",17,Rust);
                if(order!=null)
                {
                    Meter(Left,742,Pane,5,(S.Day-order.Start)/(double)Math.Max(1,order.Due-order.Start),Brass);
                    Button(Left,755,Pane,34,"取消战争准备",()=>RunFor("cancel justify "+b.Tag),size:15);
                }
                else if(!ready)
                {
                    string next=proposal.Available?$"{proposal.Cost} 政治点   ·   {proposal.Effect}":proposal.Constraint;
                    CenterText(Left,755,Pane,next,15,Muted);
                }
            }
            else
            {
                var war=Game.Conflict(a.Tag,b.Tag)!;
                Para(Left,538,Pane,war.Reason,16,Paper,2);
                KeyValue(599,"开战日期",Catalog.Format(war.Start,war.StartHour));
                bool first=war.A==a.Tag;
                KeyValue(641,"我方 / 对方损失",K(first?war.LossA:war.LossB)+"  /  "+K(first?war.LossB:war.LossA));
                Button(Left,693,Pane,45,"提议停火",()=>RunFor("peace "+b.Tag),"对方可能拒绝停火",true,"flag",17,Olive);
            }
        }
        if(b!=Player && b.Active)
            Button(Left,809,Pane,47,"接管 "+b.Name,()=>Send("tag "+b.Tag),"原政权交由内阁继续指挥",Player==null,"flag");
    }
}

