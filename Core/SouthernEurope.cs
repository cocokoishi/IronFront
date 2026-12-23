using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // Border districts are an approximation at the atlas' cell resolution.
    // Never claim a third country's territory or silently move an active front.
    private static readonly Dictionary<string,int[]> BorderDistricts=new()
    {
        ["bessarabia"]=Origins["ROM"].Where(i=>
        {
            var p=Map[i];double x=p.Longitude,y=p.Latitude;
            if(p.Hub is 980 or 982 && p.IsHub)return false;
            return p.Hub==977 || p.Hub==979 && y>=47.94 ||
                y>=45.2 && x>=Math.Clamp(28.17-(y-45.4)*.46,26.84,28.22) && p.Hub is 980 or 982 or 979;
        }).ToArray(),
        ["transylvania"]=Origins["ROM"].Where(i=>
        {
            var p=Map[i];double x=p.Longitude,y=p.Latitude;
            return p.Hub==976 && y>=46.6+Math.Max(0,x-23.8)*.14 ||
                p.Hub==984 && y>=46.04 && x<26.26 || p.Hub==979 && x<25.1 && y<47.94;
        }).ToArray(),
        ["dobruja"]=Origins["ROM"].Where(i=>Map[i].Longitude>27 && Map[i].Latitude<44.08).ToArray()
    };

    private bool ThreatensDanube()
    {
        var ger=C("GER");
        return ger.Active && RulingParty(ger)==2 && ger.Overlord=="" && ger.VictoryLoss<.18 &&
            (Held("GER","维也纳") || Contact(ger,C("HUN")) || Held("GER","布拉格"));
    }
    private bool WesternCrisis()
    {
        var f=C("FRA");
        return C("GER").Active && (Held("GER","巴黎") || !f.Active && f.Defeated ||
            f.Hostile("GER") && (f.VictoryLoss>=.15 || f.CapitalLostDay>=0 ||
                Held("GER","布鲁塞尔") && C("GER").Readiness>=.74));
    }
    private bool ItalianReach()=>C("ITA").Active && RulingParty(C("ITA"))==2 &&
        C("ITA").Overlord=="" && C("ITA").VictoryLoss<.13 && C("ITA").Stability>=26;
    private bool AlbanianFoothold()=>Held("ITA",1006) ||
        C("ALB").Active && LaunchRight(C("ITA"),C("ALB"),C("GRE")) && Held("ALB",1006);
    private bool GreekFront()
    {
        var g=C("GER");var h=C("GRE");
        if(!ThreatensDanube() || !h.Active || Allies(g,h))return false;
        return h.Hostile("ITA") && (Allies(g,C("ITA")) || HasStation(C("ENG"),h) && g.Hostile("ENG")) ||
            g.Hostile("ENG") && (Allies(h,C("ENG")) || HasStation(C("ENG"),h));
    }
    private bool BalkanPressure()=>ThreatensDanube() && (WesternCrisis() ||
        C("GER").AtWar && Held("GER","华沙") && C("GER").Divisions>=65 &&
        (C("FRA").VictoryLoss>.07 || !C("FRA").Active || !C("FRA").Hostile("GER")));
    private bool AxisTalks(Country a,Country b)=>ThreatensDanube() && a.Bloc=="轴心" && !Allies(a,b) && Compatible(a,b);

    private bool Means(Country c,int ready,int ships=0)
    {
        if(!c.Active || c.VictoryLoss>.18 || c.Fatigue>=62 || c.Stability<21 || c.Supply<.42 ||
            c.Readiness<.47 || c.Ships<ships || ships>0 && (c.Convoys-MilitaryConvoys(c)<2 || c.SeaAccess<.2))return false;
        return StrategicReserve(c).ready>=ready;
    }

    private (int count,int needed) OnApproach(Country c,Country enemy)
    {
        var edges=ContactLine(c,enemy);
        int needed=Math.Clamp((int)Math.Ceiling(StaffEstimate(c,enemy).Divisions.Estimate*.37),2,15);
        if(edges.Count==0)return (0,needed);
        int count=0;
        var staging=LandApproaches(c,edges,195);
        foreach(var u in c.Armies)
        {
            if(u.Afloat || u.Withdrawing(D) || u.Org<.36 || u.Strength<.48 || u.Supply<.35 ||
                u.RestUntil>D || InAction(u.Id) || !staging.Contains(u.At))continue;
            count+=u.Divisions;
        }
        return (count,needed);
    }

    private bool SouthAlarm()=>GreekFront() && !C("GER").Hostile("SOV") &&
        (Signed("regency") || Declined("belgrade"));
    private bool SouthernAccess()=>Signed("sofia") && HasStation(C("GER"),C("BUL")) ||
        Contact(C("GER"),C("GRE")) || LaunchRight(C("GER"),C("ITA"),C("GRE")) &&
        C("ITA").Hostile("GRE") && Contact(C("ITA"),C("GRE"));
    private bool LostDistrict(Country owner,string to)=>Origins[owner.Tag].Any(i=>R(i).Control==to);
    private bool EastFront(Country c)
    {
        var east=C("SOV");var germany=C("GER");
        return Allies(c,germany) && east.Active && germany.Hostile(east.Tag) && MayFight(c,east) &&
            germany.VictoryLoss<.18 && (Contact(c,east) || Border(germany,east).Any(e=>Distance(e.From,c.Capital)<700));
    }
    private NegotiatingPosition Situation(Negotiation t)
    {
        var a=C(t.From);var b=C(t.To);
        var ger=C("GER");var ita=C("ITA");var rom=C("ROM");var sov=C("SOV");var gre=C("GRE");
        int at=b.Capital>0?b.Capital:a.Capital;
        NegotiatingPosition When(bool valid,string refusal,string context,int place=0,int[]? land=null)=>
            new(valid?"":refusal,context,place>0?place:at,land??[]);
        NegotiatingPosition Attack(Country enemy,bool motive,string why)
        {
            if(!motive || !MayFight(a,enemy))return When(false,why,"",enemy.Capital);
            var (count,needed)=OnApproach(a,enemy);
            string evidence=$"靠近进攻出发地的可用兵力 {count}/{needed} 师，国内补给 {a.Supply:P0}。";
            return When(count>=needed && Means(a,needed),"无法形成有效突击。"+evidence,evidence,enemy.Capital) with{AwaitMuster=true};
        }
        if(!t.Internal && t.Key!="armistice" && a.Hostile(t.To))return When(false,"双方已经交战，原有外交条款无法执行","");
        if(CentralIssue(t.Key))return CentralTerms(t);
        if(BalticIssue(t.Key))return BalticTerms(t);
        if(NordicIssue(t.Key))return NordicTerms(t);
        if(AdriaticIssue(t.Key))return AdriaticTerms(t);
        if(NileIssue(t.Key))return NileTerms(t);
        if(IndochinaIssue(t.Key))return IndochinaTerms(t);
        if(SinoJapaneseIssue(t.Key))return SinoJapaneseTerms(t);
        switch(t.Key)
        {
            case "armistice":case "levies":case "anton":return WesternTerms(t);
            case "tirana":
                return When(ItalianReach() && b.Overlord=="" && b.Bloc=="" && MayFight(a,b) &&
                    (ThreatensDanube() && (Held("GER","布拉格") || Signed("bratislava") || ger.AtWar && ger.Captures>1) || a.Captures>0 && S.Tension>=48 && ger.Captures>=2) && Means(a,9,8) &&
                    Held("ALB",1006) && Origins["ALB"].Any(i=>Held("ALB",i) && R(i).Port>0),
                    "需要受威胁的亚得里亚海、可用舰队和独立的阿尔巴尼亚",
                    $"意大利拥有 {a.Ships:0} 艘军舰，阿尔巴尼亚可用 {b.Divisions} 师。",1006);
            case "adriatic":
                return When(Declined("tirana") && ItalianReach() && MayFight(a,C("ALB")) &&
                    Means(a,8,8) && Held("ALB",1006) && Origins["ALB"].Any(i=>Held("ALB",i) && R(i).Port>0),
                    "需要尚未解决的通牒、可达港口及海运部队",$"可调运输船 {Math.Max(0,a.Convoys-MilitaryConvoys(a)):0} 艘。",1006);
            case "steel":
                return When(AxisTalks(a,b) && ItalianReach() && a.Captures>=1 &&
                    S.Tension>=38 && (a.Captures>=2 || Settled("tirana") || a.AtWar),
                    "需要中欧扩张、国际紧张和相容的两届政府",
                    $"德国已取得 {a.Captures} 次扩张成果，国际紧张度 {S.Tension:0}。");
            case "intervention":
                return When(ItalianReach() && ger.Active && Allies(a,ger) && WesternCrisis() &&
                    new[]{"ENG","FRA"}.Any(tag=>ger.Hostile(tag) && MayFight(a,C(tag))) && Means(a,11,5),
                    "需要德意同盟、西线危机和可用海陆军",$"国内补给 {a.Supply:P0}，战争疲劳 {a.Fatigue:0}。",Find("罗马"));
            case "bessarabia":case "transylvania":case "dobruja":
            {
                var land=BorderDistricts[t.Key];
                bool intact=land.All(i=>R(i).Owner==b.Tag && Controller(i)==b && !Pinned(i));
                bool motive=t.Key switch
                {
                    "bessarabia"=>sov.Overlord=="" && RulingParty(sov)==1 && !sov.Hostile("GER") && Contact(a,b) &&
                        (WesternCrisis() || !ger.Active && S.Tension>=65) &&
                        (Agreement("SOV","GER","pact") || Held("SOV","利沃夫") || ger.Hostile("FRA")) && Means(a,35),
                    "transylvania"=>BalkanPressure() && !ger.Hostile(a.Tag) && !ger.Hostile(b.Tag) &&
                        Contact(a,rom) && (Signed("bessarabia") || Allies(a,ger) || ger.Guarantees.Contains(a.Tag) || Held("GER","布拉格")),
                    _=>BalkanPressure() && Contact(a,b) && (Signed("bessarabia") || Settled("transylvania"))
                };
                string motiveText=t.Key=="bessarabia"?"苏方西南边境尚未出现足够的外交与军事优势":"罗马尼亚未受孤立或尚无强国施压";
                return When(intact && MayFight(a,b) && b.Overlord=="" && motive,
                    !intact?"争议区已换手或正在交战":motiveText,
                    $"罗马尼亚稳定度 {b.Stability:0}，本土可用 {b.Divisions} 师。",land[0],land);
            }
            case "mission":
                return When(BalkanPressure() && Compatible(a,b) && Held("ROM",975) && !HasStation(b,a) &&
                    (LostDistrict(a,"SOV") || LostDistrict(a,"HUN") || a.Hostile("SOV")),
                    "罗马尼亚尚未失地、油田已失守或大国无法保障",
                    $"普洛耶什蒂当前日产石油 {Accessible(975).Oil:0.0}，罗方稳定度 {a.Stability:0}。",975);
            case "budapest":
                return When(BalkanPressure() && AxisTalks(a,b) && Contact(a,b) &&
                    (Settled("transylvania") || Signed("mission") || Held("HUN","科希策")),
                    "需要已解决的边界问题或邻国军事合作，以及德国的陆上通道",
                    $"德国与匈牙利有 {Border(a,b).Count()} 处接壤通道。");
            case "bucharest":
                return When(BalkanPressure() && AxisTalks(a,b) && Signed("mission") && HasStation(a,b) &&
                    Held("ROM",975),"需有仍在履行的军事代表团协定和本国油田",
                    $"罗马尼亚仍控制普洛耶什蒂，德国每日消耗燃料 {a.Consumption:0.0}。",975);
            case "athens":
                return When(ItalianReach() && AlbanianFoothold() && MayFight(a,b) && !HasStation(a,b) &&
                    b.Overlord=="" && Means(a,12) && (BalkanPressure() || a.Hostile("ENG") ||
                    a.Captures>=2 && S.Tension>=65 && !Allies(ger,ita) && !DefensePartners(a,b).Any(c=>c.Def.GreatPower)),"需要阿尔巴尼亚的实际基地、扩大战事的动机与可用部队",
                    $"阿尔巴尼亚方向有 {ContactLine(a,b).Count} 条越境通路。");
            case "epirus":
                return Attack(gre,ItalianReach() && AlbanianFoothold() && Declined("athens"),
                    "需有希腊拒绝进驻的决定和仍然可用的阿尔巴尼亚基地");
            case "aegean":
                return When(b.Hostile("ITA") && a.Hostile("ITA") && a.Ships>=12 && a.Convoys>=4 &&
                    b.Bloc is "" or "同盟" && b.Overlord=="" && !HasStation(a,b) && Held("GRE",998),
                    "需要共同抵抗意大利、可用英国舰队和希腊接收港","英国已同意为增援开放海运。",998);
            case "sofia":
                return When(AxisTalks(a,b) && GreekFront() && (Allies(a,rom) || HasStation(a,rom)) &&
                    Contact(b,rom) && Contact(b,gre) && !Agreement("BUL","GRE","pact"),
                    "需要可穿过罗马尼亚的通路和现实的希腊战场威胁",
                    $"保加利亚与希腊有 {Border(b,gre).Count()} 处边境通道。",985);
            case "belgrade":
                return When(ThreatensDanube() && GreekFront() && Compatible(a,b) && MayFight(a,b) &&
                    Contact(a,b) && (SouthernAccess() || Declined("sofia")) && b.Bloc=="",
                    "需要现实的希腊危机、相接的边境以及南翼借道交涉结果",
                    $"南斯拉夫稳定度 {b.Stability:0}，支持动员 {b.Support:0}。",989);
            case "regency":
                return When(Signed("belgrade") && Agreement("GER","YUG","pact") && ger.Active &&
                    a.Bloc=="" && a.Overlord=="" && Held("YUG",989),
                    "没有仍然有效的附保留协定，或政府已失去行动能力",
                    $"内阁稳定度 {a.Stability:0}，军方可动员 {a.Divisions} 师。",989);
            case "danube":return Attack(C("YUG"),SouthAlarm(),"没有南翼危机，或南斯拉夫仍在履约");
            case "marita":return Attack(gre,GreekFront() && SouthernAccess() &&
                (!C("YUG").Active || a.Hostile("YUG") || Settled("regency") || !Contact(ger,C("YUG")) ||
                    Allies(ger,C("YUG")) || !MayFight(ger,C("YUG")) && !OnTable("regency") && !Signed("belgrade")),
                "需要真实的希腊战争威胁、南方出发地和可判断的侧翼安全");
            case "romrecall":
                return When(EastFront(a) && LostDistrict(a,"SOV") && Means(a,5),
                    "需要实际失地和能协同作战的东线盟军","苏军仍占有罗马尼亚战前领土。",975);
            case "hunentry":
                return When(EastFront(a) && Means(a,4) && (C("ROM").Hostile("SOV") || Contact(a,sov)),
                    "需要东线同盟、可用军队和边境威胁","邻国部队已接近东线。");
            case "sovpressure":
                return Attack(rom,Declined("bessarabia") && !sov.Hostile("GER") && !Allies(ger,rom),
                    "边界要求未遭拒绝或爆发大国战争的风险过高");
            case "zagreb":
                return When(!C("YUG").Active && C("YUG").Occupied && Held("GER",990) &&
                    R(990).Owner=="YUG" && ThreatensDanube() && !C("CRO").Exists,
                    "南斯拉夫仍在抵抗，或萨格勒布并非德军占领区","萨格勒布及其周边的驻军急需新的行政安排。",990);
            case "thrace":
            {
                var tiles=Origins["GRE"].Where(i=>ThracianDistrict(Map[i]) && Controller(i)==ger && R(i).Owner=="GRE" && !Pinned(i)).ToArray();
                return When(Signed("sofia") && Allies(a,ger) && MainlandOccupied() && tiles.Length>0,
                    "需要由德军控制的希腊占领区及有效的借道协定","当地将继续保留原主权与抵抗力量。",tiles.FirstOrDefault(),tiles);
            }
            default:throw new ArgumentException("未定义交涉条件 "+t.Key);
        }
    }
}
