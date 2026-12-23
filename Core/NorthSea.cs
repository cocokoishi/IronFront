using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    private static bool NordicIssue(string key)=>key is "northpatrol" or "belts" or "jutland" or
        "norway" or "weser" or "northhelp" or "northatlantic";

    private bool NorthSeaCrisis()
    {
        var berlin=C("GER");var london=C("ENG");
        return berlin.Active && london.Active && berlin.Hostile("ENG") && RulingParty(berlin)==2 &&
            berlin.Overlord=="" && berlin.VictoryLoss<.15 && london.VictoryLoss<.19 &&
            london.Ships>22 && berlin.Ships>8 && (Held("GER",2) || Held("GER",3)) &&
            Held("SWE",1084) && R(1072).Port>0;
    }

    // News of a patrol gives the other cabinet time to react. A withdrawn
    // fleet cannot by itself justify a new operation years afterwards.
    private bool OreAtRisk()=>NorthernOreShare()<.96 ||
        Note("northpatrol") is {State:NoteStatus.Signed} warning && D-warning.Closed<=100;

    private bool CanPatrol(Country side,int zone)=>side.SeaAccess>.19 && side.Ships>=6 && side.Fuel>=40 &&
        Harbors(side).Any(i=>R(i).Port>0 && Shipping(ClosedLanes(side)).Cost[Oceans.Harbor[i],zone]<=AmphibiousRange(side)*1.62);

    // Swedish dispatchers can still use the Baltic outlet. Only the fraction
    // normally routed through Narvik is exposed to a hostile port or patrol.
    public double NorthernOreShare()
    {
        var buyer=C("GER");var raider=C("ENG");var harbour=Controller(1072);
        if(!Held("SWE",1084))return 1;
        double fraction=Date.Month is >=11 or <=4?.55:.23;
        double throughput=R(1072).Port==0 || buyer.Hostile(harbour.Tag) || harbour.Hostile("SWE")?
            0:1-R(1072).Damage;
        int sea=Oceans.Harbor[1072];
        if(buyer.Hostile("ENG") && raider.SeaMission=="raid" && raider.Patrol==sea)
        {
            double strength=LocalPower(raider,sea);
            double escort=LocalPower(buyer,sea)+(harbour==buyer || HasStation(buyer,harbour)?15:0);
            throughput*=1-Limit(strength/(strength+escort+15)*.84);
        }
        return Limit(1-fraction+fraction*throughput);
    }

    private NegotiatingPosition NordicTerms(Negotiation t)
    {
        var a=C(t.From);var b=C(t.To);var den=C("DEN");var nor=C("NOR");var ger=C("GER");
        int sea=Oceans.Harbor[1072];
        NegotiatingPosition Test(bool ok,string block,int at,string details)=>new(ok?"":block,details,at,[]);
        switch(t.Key)
        {
            case "northpatrol":
                return Test(NorthSeaCrisis() && Held("NOR",1072) && CanPatrol(a,sea) && !Allies(a,nor) &&
                    !Allies(a,C("SWE")) && !(a.Patrol==sea && a.SeaMission=="raid"),"需要英德海上冲突、瑞典矿区、可用舰艇和中立港口",1072,
                    $"预计从现有舰队调遣，英国可用燃料 {a.Fuel:0}。");
            case "belts":
                return Test(NorthSeaCrisis() && OreAtRisk() && MayFight(a,b) && b.Overlord=="" &&
                    b.Bloc=="" && Held("DEN",1057) && Contact(a,b) && Means(a,8,8) &&
                    Lands(b.Tag).Any(i=>Map[i].IsHub && IsOverseas(b,i)),
                    "需要北方矿运受到威胁、丹麦控制海峡和可调的德国部队",1057,
                    $"哥本哈根港口 {R(1057).Port} 级。未到达前德军无法控制海峡。");
            case "jutland":
                var (count,need)=OnApproach(a,den);
                return Test(Declined("belts") && MayFight(a,den) && NorthSeaCrisis() && Contact(a,den) &&
                    count>=need,"丹麦尚未拒绝驻军或德军不足以进攻",1058,$"接近出发地的可战兵力 {count}/{need} 师。");
            case "norway":
                return Test(NorthSeaCrisis() && MayFight(a,b) && Held("NOR",1071) && !b.AtWar &&
                    b.Overlord=="" && b.Bloc=="" && (Signed("belts") && HasStation(a,den) || Held("GER",1057) ||
                    ger.Hostile("DEN")) && CanPatrol(a,Oceans.Harbor[1071]) && Means(a,8,12),
                    "需要北海军运条件与通过丹麦海峡的现实计划",1071,
                    $"北部矿运可用份额 {NorthernOreShare():P0}。");
            case "weser":
                if(!Declined("norway") || !MayFight(a,nor) || !NorthSeaCrisis())
                    return Test(false,"挪威尚未拒绝，或海上形势已改变",1071,"");
                var option=NavalOption(a,nor,DefensePartners(a,nor).ToArray(),4,Math.Max(0,a.Convoys-MilitaryConvoys(a)));
                return Test(option.From>0 && option.To>0 && a.Ships>=14 && a.SeaAccess>.35 && a.Supply>.48 &&
                    a.Convoys-MilitaryConvoys(a)>=option.Required && a.Fuel>=ShipFuel(8,option.Distance)+40 &&
                    CanPatrol(a,Oceans.Harbor[1071]) && StrategicReserve(a).free>=4,
                    "缺少能到达挪威的出发港、护航、燃料或可调师",1071,
                    option.From>0?$"预计由{At(option.From)}出发，首批航程 {option.Distance:0} 公里。":"无可达港口。");
            case "northhelp":
                return Test(nor.Hostile("GER") && a.Hostile("GER") && a.Bloc=="同盟" && Compatible(a,b) &&
                    !Allies(a,b) && a.Convoys-MilitaryConvoys(a)>=5 && Harbors(b).Any(i=>R(i).Port>0),
                    "需要英挪共同交战、可用的接卸港与运输船",1071,"英方只能通过实际航路增援。");
            case "northatlantic":
                return Test(Held("GER",1057) && a.Hostile("GER") && !Allies(b,ger) && b.Overlord=="" &&
                    !HasStation(a,b) && Harbors(den).Any(i=>R(i).Port>0 && Map[i].Hub is 1059 or 1060 or 1062),
                    "丹麦本土尚未失守，或当地已无可用港口",b.Capital,"双方将共用剩余的海外港口。");
            default:throw new InvalidOperationException(t.Key);
        }
    }

    private (bool Yes,string Why) NordicChoice(Negotiation t)
    {
        var a=C(t.From);var b=C(t.To);
        bool yes=t.Key switch
        {
            "northpatrol"=>a.Ships>=45 && a.SeaAccess>.45 && a.Fuel>Math.Max(60,a.Consumption*6) &&
                a.MaritimeStress<.52,
            "belts"=>SecurityBalance(b,a)>2.3 && !DefensePartners(a,b).Any(x=>x.Def.GreatPower && Contact(x,b)) &&
                b.Divisions<10 && b.Support<79,
            "jutland"=>a.Support>=43 && a.Fatigue<39 && a.VictoryLoss<.12,
            "norway"=>b.Divisions<3 && b.Stability<30 && SecurityBalance(b,a)>3,
            "weser"=>a.Ships>=18 && a.SeaAccess>.48 && a.Fatigue<33 && a.VictoryLoss<.09 &&
                a.Supply>.55 && a.Fuel>Math.Max(105,a.Consumption*10),
            "northhelp" or "northatlantic"=>b.Opinion(a.Tag)>-36 && b.Stability>18 && a.SeaAccess>.4,
            _=>false
        };
        string why=t.Key switch
        {
            "belts"=>yes?"平原缺乏可坚守的纵深，海峡暴露":"驻军和外援仍可保卫国土",
            "norway"=>yes?"港口已经难以独立防守":"驻军会危及中立，峡湾与外援仍可牵制来犯舰队",
            "northpatrol" or "weser"=>yes?"舰队可调动，燃料足以支撑首批出动":"海外航路暴露或本土储备不足",
            _=>yes?"本土安全需要控制关键海上通路":"内阁暂时无法承担进一步军事承诺"
        };
        return (yes,why);
    }

    private void NordicSettlement(Negotiation t,DiplomaticNote n)
    {
        var a=C(t.From);var b=C(t.To);
        switch(t.Key)
        {
            case "northpatrol":
                SetNavalTask(a,"raid",0,Oceans.Harbor[1072]);
                a.Fuel=Math.Max(0,a.Fuel-40);C("NOR").Trust["ENG"]=Limit(C("NOR").Opinion("ENG")-12,-100,100);
                Report(t.Key,t.From,"NOR",1072);break;
            case "belts":
                BaseRight(t.From,t.To,"NOR");
                Report(t.Key,t.From,t.To,1057);break;
            case "jutland":OpenWar(a,C("DEN"),"争夺波罗的海出口",true);break;
            case "norway":
                BaseRight(t.From,t.To);b.Stability=Limit(b.Stability-10,5,100);
                Report(t.Key,t.From,t.To,1072);break;
            case "weser":
                SetNavalTask(a,"supremacy",0,Oceans.Harbor[1071]);
                OpenWar(a,C("NOR"),"争夺北方矿运与大西洋港口",true);break;
            case "northhelp":
                Cooperation("ENG","NOR");Assure("ENG","NOR");
                Report(t.Key,t.From,t.To,1071);break;
            case "northatlantic":
                BaseRight(t.From,t.To);Report(t.Key,t.From,t.To,b.Capital);break;
        }
    }
}
