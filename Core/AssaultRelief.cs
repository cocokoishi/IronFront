using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Engagement
{
    public int Handovers,FormerLead,LastHandover;
}

public sealed partial class Simulation
{
    // A support order expressly leaves its force at the departure post.
    // Only another assault already on the same battlefield may take over.
    private bool EligibleLead(Engagement battle,Country side,Contingent entry,Army u)
    {
        if(battle.Landing || !battle.Active || battle.Attacker!=side.Tag || entry.Tag!=side.Tag ||
            entry.Left>=0 || entry.Role!="attack" || entry.Unit!=u.Id || u.At!=entry.At ||
            u.Withdrawing(D) || u.Afloat || u.BeachLift>0 || !CanPush(u,D) || u.ExecuteAt>TotalHours ||
            !entry.Line.Any(line=>line.CanJoin(D,Hour)) || battle.Defender!=R(battle.To).Control ||
            !side.Hostile(battle.Defender))return false;
        return u.Order is "attack" or "plan" && MayLead(side,u,C(battle.Defender),battle.To);
    }

    private void ChangeAssaultLead(Engagement battle,Country side,Contingent incoming,Army unit,Army? original,bool withdraw)
    {
        var former=battle.Troops.Find(t=>t.Unit==battle.Lead && t.Left<0);
        if(former!=null)
        {
            if(withdraw)former.Left=D;
            else former.Role="attack";
        }
        battle.FormerLead=battle.Lead;battle.Lead=unit.Id;
        battle.Handovers++;battle.LastHandover=TotalHours;
        incoming.Role="lead";
        if(battle.AssignedSupport?.Contains(unit.Id)==true)
            battle.AssignedSupport=battle.AssignedSupport.Where(i=>i!=unit.Id).ToArray();
        // Changing roads cannot put a newly arrived second column at the
        // tip of the old advance. Credit at most its actual time in contact.
        int elapsed=TotalHours-Math.Max(battle.BeganAt,incoming.Joined*24+incoming.JoinedHour)+1;
        int travel=LegHours(side,unit,unit.At,battle.To);
        battle.From=unit.At;battle.Km=Distance(unit.At,battle.To);
        battle.Progress=Math.Min(battle.Progress,Limit((double)elapsed/Math.Max(1,travel)));
        battle.AdvanceKm=battle.Progress*FrontDepth(battle);
        battle.LastChange=0;battle.Reassemble=true;
        if(withdraw && original!=null && (original.Org<.12 || original.Strength<.07))
        {
            original.RestUntil=Math.Max(original.RestUntil,D+(original.Org<.23?8:4));
            if(original.Order=="attack" && original.Objective==battle.To)
            {ManualOrder(original);original.Order="hold";}
        }
    }

    private bool RelieveAssault(Engagement e)
    {
        if(e.Landing || !e.Active || e.Troops.Count<2)return false;
        var side=C(e.Attacker);
        Contingent? choice=null;Army? lead=null;
        double high=double.NegativeInfinity;
        foreach(var t in e.Troops)
        {
            if(t.Left>=0 || t.Role!="attack" || t.Tag!=side.Tag || FieldArmy(side,t.Unit) is not {} u ||
                u.Org<.24 || u.Strength<.18 || u.FireDays<.12 || !EligibleLead(e,side,t,u))continue;
            double score=FieldWeight(side,u)+u.Org+(u.At==e.From?2:0)+(t.Committed>0?3:0)+
                (t.Rotation=="priority"?2:t.Rotation=="reserve"?-1:0);
            if(score<=high)continue;
            high=score;choice=t;lead=u;
        }
        if(lead==null)return false;
        ChangeAssaultLead(e,side,choice!,lead,FieldArmy(side,e.Lead),true);
        return true;
    }

    private Result AppointAssaultLead(Country side,int id)
    {
        if(Encounter(id) is not {} battle || battle.Troops.Find(t=>t.Unit==id && t.Left<0) is not {} t ||
            FieldArmy(side,id) is not {} unit || !EligibleLead(battle,side,t,unit))
            return Result.No("请选择正在协同进攻、具备出击能力的本国部队。火力支援不参与占领。");
        ChangeAssaultLead(battle,side,t,unit,FieldArmy(side,battle.Lead),false);
        return Result.Yes($"{unit.Name} 接任{At(battle.To)}主攻，原主攻转为协同进攻");
    }
}
