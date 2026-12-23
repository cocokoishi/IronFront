using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private void HospitalPanel(Country c)
    {
        var row=Game.Hospitals(c);
        Section(Left,237,Pane,"战伤后送",c.AtWar?"战地医院":"军医处");
        KeyValue(281,"陆军累计损失",$"{row.Casualties:N0} 人次");
        KeyValue(314,"其中送达后方",$"{row.Evacuated:N0} 人次");
        HitArea(Rect(Left,279,Pane,66),"战伤后送",null,
            "累计损失记录每一次减员。只有沿开放补给线送回的部分伤员进入医疗系统。俘虏、海难和失踪人员不列入后送名册。");
        Rule(Left,350,Pane);
        KeyValue(363,"排队等候床位",$"{row.Waiting:N0} 人",row.Waiting>row.Capacity?Gold:Paper);
        KeyValue(399,"今日收治 / 上限",$"{row.Admitted:N0} / {row.Capacity:N0} 人");
        Meter(Left+3,433,Pane-6,9,row.Admitted/Math.Max(1,row.Capacity),row.Waiting>0?Gold:Green);
        KeyValue(458,"住院治疗",$"{row.InCare:N0} 人");
        KeyValue(491,"累计康复",$"{row.Recovered:N0} 人次",Green);
        KeyValue(524,"未能归队",$"{row.Unfit:N0} 人次",row.Unfit>0?Red:Muted);
        Section(Left,575,Pane,"医疗专列",row.TrainDays>0?$"余 {row.TrainDays} 天":"常规接送");
        KeyValue(620,"铁路运力占用",$"{row.TrainShare:P1}",row.TrainShare>0?Gold:Paper);
        string note=row.TrainDays>0?"专列按额外收治人数占用铁路，未用的车辆继续运送军需。":
            row.Waiting>0?"候诊拖得越久，能重返岗位的人就越少。发生积压时内阁可调拨医疗专列。":
            "补给线中断后，靠随身物资维持战斗的部队也无法后送伤员。";
        Para(Left+3,666,Pane-6,note,16,Muted,3,4);
        Button(Left,765,Pane,42,"查看补给线路",()=>Panel("supply"),glyph:"truck",size:16);
        Button(Left,815,Pane,43,"查看兵役法令",()=>{_tab=2;_page=0;},glyph:"policy",size:16);
    }

    private void HospitalCalendar(Country c)
    {
        var row=Game.Hospitals(c);
        const int x=476,w=325;
        Section(x,183,w,"康复日程","未来六周");
        Small(x+3,230,"下一批预计出院",Muted,147);
        Right(x+w-4,228,row.Schedule.Length==0?"暂无":Format(row.Schedule[0].Due),17,Gold,_bold,170);
        Small(x+3,269,"今日康复",Muted,143);
        Right(x+w-4,267,$"{row.Today:N0} 人",17,Green,_bold,163);
        Rule(x,307,w);
        for(int week=0;week<6;week++)
        {
            int start=S.Day+1+week*7,y=321+week*48;
            var days=row.Schedule.Where(t=>t.Due>=start && t.Due<start+7).ToArray();
            double people=days.Sum(t=>t.People);
            Small(x+4,y,Format(start)[5..]+" 至 "+Format(start+6)[5..],people>0?White:Muted,190);
            Right(x+w-4,y-1,$"{people:N0} 人",16,people>0?Green:Muted,_mono,109);
            Meter(x+3,y+27,w-6,6,people/Math.Max(1,row.InCare),Green);
            HitArea(Rect(x,y-2,w,44),"出院日程",null,days.Length==0?"本周没有安排出院的伤员。":
                string.Join("\n",days.Select(t=>$"{Format(t.Due)}     {t.People:N0} 人")));
        }
        Section(x,622,w,"人力估计","30 天内");
        Small(x+3,668,"预计康复",Muted,138);
        Right(x+w-4,666,$"{row.Next30:N0} 人",18,Green,_bold,175);
        Para(x+3,718,w-6,$"今天入院需治疗 {row.Days} 天。康复人员先冲抵超额服役名额，其余转入后备。",16,White,3,4);
        Button(x,815,w,43,"返回战时报告",()=>{_tab=4;_page=0;},glyph:"army",size:16);
    }
}
