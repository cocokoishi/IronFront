using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    public double BreakingPoint(Country c) => Limit(.26+.32*c.Unity+.0014*c.Stability+
        .0008*c.Support-.0013*c.Fatigue+(c.Doctrine=="纵深"?.12:0),.29,.87);

    private void Review()
    {
        foreach(var w in Fighting.ToArray())
        {
            if(!w.Active)continue;
            var a=C(w.A);var b=C(w.B);
            w.Occupied=Origins[b.Tag].Count(i=>R(i).Control==a.Tag) - Origins[a.Tag].Count(i=>R(i).Control==b.Tag);
            w.HighWater=Math.Max(w.Occupied,w.HighWater);
            if(w.Type=="limited" && AI(a) && AI(b) && (w.Occupied>=2 || w.Occupied>=1 && D-w.Start>90 || w.LossA>62000))
            {
                int disputed=Origins[b.Tag].Where(i=>Map[i].Adjacent.Any(j=>Map[j].Tag==a.Tag)).MinByOrDefault(i=>Distance(i,Find("列宁格勒")));
                Peace(a,b,true);
                a.Decisions.Add("buffer/"+b.Tag);
                if(disputed!=0 && w.Occupied>=1)
                {
                    Transfer(disputed,a.Tag,true);b.Decisions.Add("border_lost");
                    Report("diplomacy",a.Tag,b.Tag,disputed,$"停火附加条款将{At(disputed)}交给{a.Name}。{b.Name}保留独立。",severity:2);
                }
                continue;
            }
        }
        foreach(var c in Active.Where(c=>c.AtWar).ToArray())
        {
            if(!c.AtWar)continue;
            int[] home=c.Tag=="SPA"?Origins["SPR"]:Origins[c.Tag];
            double total=0,lost=0;
            var enemyShares=new Dictionary<string,double>();
            foreach(int i in home)
            {
                if(IsOverseas(c,i))continue;
                var r=R(i);
                if(c.Tag is "SPA" or "SPR" && r.Owner!=c.Tag)continue;
                double weight=Map[i].Value+(i==c.OriginalCapital?Math.Max(10,Math.Sqrt(home.Count(x=>Map[x].IsHub))*3):0);
                total+=weight;
                if(!c.Hostile(r.Control))continue;
                lost+=weight;
                enemyShares[r.Control]=enemyShares.GetValueOrDefault(r.Control)+weight;
            }
            c.VictoryLoss=total>0?lost/total:0;
            if(R(c.OriginalCapital).Control==c.Tag && c.Capital!=c.OriginalCapital)
            {c.Capital=c.OriginalCapital;c.CapitalLostDay=-1;}
            if(R(c.Capital).Control!=c.Tag && Lands(c.Tag).Count>0)
            {
                c.Capital=Lands(c.Tag).MaxBy(i=>Map[i].Value+(Map[i].Tag==c.Tag?5:0)+R(i).Rail*.3+
                    Math.Min(3,Distance(c.OriginalCapital,i)/350)-
                    (Map[i].Adjacent.Any(j=>c.Hostile(R(j).Control))?4:0));
                c.Stability=Limit(c.Stability-7,5,100);
                c.CapitalLostDay=D;
                if(c.Doctrine=="纵深" && c.IndustryBase>4 && !c.Decisions.Contains("evacuation"))
                {
                    c.Decisions.Add("evacuation"); c.ArmsBonus+=Math.Min(12,c.Def.Arms*.36);
                    Report("rail",c.Tag,at:c.Capital,note:"战时搬迁的机床进入后方厂房，减少了前线失地带来的工业损失。",severity:2);
                }
            }
            bool lostCapital=c.Hostile(R(c.OriginalCapital).Control);
            bool spent=c.Fielded<Math.Max(400,c.Def.Divisions*900) && c.VictoryLoss>.14;
            bool compelled=c.VictoryLoss>=BreakingPoint(c) || lostCapital && c.VictoryLoss+.15>BreakingPoint(c);
            if(c.Government=="军政" && c.Doctrine=="制海" && c.Blockade>.5 && c.Fuel<50 &&
                c.Ships<c.Def.Fleet*.2 && c.Fatigue>32 && c.IndustryHealth<.65)compelled=true;
            if((compelled || spent || Lands(c.Tag).Count==0 || total<=0) && c.Rivals.Count>0)
            {
                string winner=enemyShares.Count>0?enemyShares.MaxBy(x=>x.Value).Key:
                    c.Rivals.MaxBy(t=>Potential(C(t)))!;
                if(winner!=c.Tag && C(winner).Active)Annex(C(winner),c,"defeat");
            }
        }
        if(S.WorldWarDay>=0 && S.EndDay<0)
        {
            bool major=Active.Any(c=>c.Def.GreatPower && c.AtWar && c.Rivals.Any(t=>C(t).Def.GreatPower));
            bool axis=Active.Any(c=>c.Bloc=="轴心" && c.Def.GreatPower && c.AtWar);
            if(!major && (!axis || !Active.Any(c=>c.Bloc=="同盟" && c.Def.GreatPower && c.AtWar)))
            {
                S.EndDay=D;
                S.Ending=!C("GER").Active && !C("JAP").Active?"轴心国战败":
                    !C("ENG").Active && !C("SOV").Active && C("GER").Active?"轴心国取得大陆优势":"大国间战事告一段落";
                var leader=Active.MaxBy(Potential);
                if(leader!=null)Report("victory",leader.Tag,note:$"{S.Ending}。军事人员累计损失约 {S.Countries.Values.Sum(c=>c.Losses):N0} 人，流离失所约 {S.Displaced:N0} 人次。");
            }
        }
    }
}

