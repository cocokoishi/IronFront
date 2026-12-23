using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    private static readonly int[] NorthernDistricts=[162,160];
    private static readonly int[] SouthernDistricts=[161,176,180];
    private static bool IndochinaIssue(string key)=>key is "yunnanrail" or "tonkin" or "haiphong" or
        "saigon" or "camranh" or "pacificban" or "modus";

    private bool YunnanLink()=>C("CHI").Active && C("YUN").Active && Allies(C("YUN"),C("CHI")) &&
        Held("YUN",921) && Held("YUN",912) && Held("CHI",627);

    private static AidRelay HaiphongRelay()=>new("yunnanrail","滇越铁路",162,[162,160,921,920,912,627],["FRA","YUN"],.52);
    partial void MaritimeRelays(Country source,Country target,List<AidRelay> routes)
    {
        if(source.Tag!="FRA" || target.Tag!="CHI" || !Signed("yunnanrail") || !target.Hostile("JAP") ||
            !YunnanLink() || !Held("FRA",162) || !Held("FRA",160) || JapaneseGarrison(NorthernDistricts))return;
        routes.Add(HaiphongRelay());
    }

    private bool JapaneseGarrison(int[] districts)
    {
        var japan=C("JAP");
        if(!japan.Active)return false;
        foreach(var u in japan.Armies)
        {
            if(!districts.Contains(Map[u.At].Hub) || u.Afloat || u.Withdrawing(D) || u.Strength<.25)continue;
            var local=Controller(u.At);
            if(local==japan || HasStation(japan,local,u.At))return true;
        }
        return false;
    }

    private bool IndochinaPressure(Country japan,Country local,int port)=>
        japan.Active && local.Active && RulingParty(japan)==2 && japan.Overlord=="" &&
        japan.Hostile("CHI") && japan.VictoryLoss<.09 && japan.Fatigue<55 &&
        !japan.Hostile(local.Tag) && !Allies(japan,local) && local.Overlord=="" &&
        Held(local.Tag,port) && R(port).Port>0 && !Pinned(port) && !HasStation(japan,local,port) &&
        !Agreement(japan.Tag,local.Tag,"truce") && !Agreement(japan.Tag,local.Tag,"pact") &&
        japan.Ships>=18 && japan.Fuel>Math.Max(58,japan.Consumption*3) &&
        japan.Convoys-MilitaryConvoys(japan)>=3 && CanPatrol(japan,Oceans.Harbor[port]);

    private NegotiatingPosition IndochinaTerms(Negotiation t)
    {
        var a=C(t.From);var b=C(t.To);var japan=C("JAP");var west=C("USA");
        NegotiatingPosition AtSite(bool ok,string why,int at,string details,int[]? parcels=null)=>
            new(ok?"":why,details,at,parcels??[]);
        switch(t.Key)
        {
            case "yunnanrail":
                if(!a.Hostile("JAP") || !Held("FRA",162) || !Held("FRA",160) || !YunnanLink() ||
                    b.Hostile("JAP") || JapaneseGarrison(NorthernDistricts) || b.VictoryLoss>.12 ||
                    HasStation(japan,b,162))
                    return AtSite(false,"需要中日交战、法方控制北部口岸，并有云南方面的通行同意",162,"");
                var quote=QuoteRelay(b,a,"guns",12,HaiphongRelay());
                return AtSite(quote is {Received:>0} && b.Guns>=12,
                    "港口、铁路或法方供货能力不足",162,"海防 → 河内 → 河口 → 昆明 → 贵阳，沿途每个地块都须放行。");
            case "tonkin":case "haiphong":
                bool weakened=b.Tag=="VIC" || b.Hostile("GER") && (b.VictoryLoss>.16 || b.Capital!=121) ||
                    b.Stability<38 || Signed("yunnanrail") && FleetPressure();
                return AtSite(weakened && Held(b.Tag,160) && !OnTable("armistice") &&
                    IndochinaPressure(a,b,162) && !HarbourCompromise(),
                    "需要侵华战争持续，日方能够到达海防，且法方受本土危机或断运压力影响",162,
                    "驻军权仅限河内和海防。日军真正进入该地区后，滇越援华运输才会中止。",NorthernDistricts);
            case "saigon":case "camranh":
                bool north=HasStation(a,b,162) && JapaneseGarrison(NorthernDistricts);
                return AtSite(north && IndochinaPressure(a,b,161) && !HarbourCompromise() &&
                    (OilRisk(a)>.12 || OilPressure(a) || a.Hostile("ENG") || a.FuelFulfilled<.85) &&
                    SouthernDistricts.All(i=>Held(b.Tag,i)),
                    "需要北部已有驻军、南部港口仍在对方控制下，且燃料或海上交通受压",161,
                    "许可限南部港区使用，不能从这里直接进攻第三国。进一步进驻会增加美国制裁的风险。",SouthernDistricts);
            case "pacificban":
                return AtSite(japan.Active && JapaneseGarrison(SouthernDistricts) && !Allies(west,japan) &&
                    !west.Hostile("JAP") && !RestrictsOil(west,japan) && Extraction(west,"oil")>=30 &&
                    !HarbourCompromise(),"需要南部港口已有日军、美国仍能供油且尚未实施禁运",161,
                    "美国停止本国出口。另一个出口国是否响应由其自行决定。");
            case "modus":
                bool assent=IndochinaGrants().Any() && JapaneseGarrison(SouthernDistricts) && RestrictsOil(west,japan);
                return AtSite(assent && !Allies(west,japan) && !PacificWar() && !HarbourCompromise() &&
                    west.Support>=18 && west.VictoryLoss<.08,
                    "需要日军进驻南部、美国已经实施石油禁运，且双方仍有和谈余地",161,
                    "撤离期限为 56 天。开始撤离不会立即恢复贸易，美方将在实际撤离后重新开放石油许可。");
            default:throw new ArgumentException(t.Key);
        }
        bool FleetPressure()=>S.Tension>=45 && japan.Ships>b.Ships*.72 && b.AtWar;
    }

    private (bool Yes,string Why) IndochinaChoice(Negotiation t)
    {
        var a=C(t.From);var b=C(t.To);var japan=C("JAP");
        if(t.Key=="yunnanrail")
        {
            bool furnish=b.Guns>Math.Max(3500,b.Divisions*110) && b.Supply>.58 && b.Opinion("CHI")>=-28 &&
                b.SeaAccess>.28 && b.Stability>28;
            return (furnish,furnish?"本土库存足以支援中国，并保留整补所需":"优先满足本土军需与沿海防卫");
        }
        if(t.Key=="pacificban")
        {
            bool impose=a.Support>=22 && a.Stability>34 && a.FuelFulfilled>.82 && a.Opinion("JAP")<19;
            return (impose,impose?"南部港口的军事部署威胁菲律宾周边航线":"国内反对扩大摩擦，暂时保留供油渠道");
        }
        if(t.Key=="modus")
        {
            bool withdraw=japan.Fuel<japan.Consumption*27 && japan.Supply>.43 && japan.SeaAccess>.39 &&
                (japan.Fatigue>29 || japan.Support<55 || japan.Ships<90);
            return (withdraw,withdraw?"燃料储备和国内压力使临时撤兵值得考虑":"军方仍希望依靠南部基地，且美方无法保证其他国家供油");
        }
        int post=t.Key is "tonkin" or "haiphong"?162:161;
        int guard=b.Armies.Where(u=>!u.Afloat && u.Strength>.35 && Distance(u.At,post)<360).Sum(u=>u.Divisions);
        bool help=Allies(b,C("ENG")) && C("ENG").SeaAccess>.58 && C("ENG").Ships>a.Ships*.8;
        bool accept=guard<6 && b.Fatigue<80 && (b.Tag=="VIC" || !help && (b.VictoryLoss>.16 || b.Stability<37 ||
            b.Ships<a.Ships*.5 && b.AtWar));
        return (accept,accept?"当地守军和海上援军不足，暂时保留地方行政权":"现有守军与外援仍可保卫港口，拒绝扩大驻军");
    }

    private void IndochinaSettlement(Negotiation t,DiplomaticNote n)
    {
        var a=C(t.From);var b=C(t.To);
        switch(t.Key)
        {
            case "yunnanrail":
                var current=S.Agreements.FirstOrDefault(r=>r.Kind=="aid" && r.A==b.Tag && r.B==a.Tag && r.Goods=="guns");
                // ValidNote has just priced the full route, including all other waybills.
                if(current==null)AddAid(b,a,"guns",12,"yunnanrail");
                else current.Relay="yunnanrail";
                Report(t.Key,a.Tag,b.Tag,162);break;
            case "tonkin":case "haiphong":case "saigon":case "camranh":
                BaseRight(a.Tag,b.Tag,"",n.Parcels);
                Report(n.At==162?"tonkin":"saigon",a.Tag,b.Tag,n.At);break;
            case "pacificban":
                SuspendOil(a,C("JAP"));break;
            case "modus":
                Report("modus",a.Tag,b.Tag,161);break;
        }
    }
}
