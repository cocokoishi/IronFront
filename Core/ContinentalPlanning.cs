using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    // A temporary non-aggression pact can outlive its strategic rationale.
    // Quiet staff work is capped below both mobilisation and a public crisis.
    // A ceasefire, a renewed pledge or a friendly neighbour blocks it.
    private const double StudyLimit=.57;
    private int StudyUnderPact(Country actor,Country target,Interest objective)
    {
        if(objective.Kind!="depth" || RulingParty(actor)!=2 || actor.Opinion(target.Tag)>-30 ||
            Allies(actor,target) || actor.Hostile(target.Tag) || actor.Guarantees.Contains(target.Tag) ||
            Agreement(actor.Tag,target.Tag,"truce") || !Contact(actor,target) ||
            S.Tension<45 || actor.VictoryLoss>.04)return 0;
        int expiry=0;
        foreach(var deal in S.Agreements)
        {
            if(deal.Kind!="pact" || !deal.Matches(actor.Tag,target.Tag))continue;
            if(deal.Until<0 || deal.Until-D>Math.Min(210,objective.Cost*.64))return 0;
            expiry=Math.Max(expiry,deal.Until);
        }
        return expiry>D?expiry:0;
    }

    // The frontier of an occupied territory can touch an enemy expedition.
    // Its cost is already reflected in field commitments. Count it as a
    // continental threat only if it threatens the home network or provides
    // a major opponent with an unbroken land approach from its own capital.
    private int ContinentalThreats(Country side)
    {
        int fronts=0;
        foreach(string tag in side.Rivals)
        {
            var foe=C(tag);
            foreach(var e in Border(side,foe))
            {
                if(!Connected(side.Capital,e.From))continue;
                if(Distance(e.From,side.Capital)>=650 && Map[e.From].Tag!=side.Tag &&
                    Map[e.To].Tag!=side.Tag && !(foe.Def.GreatPower && Connected(foe.Capital,e.To)))continue;
                fronts++;break;
            }
        }
        return fronts;
    }
}
