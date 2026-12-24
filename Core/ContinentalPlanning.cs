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

    // Moving a large army to its departure stations is real preparatory
    // work. Count only formations actually on the frontier, not a paper
    // assignment or units still riding the railway. This share disappears
    // if a rival front pulls them away, or their stocks run out.
    private StrategicCost AccountForAssembly(Country side,Country target,StrategicCost forecast)
    {
        if(forecast.Required<18 || forecast.FuelDays<24 || side.Supply<.55 ||
            side.Power<15 || side.Readiness<.7 || side.VictoryLoss>.05)return forecast;
        int atFront=0;
        double delivered=0;
        foreach(var u in side.Armies)
        {
            if(u.Theatre!=target.Tag || u.Order!="auto" || u.Route.Count!=0 || InTransit(u) ||
                u.Regrouping(D) || u.RestUntil>D || !FreshColumn(u) || InAction(u.Id) || Pinned(u.At) ||
                !Map[u.At].Adjacent.Any(i=>_holder[i]==target) || !HostileBase(side,target,u.At) ||
                !CanSupply(side,u.At))continue;
            atFront+=u.Divisions;
            delivered+=u.Divisions*Limit(.55*u.Issued+.25*Limit(u.Stocks/3)+.20*Limit(u.FireDays/2));
        }
        if(atFront==0)return forecast;
        double scale=Limit((forecast.Required-16)/40d);
        double phased=Limit(delivered/forecast.Required)*Limit(forecast.FuelDays/70d);
        return forecast with{Assembled=atFront,FieldPreparation=.34*scale*phased};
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
