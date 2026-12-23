using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    private const int Suez=1173,PortSaid=1174;
    private static bool NileIssue(string key)=>key=="sueztreaty";

    private NegotiatingPosition NileTerms(Negotiation t)
    {
        var britain=C("ENG");var egypt=C("EGY");
        if(!Compatible(britain,egypt) || !Held("EGY",egypt.Capital) || egypt.Bloc!="" ||
            HasStation(britain,egypt))return new("需要独立且愿意接洽的埃及政府，现有驻军权不能重复授予","",Suez,[]);
        if(!Held("EGY",Suez) || !Held("EGY",PortSaid) || Pinned(Suez) || Pinned(PortSaid))
            return new("开罗尚未控制运河两端","",Suez,[]);
        return new("","驻地限于塞得港和苏伊士两区。到岸的英军可阻止交战对手使用运河，不得从埃及出兵。埃及保持独立，参战另议。",Suez,[]);
    }

    private (bool Yes,string Why) NileInitiative(Negotiation t)
    {
        var britain=C("ENG");
        if(britain.Besieged!=0 || britain.VictoryLoss>.1 || britain.Fatigue>50 ||
            britain.SeaAccess<.34 || britain.Convoys-MilitaryConvoys(britain)<2 ||
            britain.Divisions<6 || britain.Opinion("EGY")<-30)
            return (false,"本土防务、远洋运力或双边关系不足以维持驻军");
        if(!Held("ENG",52) && !Held("ENG",50) && !Held("ENG",48))
            return (false,"缺少红海、巴勒斯坦或地中海的支援基地");
        return (true,"保护通往红海和印度洋的航路，避免物资绕行好望角");
    }

    private (bool Yes,string Why) NileChoice(Negotiation t)
    {
        var egypt=C("EGY");var britain=C("ENG");var west=Controller(475);
        bool threat=west!=egypt && !Allies(west,egypt) &&
            (west.AtWar || west.Def.Expansionist || west.Hostile("EGY"));
        if(egypt.Opinion("ENG")<-28 || egypt.Stability<26 || egypt.Besieged!=0 ||
            britain.VictoryLoss>.15 || britain.SeaAccess<.25 ||
            !threat && !britain.Guarantees.Contains("EGY") && egypt.Opinion("ENG")<30)
            return (false,"外援不可靠或不足以抵消驻军的政治代价");
        return (true,"保留政府、领土和军队的管辖权，接受运河区共同防务");
    }

    private void NileSettlement(Negotiation t,DiplomaticNote n)
    {
        BaseRight("ENG","EGY","",PortSaid,Suez);
        Assure("ENG","EGY");
        Report("sueztreaty",t.From,t.To,n.At);
    }

    // An assignment, an army aboard a transport, or a treaty without a
    // garrison cannot stop shipping. The local controller also has a veto.
    private Army? CanalGuard()
    {
        var britain=C("ENG");
        if(!britain.Active)return null;
        foreach(var u in britain.Armies)
        {
            if(u.At is not (Suez or PortSaid) || u.Afloat || u.Withdrawing(D) ||
                u.To!=0 || u.Strength<.25 || u.Org<.15 || u.Supply<.16)continue;
            if(Held("EGY",u.At) && Signed("sueztreaty") && HasStation(britain,C("EGY"),u.At))return u;
        }
        return null;
    }

    private bool CanalClosedTo(Country side)=>side.Hostile(R(PortSaid).Control) ||
        side.Hostile("ENG") && CanalGuard()!=null;

    private void ReviewNile()
    {
        if(D%7!=0 || !Signed("sueztreaty"))return;
        var britain=C("ENG");var egypt=C("EGY");
        if(!britain.Active || !HasStation(britain,egypt))return;
        if(CanalGuard() is {} guard)
        {
            if(S.Timers.TryAdd("suez/watch",D))Report("canalwatch","ENG","EGY",guard.At);
            if(AI(britain) && guard.Order=="auto" && guard.Duty=="mission" && guard.Post==guard.At)
                guard.Until=D+90;
            return;
        }
        if(!AI(britain) || britain.Armies.Any(a=>a.Post is Suez or PortSaid && a.Duty=="mission" ||
            a.Route.LastOrDefault() is Suez or PortSaid))return;
        foreach(int port in new[]{PortSaid,Suez})
        {
            if(!HasStation(britain,egypt,port) || Pinned(port) || R(port).Port<=0)continue;
            SendGarrison(britain,port);
            if(britain.Armies.Any(a=>a.Post==port && a.Duty=="mission"))break;
        }
    }
}
