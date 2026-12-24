using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    public double BreakingPoint(Country c) => Limit(.26+.32*c.Unity+.0014*c.Stability+
        .0008*c.Support-.0013*c.Fatigue+(c.Doctrine=="纵深"?.12:0),.29,.87);

    // Metropolitan boundaries change with a government in exile, a restored
    // capital or a partition. The atlas and the weights in one charter are
    // fixed, whereas control and the Spanish civil war claims remain live.
    private sealed record Heartland(int Capital,int[] Charter,(int Id,double Points)[] Places);
    private readonly Heartland?[] _heartlands=new Heartland?[Nations.Count];
    private (int Id,double Points)[] HomePoints(Country c)
    {
        int[] home=c.Jurisdiction.Length>0?c.Jurisdiction:Origins[c.Tag=="SPA"?"SPR":c.Tag];
        var prior=_heartlands[c.Index];
        if(prior!=null && prior.Charter==home && prior.Capital==c.OriginalCapital)return prior.Places;
        double seat=Math.Max(10,Math.Sqrt(home.Count(x=>Map[x].IsHub))*3);
        var places=home.Where(i=>!IsOverseas(c,i))
            .Select(i=>(i,Map[i].Value+(i==c.OriginalCapital?seat:0))).ToArray();
        _heartlands[c.Index]=new(c.OriginalCapital,home,places);
        return places;
    }

    private void Review()
    {
        foreach(var w in Fighting.ToArray())
        {
            if(!w.Active)continue;
            var a=C(w.A);var b=C(w.B);
            w.Occupied=_occupied[a.Index,b.Index]-_occupied[b.Index,a.Index];
            w.HighWater=Math.Max(w.Occupied,w.HighWater);
            if(w.Type=="limited")NegotiateFrontier(w,a,b);
        }
        foreach(var c in Active.Where(c=>c.AtWar).ToArray())
        {
            if(!c.AtWar)continue;
            double total=0,lost=0;
            var enemyShares=new Dictionary<string,double>();
            bool civil=c.Tag is "SPA" or "SPR";
            foreach(var (i,weight) in HomePoints(c))
            {
                if(civil && R(i).Owner!=c.Tag)continue;
                total+=weight;
                var holder=_holder[i];
                if(holder==c || !c.Hostile(holder.Tag))continue;
                lost+=weight;
                enemyShares[holder.Tag]=enemyShares.GetValueOrDefault(holder.Tag)+weight;
            }
            c.VictoryLoss=total>0?lost/total:0;
            if(R(c.OriginalCapital).Control==c.Tag && c.Capital!=c.OriginalCapital)
            {c.Capital=c.OriginalCapital;c.CapitalLostDay=-1;}
            if(R(c.Capital).Control!=c.Tag && Lands(c.Tag).Count>0)
            {
                c.Capital=ReserveHeadquarters(c);
                c.Stability=Limit(c.Stability-(c.WartimeSeat>0?2:7),5,100);
                c.CapitalLostDay=D;
                _networks.Clear();
                Report("headquarters",c.Tag,at:c.Capital,note:c.WartimeSeat>0?
                    $"政府仍在{At(c.WartimeSeat)}运作。":"政府开始重整行政机关。");
            }
            bool lostCapital=c.Hostile(R(c.OriginalCapital).Control);
            bool spent=c.Fielded<Math.Max(400,c.Def.Divisions*900) && c.VictoryLoss>.14;
            bool compelled=c.VictoryLoss>=BreakingPoint(c) || lostCapital && c.VictoryLoss+(c.WartimeSeat>0?.025:.15)>BreakingPoint(c);
            bool blockade=NavalCollapse(c);
            if(blockade)compelled=true;
            if((compelled || spent || Lands(c.Tag).Count==0 || total<=0) && c.Rivals.Count>0)
            {
                string winner=enemyShares.Count>0?enemyShares.MaxBy(x=>x.Value).Key:
                    c.Rivals.MaxBy(t=>Potential(C(t)))!;
                if(blockade && c.Approaches.Where(p=>c.Hostile(p.Opponent)).MaxBy(p=>p.Blocked*p.Traffic) is {} attacker)
                {
                    winner=attacker.Opponent;
                }
                if(winner=="GER" && c.Tag=="FRA" && AwaitFrenchTerms(c))continue;
                if(c.Tag=="GRE" && !blockade && HoldIsland(c))continue;
                if(winner!=c.Tag && C(winner).Active)
                {
                    if(blockade)Report("maritimecollapse",c.Tag,winner,c.Capital,
                        $"投降前，{c.Name}工业开工率降至 {c.IndustryHealth:P0}，海运通达率仅为 {c.SeaAccess:P0}。");
                    Annex(C(winner),c,"defeat");
                }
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

