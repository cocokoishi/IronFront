using static IronFront.Core.Catalog;

namespace IronFront.Core;

public readonly record struct BeachObservation(int At,int Day,int Divisions,double Confidence,string Evidence)
{
    public bool Known=>Day>=0;
    public string Summary=>Known?$"{Evidence} {Divisions} 师":"岸防未明";
}

public sealed partial class Simulation
{
    // Fleet planning, coast defence and staff reviews may consult the same
    // national estimate in one pulse. Only cache it for that planning day.
    private readonly Dictionary<(int,int,int),ForceEstimate> _estimates=[];
    private int _estimateDay=-1;
    private ForceEstimate StaffEstimate(Country viewer,Country enemy)
    {
        if(_estimateDay!=D){_estimates.Clear();_estimateDay=D;}
        var pair=(viewer.Index,enemy.Index,viewer.Reports.Count);
        if(!_estimates.TryGetValue(pair,out var report))
            _estimates[pair]=report=Intelligence(viewer,enemy);
        return report;
    }

    // Fresh visual contact, dated photography and an earlier fight are
    // different sources. An empty observation is still a useful report.
    public BeachObservation ObserveBeach(Country viewer,int at)
    {
        BeachObservation best=new(at,-1,0,0,"");
        if(at<=0 || at>=Map.Length || !Map[at].Port)return best;
        var host=Controller(at);
        if(!viewer.Hostile(host.Tag))return best;

        bool Identify(Country witness)
        {
            bool shared=witness!=viewer;
            if(InSight(witness,host,at))
            {
                int count=0;
                foreach(var tag in viewer.Rivals)
                {
                    var force=C(tag);
                    if(force!=host && !SharesDefence(force,host,viewer,at))continue;
                    foreach(var u in force.Armies)
                        if(u.At==at && !u.Afloat && u.Retreat==null)count+=u.Divisions;
                }
                best=new(at,D,count,shared?.9:1,shared?"盟军目视":"目视");
                return true;
            }
            for(int i=witness.Reports.Count-1;i>=0;i--)
            {
                var report=witness.Reports[i];
                int age=D-report.Day;
                if(age>=14 || report.Day<R(at).LastChange)break;
                if(report.Target!=host.Tag)continue;
                double reliability=(1-age/14d)*(.28+.68*report.Quality)*(shared?.86:1);
                if(reliability<=best.Confidence)continue;
                foreach(var seen in report.Positions)
                    if(seen.At==at)
                    {
                        best=new(at,report.Day,seen.Divisions,reliability,shared?"盟军航报":"航报");
                        break;
                    }
            }
            return false;
        }
        if(Identify(viewer))return best;
        foreach(var ally in CoBelligerents(viewer,host))
            if(Identify(ally))return best;
        for(int i=S.BattleReports.Count-1;i>=0;i--)
        {
            var report=S.BattleReports[i];
            int age=D-report.Finish;
            if(age>=28 || report.Finish<R(at).LastChange)break;
            if(report.To!=at || report.Attacker!=viewer.Tag || report.Defender!=host.Tag ||
                report.Outcome!="repelled")continue;
            double reliability=.74*(1-age/28d);
            if(reliability>best.Confidence)
                best=new(at,report.Finish,report.Garrison.Divisions,reliability,"前次交锋");
            break;
        }
        return best;
    }
}
