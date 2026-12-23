using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    private bool NegotiateFrontier(War war,Country claimant,Country defender)
    {
        if(!AI(claimant) || !AI(defender) || D-war.Start<56 || S.Battles.Any(e=>e.War==war.Id))return false;
        double strain=war.LossA/Math.Max(1000,claimant.Fielded+war.LossA);
        double pressure=war.LossB/Math.Max(1000,defender.Fielded+war.LossB);
        bool withdraw=strain>.058 || claimant.VictoryLoss>.08 || claimant.Supply<.39 || claimant.Fatigue>56;
        bool stalled=D-war.LastAdvance>=168;
        bool concede=!withdraw && war.Occupied>0 && (pressure>.047 || defender.VictoryLoss>.11 ||
            D-war.Start>=135 && war.Occupied>=2);
        if(!withdraw && !stalled && !concede)return false;
        int disputed=0;
        if(concede)
        {
            // A defensible buffer must be in our hands, on the actual
            // frontier and connected to the home supply network.
            double best=double.NegativeInfinity;
            foreach(int id in Origins[defender.Tag])
            {
                var cell=R(id);
                if(Controller(id)!=claimant || cell.Owner!=defender.Tag || D-cell.LastChange<35 ||
                    Map[id].Capital || id==defender.Capital || !Connected(claimant.Capital,id) ||
                    SupplyAt(claimant,id)<.34)continue;
                double value=0;
                foreach(int near in Map[id].Adjacent)
                    if(Map[near].Tag==claimant.Tag && Controller(near)==claimant)
                        value+=1+Map[near].Value+R(near).Rail*.4;
                if(value<=0 || value<=best)continue;
                disputed=id;best=value;
            }
            if(disputed==0 && !stalled)return false;
        }
        if(!Peace(claimant,defender,true).Ok)return false;
        if(disputed>0)
        {
            Transfer(disputed,claimant.Tag,true);
            claimant.Decisions.Add("buffer/"+defender.Tag);
            if(!defender.Decisions.Contains("border_lost"))defender.Decisions.Add("border_lost");
            Report("diplomacy",claimant.Tag,defender.Tag,disputed,
                $"停火谈判确认{claimant.Name}保留已控制的{At(disputed)}。双方撤出其他占领区。",severity:2);
        }
        return true;
    }
}
