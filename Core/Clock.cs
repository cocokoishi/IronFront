using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    /// <summary>Advance by integral days. stopAfter runs after each complete day.</summary>
    public int Advance(int days, Func<Simulation,bool>? stopAfter=null)
    {
        if(days<0 || days>36525 || D+days>1000000)throw new ArgumentOutOfRangeException(nameof(days));
        int origin=D;
        for(int i=0;i<days;i++)
        {
            S.Day++;
            _networks.Clear();
            foreach(var side in S.Countries.Values)if(side.Active)side.Ledger.Begin(side);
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
            Decisions();
            ForeignAffairs();
            FrontierWatch();
            Operations();
            if(S.Exercise!=null)JudgeExercise();
            Gazette();
            foreach(var side in S.Countries.Values)
                if(side.Ledger.Recording){ServiceAircraft(side);side.Ledger.Close(side,D);}
            if(Date.Day==1){foreach(var c in Active)OpinionMonth(c);MonthlyRecord();}
            if(S.Exercise?.End==D || stopAfter!=null && stopAfter(this))break;
        }
        return D-origin;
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

