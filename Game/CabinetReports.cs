using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private void CabinetPapers(Country c)
    {
        var pending=S.Choices.Where(q=>q.Tag==c.Tag).OrderBy(q=>q.ExpiresAt).ToArray();
        var needs=Game.HomeFront(c);
        int total=pending.Length+needs.Available.Length;
        Section(Left,236,Pane,"待议与提案",$"资金 {c.Bank:N1}");
        int start=LimitPage(total,3);
        for(int i=start;i<Math.Min(total,start+3);i++)
        {
            float y=278+(i-start)*51;
            var q=i<pending.Length?pending[i]:null;
            var next=q==null?needs.Available[i-pending.Length]:null;
            var opinion=q==null?next!.Review:Game.Examine(q);
            string title=opinion.Decision.Title;
            bool active=q!=null;
            void Open()
            {
                if(q!=null)_issue=q.Id;
                else
                {
                    var key=next!.Key;
                    if(!Send("homefront "+key).Ok)return;
                    _issue=S.Choices.Last(x=>x.Tag==c.Tag && x.Key==key).Id;
                }
                Modal("decision");
            }
            bool hot=HitArea(Rect(Left,y,Pane,45),title,c==Player && (active || !Game.AI(c))?Open:null,
                opinion.Decision.Body+"\n"+(active?"点击处理这项议题":"提请审议后开始计算答复期限"));
            SwitchFace(Left,y,Pane,45,c==Player && (active || !Game.AI(c)),active,hot);
            LabelAt(Left+14,y+10,title,16,active?Paper:White,295,_bold);
            Right(End-12,y+10,active?Format(q!.Expire,q.ExpireHour)[5..]:Game.AI(c)?"评估中":"提请审议",15,
                active?Gold:opinion.FirstAllowed?Green:Muted,_bold,91);
        }
        if(total>3)Pager(Left,433,Pane,_page,total,3,v=>_page=v);
        if(total==0)Para(Left+3,291,Pane-6,"暂时没有待处理的议题。出现燃料短缺、伤员积压等情况时，相关部门会将提案送到这里。",16,Muted,3);
        if(total is >0 and <=3)Small(Left+2,434,"选择提案查看成本、影响与内阁建议。",Muted,Pane-2);
    }

    private void DomesticRecord(Country c)
    {
        var h=c.Home;
        var active=new (string Name,int Days)[]{
            ("医疗专列",h.TrainDays),("交通限行",c.RationDays),("安置住房",h.HousingDays),
            ("工厂轮休",h.RestDays),("陆军合练",h.DrillDays),("借调工程师",h.LabDays)};
        var entries=active.Where(t=>t.Days>0).Select(t=>$"{t.Name} {t.Days} 天").ToArray();
        Section(Left,476,Pane,"执行情况",entries.Length==0?"无临时安排":"剩余天数");
        if(entries.Length>0)Para(Left+3,519,Pane-6,string.Join("    ",entries),16,Green,3,4);
        else Para(Left+3,519,Pane-6,c.Displaced>0?$"已安置 {h.Settled:N0} 人次，仍有 {c.Displaced-h.Settled:N0} 人等待安置。":"各部门正在按常规安排运作。",16,Muted,3,4);
        if(h.Minutes.LastOrDefault() is {} minute)
        {
            Small(Left+3,597,Format(minute.Day)+"   "+minute.Title,Gold,Pane-4);
            Para(Left+3,629,Pane-6,minute.Action,16,White,2,4);
            HitArea(Rect(Left,590,Pane,86),"上次决定",null,minute.Evidence);
        }
        else Para(Left+3,600,Pane-6,"内阁可代管生产、科研、征召、建设和外交。前线也可以单独委托。",16,Muted,3,4);
        Button(Left,690,Pane,46,"后方与战伤报告",()=>{_tab=5;_page=0;},glyph:"truck");
        Button(Left,750,Pane,46,c.Auto?"停用本国内阁 AI":"委托内阁 AI",()=>Send("ai "+c.Tag),active:c.Auto);
        Button(Left,810,Pane,46,Player==null?"接管 "+c.Name:"进入观察模式",()=>Send(Player==null?"tag "+c.Tag:"observe"),glyph:"eye");
    }

    private void CabinetReports(Country c)
    {
        string[] names=["产能","现役","稳定","燃料"];
        Section(476,183,325,"内阁月报",c.Tag);
        for(int i=0;i<4;i++)
        {
            int n=i;
            Button(476+i*82,224,77,35,names[i],()=>_ledgerMeasure=n,active:_ledgerMeasure==i,size:15);
        }
        var list=S.History.Where(m=>m.Powers.ContainsKey(c.Tag)).TakeLast(25).ToArray();
        double Value(Snapshot s)=>_ledgerMeasure switch{1=>s.Men,2=>s.Stability,3=>s.Fuel,_=>s.Industry};
        string TextOf(double amount)=>_ledgerMeasure switch{1=>K(amount)+" 人",2=>$"{amount:0.0}%",3=>K(amount),_=>amount.ToString("N0")};
        Bevel(476,274,325,191,Inset,Black,true);
        if(list.Length>1)
        {
            double[] values=list.Select(m=>Value(m.Powers[c.Tag])).ToArray();
            double high=values.Max(),low=values.Min(),span=Math.Max(1,high-low);
            var path=new Vector2[list.Length];
            for(int i=0;i<4;i++)Box(488,313+35*i,301,1,Op(Line,.46f));
            for(int n=0;n<values.Length;n++)
                path[n]=new(490+n*296f/(values.Length-1),421-(float)((values[n]-low)/span)*104);
            var ink=values[^1]>=values[0]?Green:Red;
            _pen.DrawPolyline(path,ink,2.4f,true);
            LabelAt(490,282,TextOf(values[0]),15,Muted,137);
            Right(786,282,TextOf(values[^1]),16,ink,_bold,147);
            Small(490,434,Format(list[0].Day)[..7],Muted,120);
            Right(787,434,Format(list[^1].Day)[..7],15,Muted,_mono,110);
            for(int n=0;n<path.Length;n++)
            {
                float w=296f/(path.Length-1);
                if(HitArea(Rect(Math.Max(478,path[n].X-w/2),307,n==0 || n==path.Length-1?w/2+5:w,122),
                    "月报 "+n,null,Format(list[n].Day)+"    "+TextOf(values[n])))
                    Dot(path[n].X,path[n].Y,4,Paper);
            }
        }
        else CenterText(477,353,323,"下份月报抵达后显示趋势",16,Muted);
        Section(476,493,325,"国内电讯","WIRE");
        var papers=S.News.Concat(Game.JournalEntries()).Where(n=>n.Actor==c.Tag || n.Other==c.Tag).OrderByDescending(n=>n.Id).Take(4).ToArray();
        for(int i=0;i<papers.Length;i++)
        {
            var item=papers[i];int y=533+i*65;
            bool hot=HitArea(Rect(476,y,325,59),item.Title,()=>OpenArticle(item.Id),item.Title);
            Bevel(476,y,325,59,hot?Worn:Gun,Black);
            Small(487,y+4,Format(item.Day),Gold,287);
            LabelAt(487,y+27,item.Title,16,Paper,301,_bold);
        }
        if(papers.Length==0)Small(478,554,"暂无本国电讯。",Muted);
        Button(477,812,323,45,"翻阅本国新闻",()=>{Panel("wire");_tab=1;},glyph:"news",size:16);
    }

    private void DomesticFront(Country c)
    {
        var report=Game.Personnel(c);
        Section(476,183,325,"本土动员",c.AtWar?"交战":"和平");
        void Row(int y,string label,string value,Color? color=null)
        {
            Small(478,y,label,Muted,166);Right(794,y-1,value,16,color??Paper,_bold,155);
        }
        Row(224,"累计军事损失",K(c.Losses)+" 人",c.Losses>0?Red:Paper);
        Row(257,"流离失所",K(c.Displaced)+" 人");
        Row(290,"守备与治安占用",$"{c.SecurityFraction:P1}");
        Row(323,"工业运行率",$"{c.IndustryHealth:P1}");
        Row(356,"补足缺员后余量",K(report.Balance30)+" 人",report.Balance30<0?Red:Green);
        HitArea(Rect(476,351,325,36),"后备预计",null,"按现有到队速度和医院的出院计划推算未来 30 天，并扣除现有缺员。未包含未来伤亡和新训练。");
        Button(477,402,156,43,"兵役法令",()=>_tab=2,glyph:"policy",size:16);
        Button(640,402,160,43,"战伤后送",()=>_tab=5,glyph:"truck",size:16);
        var wars=Game.Fighting.Where(w=>w.Involves(c.Tag)).OrderByDescending(w=>w.LossA+w.LossB).ToArray();
        Section(476,477,325,"正在进行的战争",wars.Length.ToString());
        if(wars.Length==0)
        {
            Picture(24,Rect(477,533,323,133));
            Para(478,689,323,"暂未与其他国家交战。可提前检查后备人力与动员条件。",16,Muted,3);
        }
        for(int i=0;i<Math.Min(4,wars.Length);i++)
        {
            var war=wars[i];int y=520+i*67;
            var foe=Game.C(war.Other(c.Tag));
            bool hot=HitArea(Rect(476,y,325,62),"战况 "+foe.Name,()=>OpenWarBriefing(war),"转至该战区的攻防作战图");
            Bevel(476,y,325,62,hot?Worn:Gun,Black);
            Flag(foe.Tag,485,y+13,53,34);
            LabelAt(548,y+4,foe.Name,16,Paper,194,_bold);
            Small(548,y+31,$"开战 {S.Day-war.Start} 天   损失 "+K(war.A==c.Tag?war.LossA:war.LossB),Muted,239);
        }
        Button(477,812,323,45,"查看全部战区",()=>OpenWarBriefing(),active:wars.Length>0,glyph:"army",size:16);
    }
}
