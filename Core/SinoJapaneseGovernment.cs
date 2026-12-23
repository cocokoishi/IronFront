using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    private static class YangtzeOffices
    {
        internal static readonly int Nanjing=Find("南京"),Wuhan=Find("武汉"),Chongqing=Find("重庆");
    }

    private Refuge? FirstOffice(Country side,Refuge[] options)
    {
        var normal=options.FirstOrDefault();
        if(normal==null || side.Tag!="CHI" || !side.Hostile("JAP") || side.Capital!=YangtzeOffices.Nanjing)
            return normal;
        // A functioning middle Yangtze railhead can receive the machinery
        // earlier and keep the cabinet near its commands. Use the ordinary
        // fallback when the city is exposed, damaged or cut off.
        int hub=YangtzeOffices.Wuhan;
        var river=options.FirstOrDefault(x=>x.At==hub && x.Workshop==hub);
        if(river==null || river.FrontKm<330 || R(hub).Rail<3 || R(hub).Damage>.34 ||
            river.Days>normal.Days+4 || SupplyAt(side,hub)<.48)return normal;
        var road=Route(side,side.Capital,hub,false,false);
        return road.Count!=0 && !road.Any(Pinned)?river:normal;
    }

    private bool OfficeHostChanged(Country side,int city)=>side.Tag=="CHI" &&
        city==YangtzeOffices.Chongqing && Controller(city).Tag is not ("CHI" or "SIC");

    private bool MayReceiveCabinet(Country side,Country host)
    {
        int site=YangtzeOffices.Chongqing;
        return host.Active && host!=side && Controller(site)==host && host.Capital!=site &&
            Allies(side,host) && host.Hostile("JAP") && !Pinned(site) && R(site).Damage<.55 &&
            !S.Countries.Values.Any(other=>other!=side && (other.WartimeSeat==site || other.Column?.Goal==site));
    }

    private sealed record WesternRoad(List<int> Route,int Days,int Workshop,int Front,bool Threat);

    private WesternRoad? OfficeCorridor(Country side,int start)
    {
        int end=YangtzeOffices.Chongqing;
        if(Controller(start)!=side || Pinned(start) || Pinned(end))return null;
        int Travel(List<int> road)
        {
            int time=6,from=start;
            foreach(int step in road)
            {
                if(!Allies(side,Controller(step)) || Pinned(step))return int.MaxValue;
                time+=LegTime(from,step);from=step;
            }
            return time;
        }
        var path=Route(side,start,end,false,false);
        int days=Travel(path),workshop=start;
        if(path.Count==0 || days==int.MaxValue)return null;
        // The fastest road can bypass a railhead by one field. A short
        // detour to a secure inland siding can preserve an entire cargo.
        if(start==YangtzeOffices.Wuhan && (R(start).MovedCivil>0 || R(start).MovedArms>0 ||
            side.Column?.Workshop==start))
        {
            double direct=Distance(start,end),best=0;
            int fastest=days;
            var depots=Hubs.Where(p=>p.Value>=3 && Controller(p.Id)==side && IsCore(side.Tag,p.Id) &&
                R(p.Id).Rail>=2 && R(p.Id).Damage<.5 && Distance(start,p.Id)>=120 &&
                Distance(end,p.Id)+110<direct && Distance(start,p.Id)+Distance(end,p.Id)<direct+180)
                .OrderByDescending(p=>R(p.Id).Rail+p.Value-Distance(p.Id,end)/150).Take(6);
            foreach(var depot in depots)
            {
                var leg=Route(side,start,depot.Id,false,false);
                var next=Route(side,depot.Id,end,false,false);
                if(leg.Count==0 || next.Count==0)continue;
                leg.AddRange(next);
                if(leg.Distinct().Count()!=leg.Count || leg.Contains(start))continue;
                int elapsed=Travel(leg);
                if(elapsed>fastest+Math.Min(10,fastest/3))continue;
                double score=R(depot.Id).Rail*2+depot.Value+(direct-Distance(end,depot.Id))/75-
                    (elapsed-fastest)*.7-R(depot.Id).Damage*6;
                if(score<=best)continue;
                best=score;days=elapsed;path=leg;workshop=depot.Id;
            }
        }
        var front=Incursion(side);
        int distance=(int)FrontRange(front,start);
        if(FrontRange(front,end)<Math.Max(240,Math.Min(720,distance+90)))return null;
        bool lost=Controller(YangtzeOffices.Nanjing)!=side;
        double horizon=Math.Min(610,8*(days+18));
        // No inference from an unseen enemy order or a distant hostile border.
        bool approaching=distance<=horizon && side.Rivals.Any(tag=>
            C(tag).Armies.Any(u=>!u.Afloat && u.Retreat==null && front.Contains(u.At) &&
                Distance(start,u.At)<=horizon && InSight(side,C(tag),u.At)));
        return new(path,days,workshop,distance,lost || approaching);
    }

    private NegotiatingPosition GovernmentTerms(Negotiation t)
    {
        var china=C("CHI");var host=C("SIC");
        int hub=YangtzeOffices.Wuhan,seat=YangtzeOffices.Chongqing;
        NegotiatingPosition Block(string reason)=>new(reason,"",seat,[]);
        if(!china.Hostile("JAP"))return Block("目前没有对日战事");
        int from=hub;
        if(china.Column?.Goal!=hub && china.GovernmentAt!=hub)
        {
            if(t.Key!="sichuan" || china.Column!=null || china.GovernmentAt!=YangtzeOffices.Nanjing ||
                Held("CHI",hub) && !Pinned(hub) && R(hub).Damage<=.55 || CapitalAlert(china).Axis==0)
                return Block("政府尚未转往武汉，中游通道也未告急");
            from=china.GovernmentAt;
        }
        bool domestic=Controller(seat)==china && IsCore(china.Tag,seat);
        if(t.Key=="sichuan" && domestic)return Block("重庆已由本国直接管理");
        if(!domestic && !MayReceiveCabinet(china,host))return Block("重庆缺少共同参战的接待方，或驻地不可用");
        if(t.Key=="riverseat" && !domestic && !Signed("sichuan"))return Block("需先获得四川方面的接待许可");
        if(t.Key=="riverseat" && (china.Column!=null || china.GovernmentAt!=hub))
            return Block("须等第一批车队抵达武汉再作决定");
        var route=OfficeCorridor(china,from);
        if(route==null)return Block($"{At(from)}至重庆的友方陆路不通，或后方驻地不够安全");
        if(t.Key=="riverseat" && !route.Threat)return Block("南京仍在手中，武汉附近尚未出现迫切威胁");
        string plant=from!=hub?"可在南京另行下令直接疏散。":route.Workshop==hub?"武汉厂区继续生产。":$"先前内迁的设备可转至{At(route.Workshop)}复工。";
        return new("",$"经 {route.Route.Count} 个地块，预计 {route.Days} 天抵达重庆。"+plant,seat,[]);
    }

    private (bool Yes,string Why) GovernmentChoice(Negotiation t)
    {
        var terms=GovernmentTerms(t);
        if(terms.Block!="")return (false,terms.Block);
        if(t.Key=="riverseat")return (true,"中游机关面临威胁。"+terms.Evidence);
        var host=C("SIC");
        if(host.VictoryLoss>.2 || host.Besieged!=0 || host.Stability<28 || host.Opinion("CHI")<5)
            return (false,"四川方面担心本地防务或行政负担，暂不承诺接待");
        return (true,"双方共同抗战，接待临时机关不改变川军指挥权和地方行政权");
    }

    private void GovernmentAction(Negotiation t,DiplomaticNote n,bool accepted)
    {
        if(!accepted)return;
        if(t.Key=="sichuan")
        {
            Report("chungkingoffice","SIC","CHI",n.At,"驻地接待获得许可，车队仍需另行安排。");
            return;
        }
        var side=C("CHI");int origin=YangtzeOffices.Wuhan;
        var path=OfficeCorridor(side,origin)!;
        var train=side.Column=new WartimeColumn{At=origin,Goal=n.At,Workshop=path.Workshop,Start=D,
            Next=D+6+LegTime(origin,path.Route[0]),Route=path.Route};
        side.WartimeSeat=0;
        side.Stability=Limit(side.Stability-2,1,100);
        // Only equipment actually delivered on the first leg is available.
        // Local capital, workshops and armies in the host remain untouched.
        if(path.Workshop!=origin)
        {
            var yard=R(origin);
            train.Civil=Math.Max(0,yard.MovedCivil);train.Arms=Math.Max(0,yard.MovedArms);
            yard.MovedCivil-=train.Civil;yard.MovedArms-=train.Arms;
            UpdateIndustry(side);
        }
        Report("evacuate",side.Tag,at:n.At,note:$"机关从{At(origin)}转移，预计约 {path.Days} 天抵达。");
    }

    private void ReviewGovernmentPassage()
    {
        foreach(string key in new[]{"sichuan","riverseat"})
            if(Note(key) is {Pending:false} prior && (prior.State==NoteStatus.Lapsed && D-prior.Closed>=42 ||
                Conflict("JAP","CHI") is {} current && current.Start>prior.Closed))FileAway(prior);
    }
}
