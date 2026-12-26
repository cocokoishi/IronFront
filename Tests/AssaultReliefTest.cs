using IronFront.Core;

internal static class AssaultReliefTest
{
    private static Simulation Open(bool support=false)
    {
        var sim=Simulation.Practice("assault",198);
        sim.S.GlobalAI=false;
        var own=sim.Player!;var ex=sim.S.Exercise!;
        sim.C(ex.Enemy).Armies[0].Divisions=5;
        foreach(var a in own.Armies){a.Org=.89;a.Magazine=a.DailyRounds*4;}
        sim.Direct(own,ex.Lead,"attack",ex.Goal);
        sim.Direct(own,ex.Support,support?"support":"attack",ex.Goal);
        sim.AdvanceHours(2);
        return sim;
    }

    public static void Run(Action<bool,string> check)
    {
        var sim=Open();
        var own=sim.Player!;
        var e=sim.S.Battles.Single(b=>b.Attacker==own.Tag);
        int old=e.Lead;
        var next=e.Troops.Single(t=>t.Role=="attack");
        var desk=new Desk(sim);
        int id=e.Id,started=e.BeganAt;
        double losses=e.LossA;
        int stamp=sim.TotalHours;
        check(desk.Run($"rotation {next.Unit} lead").Ok && e.Lead==next.Unit && e.From==next.At &&
            e.FormerLead==old && e.Troops.Single(t=>t.Unit==old).Role=="attack" && next.Role=="lead" &&
            e.Handovers==1 && e.LastHandover==stamp && sim.TotalHours==stamp && e.LossA==losses,
            "The commander can exchange lead and assault roles in a live battle without ticking the clock");
        var clone=Simulation.Deserialize(sim.Serialize());
        sim.AdvanceHours(2);clone.AdvanceHours(2);
        check(e.Active && e.Id==id && e.BeganAt==started && e.Handovers==1 &&
            e.Troops.Count(t=>t.Left<0 && t.Role=="lead")==1 && e.Attacking(old) &&
            sim.Serialize()==clone.Serialize(),"A handover retains battle identity, fire records and deployed divisions across save");
        var lead=own.Armies.Single(u=>u.Id==e.Lead);
        lead.Org=.108;
        sim.AdvanceHours(1);
        check(e.Active && e.Lead==old && e.Handovers==2 && e.FormerLead==lead.Id &&
            !e.Attacking(lead.Id) && lead.RestUntil>sim.D && lead.Order=="hold" && e.LossA>=losses &&
            sim.S.BattleReports.All(r=>r.Id!=id),
            "Only the exhausted lead leaves when a fit, already participating assault can carry on");
        sim.AdvanceHours(1);sim.Validate();
        var picked=Open();var combat=picked.S.Battles.Single(b=>b.Attacker==picked.S.Player);
        int replace=combat.Troops.Single(t=>t.Role=="attack").Unit;
        picked.Direct(picked.Player!,combat.Lead,"hold");
        picked.AdvanceHours(1);
        check(combat.Active && combat.Lead==replace && combat.Handovers==1 && combat.Attacking(replace),
            "Stopping just one assault by hand does not cancel another column's explicit advance");
        check(picked.BreakOff(picked.Player!,combat.To).Ok && !combat.Active,
            "The battle-level stop still withdraws every attacking formation");
        picked.Validate();
        var hold=Open(true);
        var action=hold.S.Battles.Single(b=>b.Attacker==hold.S.Player);
        int guns=action.Troops.Single(t=>t.Role=="support").Unit;
        string before=hold.Serialize();
        check(!new Desk(hold).Run($"rotation {guns} lead").Ok && hold.Serialize()==before,
            "Fire support does not silently acquire an assault order");
        hold.Player!.Armies.Single(u=>u.Id==action.Lead).Org=.1;
        hold.AdvanceHours(2);
        check(!action.Active && action.Outcome=="repelled" && action.Handovers==0 &&
            hold.Player.Armies.Single(u=>u.Id==guns).At!=action.To,
            "A supporting unit stays at its post when the sole assault is repulsed");
        hold.Validate();
    }
}
