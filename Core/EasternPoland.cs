using static IronFront.Core.Catalog;

namespace IronFront.Core;

public enum EasternStage { Proposal, Standstill, Intervention, Demarcation, Refused, Closed }

// The initial protocol grants no land, military access or joint command.
// Actual orders and marches remain in each country's ordinary army list.
public sealed class EasternNegotiations
{
    public EasternStage Stage;
    public int Proposed, Signed=-1, Entered=-1, Agreed=-1, Handovers;
    public string Note="";
}

public sealed partial class Simulation
{
    private const int ProtocolCost=38, InterventionCost=32, DemarcationCost=16;
    private static bool IsEasternIncident(string key)=>key is "eastpact" or "eastentry" or "eastline";

    private bool PolishCampaign()=>Conflict("GER","POL") is {A:"GER",Type:"land"};
    private bool JointOccupation()
    {
        var poland=C("POL");
        return poland.Active?PolishCampaign() && Conflict("SOV","POL") is {A:"SOV",Type:"land"}:
            poland.Occupied && poland.Defeated;
    }

    private bool PolishCrisis()
    {
        if(PolishCampaign())return true;
        var west=C("GER");var poland=C("POL");
        return MayFight(west,poland) && (west.Aim==poland.Tag && west.Pressure>=.80 ||
            S.Orders.Any(o=>o.Kind=="justify" && o.Side=="GER" && o.Target=="POL"));
    }

    private bool PolishApproach(Country side,Country poland)=>Border(side,poland).Any(e=>
        Map[e.To].Tag==poland.Tag && R(e.To).Owner==poland.Tag && Connected(side.Capital,e.From));

    private bool ProtocolPossible()
    {
        var west=C("GER");var east=C("SOV");var poland=C("POL");
        if(!west.Active || !east.Active || !poland.Active || west.Overlord!="" || east.Overlord!="" ||
            Allies(west,east) || west.Hostile(east.Tag) || !MayFight(east,poland) ||
            west.Guarantees.Contains(poland.Tag) || east.Guarantees.Contains(poland.Tag) ||
            Allies(west,poland) || !PolishCrisis())return false;
        return PolishApproach(west,poland) && PolishApproach(east,poland);
    }

    private bool ProtocolLive()=>C("GER").Active && C("SOV").Active && !C("GER").Hostile("SOV") &&
        S.Agreements.Any(r=>r.Matches("GER","SOV") && r.Kind=="pact" && (r.Until<0 || r.Until>D));

    private bool AwaitEasternReply(Country side,Country target)
    {
        if(side.Tag!="GER" || target.Tag!="POL" || S.Eastern?.Stage!=EasternStage.Proposal ||
            !S.Choices.Any(q=>q.Key=="eastpact"))return false;
        side.PlanReason="等待互不侵犯谈判答复，避免仓促陷入两线作战";
        return true;
    }

    private bool EasternPriority(Country side)
    {
        if(side.Tag!="SOV" || S.Eastern is not {Stage:EasternStage.Standstill} state ||
            !ProtocolLive() || !PolishCrisis() || !MayFight(side,C("POL")) ||
            side.AtWar && (side.VictoryLoss>.03 || HomeFronts(side)>0))return false;
        // A limited concentration uses the same transport and supply
        // network as every other deployment. No units are spawned or moved here.
        side.Aim="POL";side.Pressure=PolishCampaign()?.56:.34;
        side.Plan="评估波兰东部战局";
        side.PlanReason=state.Note;
        return true;
    }

    private void ReviewEasternPoland()
    {
        if(S.Exercise!=null)return;
        var state=S.Eastern;
        if(state==null)
        {
            if(!S.GlobalAI || D%7!=0 || !ProtocolPossible())return;
            var proposer=C("GER");
            if(!AI(proposer) && proposer!=Player || !AI(C("SOV")) && C("SOV")!=Player)return;
            S.Eastern=state=new(){Proposed=D};
        }
        if(state.Stage is EasternStage.Refused or EasternStage.Closed)return;
        if(state.Stage==EasternStage.Proposal)
        {
            if(!ProtocolPossible()){CloseEastern(state,"争端条件已经改变");return;}
            ConsultEastern(state,"eastpact");
            return;
        }
        if(!ProtocolLive() || state.Stage==EasternStage.Demarcation && !JointOccupation())
        {
            if(state.Stage==EasternStage.Demarcation)Changeover(state,false);
            CloseEastern(state,ProtocolLive()?"双方不再共同占领波兰，停止换防":"互不侵犯承诺已失效");
            return;
        }
        if(state.Stage==EasternStage.Demarcation)
        {
            Changeover(state,true);
            return;
        }
        if(state.Stage==EasternStage.Standstill)
        {
            var east=C("SOV");var poland=C("POL");
            if(!poland.Active || (!east.Hostile("POL") && !MayFight(east,poland)))
            {
                CloseEastern(state,"波兰战局或现行条约已阻止介入");return;
            }
            if(!PolishCampaign())return;
            if(east.Hostile("POL"))
            {
                if(Conflict("SOV","POL")?.A!="SOV"){CloseEastern(state,"战事性质已经改变");return;}
                state.Stage=EasternStage.Intervention;state.Entered=D;
            }
            else
            {
                if((D-state.Signed)%3!=0 || S.Choices.Any(q=>q.Key=="eastentry"))return;
                var assessment=InterventionReview();
                state.Note=assessment.Reason;
                if(assessment.FirstAllowed)ConsultEastern(state,"eastentry",assessment);
                return;
            }
        }
        if(state.Stage==EasternStage.Intervention)
        {
            if(!JointOccupation())
            {
                CloseEastern(state,"已有交战方退出战争，分界会谈中止");return;
            }
            if((D-state.Entered)%3==0 && MeetingFront())ConsultEastern(state,"eastline");
        }
    }

    private void CloseEastern(EasternNegotiations state,string reason)
    {
        state.Stage=EasternStage.Closed;state.Note=reason;
        S.Choices.RemoveAll(q=>IsEasternIncident(q.Key));
    }

    private void ConsultEastern(EasternNegotiations state,string key,ChoiceReview? entry=null)
    {
        if(!S.GlobalAI || S.Choices.Any(q=>q.Key==key))return;
        Country[] parties=key=="eastentry"?[C("SOV")]:[C("GER"),C("SOV")];
        foreach(var side in parties)
        {
            if(side==Player)continue;
            if(!AI(side))return;
            var review=entry??EasternTerms(key,side);
            if(!review.FirstAllowed){state.Note=review.Reason;return;}
            if(review.Recommended=="a")continue;
            DeclineEastern(state,key,side,review.Reason);
            return;
        }
        if(Player is {} player && parties.Contains(player))
        {
            string other=key=="eastentry"?"POL":player.Tag=="GER"?"SOV":"GER";
            int at=key=="eastline"?Find("布列斯特"):C("POL").OriginalCapital;
            AddIncident(player,key,at,other);
            return;
        }
        AcceptEastern(state,key);
    }

    private ChoiceReview EasternReview(Incident item)
    {
        var assessment=item.Key=="eastentry"?InterventionReview():EasternTerms(item.Key,C(item.Tag));
        // A timeout on a player decision cannot authorize an attack or
        // surrender control of a district, even if automation is enabled.
        return item.Tag==S.Player && C(item.Tag).Auto?assessment with{Recommended="b"}:assessment;
    }

    private Result AnswerEastern(Incident q,bool first)
    {
        if(S.Eastern is not {} state || !CurrentQuestion(q.Key,state))return Result.No("会谈已结束");
        if(!first)return DeclineEastern(state,q.Key,C(q.Tag),"内阁拒绝了这项提案");
        var current=EasternReview(q);
        if(!current.FirstAllowed)return Result.No(current.FirstBlock);
        if(q.Key!="eastentry")
        {
            var peer=C(q.Other);
            if(!AI(peer) || peer==Player)return Result.No("另一方尚未授权");
            var response=EasternTerms(q.Key,peer);
            if(!response.FirstAllowed || response.Recommended!="a")
                return DeclineEastern(state,q.Key,peer,"对方重新评估了风险");
        }
        return AcceptEastern(state,q.Key);
    }

    private static bool CurrentQuestion(string key,EasternNegotiations state)=>key switch
    {
        "eastpact"=>state.Stage==EasternStage.Proposal,
        "eastentry"=>state.Stage==EasternStage.Standstill,
        "eastline"=>state.Stage==EasternStage.Intervention,
        _=>false
    };

    private Result DeclineEastern(EasternNegotiations state,string key,Country declining,string why)
    {
        state.Note=why;
        state.Stage=EasternStage.Refused;
        var other=key=="eastentry"?"POL":declining.Tag=="GER"?"SOV":"GER";
        if(key=="eastline")Report("borderheld",declining.Tag,other,Find("布列斯特"));
        else if(key=="eastpact")Report("talksbreak",declining.Tag,other);
        else Report("postponeeast",declining.Tag,other,C("POL").OriginalCapital);
        return Result.Yes(key=="eastline"?"双方保留实控阵地":key=="eastpact"?"不签订补充协定":"不介入波兰战争");
    }

    private Result AcceptEastern(EasternNegotiations state,string key)
    {
        var east=C("SOV");var west=C("GER");var poland=C("POL");
        if(key=="eastpact")
        {
            if(!Agreement("GER","SOV","pact"))
            {
                var pact=Pact(west,east,true);
                if(!pact.Ok)return pact;
            }
            west.Power-=ProtocolCost;east.Power-=ProtocolCost;
            state.Stage=EasternStage.Standstill;state.Signed=D;
            state.Note="互不侵犯承诺已经生效，等待确切战况与集结报告";
            Report("easttalks",west.Tag,east.Tag,east.Capital);
        }
        else if(key=="eastentry")
        {
            OpenWar(east,poland,"苏军从东面入侵波兰，争夺边境铁路与战略纵深",true);
            if(!east.Hostile(poland.Tag))return Result.No("对波兰的军事行动已无法执行");
            east.Power-=InterventionCost;
            state.Stage=EasternStage.Intervention;state.Entered=D;
            state.Note="东部战线已经开辟，等待实际接触";
            Report("eastentry",east.Tag,poland.Tag,poland.OriginalCapital);
        }
        else
        {
            east.Power-=DemarcationCost;west.Power-=DemarcationCost;
            state.Stage=EasternStage.Demarcation;state.Agreed=D;
            state.Note="双方同意调换阵地，按路程和驻军实况执行";
            Report("eastline",west.Tag,east.Tag,Find("布列斯特"));
        }
        return Result.Yes(state.Note);
    }
}
