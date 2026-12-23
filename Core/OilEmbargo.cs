namespace IronFront.Core;

public sealed partial class Simulation
{
    // New sanctions identify both parties. Earlier saves recorded only
    // the issuer, a flag on the buyer and the diplomatic reaction.
    public bool RestrictsOil(Country exporter,Country buyer)
    {
        if(exporter==buyer || !buyer.Embargoed)return false;
        string order="embargo/"+buyer.Tag;
        if(exporter.Decisions.Contains(order))return true;
        if(!exporter.Decisions.Contains("embargo"))return false;
        if(buyer.Opinion(exporter.Tag)<=-80 || S.News.Any(n=>n.Topic=="embargo" &&
            n.Actor==exporter.Tag && n.Other==buyer.Tag))return true;
        return !S.Countries.Values.Any(c=>c!=exporter &&
            (c.Decisions.Contains("embargo") || c.Decisions.Contains(order)));
    }

    private bool OilPressure(Country target)
    {
        if(!target.Embargoed)return false;
        bool identified=false;
        foreach(var source in S.Countries.Values)
        {
            if(!RestrictsOil(source,target))continue;
            if(source.Active)return true;
            identified=true;
        }
        // A legacy country flag alone indicates political pressure. It
        // cannot impose an export prohibition on any unnamed government.
        return !identified;
    }

    private void ConsiderEmbargo(Country member,Country[] states,War[] conflicts)
    {
        if(member.Tag==S.Player || member.Power<35 || member.Support<33 || member.VictoryLoss>.05 ||
            member.FuelFulfilled<.9 || member.Fatigue>35 ||
            Extraction(member,"oil")<Math.Max(30,Burn(member)*1.12))return;
        foreach(var w in conflicts)
        {
            var target=C(w.A);
            if(member.Tag=="USA" && target.Tag=="JAP" && (HarbourCompromise() || OnTable("modus") ||
                JapaneseGarrison(SouthernDistricts) && !PacificWar()))continue;
            if(!target.Embargoed || !MayFight(member,target) || RestrictsOil(member,target))continue;
            if(member.Opinion(target.Tag)>-15 && !member.Guarantees.Contains(w.B) && !Allies(member,C(w.B)))continue;
            if(S.Agreements.Any(r=>r.Kind=="trade" && r.A==member.Tag && r.B==w.A))continue;
            if(!states.Any(s=>s!=member && Allies(member,s) && member.Opinion(s.Tag)>=25 &&
                RestrictsOil(s,target)))continue;
            // A partner must pass the same production and political cost
            // checks as an independent issuer. No inherited blanket ban.
            if(Embargo(member,target).Ok)return;
        }
    }
}
