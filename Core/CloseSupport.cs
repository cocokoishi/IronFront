using static IronFront.Core.Catalog;
namespace IronFront.Core;

public readonly record struct AirSection(int Base,int Wing,string Mission,double Sorties,double Lost);

public sealed record AirSummary(double Sorties,double Support,double OnTarget,double Lost,double GroundLoss,double Shock,double Fuel)
{
    public static AirSummary? Of(AirAction a)=>a.Sorties<=0?null:
        new(a.Sorties,a.Support,a.OnTarget,a.Airframes,a.GroundLoss,a.Shock,a.Fuel);
}

public sealed class AirAction
{
    public List<AirSection> Flights=[];
    public double Sorties,Support,OnTarget,Disrupted,Airframes,CrewLoss,Fuel,GroundLoss,Shock;
    public double Intensity,Control,AirDefense,Weather=1;
    public int MainBase;
}

public sealed partial class Simulation
{
    private sealed record FlightOrder(AirAction Action,LocalAir Cover);
    private readonly Dictionary<(int battle,bool attacker),FlightOrder> _flightOrders=[];

    private static double FlyingWeather(string condition)=>condition switch
    {
        "严寒"=>.76,"季风"=>.64,"泥泞"=>.86,"暴雪"=>.48,"阴雨"=>.84,_=>1
    };

    private FlightOrder Dispatch(Country c,int tile)
    {
        var action=new AirAction {Weather=FlyingWeather(Weather(tile))};
        var cover=AirFor(c,tile,action);
        action.Sorties=cover.Aircraft;
        action.Support=cover.Support;
        // These sorties draw on the operational share already issued during
        // EconomyDay. Include the attributable amount without charging twice.
        action.Fuel=action.Sorties*FlightFuelRate(c);
        if(action.Flights.Count>0)action.MainBase=action.Flights.MaxBy(g=>g.Sorties).Base;
        return new(action,cover);
    }

    private void AssignFlights(Engagement[] contacts)
    {
        // Freeze all assignments before the first assault. Closing a battle
        // at noon cannot make this morning's sorties fly another mission.
        _flightOrders.Clear();
        foreach(var e in contacts)
        {
            _flightOrders[(e.Id,true)]=Dispatch(C(e.Attacker),e.To);
            _flightOrders[(e.Id,false)]=Dispatch(C(e.Defender),e.To);
        }
    }

    private void AirSupport(Engagement e,Country a,Country b)
    {
        bool forecast=e.Id==0;
        var red=forecast?Dispatch(a,e.To):_flightOrders[(e.Id,true)];
        var blue=forecast?Dispatch(b,e.To):_flightOrders[(e.Id,false)];
        Calculate(a,b,red,blue,e.Assault,e.Garrison,e.To,true);
        Calculate(b,a,blue,red,e.Garrison,e.Assault,e.From,false);

        void Calculate(Country side,Country target,FlightOrder order,FlightOrder opponent,
            BattleWing wing,BattleWing enemy,int approach,bool attack)
        {
            var report=wing.Aviation=order.Action;
            double power=wing.AirPower=order.Cover.Power;
            double threat=opponent.Cover.Power;
            report.Control=(power-threat)/(power+threat+185);
            if(report.Sorties<=0)return;
            // Attacking aircraft cross the defender's guns. Defensive support
            // faces guns on the approach, never the battery it is defending.
            var r=R(approach);
            double batteries=!attack && e.Landing?0:r.Flak*(1-.75*r.Damage);
            double radar=!attack && e.Landing?0:r.Radar*(target.Has("radar")?1.35:.85);
            report.AirDefense=batteries+.48*radar;
            double interception=threat/(power+threat+65);
            double screened=Limit(.69*interception+.039*batteries+.023*radar,0,.92);
            double support=0;
            for(int i=0;i<report.Flights.Count;i++)
            {
                var flight=report.Flights[i];
                bool low=flight.Mission=="support";
                double exposure=low?1.14:.72;
                double rate=.00026+interception*.0057*exposure+
                    report.AirDefense*(low?.00073:.00023);
                if(side.Has("jets"))rate*=.76;
                double loss=flight.Sorties*Limit(rate,0,.12);
                report.Airframes+=loss;
                if(low)support+=flight.Sorties-loss;
                report.Flights[i]=flight with {Lost=loss};
            }
            report.CrewLoss=report.Airframes*(attack?.54:.24);
            // Available front space limits the number that can acquire
            // targets. The rest fly cover or turn back, without ground hits.
            report.Disrupted=support*screened;
            double capacity=enemy.Divisions>0?Math.Min(e.Width*1.87,enemy.Width*2.42):0;
            report.OnTarget=Math.Min(capacity,support-report.Disrupted);
            double protection=attack?(e.Urban?.78:1)/(1+.042*e.Fort):1;
            if(Map[e.To].Terrain is "森林" or "山地")protection*=.84;
            double density=report.OnTarget/Math.Max(1,enemy.Width);
            report.Intensity=Limit(density*(side.Has("closeair")?.68:.47)*protection);
            wing.Air=1+.068*Math.Max(0,report.Control)+report.Intensity*.108;
        }
    }

    private void ReturnFlights(Engagement e)
    {
        var a=e.Assault.Aviation;var b=e.Garrison.Aviation;
        if(a.Sorties+b.Sorties<=0)return;
        Land(C(e.Attacker),a,false);
        Land(C(e.Defender),b,true);
        if(a.Sorties+b.Sorties>=1)
            S.Strikes.Add(new Strike{At=e.To,From=a.MainBase,Day=D,Side=e.Attacker,Target=e.Defender,
                Kind="ground",Battle=e.Id,Attack=a.Sorties,Defense=b.Sorties,Lost=a.Airframes,Intercepted=b.Airframes});
        if(a.Airframes+b.Airframes>8 && Mark("air/"+e.War,105))
            Report(a.Airframes+b.Airframes>=30 && Math.Min(a.Sorties,b.Sorties)>20?"airbattle":"air",
                e.Attacker,e.Defender,e.To,$"双方出动 {a.Sorties+b.Sorties:0} 架次，损失约 {a.Airframes+b.Airframes:0} 架飞机。",battle:e);

        void Land(Country side,AirAction result,bool home)
        {
            if(result.Sorties<=0)return;
            AirLoss(side,result.Airframes,home);
            foreach(var flight in result.Flights)
            {
                LogFlightHours(side,flight.Sorties-flight.Lost,flight.Base,e.To);
                if(flight.Wing==0)continue;
                var wing=side.Wings.Find(w=>w.Id==flight.Wing);
                if(wing==null)continue;
                wing.Sorties+=flight.Sorties;wing.Losses+=flight.Lost;
            }
        }
    }
}
