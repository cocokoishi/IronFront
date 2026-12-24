using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    // One simulation clock for GUI, CLI and replays. A day-sized request
    // always ends at its starting hour. Choice and news stops use AdvanceHours.
    public int Advance(int days,Func<Simulation,bool>? stopAfter=null)
    {
        if(days<0 || days>36525 || D+days>1000000)throw new ArgumentOutOfRangeException(nameof(days));
        int start=D,at=Hour;
        AdvanceHours(days*24,stopAfter==null?null:sim=>sim.Hour==at && stopAfter(sim));
        return D-start;
    }

    public int AdvanceHours(int hours,Func<Simulation,bool>? stopAfterHour=null)
    {
        if(hours<0 || hours>36525*24 || (TotalHours+hours)/24>1000000)
            throw new ArgumentOutOfRangeException(nameof(hours));
        int start=TotalHours;
        for(int i=0;i<hours;i++)
        {
            int firstBattle=S.NextBattle;
            if(++S.Hour==24)
            {
                S.Hour=0;
                S.Day++;
                Midnight();
                if(_returns.Count!=0)CloseReturns();
                if(S.Exercise?.End==D)break;
            }
            else
            {
                WatchHour();
                if(_returns.Count!=0)CloseReturns();
            }
            if(firstBattle!=S.NextBattle && S.Battles.Count>=5)ReviewOffensives(firstBattle);
            if(stopAfterHour?.Invoke(this)==true)break;
        }
        return TotalHours-start;
    }

    private void WatchHour()
    {
        if(Hour==1)
            foreach(var side in S.Countries.Values)if(side.Active)side.Ledger.Begin(side);
        if(MailDue())ReviewNotes();
        if(S.Choices.Count>0)Decisions();
        // The ministries meet on their own shifts. Decisions consider the
        // live situation at that hour, including preceding player actions.
        if(Hour==8)CabinetSession();
        if((D+1)%7==0)
        {
            if(Hour==9)DiplomaticSession();
            if(Hour==12)ForeignAffairs();
        }
        ProcessWithdrawals();
        foreach(var side in S.Countries.Values)if(side.Active)Travel(side,true);
        DirectContacts(true);
        ReceiveOrders();
        MorningReconnaissance();
        FieldHour();
    }

    // National accounts, trade, stores and full fire reports close once a
    // day. Hourly arrivals and sorties have already entered today's books.
    private void Midnight()
    {
        _networks.Clear();
        foreach(var side in S.Countries.Values)if(side.Active && !side.Ledger.Recording)side.Ledger.Begin(side);
        ScheduleDeliveries();
        ScheduleBerths();
        Trade();
        foreach(var c in S.Countries.Values)
        {
            if(c.Reports.Count>0 && D-c.Reports[0].Day>14)c.Reports.RemoveAll(r=>D-r.Day>14);
            if(!c.Active)continue;
            DriveColumns(c);
            CivilDefence(c);
            SiegeDay(c);
            EconomyDay(c);
            RouteColumns(c);
            Cabinet(c);
            ReviewPlayerWorkshops(c);
            CommandDay(c);
            if(AI(c) && Every(c,52))Shopping(c);
        }
        if(D%7==0)Maintenance();
        ReviewLiberation();
        ResistanceFlights();
        ReviewNotes();
        RegionalSession();
        Decisions();
        ReviewEasternPoland();
        FrontierWatch();
        Operations();
        if(D%12==0)ReviewShipping();
        if(S.Strikes.Count>0)ReviewAirBattle();
        if(S.Exercise!=null)JudgeExercise();
        foreach(var side in S.Countries.Values)
            if(side.Ledger.Recording){ServiceAircraft(side);side.Ledger.Close(side,D);}
        if(Date.Day==1){foreach(var c in Active)OpinionMonth(c);MonthlyRecord();}
    }
    private readonly int[] _guarded=new int[Map.Length];
    private void Maintenance()
    {
        foreach(var c in S.Countries.Values)
            foreach(var unit in c.Armies)
                if(!unit.Afloat && !unit.Withdrawing(D) && Controller(unit.At)==c)_guarded[unit.At]=D;
        foreach(var p in Map)
        {
            if(p.Id==0)continue;
            var r=R(p.Id);
            var c=C(r.Control);
            if(r.Damage>0)
                r.Damage=Limit(r.Damage-(.008+.002*r.Rail)*(c.Has("gauge")?1.6:1));
            if(r.Control==r.Owner)
            {
                r.Resistance=Math.Max(0,r.Resistance-1.2);
                continue;
            }
            bool guarded=_guarded[p.Id]==D;
            double gap=c.Occupation switch { "local"=>.21,"guard"=>-.14,_=>0.0 };
            if(c.SecurityFraction>=.42)gap+=.12;
            r.Resistance=Limit(r.Resistance+(guarded?-1:.23)+gap,0,88);
            if(r.Resistance>25 && Roll()<.018)
            {
                r.Damage=Limit(r.Damage+.14);
                if(Mark("resist/"+r.Control,105))Report("resist",r.Control,r.Owner,p.Id,$"当地抵抗强度为 {r.Resistance:0}%。");
            }
        }
        ResistanceWeek();
        S.Movements.RemoveAll(m=>m.End<D);
        S.Strikes.RemoveAll(m=>m.Day<D-42);
    }
    partial void Decisions();
    partial void ForeignAffairs();
    partial void Operations();
}

