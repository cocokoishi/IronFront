using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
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
        var papers=S.News.Where(n=>n.Actor==c.Tag || n.Other==c.Tag).TakeLast(4).Reverse().ToArray();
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
