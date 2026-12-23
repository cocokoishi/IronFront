using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    private (bool Yes,string Why) CentralPosition(Negotiation t)
    {
        var a=C(t.From);var b=C(t.To);var ger=C("GER");var cze=C("CZE");
        int allied=new[]{"ENG","FRA"}.Count(CzechBacker);
        double relative=Potential(ger)/Math.Max(1,EstimatedPower(ger,cze));
        double pressure=t.Internal?0:SecurityBalance(b,a);
        (bool,string) Weigh(bool yes,string accept,string reject)=>(yes,yes?accept:reject);
        switch(t.Key)
        {
            case "whitehall":case "quai":
                bool deterrence=RulingParty(a)==0 && a.Stability>=35 && !a.AtWar &&
                    (a.Support>=68 && a.Readiness>=.64 || a.Opinion("CZE")>=47 && a.Readiness>=.60 ||
                        a.Tag=="FRA" && CzechBacker("ENG") && a.Support>=39);
                return Weigh(!deterrence,"民意、军备和外援不足以支撑一场大陆战争","武力威慑有外援和民众支持");
            case "sudeten":
                double risk=SecurityBalance(cze,ger);
                return Weigh(allied==0 && risk>1.08 && !cze.Hostile("GER") && cze.Stability<90 &&
                    (cze.Support<75 || risk>2.8),"缺乏外部保障，保留腹地与军队比立即开战更有利",
                    "防线及防务承诺仍可阻止进攻，交出工事将失去纵深");
            case "zaolzie":case "vienna":
                return Weigh(allied==0 && (b.Stability<55 || pressure>.82 || relative>=1.45),
                    "两面受压且失去部分防线，权衡后放弃边界据点","现有盟友和守军足以拒绝要求");
            case "bratislava":
                return Weigh(allied==0 && a.Stability<60 && (Signed("vienna") || relative>2.1),
                    "中央失去边防与议会支持，无法维持统一指挥","仍有军队和外援能够维持联邦");
            case "carpathia":
                return Weigh(allied==0 && b.Supply>.2 && a.Divisions>1,
                    "铁路已断，驻军难以得到补给","仍可争取盟国协防");
            case "prague":
                return Weigh(allied==0 && relative>1.18 && (b.Stability<45 || b.Divisions<9 || Signed("bratislava") && b.Stability<54 && Lands(b.Tag).Count<Origins[b.Tag].Length*.6) && b.Support<90,
                    "外部支援落空，军队已失去外围工事和后方基地","本土抵抗仍有足够兵力或明确外援");
            case "green":
                return Weigh(relative>1.5+allied*.95 && ger.Fatigue<26 && !ger.AtWar &&
                    (allied==0 || ger.Support>=76 && ger.Readiness>=.85),
                    "德方判断局部优势足以突破现有工事","西线干预或工事正面的代价过高");
            case "memel":
                return Weigh(pressure>2.1 && !DefensePartners(ger,b).Any(p=>p.Def.GreatPower && Contact(p,ger)),
                    "军力悬殊且港口暴露，保住本土优先","港区仍可依托邻国保障和防御部队");
            case "danzig":
                bool support=DefensePartners(a,b).Any(p=>p.Def.GreatPower && (Allies(p,b) || CoveredThreat(p,a,b)));
                return Weigh(!support && (pressure>3.5 && b.Support<32 || b.VictoryLoss>.25 || b.Stability<20),
                    "外援无望，接受有限割让以换取停战保证","交出港口会损害海上联系和国家主权，政府准备抵抗");
            default:throw new InvalidOperationException(t.Key);
        }
    }

    private void SeparateSlovakia(DiplomaticNote n)
    {
        var cze=C("CZE");var slo=C("SLO");
        var units=cze.Armies.Where(u=>!u.Afloat && !u.Withdrawing(D) && n.Parcels.Contains(u.At)).ToArray();
        foreach(var u in units)
        {
            ResetOrder(u);cze.Armies.Remove(u);cze.Mobilized=Math.Max(0,cze.Mobilized-u.Men);
            PlaceUnderCommand(slo,u);slo.Armies.Add(u);slo.Mobilized+=u.Men;
        }
        Constitute(slo,cze,cze,963,n.Parcels,.26,false,"GER");
        cze.Stability=Limit(cze.Stability-10,5,100);
        slo.Trust["GER"]=52;slo.Autonomy=44;
        Assure("GER","SLO");RetireOrders();
        Report("bratislava","SLO","CZE",963,amount:n.Parcels.Length.ToString());
    }

    private void CentralSettlement(Negotiation t,DiplomaticNote n)
    {
        var a=C(t.From);var b=C(t.To);
        switch(t.Key)
        {
            case "whitehall":case "quai":
                Report("munich",a.Tag,"CZE",959);break;
            case "sudeten":
                Cede(a,b,n.Parcels,15,t.Key);
                b.Readiness=Limit(b.Readiness-.09);b.Unity=Limit(b.Unity-.08);
                a.Cooldown["CZE"]=D+315;
                break;
            case "zaolzie":Cede(a,b,n.Parcels,3,t.Key);break;
            case "vienna":Cede(a,b,n.Parcels,6,t.Key);a.Trust["GER"]=Math.Max(28,a.Opinion("GER"));break;
            case "bratislava":SeparateSlovakia(n);break;
            case "carpathia":Cede(a,b,n.Parcels,4,t.Key);break;
            case "prague":
                Annex(a,b,"occupation");
                if(Player==b)Switch("");
                Report("prague",a.Tag,b.Tag,959,"原捷克斯洛伐克的主权记录仍然保留。");
                DisputePaid(a,b);break;
            case "green":OpenWar(a,C("CZE"),"苏台德危机与布拉格交涉破裂",true);break;
            case "memel":Cede(a,b,n.Parcels,6,t.Key);break;
            case "danzig":
                Cede(a,b,n.Parcels,8,t.Key);
                S.Agreements.Add(new Relation{Kind="pact",A=a.Tag,B=b.Tag,Start=D,Until=D+540});
                a.Cooldown[b.Tag]=D+540;break;
        }
    }

    private bool CentralRefusal(Negotiation t)
    {
        switch(t.Key)
        {
            case "whitehall":case "quai":
                var c=C(t.From);
                Assure(c.Tag,"CZE");
                c.Decisions.Add("guarantee/CZE/GER");
                Report("standfirm",t.From,"CZE",959);return true;
            case "bratislava":
                C("CZE").Stability=Limit(C("CZE").Stability-9,5,100);break;
            case "sudeten":case "prague":
                DisputePaid(C("GER"),C("CZE"),250);break;
            case "danzig":
                C("GER").Trust["POL"]=-65;
                break;
        }
        return false;
    }
}
