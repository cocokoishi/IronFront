using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    private static bool CentralIssue(string key)=>key is "whitehall" or "quai" or "sudeten" or "zaolzie" or "vienna"
        or "bratislava" or "carpathia" or "prague" or "green" or "memel" or "danzig";
    private static readonly int[] SudetenRim=Origins["CZE"].Where(i=>
    {
        var p=Map[i];
        if(p.Hub is 965 or 966)return true;
        if(p.IsHub || p.Hub is not (959 or 960 or 961 or 962))return false;
        return p.Adjacent.Any(j=>Map[j].Tag=="GER" || Map[j].Tag=="AUS" && p.Latitude<49.03);
    }).ToArray();
    private static readonly int[] SouthSlovakia=Origins["CZE"].Where(i=>
        Map[i].Hub is 963 or 964 or 967 or 968 && i!=963 && Map[i].Latitude<48.8 &&
        Map[i].Adjacent.Any(j=>Map[j].Tag=="HUN")).ToArray();
    private static readonly int[] Klaipeda=Origins["LIT"].Where(i=>Map[i].Hub==1110 &&
        (i==1110 || Map[i].Latitude<55.5 && Map[i].Longitude<22.3)).ToArray();

    private bool GermanPressure(string target,double fraction)
    {
        var ger=C("GER");
        return (ger.Aim==target && ger.Pressure>=fraction) ||
            S.Pressures.GetValueOrDefault("GER/"+target)>=Goals["GER"].First(g=>g.Target==target).Cost*fraction ||
            S.Orders.Any(o=>o.Kind=="justify" && o.Side=="GER" && o.Target==target) || ger.Tag==S.Player && !ger.Auto;
    }

    private bool CzechAlarm()
    {
        var ger=C("GER");var c=C("CZE");
        return RulingParty(ger)==2 && ger.Overlord=="" && ger.VictoryLoss<.12 && MayFight(ger,c) &&
            Held("CZE",959) && c.Overlord=="" && Contact(ger,c) && S.Tension>=18 &&
            (Held("GER","维也纳") || Potential(ger)>EstimatedPower(ger,c)*2.3) &&
            (GermanPressure("CZE",.41) || OnTable("sudeten") || Signed("sudeten"));
    }

    private bool CzechBacker(string tag)
    {
        var c=C(tag);var prague=C("CZE");
        return c.Active && !c.Hostile("CZE") && (c.Guarantees.Contains("CZE") || Allies(c,prague)) &&
            c.VictoryLoss<.22 && (MayFight(c,C("GER")) || c.Hostile("GER"));
    }
    private bool ConsultationClosed(string tag,string key)
    {
        var c=C(tag);
        return !c.Active || c.Hostile("GER") || c.Hostile("CZE") || Allies(c,C("GER")) ||
            c.Overlord!="" || CzechBacker(tag) || Note(key) is {Pending:false} || c.Power<Negotiations[key].Cost;
    }
    private bool FormerCession()=>Signed("sudeten") || C("CZE").Decisions.Contains("concession") &&
        Held("GER",965) && Held("GER",966);
    private int[] RetainedByCzechs(Func<Place,bool> condition)=>Origins["CZE"].Where(i=>
        R(i).Owner=="CZE" && R(i).Control=="CZE" && condition(Map[i])).ToArray();

    private NegotiatingPosition CentralTerms(Negotiation t)
    {
        var a=C(t.From);var b=C(t.To);var ger=C("GER");var cze=C("CZE");
        bool earlier=FormerCession();
        NegotiatingPosition Test(bool yes,string block,int at,string text,int[]? list=null)
        {
            if(list!=null && (list.Length==0 || list.Any(i=>Controller(i)!=b || R(i).Owner!=b.Tag || Pinned(i)) ||
                list.Length>=Lands(b.Tag).Count || list.Contains(b.Capital)))
                return new("争议区已换手、正在交战或涉及政府驻地",text,at,list);
            return new(yes?"":block,text,at,list??[]);
        }
        switch(t.Key)
        {
            case "whitehall":case "quai":
                return Test(!earlier && CzechAlarm() && !a.Hostile("GER") && !a.Hostile("CZE") &&
                    !Allies(a,ger) && a.Overlord=="" && !CzechBacker(a.Tag),
                    "需要德捷边界危机，且本国尚未做出防务承诺",959,
                    $"本国战备 {a.Readiness:P0}，民众战争支持率 {a.Support:0}。");
            case "sudeten":
                return Test(!earlier && CzechAlarm() && (GermanPressure("CZE",.78) || OnTable(t.Key)) &&
                    ConsultationClosed("ENG","whitehall") && ConsultationClosed("FRA","quai"),
                    "需要德国持续施压、捷方控制原防线和英法完成磋商",965,
                    $"仍有 {new[]{"ENG","FRA"}.Count(CzechBacker)} 个西方大国愿对武装进攻提供保障。",SudetenRim);
            case "zaolzie":
                return Test(earlier && MayFight(a,b) && !a.AtWar && a.Overlord=="" && Contact(a,b),
                    "捷方尚未失去边境屏障，或波方无力另开争端",2716,
                    "交接限于靠近波兰边境的两处交通节点。",[2668,2716]);
            case "vienna":
                return Test(earlier && MayFight(a,b) && Contact(a,b) && ThreatensDanube() &&
                    !a.Hostile("GER") && a.Overlord=="","需要苏台德危机后的领土争端和德国施压",964,
                    "科希策的交通归属会影响捷方保持东西联系的能力。",SouthSlovakia);
            case "bratislava":
            {
                var land=RetainedByCzechs(p=>p.Hub is 963 or 964 or 968 || p.Hub==962 && p.Longitude>=18.25 && p.Latitude<49.18);
                return Test(earlier && ThreatensDanube() && !a.AtWar && a.Overlord=="" && !C("SLO").Exists &&
                    Held("CZE",963) && !Allies(a,ger) && (Settled("vienna") || !C("HUN").Active || !Contact(a,C("HUN"))),
                    "需要边境重划、斯洛伐克地方机构和仍在施压的德国",963,
                    $"中央政府稳定度 {a.Stability:0}。",land);
            }
            case "carpathia":
            {
                var land=RetainedByCzechs(p=>p.Hub==967);
                return Test(Signed("bratislava") && MayFight(a,b) && land.Length>0 && Contact(a,b) &&
                    !land.Any(i=>Connected(cze.Capital,i)) && !a.AtWar,
                    "需要斯洛伐克分离后失去陆路联系的山地飞地",land.FirstOrDefault(967),
                    "现有中央铁路无法抵达该区。",land);
            }
            case "prague":
                return Test(earlier && ThreatensDanube() && MayFight(a,b) && !a.AtWar && !b.AtWar &&
                    Contact(a,b) && Held("CZE",959) && b.Overlord=="" && (Signed("bratislava") ||
                    Declined("bratislava") && b.Stability<35) && !OnTable("carpathia"),
                    "需要德军逼近布拉格、捷方已失去工事且中央出现分裂",959,
                    $"捷方稳定度 {b.Stability:0}，仍有 {b.Divisions} 个师。");
            case "green":
            {
                var (count,need)=OnApproach(ger,cze);
                return Test((Declined("sudeten") || Declined("prague")) && MayFight(ger,cze) &&
                    ThreatensDanube() && Contact(ger,cze) && count>=need && Means(ger,need),
                    "需要交涉遭拒和能突破边境的现地部队",959,
                    $"靠近出发地的可战师 {count}/{need}，有 {DefensePartners(ger,cze).Count()} 个潜在干预方。");
            }
            case "memel":
                return Test(ThreatensDanube() && MayFight(ger,b) && !ger.AtWar && b.Bloc=="" &&
                    b.Overlord=="" && (Held("GER",959) || ger.Captures>=2 && S.Tension>55) &&
                    Border(ger,b).Any(e=>Klaipeda.Contains(e.To) && Map[e.From].Tag=="GER") &&
                    ger.Readiness>=.58 && ger.Ships>5,"需要东普鲁士出发地和中欧扩张后的施压能力",1110,
                    "港口控制权将影响波罗的海沿岸的运输。",Klaipeda);
            case "danzig":
                return Test(ThreatensDanube() && MayFight(ger,b) && !ger.AtWar && Contact(ger,b) &&
                    (GermanPressure("POL",.39) || OnTable("danzig")) && ger.Readiness>=.66 &&
                    (!cze.Active || !earlier || Settled("prague") || Settled("green") || Declined("bratislava")),
                    "需要德国扩张至中欧、波兰仍掌握但泽且双方存在走廊危机",935,
                    "走廊主权与一般军事通行权并不包含在条款中。",[935]);
            default:throw new InvalidOperationException(t.Key);
        }
    }
}
