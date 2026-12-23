using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    private (Army? Unit,PassageReport? Sailing) CreteLift(Country g)
    {
        if(!g.Active || !g.AtWar || !Held("GRE",998) || !Held("GRE",1000) || g.OriginalCapital!=998 ||
            g.Column!=null || g.WartimeSeat!=0 || Pinned(998) || Pinned(1000) ||
            R(1000).Port<=0 || R(998).Port<=0 || (!g.Hostile("ITA") && !g.Hostile("GER")))return default;
        if(!Incursion(g).Any(i=>Distance(i,998)<330))return default;
        var guard=g.Armies.Where(u=>u.At==998 && !InTransit(u) && !InAction(u.Id) && u.FieldPlan==0 &&
            u.Host=="" && !u.Regrouping(D) && u.RestUntil<=D && u.Order=="auto" &&
            u.Strength>.45 && u.Org>.31 && u.Usable>.45 && u.Supply>.27).OrderByDescending(u=>u.Divisions)
            .ThenBy(u=>u.Id).FirstOrDefault();
        if(guard==null || guard.Divisions==1 && !g.Armies.Any(u=>u!=guard && Stationed(u,998)))return default;
        var draft=guard.Draft();draft.Divisions=1;
        var leg=InspectPassage(g,draft,998,1000);
        if(leg.Ships>g.Convoys-MilitaryConvoys(g))return default;
        return (guard,leg);
    }

    private NegotiatingPosition IslandRefuge(Country g)
    {
        var (unit,plan)=CreteLift(g);
        if(unit==null || plan==null)
            return new("需要敌军逼近雅典、两端港口可用、足够的运输船和可抽调的雅典驻军",
                "首都须留下守军，手动命令中的部队不会被抽调。",1000,[],true);
        string status=$"从{unit.Name}抽调 1 师，需 {plan.Ships} 艘运输船、{plan.Fuel:0.#} 燃料，预计航行 {plan.Days} 天。";
        return new(plan.Issue,status,1000,[],true);
    }

    private void EmbarkCabinet(Country c)
    {
        var (guard,lift)=CreteLift(c);
        if(guard==null || lift==null || lift.Issue!="")throw new InvalidOperationException("撤离条件已经改变");
        var escort=guard.Divisions>1?Detach(c,guard,1):guard;
        ResetOrder(escort);
        escort.Order="move";escort.Objective=lift.To;escort.Route=[lift.To];escort.Executing=true;
        BoardShips(c,escort,lift,true);StartMarch(c,escort,lift.To);
        c.Column=new WartimeColumn{At=lift.From,Goal=lift.To,Workshop=lift.From,Start=D,Next=escort.Arrive,
            Transport=escort.Id,Route=[lift.To]};
        S.Choices.RemoveAll(q=>q.Tag==c.Tag && q.Key=="relocate");
        Report("crete",c.Tag,at:lift.To,note:$"护送部队 #{escort.Id}，计划于 {Format(escort.Arrive)} 靠岸。");
    }

    private void TrackCabinet(Country c,WartimeColumn column)
    {
        var unit=c.Armies.Find(u=>u.Id==column.Transport);
        if(unit?.Convoy!=null)
        {
            column.Next=Math.Max(D+1,unit.Arrive);
            return;
        }
        if(unit==null || unit.At!=column.Goal || Controller(column.Goal)!=c ||
            unit.Strength<=.05 || R(column.Goal).Port==0)
        {
            StopColumn(c,"护送船队未能在预定港口完成卸载。");return;
        }
        c.WartimeSeat=column.Goal;c.Column=null;S.Revision++;
        Report("islandseat",c.Tag,at:unit.At);
    }

    // An island command must be supplied and guarded. The evacuation never
    // hands mainland territory to the enemy, and makes no extra divisions.
    private bool HoldIsland(Country c)
    {
        if(c.Tag!="GRE" || !Signed("crete") || c.OriginalCapital!=998 || !Held("GRE",1000) ||
            R(1000).Port==0 || c.SeaAccess<.18 || !c.Hostile(R(998).Control))return false;
        if(c.Column is {Transport:>0} column && D-column.Start<=18 &&
            c.Armies.Any(u=>u.Id==column.Transport && u.Afloat && u.To==1000))return true;
        if(c.WartimeSeat!=1000 || !c.Armies.Any(u=>u.At==1000 && !u.Afloat && !u.Withdrawing(D) &&
            u.Strength>.22 && u.Supply>.18))return false;
        c.Capital=c.OriginalCapital=1000;c.WartimeSeat=0;c.CapitalLostDay=-1;
        c.Jurisdiction=Origins[c.Tag].Where(i=>Map[i].Hub==1000).ToArray();
        c.VictoryLoss=0;c.Besieged=0;c.IsolationDay=-1;
        _networks.Clear();_berthDay=-1;S.Revision++;
        Report("cretecommand",c.Tag,at:1000);
        return true;
    }

    private void RestoreAthens()
    {
        var g=C("GRE");
        if(!g.Active || !Signed("crete") || g.OriginalCapital!=1000 || !Held("GRE",998) ||
            Pinned(998) || R(998).Port<1 || g.AtWar && D-R(998).LastChange<28)return;
        g.Capital=g.OriginalCapital=998;g.WartimeSeat=0;g.Jurisdiction=[];g.CapitalLostDay=-1;
        g.Besieged=0;g.IsolationDay=-1;g.VictoryLoss=0;
        _networks.Clear();_berthDay=-1;S.Revision++;
        Report("athensreturn",g.Tag,at:998);
    }

    private bool MainlandOccupied()=>!C("GRE").Active && C("GRE").Occupied ||
        Signed("crete") && C("GRE").OriginalCapital==1000 && !Held("GRE",998) &&
        !Origins["GRE"].Any(i=>Map[i].Hub is 999 or 1002 or 1001 or 1004 && Controller(i).Tag=="GRE" && Map[i].IsHub);
}
