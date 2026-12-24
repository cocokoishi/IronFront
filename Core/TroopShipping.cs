using System.Text.Json.Serialization;
using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed record AbortedLanding(int Destination,int[] Course,double Turn);

public sealed class TroopConvoy
{
    public int Hulls,Zone=-1,Started,Diverted,Stranded;
    public int[] Track=[];
    public double Lost,Casualties;
    public bool Homebound,Evacuating;
    public string Beach="";
    public double PaidFuel;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public AbortedLanding? Recall;
    private SeaCourse? _course;
    internal void ResetCourse()=>_course=null;
    public SeaCourse Course(Army a)=>_course??=Recall is {} reverse?
        new SeaCourse(a.At,reverse.Destination,reverse.Course).TurnBack(reverse.Turn):new(a.At,a.To,Track,Diverted>0);
    public void Replot(int[] route){Track=route;Recall=null;_course=null;}
    public double Progress(Army a,double now)=>Stranded>0?1:
        Math.Clamp((now*24-a.DepartedAt)/Math.Max(1,a.ArrivesAt-a.DepartedAt),0,1);
    public SeaPosition Position(Army a,double now)=>Course(a).Position(Progress(a,now));
}

public sealed partial class Army
{
    public TroopConvoy? Convoy;
    [JsonIgnore] public bool Afloat=>Convoy!=null;
}

public sealed record PassageReport(int Id,string Name,int Divisions,int From,int To,int Destination,
    int Ships,double Fuel,int Days,int[] Route,int Weakest,double Danger,string Issue,int Arrival,
    bool AtSea,double Lost,double Casualties,int Zone)
{
    public bool Evacuating { get; init; }
    public bool Assault { get; init; }
    public string Status=>Issue!=""?Issue:AtSea?Assault?"驶向滩头":Evacuating?"海上撤离":"运输中":"等待装船";
}

public sealed partial class Simulation
{
    public static int HullsRequired(Army unit)=>Math.Max(2,(int)Math.Ceiling(unit.Divisions*
        (unit.Type switch {"armor"=>3.25,"motor"=>2.75,"marines"=>1.6,"militia"=>1.55,_=>2})));
    public static double CommittedHulls(Country c)=>c.Armies.Sum(u=>u.Convoy is {} v?v.Hulls-v.Lost:u.BeachLift);
    private (double Risk,Country? Enemy) DangerAt(Country c,int water)
    {
        double peak=0,total=0;
        Country? enemy=null;
        foreach(var tag in c.Rivals)
        {
            var other=C(tag);
            double risk=SeaThreat(other,water);
            if(risk>peak){peak=risk;enemy=other;}
            total+=risk;
        }
        if(enemy==null || total<.15)return (0,null);
        double cover=EscortAt(c,water,enemy);
        return (Limit(total/(total+cover+5),0,.98),enemy);
    }

    private int SeaDays(Country c,Army a,int from,int to)
    {
        double km=SailingKm(c,from,to);
        if(!double.IsFinite(km))return 95;
        double facilities=Math.Max(1,Math.Min(R(from).Port*(1-R(from).Damage*.68),
            R(to).Port*(1-R(to).Damage*.68)));
        int dock=Math.Clamp((int)Math.Ceiling(HullsRequired(a)/(facilities*2)),2,12);
        double sea=km/(Weather(to) is "严寒" or "季风"?310:370);
        return dock+(int)Math.Ceiling(sea);
    }

    private static double ShipFuel(int ships,double distance)=>Math.Ceiling(ships*(.25+distance*.00048));
    public PassageReport InspectPassage(Country c,Army a,int from,int to,int goal=0,bool evacuating=false)
    {
        var afloat=a.Convoy;
        int ships=afloat?.Hulls??HullsRequired(a);
        bool valid=from>0 && to>0 && from<Map.Length && to<Map.Length &&
            Map[from].Port && Map[to].Port && R(from).Port>0 && R(to).Port>0 &&
            Friendly(c,from) && Friendly(c,to);
        int[] track=afloat?.Track??(valid?SeaRoute(c,Oceans.Harbor[from],Oceans.Harbor[to]):[]);
        double danger=0;
        int weakest=-1;
        foreach(int zone in track)
        {
            var threat=DangerAt(c,zone);
            if(threat.Risk>danger || weakest<0){weakest=zone;danger=threat.Risk;}
        }
        double distance=valid?SailingKm(c,from,to):0;
        int days=afloat!=null?Math.Max(0,a.Arrive-D):track.Length==0?0:LegDays(c,a,from,to);
        double fuel=afloat is {PaidFuel:>0}?afloat.PaidFuel:double.IsFinite(distance)?ShipFuel(ships,distance):0;
        string issue=afloat!=null?afloat.Stranded>0?"等待靠泊":afloat.Homebound?"返航":afloat.Diverted>0?"改航中":"":
            !valid?"港口不可用":track.Length==0?"海峡关闭":
            a.At!=from?"向出发港集结":(!evacuating && Pinned(from)) || Pinned(to)?"港口交战":
            c.Convoys+1e-6<ships?$"还需 {Math.Ceiling(ships-c.Convoys):0} 艘运输船":
            !evacuating && a.Duty is "returning" or "evacuating" && c.Convoys-MilitaryConvoys(c)<ships?"等待军需船只回港":
            !evacuating && a.Duty=="evacuating" && Map[from].Adjacent.Any(i=>c.Hostile(R(i).Control)) &&
                !c.Armies.Any(u=>u!=a && Stationed(u,from))?"等待港口接防":
            c.Fuel<fuel?$"还需 {Math.Ceiling(fuel-c.Fuel):0} 燃料":c.SeaAccess<.18?"封锁未解除":
            danger>=.83?"航线遇袭风险过高":"";
        return new(a.Id,a.Name,a.Divisions,from,to,goal>0?goal:to,ships,fuel,days,track,weakest,danger,
            issue,afloat!=null?a.Arrive:-1,afloat!=null,afloat?.Lost??0,afloat?.Casualties??0,afloat?.Zone??-1){Evacuating=afloat?.Evacuating??false,Assault=afloat is {Beach.Length:>0}};
    }

    public IEnumerable<PassageReport> TroopPassages(Country c)
    {
        foreach(var a in c.Armies)
        {
            if(a.Afloat)
            {
                yield return InspectPassage(c,a,a.From,a.To,a.Route.LastOrDefault(a.To));
                continue;
            }
            int last=a.At;
            foreach(int next in a.Route)
            {
                if(!Map[last].Adjacent.Contains(next))
                {
                    yield return InspectPassage(c,a,last,next,a.Route[^1]);
                    break;
                }
                last=next;
            }
        }
    }

    private bool HasLift(Country c,Army a,List<int> path)
    {
        int last=a.At;
        foreach(int next in path)
        {
            if(!Map[last].Adjacent.Contains(next))
                return c.Convoys+CommittedHulls(c)>=HullsRequired(a);
            last=next;
        }
        return true;
    }

    private bool Embark(Country c,Army a,int to)
    {
        if(a.Duty=="returning" && !ReliefDepartureSafe(c,a))return false;
        var lift=InspectPassage(c,a,a.At,to);
        if(UnsafeReinforcement(c,a,lift))
        {
            ResetOrder(a);
            return false;
        }
        if(lift.Issue!="")return false;
        BoardShips(c,a,lift,a.Duty=="evacuating");
        if(a.Duty=="returning")CancelPost(a);
        return true;
    }
    private void BoardShips(Country c,Army a,PassageReport lift,bool evacuation)
    {
        c.Convoys=Math.Max(0,c.Convoys-lift.Ships);
        c.Fuel=Math.Max(0,c.Fuel-lift.Fuel);
        a.Convoy=new(){Hulls=lift.Ships,Zone=lift.Route[0],Track=lift.Route,Started=D,Evacuating=evacuation,PaidFuel=lift.Fuel};
        a.Dig=0;
        _networks.Remove(c.Tag);
    }

    // A ship on a booked passage cannot also haul supplies or another division.
    // Sunk tonnage never comes back when the empty ships rejoin the pool.
    private void ReleaseShipping(Country c,Army a)
    {
        ReleaseCraft(c,a);
        if(a.Convoy is not {} voyage)return;
        c.Convoys+=voyage.Hulls-voyage.Lost;
        a.Convoy=null;
        _networks.Remove(c.Tag);
    }

    private void Sail(Country c,Army a)
    {
        var v=a.Convoy!;
        int port=a.To;
        int days=Math.Max(1,a.Arrive-a.Depart);
        var course=v.Course(a);
        var prior=v.Zone;
        v.Zone=course.Sector((D-a.Depart)/(double)days);
        bool assault=v.Beach!="";
        bool accessible=assault?ApproachOpen(c,a,v):Friendly(c,port) && R(port).Port>0;
        if(!accessible || prior!=v.Zone && !LaneOpen(c,prior,v.Zone))
        {
            v.Zone=prior;
            Divert(c,a,v);
            return;
        }
        var (danger,foe)=DangerAt(c,v.Zone);
        if(foe!=null && danger>.055)
        {
            // Continuous attrition follows local raiding power along the
            // actual, dated course. No presentation query consumes a roll.
            double fraction=Math.Pow(danger,1.78)*.018*(c.Has("escorts")?.74:1);
            double sunk=(v.Hulls-v.Lost)*fraction;
            v.Lost+=sunk;LostTransport(c,sunk);
            var loaded=IssuedEquipment(a);
            double losses=a.Men*fraction*.57;
            v.Casualties+=losses;
            a.Strength*=1-fraction*.57;
            a.Rifles*=1-fraction*.38;
            a.MotorPool*=1-fraction*.59;
            a.ArmorFleet*=1-fraction*.61;
            c.Ledger.Combat+=loaded-IssuedEquipment(a);
            a.Org=Limit(a.Org-fraction*1.45,.04,1);
            if(Conflict(c.Tag,foe.Tag) is {} war)BookLoss(war,c,losses);
        }
        if(a.Arrive>D)return;
        if(assault){UnloadAssault(c,a,v);return;}
        if(Pinned(port))
        {
            if(v.Stranded==0)v.Stranded=D;
            a.Arrive=D+1;
            if(D-v.Stranded>=5)Divert(c,a,v);
            return;
        }
        ReleaseShipping(c,a);
        if(port!=a.At)Rebase(c,a,port,"transport");
        else
        {
            a.To=a.From=a.Arrive=a.Depart=0;
            a.Route.Clear();a.LastMoved=D;
        }
        if(v.Homebound || v.Diverted>0)
        {
            ResetOrder(a);
            if(!AI(c))a.Order="hold";
        }
        if(a.Duty=="evacuating")a.Duty="reserve";
        if(c.Column is {Transport:>0} passengers && passengers.Transport==a.Id)TrackCabinet(c,passengers);
        a.RestUntil=Math.Max(a.RestUntil,D+2);
        a.Issued=Issue(c,a);
        a.Supply=ReadyRations(a,a.Issued);
        a.Distance=Math.Min(40000,TransitKm(c,port));
        if(c.Tag==S.Player || v.Casualties>120 || Mark("transport/"+c.Tag,100))
            Report("trooplift",c.Tag,Controller(port).Tag,port,
                $"{a.Name}在海上共航行 {D-v.Started} 天，损失运输船 {v.Lost:0.0} 艘、人员约 {v.Casualties:N0}。",a.Divisions.ToString());
    }

    private bool LaneOpen(Country c,int from,int to)
    {
        int closed=ClosedLanes(c);
        if(closed==0)return true;
        return double.IsFinite(Shipping(closed).Cost[from,to]) && Shipping(closed).Cost[from,to]<=Shipping(0).Cost[from,to]+.01;
    }

    private void Divert(Country c,Army a,TroopConvoy v)
    {
        if(v.Beach!="" && ReverseLanding(c,a,v))return;
        int best=0;double distance=double.PositiveInfinity;
        var map=Shipping(ClosedLanes(c));
        var here=Oceans.Waters[v.Zone];
        foreach(var p in Ports)
        {
            int id=p.Id;
            if(!Friendly(c,id) || R(id).Port<=0 || Pinned(id))continue;
            double km=map.Cost[v.Zone,Oceans.Harbor[id]]+
                Oceans.Km(here.Longitude,here.Latitude,p.Longitude,p.Latitude)*.32;
            if(km>=distance)continue;
            distance=km;best=id;
        }
        if(best==0)
        {
            if(v.Stranded==0)v.Stranded=D;
            a.Arrive=D+1;
            a.Org=Limit(a.Org-.025,.04,1);
            return;
        }
        if(v.Beach!="")
        {
            if(Conflict(c.Tag,v.Beach)?.Crossing(c.Tag) is {} p && p.Unit==a.Id)
            {
                p.From=p.To=p.Unit=0;p.Review=D+21;p.Preparation*=.4;p.Status="舰队改航";
            }
            v.Beach="";
        }
        v.Replot(map.Path(v.Zone,Oceans.Harbor[best]));
        v.Stranded=0;v.Diverted=D;v.Homebound=best==a.At;
        ResetOrder(a);
        a.To=best;a.From=a.At;
        a.Depart=D;a.DepartHour=Hour;a.ArriveHour=0;a.Arrive=D+Math.Clamp((int)Math.Ceiling(distance/370)+1,2,95);
        a.Route=[best];
        if(c.Tag==S.Player || Mark("divert/"+c.Tag,50))
            Report("divert",c.Tag,Controller(best).Tag,best,
                $"{a.Name}改变航向，预计 {Format(a.Arrive)} 靠泊。",a.Divisions.ToString());
    }
}
