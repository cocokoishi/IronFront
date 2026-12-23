using Godot;
using IronFront.Core;
namespace IronFront.Game;

public partial class IronFront
{
    private void DiplomacyPane()
    {
        var b=Selected;var a=Side;
        Tabs("外交","各国","研判","援助","协防");
        if(_tab==4){CoalitionPane();return;}
        if(_tab==1)
        {
            var countries=Game.Active.OrderByDescending(x=>x.Def.GreatPower).ThenBy(x=>x.Tag).ToArray();
            int start=LimitPage(countries.Length,10);
            for(int n=0;n<10 && n+start<countries.Length;n++)
            {
                var t=countries[n+start];
                int y=242+n*56;
                bool over=HitArea(Rect(Left,y,Pane,50),t.Name,()=>
                {
                    _foreign=t.Tag;_tab=0;_page=0;_area=t.Capital;CenterOn(_area);
                    if(Player==null)_pickedTag=t.Tag;
                },t.Tag+" · "+t.Government);
                Bevel(Left,y,Pane,50,t==b?Olive:over?Steel:Gun,t==b?Brass:Line);
                Flag(t.Tag,Left+12,y+10,48,30);
                LabelAt(Left+72,y+10,t.Name,18,White,172,_bold);
                LabelAt(Left+243,y+14,t.Bloc==""?"未结盟":t.Bloc,14,Muted,91);
                Right(End-11,y+14,t.Tag,14,Gold,_mono,60);
            }
            PageControls(countries.Length,10);
            return;
        }
        if(_tab==3){TradePane(true);return;}
        Flag(b.Tag,Left,249,87,56);
        LabelAt(Left+106,233,b.Name,24,Paper,238,_bold);
        Small(Left+107,273,b.Government+" / "+(b.Bloc==""?"未结盟":b.Bloc),Muted,257);
        Button(End-40,255,40,36,"",()=>CenterOn(b.GovernmentAt),"定位政府",glyph:"target");
        if(_tab==2)
        {
            Section(Left,332,Pane,"内阁判断",b.Auto?"AI":"PLAYER");
            LabelAt(Left,373,b.Plan==""?"暂未作出评估":b.Plan,17,Gold,Pane,_bold);
            Para(Left,412,Pane,b.PlanReason,16,White,3);
            string aim=b.Aim==""?"暂无行动":Catalog.Name(b.Aim)+"    "+b.Pressure.ToString("P0");
            KeyValue(492,"行动准备",aim);
            Meter(Left,533,Pane,7,b.Pressure,Brass);
            var operation=Game.Fighting.Where(w=>w.Involves(b.Tag)).Select(w=>w.For(b.Tag)).FirstOrDefault(op=>op.Active);
            if(operation!=null)
            {
                Section(Left,567,Pane,"陆上主攻方向","OPERATIONS");
                Button(Left,613,Pane,42,AtName(operation.Staging)+"  →  "+AtName(operation.Goal),
                    ()=>{SetMode(5);CenterOn(operation.Goal);},"显示作战地区",glyph:"target");
                KeyValue(663,operation.Stage,operation.Preparation.ToString("P0"));
                Meter(Left,700,Pane,6,operation.Preparation,Brass);
                Para(Left,728,Pane,operation.Reason,16,White,3);
                Small(Left,818,$"累计投入燃料 {operation.FuelCost:N0}",Muted,Pane);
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
        KeyValue(443,"现役 / 工业",$"{b.Divisions} 师   /   {b.TotalFactories:0} 座");
        Section(Left,488,Pane,"外交行动",b.Tag);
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
            string warWord=hostile?"提议停火":order==null && !S.FreeDiplomacy?"准备战争理由":order!=null && order.Due>S.Day?"正在准备 · "+(order.Due-S.Day)+" 天":"宣战";
            if(!hostile)
            {
                void Act(int pos,string label,string cmd,string hint)
                {
                    Button(Left+pos%2*209,535+pos/2*48,201,39,label,()=>RunFor(cmd+" "+b.Tag),hint,size:16);
                }
                Act(0,"改善关系","improve","24 政治点 · 增加互信");
                Act(1,"独立保障","guarantee","48 政治点 · 对方遇袭后收到参战请求");
                Act(2,"缔结同盟","ally","70 政治点 · 对方关系需要达到 +45");
                Act(3,"互不侵犯","pact","38 政治点 · 对方关系需要达到 +20");
                Act(4,"军事通行","access","对方关系需要达到 +32");
                Act(5,"石油禁运","embargo","石油产能 30 · 35 政治点");
            }
            else
            {
                var war=Game.Conflict(a.Tag,b.Tag)!;
                Para(Left,538,Pane,war.Reason,16,Paper,2);
                KeyValue(606,"开战日期",Catalog.Format(war.Start));
                KeyValue(641,"双方军事损失",K(war.LossA)+"  /  "+K(war.LossB));
            }
            Button(Left,691,Pane,46,warWord,order!=null && order.Due>S.Day && !hostile?null:
                ()=>RunFor((hostile?"peace":order!=null || S.FreeDiplomacy?"declare":"justify")+" "+b.Tag),
                "准备完成后仍需再次确认宣战",true,"army",17,hostile?Olive:Rust);
            if(order!=null)Button(Left,750,Pane,35,"取消战争准备",()=>RunFor("cancel justify "+b.Tag),size:15);
        }
        if(b!=Player && b.Active)
            Button(Left,809,Pane,47,"接管 "+b.Name,()=>Send("tag "+b.Tag),"原政权交由内阁继续指挥",Player==null,"flag");
    }
}

