using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    private ChoiceReview EasternTerms(string key,Country side)
    {
        bool pact=key=="eastpact";
        int cost=pact?ProtocolCost:DemarcationCost;
        var poland=C("POL");
        var peer=C(side.Tag=="GER"?"SOV":"GER");
        int others=side.Rivals.Count(t=>t!="POL" && Border(side,C(t)).Any(e=>Connected(side.Capital,e.From)));
        var reserve=StrategicReserve(side);
        string invalid=S.Eastern is not {} state || !CurrentQuestion(key,state)?"会谈已经结束":
            pact?!ProtocolPossible()?"现行条约、危机状态或边境通道已改变":"":
            !ProtocolLive() || !JointOccupation() || !MeetingFront()?"双方已无可协商的接触线":"";
        if(invalid=="" && side.Power<cost)invalid=$"缺少政治点，需要 {cost} 点";
        bool secure=side.Stability>=32 && side.VictoryLoss<.09 && side.Fatigue<46 && side.Supply>=.50;
        bool favourable;
        Dilemma question;
        string evidence;
        if(pact)
        {
            bool existing=Agreement("GER","SOV","pact");
            string treaty=existing?"沿用现有互不侵犯条约的剩余期限":"双方在未来 540 天内互不侵犯";
            question=new($"与{peer.Name}划定势力范围？",
                $"{treaty}。秘密议定书以纳雷夫河、维斯瓦河和桑河为暂定线。"+
                "波兰没有参加谈判。签约不改变领土，也没有共同宣战义务。",
                $"签署协议 · 双方各支出 {cost} 政治点","拒签 · 放弃这轮磋商","b");
            int pledges=DefensePartners(C("GER"),poland).Count(x=>x.Def.GreatPower);
            double relative=EstimatedPower(side,peer)/Math.Max(1,Potential(side));
            bool danger=side.Tag=="GER"?pledges+others>0 || relative>=.58:
                PolishCampaign() || peer.Captures>0 || S.Tension>=32;
            favourable=secure && side.Opinion("POL")<36 && danger &&
                (others<2 || side.Tag=="GER") && reserve.ready>=Math.Max(6,side.Divisions*.35);
            evidence=$"波兰有 {pledges} 个大国防务承诺。我方另有 {others} 条本土战线，可战 {reserve.ready} 师。"+
                (favourable?"限制另一方向的军事风险有利于保留兵力":"国内状况、对波关系或边境风险不支持签署协议");
        }
        else
        {
            var line=LineBalance(side);
            question=new("是否同意重新划定占领区？",
                $"拟把中段分界从维斯瓦河调整到布格河附近。按当前控制线，我方拟撤出 {line.Give} 格，"+
                $"可接防 {line.Receive} 格。双方只调动自动待命部队逐地换防，仍在交战或有驻军的地点暂缓交接。",
                $"批准换防 · 双方各支出 {cost} 政治点","拒绝让步 · 保持实控线","b");
            // Giving up a salient frees forces for another theatre. The
            // value of disengagement rises when the other front is active.
            double threat=EstimatedPower(side,peer)/Math.Max(1,Potential(side));
            double benefit=line.ValueIn-line.ValueOut+Math.Min(1.6,threat)*18+others*29+10;
            favourable=side.Stability>=22 && side.VictoryLoss<.29 && benefit>=0;
            evidence=$"可接防 {line.HubsIn} 处枢纽，拟交出 {line.HubsOut} 处。其他本土战线 {others} 条。"+
                (favourable?"约定撤军有助于减少摩擦和释放守备兵力":"让出枢纽与交通线的代价过高");
        }
        return new(question,invalid=="" && favourable?"a":"b",invalid==""?evidence:invalid,invalid);
    }

    private ChoiceReview InterventionReview()
    {
        var east=C("SOV");var poland=C("POL");var west=C("GER");
        int capital=poland.OriginalCapital;
        int lost=0,hubs=0,area=0;
        bool threatened=false;
        foreach(int at in Origins[poland.Tag])
        {
            if(R(at).Owner!=poland.Tag)continue;
            area++;
            if(Controller(at)!=west)continue;
            lost++;if(Map[at].IsHub)hubs++;
            if(Distance(at,capital)<155)threatened=true;
        }
        bool pressure=Controller(capital)==west || lost>=area*.17 ||
            threatened && hubs>=2 && lost>=area*.072;
        var study=StudyCampaign(east,poland);
        var reserve=StrategicReserve(east);
        int minimum=Math.Max(5,(int)Math.Ceiling(study.Needed*.68));
        var partners=DefensePartners(east,poland)
            .Where(x=>Allies(x,poland) || CoveredThreat(x,east,poland) || Contact(x,east)).ToArray();
        double response=partners.Sum(x=>EstimatedPower(east,x)*(Contact(x,east)?.77:.34));
        double resistance=EstimatedPower(east,poland)+response;
        string invalid=S.Eastern is not {Stage:EasternStage.Standstill} || !ProtocolLive() ||
            !PolishCampaign()?"没有生效的议定书或西线入侵已经结束":
            !MayFight(east,poland) || east.Guarantees.Contains("POL") || !PolishApproach(east,poland)?"条约或接壤条件已变化":
            !pressure?"德军的实际推进尚不足以威胁波兰的主要防线":
            east.Power<InterventionCost?$"政治点不足 {InterventionCost}":
            study.Staging==0 || study.Ready<minimum?"边境部队尚未完成集结":
            study.Delivery<.48 || study.Roads<.64 || study.ReserveDays<19?"军需、道路或燃料不足以支持推进":"";
        // The player's hold orders can be changed by the player. A staff
        // decision cannot count such orders as disposable attack formations.
        int automatic=0;
        if(AI(east))foreach(var unit in east.Armies)
        {
            if(!AvailableToAdvance(east,unit))continue;
            if(Border(east,poland).Any(e=>Distance(unit.At,e.From)<=215))automatic+=unit.Divisions;
        }
        if(invalid=="" && AI(east) && automatic<minimum)invalid="能够接令的边境部队尚未完成集结";
        bool viable=east.VictoryLoss<.05 && east.Stability>=33 && east.Support>=34 && east.Fatigue<34 &&
            east.Readiness>=.48 && east.Supply>=.62 && east.Opinion("POL")<35 &&
            HomeFronts(east)==0 && reserve.free>=minimum &&
            Potential(east)*.71>resistance && reserve.strained<Math.Max(4,reserve.ready*.12);
        string evidence=$"德军已占波兰 {lost}/{area} 格、{hubs} 处枢纽。边境可战 {study.Ready}/{minimum} 师，"+
            $"到货 {study.Delivery:P0}，可能面临 {partners.Length} 个增援国。";
        var dilemma=new Dilemma("是否从东面入侵波兰？",evidence+
            "进攻意味着向仍在抵抗的波兰开战。波兰的防务伙伴可以参战，边界需另行协商。",
            $"下令进攻 · 支出 {InterventionCost} 政治点","保持中立 · 不开启东部战线","b");
        return new(dilemma,invalid=="" && viable?"a":"b",invalid!=""?invalid+"。"+evidence:
            evidence+(viable?"现有预备队足以承担第二条战线":"敌方增援或现有战事可能压垮预备队"),invalid);
    }
}
