using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    private (bool Yes,string Why) Initiative(Negotiation t)
    {
        if(NileIssue(t.Key))return NileInitiative(t);
        if(SinoJapaneseIssue(t.Key))return SinoJapaneseInitiative(t);
        var c=C(t.From);
        // A government can wait for the outcome of the campaign in France
        // instead of permanently refusing at the first report from Brussels.
        if(t.Key=="intervention" && AI(c) && !Held("GER",121) && C("FRA").VictoryLoss<=.28)
            return (false,"等待法国本土战况明朗");
        if(t.Internal)return (true,"提交本国内阁表决");
        if(t.Key=="armistice")return SeekArmistice(c);
        if(c.VictoryLoss>.2 || c.Stability<20 || c.Fatigue>66)return (false,"优先保卫本土与恢复秩序");
        return (true,Situation(t).Evidence);
    }

    private double RegionalForce(Country side,Country neighbour)
    {
        // A distant guarantee can have political value without putting that
        // country's entire army at a minor government's disposal.
        double power=EstimatedPower(side,neighbour);
        if(Contact(side,neighbour))return power;
        if(!Border(side,neighbour).Any() && !Active.Any(x=>x!=side && x!=neighbour && Contact(x,side) &&
            Contact(x,neighbour) && (Allies(x,neighbour) || HasStation(neighbour,x))))return power*.15;
        return power*(Distance(side.Capital,neighbour.Capital)<1200?.53:.22);
    }
    private double SecurityBalance(Country local,Country rival)
    {
        double own=Potential(local)*(1-local.VictoryLoss)*(.74+local.Support/190);
        double friends=0;
        foreach(var backer in DefensePartners(rival,local))
        {
            if(backer.VictoryLoss>.25 || backer.Fatigue>60 || !CoveredThreat(backer,rival,local))continue;
            friends+=RegionalForce(local,backer)*(backer.AtWar?.19:.5);
        }
        return RegionalForce(local,rival)/Math.Max(1,own+friends);
    }

    private (bool Yes,string Why) Response(Negotiation t)
    {
        if(NileIssue(t.Key))return NileChoice(t);
        if(SinoJapaneseIssue(t.Key))return SinoJapaneseChoice(t);
        var a=C(t.From);var b=C(t.To);var ger=C("GER");
        var rom=C("ROM");var ita=C("ITA");
        double pressure=t.Internal?0:SecurityBalance(b,a);
        double leverage=ger.Active && ger!=b?SecurityBalance(b,ger):0;
        bool threatened=LostDistrict(rom,"SOV") || rom.Hostile("SOV");
        bool exposure=b.AtWar && b.VictoryLoss>.1 || b.Fatigue>45;
        (bool,string) Weigh(bool yes,string accept,string reject)=>(yes,yes?accept:reject);
        (bool,string) Risk(Country target,double limit)
        {
            var r=StrategicReserve(a);
            double odds=Potential(a)/Math.Max(2,EstimatedPower(a,target));
            bool enough=a.Fatigue<50 && a.VictoryLoss<.08 && a.Support>=32 && a.Supply>.43 &&
                odds>limit && (r.free>=2 || a.Divisions<=12 && r.free>0);
            return Weigh(enough,$"尚有 {r.free} 个可调师，预估相对实力 {odds:0.0} 倍",
                $"可调兵力 {r.free} 师，补给 {a.Supply:P0}，增加战线的风险过高");
        }
        if(CentralIssue(t.Key))return CentralPosition(t);
        if(BalticIssue(t.Key))return BalticPosition(t);
        if(NordicIssue(t.Key))return NordicChoice(t);
        if(AdriaticIssue(t.Key))return AdriaticChoice(t);
        if(IndochinaIssue(t.Key))return IndochinaChoice(t);
        switch(t.Key)
        {
            case "armistice":return Weigh(b.Fatigue>7 || b.Rivals.Count>=2 || b.Supply<.85 || b.Divisions<130,
                "可减少占领负担并把机动部队调往其他方向","只剩一个战场且兵力充足，可以继续争夺南部");
            case "levies":return Weigh(a.VictoryLoss>.1 || a.Support<79 || a.Opinion("GER")<30,
                "巴黎重归法国控制，恢复统一指挥有助于避免内战","现任内阁仍有足够支持维持自治");
            case "anton":return Weigh(pressure>=1.25 && !b.Hostile("ENG"),
                "本土战线无法抵挡德军，保存海外力量","部队和外援仍能保卫南方");
            case "tirana":
                return Weigh(pressure>3 && (b.Stability<38 || b.Support<24 || b.Divisions==0 || exposure),
                    "政府无法维持港口防务","接受全部条件将失去独立指挥权，沿岸仍有守备力量");
            case "adriatic":return Risk(C("ALB"),1.6);
            case "steel":
                return Weigh(b.Opinion(a.Tag)>-37 && !exposure && b.Support>42 &&
                    (a.Captures>=2 || a.Divisions>=42 || a.Hostile("FRA")),
                    "共同压制西地中海对手，争取大国支援","柏林无法提供足够保证，或既有战事已牵制陆军");
            case "intervention":
                return Weigh(a.Ships>20 && a.Support>=50 && a.Fatigue<45 && a.Supply>.49 &&
                    StrategicReserve(a).free>=5 && !a.Hostile("SOV") && (Held("GER","巴黎") || C("FRA").VictoryLoss>.28),
                    "法国本土防线失守，尚有军队可保卫本土","法国仍有抵抗力，或远征军已占用大部分运力");
            case "bessarabia":
                return Weigh(pressure>1.85 && !Allies(ger,rom) && !(ger.Guarantees.Contains("ROM") && leverage>1.6),
                    $"估计苏军相对实力 {pressure:0.0} 倍，没有可靠陆上援军","防务保证和现有兵力仍能支撑抵抗");
            case "transylvania":case "dobruja":
                return Weigh(pressure+.53*leverage+(threatened?.65:0)+(t.Key=="dobruja" && Signed("transylvania")?.45:0)>1.66 && !b.Hostile("GER") &&
                    !Allies(b,C("SOV")) && (b.Stability<84 || threatened || leverage>=3.2),
                    "北方压力与东方失地使两面作战的代价过高","现有保证和动员程度足以对抗边界要求");
            case "sovpressure":return Risk(rom,2.9);
            case "mission":
                return Weigh(!exposure && (Accessible(975).Oil>0 || OilRisk(b)>.10) && b.Opinion("ROM")>-55,
                    "保护陆上石油来源并阻止边界进一步后退","油区已不能供货，或现有战事无力支援盟友");
            case "budapest":
                return Weigh(leverage>=1.15 && b.Opinion("GER")> -46 && !exposure &&
                    (Signed("transylvania") || Held("HUN","科希策") || b.Hostile("SOV") || leverage>3),
                    "领土收益依赖柏林，边境军力差距大","参加同盟的收益不足以抵消卷入战争的风险");
            case "bucharest":
                return Weigh((threatened || leverage>=2) && b.Opinion("GER")>=-32 && !ger.Hostile("ROM"),
                    "国界受压，油区防卫与收复失地需要外援","维持现有军事代表团已足以保护油区");
            case "athens":
                return Weigh(pressure>3.5 && (b.Stability<29 || b.Divisions<4 || exposure) && !C("ENG").Guarantees.Contains("GRE"),
                    "本国无力守住港口与首都","边防部队与山地屏障仍可抵抗，交出战略据点代价太大");
            case "epirus":return Risk(C("GRE"),1.65);
            case "aegean":
                return Weigh(b.Hostile("GER") || SecurityBalance(b,ita)>.78 || b.VictoryLoss>.04 ||
                    !Contact(ger,b) && b.Opinion("ENG")> -20,
                    "抵御入侵需要外来军需和港口掩护","德军已经临近，英国基地可能引来新的战线");
            case "sofia":
                return Weigh((leverage>1 || Signed("dobruja")) && !exposure && !b.Hostile("ROM") &&
                    !Allies(b,C("ENG")) && !Allies(b,C("SOV")),
                    "换取边界承认与南方利益，同时保留本国出兵决定权","保护现有边境比允许外国使用基地重要");
            case "belgrade":
            {
                int fronts=new[]{"GER","ITA","BUL","HUN","ROM"}.Count(x=>C(x).Active &&
                    (Allies(ger,C(x)) || HasStation(ger,C(x))) && Contact(b,C(x)));
                return Weigh(fronts>=2 && leverage>1.1 && b.Opinion("GER")> -65,
                    $"已有 {fronts} 个方向受压，争取免于驻军和参战","抵抗阵营尚有足够外援，或协定的政治代价过高");
            }
            case "regency":
            {
                double opposition=b.Support*.52+(100-b.Stability)*.61+Math.Min(20,b.Divisions*.9)+
                    (C("ENG").Active && C("ENG").Hostile("GER")?19:0)+(C("ENG").Guarantees.Contains("YUG")?8:0)
                    -b.Opinion("GER")*.43-b.Popularity[2]*.33;
                return Weigh(opposition>=63 && b.Divisions>=5 && RulingParty(b)!=2,
                    "军方、反对派和外部支持足以迫使摄政内阁下台","政府仍控制军队，反对派缺乏组织和外援");
            }
            case "danube":return Risk(C("YUG"),1.45);
            case "marita":return Risk(C("GRE"),1.33);
            case "romrecall":case "hunentry":
                return Weigh(!exposure && b.Support>=38 && b.Supply>=.48 && b.Divisions>=6 &&
                    ger.VictoryLoss<.09 && Potential(ger)+Potential(b)>EstimatedPower(b,C("SOV"))*.41,
                    "同盟主力已牵制苏军，本国仍有可调兵力","盟军缺乏进攻能力或本土补给难以维持");
            case "zagreb":return Weigh(ger.Stability>29 && Lands("GER").Count>Origins["GER"].Length,
                "需要分担后方的占领负担","缺少维持附属机构的政治资源");
            case "thrace":return Weigh(b.Stability>=32 && b.SecurityFraction<.22 && !exposure,
                "驻防兵力允许接管通向爱琴海的占领区","现有守备任务已占用过多兵力");
            default:throw new InvalidOperationException(t.Key);
        }
    }
}
