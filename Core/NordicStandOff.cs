using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    private bool ApproachCopenhagen(Country guest)
    {
        if(!AI(guest) || guest.VictoryLoss>.1 || guest.Supply<.44)return false;
        if(guest.Armies.Any(u=>u.Duty=="mission" && u.Post==1057 && u.Until>=D))return true;
        foreach(var u in guest.Armies.Where(a=>a.Order=="auto" && a.FieldPlan==0 && a.Host=="" &&
            !a.Afloat && !a.Withdrawing(D) && !a.Regrouping(D) && !InTransit(a) && !Posted(a,D) &&
            !InAction(a.Id) && !Pinned(a.At) && !Map[a.At].Adjacent.Any(i=>guest.Hostile(R(i).Control)) &&
            a.Org>.45 && a.Supply>.35 && a.RestUntil<=D && Controller(a.At)==guest &&
            Connected(guest.Capital,a.At)).OrderBy(a=>Distance(a.At,1057)+(Mobile(a)?130:0)).ToArray())
        {
            var path=Route(guest,u.At,1057);
            if(path.Count==0)continue;
            var unit=u.Divisions>3?Detach(guest,u,2):u;
            unit.Route=path;
            if(PostUnit(guest,unit,"",1057,"mission",120))return true;
            unit.Route.Clear();
        }
        return false;
    }

    private void NorthernDeployment()
    {
        var ger=C("GER");var den=C("DEN");var eng=C("ENG");
        // Stop an AI patrol when its specific task ends. Later player
        // instructions or a different theatre own the fleet from then on.
        if(Note("northpatrol") is {State:NoteStatus.Signed} patrol && eng.Active && AI(eng) &&
            eng.Patrol==Oceans.Harbor[1072] && eng.SeaMission=="raid" &&
            S.Timers.GetValueOrDefault("fleet-command/ENG",-1)==patrol.Closed &&
            (!NorthSeaCrisis() || D-patrol.Closed>=110 || eng.Fuel<eng.Consumption*4))
            SetNavalTask(eng,"escort",0);
        if(Note("weser") is {State:NoteStatus.Signed} navy && ger.Active && AI(ger) &&
            ger.Patrol==Oceans.Harbor[1071] && ger.SeaMission=="supremacy" &&
            S.Timers.GetValueOrDefault("fleet-command/GER",-1)==navy.Closed &&
            (!ger.Hostile("NOR") || D-navy.Closed>=90))
            SetNavalTask(ger,"raid",0);
        if(!Signed("belts") || !den.Active || !ger.Active || !HasStation(ger,den) || !Held("DEN",1057) ||
            den.AtWar || Allies(den,ger) || ger.Hostile("DEN"))return;
        int seat=Lands("DEN").Where(i=>Map[i].IsHub && IsOverseas(den,i))
            .MinByOrDefault(i=>i==1059?-100:-Map[i].Value);
        if(seat==0)return;
        if(!ger.Armies.Any(u=>u.At==1057 && !u.Afloat && !u.Withdrawing(D) && !InTransit(u) && u.Strength>.42))
        {ApproachCopenhagen(ger);return;}
        int[] mainland=Lands("DEN").Where(i=>Map[i].Tag=="DEN" && !IsOverseas(den,i)).ToArray();
        if(mainland.Length==0 || mainland.Any(Pinned))return;
        int demob=0;
        foreach(var u in den.Armies.Where(u=>!u.Afloat && mainland.Contains(u.At)).ToArray())
        {
            CloseColumn(u);ReleaseShipping(den,u);den.Armies.Remove(u);
            den.Mobilized=Math.Max(0,den.Mobilized-u.Men);demob+=(int)Math.Round(u.Men);
        }
        DemobilizeGovernment(den);
        den.Capital=den.OriginalCapital=seat;den.CapitalLostDay=-1;
        den.Jurisdiction=Lands("DEN").Except(mainland).ToArray();
        Reassign(ger,mainland,false);
        foreach(var unit in ger.Armies.Where(u=>u.Duty=="mission" && u.Post==1057))CancelPost(unit);
        foreach(var r in S.Agreements.Where(r=>r.Kind=="base" && r.A=="GER" && r.B=="DEN").ToArray())Cancel(r);
        S.Agreements.Add(new Relation{A="GER",B="DEN",Kind="truce",Start=D,Until=D+365});
        den.Building.RemoveAll(j=>Controller(j.At)!=den);den.Recruits.RemoveAll(j=>Controller(j.At)!=den);
        RetireOrders();_networks.Clear();_berthDay=-1;S.Revision++;
        Report("denmark","GER","DEN",seat,$"本土约 {demob:N0} 名军人解除武装。");
    }
}
