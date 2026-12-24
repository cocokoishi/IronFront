using static IronFront.Core.Catalog;
namespace IronFront.Core;

// Unfinished field return. The rounds and losses below have already left
// the formations. A save or pause must never charge them a second time.
public sealed class FireReturn
{
    public int Hours,PreviousPrisoners;
    public double PreviousA,PreviousB,FrictionA,FrictionB;
    public double NeedA,NeedB,SpentA,SpentB;
    public GearLoss GearA,GearB;
}

public sealed partial class Engagement
{
    public FireReturn? Pending;
}

public sealed partial class Simulation
{
    // Hold the random conditions of the exchange until the next daily
    // assessment. A shorter step, a forecast, and a save must not roll dice.
    private void ExchangeFire(War war,Engagement battle)
    {
        var a=battle.Assault;var b=battle.Garrison;
        if(b.Divisions<=0 || a.Divisions<=0)return;
        var live=battle.Pending??=new()
        {
            PreviousA=battle.LossA,PreviousB=battle.LossB,PreviousPrisoners=battle.Prisoners,
            FrictionA=Range(.91,1.09),FrictionB=Range(.91,1.09)
        };
        double part=(Daylight(battle.To)?1.25:.75)/24;
        live.Hours++;
        OpenFire(battle,part,live);
        ApplyLosses(war,battle,true,battle.Defense,part,live.FrictionA);
        ApplyLosses(war,battle,false,battle.Attack,part,live.FrictionB);
        var from=C(battle.Attacker);var to=C(battle.Defender);
        from.Planning=Limit(from.Planning-.0007*part);
        to.Planning=Limit(to.Planning-.0003*part);
        var place=R(battle.To);
        place.Damage=Limit(place.Damage+.002*part*Limit((battle.Attack+battle.Defense)/90,.3,2));
    }

    private EngagementDay ReturnOf(Engagement e,bool flights)
    {
        var a=e.Assault;var b=e.Garrison;var live=e.Pending;
        return new(D,e.Progress,e.Attack,e.Defense,a.Org,b.Org,a.Supply,b.Supply,
            a.Divisions,b.Divisions,e.LossA-(live?.PreviousA??e.LossA),e.LossB-(live?.PreviousB??e.LossB),
            e.Prisoners-(live?.PreviousPrisoners??e.Prisoners),e.Weather,a.Tactic,b.Tactic)
        {
            Hour=Hour,Hours=live?.Hours??0,
            GearA=live?.GearA??default,GearB=live?.GearB??default,
            AirA=flights?AirSummary.Of(a.Aviation):null,AirB=flights?AirSummary.Of(b.Aviation):null,
            FireA=live?.SpentA??0,FireB=live?.SpentB??0,NeedA=live?.NeedA??0,NeedB=live?.NeedB??0
        };
    }

    // Show the provisional totals in both interfaces without mutating the
    // campaign. Only midnight and an actual end of contact seal a report.
    public IReadOnlyList<EngagementDay> FireReports(Engagement battle)
    {
        if(battle.Pending==null)return battle.DailyLog;
        return [..battle.DailyLog,ReturnOf(battle,false)];
    }
    private void CloseFireReport(Engagement e,bool flights)
    {
        var report=ReturnOf(e,flights);
        void Settle(BattleWing wing,double used,double requested,GearLoss gear)
        {
            wing.Expended=used;wing.Materiel=gear;
            // Troop relief and a late reinforcement can change the daily
            // forecast. Display the actual quantities for the closed return.
            wing.AvailableRounds=Math.Max(wing.AvailableRounds,used);
            wing.RequestedRounds=Math.Max(wing.RequestedRounds,Math.Max(wing.AvailableRounds,requested));
        }
        Settle(e.Assault,report.FireA,report.NeedA,report.GearA);
        Settle(e.Garrison,report.FireB,report.NeedB,report.GearB);
        e.DailyLog.Add(report);
        e.Last=D;e.Pending=null;
    }
}
