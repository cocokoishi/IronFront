using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private void NationalCalendar(Country c)
    {
        var jobs=Game.Schedule(c,true);
        Section(476,183,325,"任务日程",jobs.Count+" 项");
        if(jobs.Count==0)
        {
            Picture(0,Rect(477,231,323,134));
            Para(478,393,319,"点左侧任务可立即执行。想提前安排几项任务时，打开国家任务树，点选目标，再点「规划至此」。",17,White,5);
        }
        int limit=Math.Min(5,jobs.Count);
        for(int n=0;n<limit;n++)
        {
            var item=jobs[n];int y=225+n*77;
            bool hot=HitArea(Rect(476,y,325,70),"计划 "+item.Name,()=>OpenTree(true,item.Id),
                $"{Format(item.Start)} 开始   {Format(item.Finish)} 预计完成\n"+Simulation.Focuses[item.Id].Effect);
            Bevel(476,y,325,70,hot?Steel:item.Active?Olive:Gun,item.Active?Brass:Black);
            ProjectArt(item.Id,Rect(481,y+7,56,56));
            LabelAt(549,y+7,item.Name,16,Paper,170,_bold);
            Right(790,y+9,item.Active?"进行中":item.Goal?"目标":"前置",14,item.Active?Gold:Muted,_zh,68);
            Small(549,y+37,Format(item.Start)+" → "+Format(item.Finish),Muted,248);
        }
        if(jobs.Count>limit)Small(479,608,$"另有 {jobs.Count-limit} 项，完整顺序见排期。",Gold,318);
        Section(476,653,325,"排期所需政治点","");
        int total=jobs.Count(j=>!j.Active)*10;
        Small(478,702,$"后续需要 {total} 点    当前 {Math.Floor(c.Power):N0} 点",total>c.Power?Red:Green,322);
        Para(478,738,319,"日期按当前速度估计。政治点不足时，下一项会等待。",15,Muted,3,3);
        Button(477,810,323,47,"查看完整日程",()=>OpenTree(true,schedule:true),glyph:"policy",size:16);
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
        HitArea(Rect(476,351,325,36),"后备预计",null,"按现有到队速度推算未来 30 天，并扣除现有缺员。未包含未来伤亡和新训练。");
        Button(477,402,323,43,"调整征兵与经济法令",()=>_tab=2,glyph:"policy",size:16);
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
