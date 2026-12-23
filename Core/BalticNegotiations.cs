using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    private static readonly (string nation,string access,string occupation,int seat)[] BalticStates=
        [("EST","tallinn","estonian",1103),("LAT","riga","latvian",1106),("LIT","kaunas","lithuanian",1109)];
    private static bool BalticIssue(string key)=>key is "tallinn" or "riga" or "kaunas" or "vilna" or
        "estonian" or "latvian" or "lithuanian" or "karelia" or "helsinki" or "continuation";
    private static readonly int[] Isthmus=[8921,8944],ForestConcession=[8753,8781,8807,8833];

    private bool BalticPressure()
    {
        var east=C("SOV");var west=C("GER");var pol=C("POL");
        if(!east.Active || RulingParty(east)!=1 || east.Overlord!="" || east.Hostile("GER") ||
           east.VictoryLoss>.12 || east.Fatigue>51 || !Held("SOV",237) || S.Tension<38)return false;
        bool westAdvances=pol.Hostile("GER") && Origins["POL"].Any(i=>Controller(i)==west);
        return westAdvances && ProtocolLive() || pol.Occupied && Origins["POL"].Any(i=>Controller(i)==east) ||
            west.Active && west.Hostile("ENG") && west.Hostile("FRA") && Held("GER",948) ||
            (C("FIN").Hostile("SOV") || C("EST").Hostile("SOV")) && !east.Hostile("GER");
    }
    private bool SovietPresence(Country host)=>C("SOV").Armies.Any(u=>!u.Afloat && !u.Withdrawing(D) &&
        !InTransit(u) && Controller(u.At)==host && u.Strength>.38 && u.Supply>=.25);
    private bool FinishBorderPossible()=>Isthmus.All(i=>Held("FIN",i) && R(i).Owner=="FIN" && !Pinned(i)) &&
        ForestConcession.All(i=>Held("SOV",i) && R(i).Owner=="SOV" && !Pinned(i));
    private bool BalticNeighbour(Country local)=>Contact(C("SOV"),local) ||
        S.Agreements.Any(r=>r.A=="SOV" && r.Kind=="base" && C(r.B).Active && Contact(C(r.B),local) &&
            SovietPresence(C(r.B)));

    private NegotiatingPosition BalticTerms(Negotiation t)
    {
        var a=C(t.From);var b=C(t.To);var east=C("SOV");var west=C("GER");var fin=C("FIN");
        NegotiatingPosition Test(bool ok,string no,string evidence,int anchor,int[]? sites=null)=>
            new(ok?"":no,evidence,anchor,sites??[]);
        switch(t.Key)
        {
            case "tallinn":case "riga":case "kaunas":
                return Test(BalticPressure() && MayFight(a,b) && b.Overlord=="" && b.Bloc=="" &&
                    !HasStation(a,b) && !b.AtWar && BalticNeighbour(b) && Means(a,16) && Held(t.To,b.Capital),
                    "需要东欧安全危机、苏方有驻军通路且当地仍独立",
                    $"{b.Name}战备 {b.Readiness:P0}，边界受到外部压力。",b.Capital);
            case "estonian":case "latvian":case "lithuanian":
                string key=BalticStates.Single(x=>x.nation==b.Tag).access;
                return Test(BalticPressure() && WesternCrisis() && Signed(key) && Note(key)!.Closed+70<=D &&
                    HasStation(a,b) && SovietPresence(b) && MayFight(a,b) && b.Overlord=="" && b.Bloc=="" &&
                    b.Active && !b.AtWar && Means(a,22),
                    "须有仍在履行的基地协定、实际到达的苏军及西方的军事危机",
                    $"当地已有苏军驻防，政府稳定度 {b.Stability:0}。",b.Capital);
            case "vilna":
                return Test(Signed("kaunas") && HasStation(a,b) && Held("SOV",948) && C("POL").Occupied &&
                    R(948).Owner=="POL" && !Pinned(948) && b.Active && !b.AtWar,
                    "维尔诺尚未由苏军接管，或未达成立陶宛驻军协议","划界限于维尔诺城区。",948,[948]);
            case "karelia":
                return Test(BalticPressure() && !a.AtWar && (!C("POL").Active || !C("POL").Hostile("GER") || !ProtocolLive()) && MayFight(a,b) && Contact(a,b) &&
                    FinishBorderPossible() && b.Overlord=="" && Means(a,22),
                    "需要列宁格勒方面的安全压力与双方均持有的可交换地区",
                    "芬方交接地峡前沿 2 格，同时接收苏方北部 4 格。",1094,[..Isthmus,..ForestConcession]);
            case "helsinki":
                return Test(west.Active && RulingParty(west)==2 && Compatible(west,b) && !HasStation(west,b) &&
                    !b.AtWar && !Allies(b,east) && LostDistrict(b,"SOV") && !Signed("karelia") &&
                    (Held("GER",1071) || Held("GER",934) || west.Hostile("SOV")),
                    "需要实际失地、德国进入东欧或北欧且芬兰保持独立","通行与补给许可不包含对苏攻击权。",1093);
            case "continuation":
                return Test(fin.Active && Signed("helsinki") && HasStation(west,fin) && Contact(fin,east) &&
                    LostDistrict(fin,"SOV") && MayFight(fin,east) && west.Hostile("SOV") && Means(fin,3),
                    "芬兰需要实际失地、有效交通协定和仍在作战的东线伙伴",
                    $"国防军可用 {fin.Divisions} 师，补给 {fin.Supply:P0}。",1094);
            default:throw new InvalidOperationException(t.Key);
        }
    }

    private (bool Yes,string Why) BalticPosition(Negotiation t)
    {
        var b=C(t.To);var east=C("SOV");
        double ratio=SecurityBalance(b,east);
        bool cover=DefensePartners(east,b).Any(c=>c.Def.GreatPower && c.VictoryLoss<.12 && Contact(c,east));
        bool yes=t.Key switch
        {
            "karelia"=>!cover && (b.Stability<28 || b.Divisions<5 || b.Readiness<.35 && b.Support<39),
            "vilna"=>b.Stability>21,
            "helsinki"=>b.Opinion("GER")>=-30 && b.Support>=31 && !b.Hostile("GER"),
            "continuation"=>b.Supply>=.53 && b.Stability>28 && b.Support>42 && C("GER").VictoryLoss<.1 &&
                Potential(C("GER"))+Potential(b)>EstimatedPower(b,east)*.4,
            "tallinn" or "riga" or "kaunas"=>!cover && ratio>=1.55 && b.Support<80,
            _=>!cover && ratio>=2.4 && b.Support<86 && b.Government!="军政"
        };
        string why=t.Key switch
        {
            "karelia"=>yes?"缺少守备力量，交换可以保住维堡":"地峡是首都方向的重要防线，林地不足以补偿",
            "vilna"=>yes?"可以恢复当地行政":"本土行政已不堪负重",
            "helsinki" or "continuation"=>yes?"边境尚有失地，可借助他国压力":"本国兵力不足或盟军形势不利",
            _=>yes?$"相对军力压力约 {ratio:0.0} 倍，缺乏陆上援军":"政府仍能动员抵抗或取得外援"
        };
        return (yes,why);
    }

    private void BalticSettlement(Negotiation t,DiplomaticNote n)
    {
        var a=C(t.From);var b=C(t.To);
        switch(t.Key)
        {
            case "tallinn":case "riga":case "kaunas":
                BaseRight(t.From,t.To);
                b.Stability=Limit(b.Stability-5,5,100);
                Report("balticbase","SOV",t.To,n.At);break;
            case "vilna":
                Reassign(b,[948],false);Report("vilna","LIT","SOV",948);break;
            case "estonian":case "latvian":case "lithuanian":
                Annex(a,b,"occupation");
                if(Player==b)Switch("");
                break;
            case "karelia":
                Reassign(a,Isthmus,true);Reassign(b,ForestConcession,true);
                S.Agreements.Add(new Relation{Kind="pact",A=a.Tag,B=b.Tag,Start=D,Until=D+540});
                a.Decisions.Add("buffer/FIN");DisputePaid(a,b,540);DisputePaid(b,a,540);
                Report("karelia","SOV","FIN",1094);break;
            case "helsinki":
                BaseRight("GER","FIN");Report("helsinki","FIN","GER",1093);break;
            case "continuation":
                OpenWar(a,C("SOV"),"芬兰政府请求收复冬季战争失地",false);
                BaseRight("GER","FIN","SOV");Report("continuation","FIN","SOV",1094);break;
        }
    }
    private void BalticDetachments()
    {
        var visiting=C("SOV");
        if(!AI(visiting) || !visiting.Active || visiting.VictoryLoss>.1)return;
        foreach(var (nation,access,_,seat) in BalticStates)
        {
            var host=C(nation);
            if(!host.Active || !Signed(access) || !HasStation(visiting,host) || Controller(seat)!=host)continue;
            if(SovietPresence(host))
            {
                if(!host.Decisions.Contains("arrival/SOV"))
                {
                    int divisions=visiting.Armies.Where(u=>!u.Afloat && Controller(u.At)==host).Sum(u=>u.Divisions);
                    host.Decisions.Add("arrival/SOV");Report("postedbase","SOV",nation,seat,amount:divisions.ToString());
                }
                continue;
            }
            if(visiting.Armies.Any(u=>u.Duty=="mission" && u.Post==seat && u.Until>=D))continue;
            var unit=visiting.Armies.Where(u=>!u.Afloat && u.Order=="auto" && !visiting.Hostile(u.Theatre) &&
                u.FieldPlan==0 && u.Strength>.55 && u.Supply>.38 && u.Org>.45 && u.RestUntil<=D && !InAction(u.Id) &&
                Controller(u.At)==visiting && !InTransit(u) && !Posted(u,D) && !Pinned(u.At) &&
                Connected(visiting.Capital,u.At)).MinBy(u=>Distance(u.At,seat)+u.Divisions*32);
            if(unit==null || Route(visiting,unit.At,seat,false,false).Count==0)continue;
            if(unit.Divisions>3)unit=Detach(visiting,unit,2);
            PostUnit(visiting,unit,"",seat,"mission",270);
        }
    }
}
