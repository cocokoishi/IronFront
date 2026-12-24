using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    private static class BeipingDistrict
    {
        internal static readonly int Bridge=Find("卢沟桥"),City=Find("北平"),Quarters=Find("通县");
        internal const string Breach="wanping/movement",Cabinet="wanping/authorised",Cooling="wanping/closed";
    }

    private static bool SinoJapaneseIssue(string key)=>ChinaAidIssue(key) ||
        key is "wanping" or "northchina" or "huangpu" or "songhu" or "sichuan" or "riverseat";

    private bool AlongRailway(Country owner,Country observer,Army u,int radius)=>
        !InTransit(u) && !u.Withdrawing(D) && !InAction(u.Id) && u.Strength>.3 &&
        Distance(u.At,BeipingDistrict.Bridge)<=radius && Friendly(owner,u.At) &&
        (owner==observer || InSight(observer,owner,u.At));

    private bool WanpingContact()
    {
        var japan=C("JAP");var china=C("CHI");
        return MayFight(japan,china) && Held(china.Tag,BeipingDistrict.Bridge) &&
            Held(china.Tag,BeipingDistrict.City) && japan.Armies.Any(u=>AlongRailway(japan,china,u,90)) &&
            china.Armies.Any(u=>AlongRailway(china,japan,u,90));
    }

    // A guard can approach through an actual client district. It has no
    // right to enter Chinese-controlled territory before a declaration.
    private void SecureRailway(Country japan,Country china)
    {
        int at=BeipingDistrict.Quarters;
        var district=Controller(at);
        if(!AI(japan) || japan==Player || japan.AtWar || japan.Aim!=china.Tag || japan.Pressure<.54 ||
            district.Overlord!=japan.Tag || !Friendly(japan,at) || !Held(china.Tag,BeipingDistrict.City) ||
            !Held(china.Tag,BeipingDistrict.Bridge) || !Ready("wanping/guard",63) ||
            japan.Armies.Any(u=>!u.Afloat && (Distance(u.At,BeipingDistrict.Bridge)<=90 ||
                u.Route.LastOrDefault()==at)))return;
        foreach(var unit in japan.Armies.Where(u=>u.Theatre==china.Tag && u.Order=="auto" &&
            !u.Executing && !InTransit(u) && !u.Withdrawing(D) && !InAction(u.Id) && !Pinned(u.At) &&
            u.FieldPlan==0 && u.Host=="" && !Posted(u,D) && u.RestUntil<=D && u.Divisions>=3 &&
            !Mobile(u) && FreshColumn(u) && Distance(u.At,at)<370).OrderBy(u=>Distance(u.At,at)))
        {
            var route=Route(japan,unit.At,at,false,false);
            if(route.Count==0 || route.Any(i=>Pinned(i) || Controller(i)==china) || SupplyAt(japan,at)<.48)continue;
            var guard=Detach(japan,unit,1);
            guard.Route=route;
            PostUnit(japan,guard,china.Tag,at,"screen",154);
            S.Timers["wanping/guard"]=D;
            break;
        }
    }

    private bool WanpingBroken(DiplomaticNote note)=>S.Timers.GetValueOrDefault(BeipingDistrict.Breach,-1)>note.Closed;

    private NegotiatingPosition SinoJapaneseTerms(Negotiation terms)
    {
        if(ChinaAidIssue(terms.Key))return ChinaAidTerms(terms);
        if(terms.Key is "sichuan" or "riverseat")return GovernmentTerms(terms);
        if(terms.Key is "huangpu" or "songhu")return RiverTerms(terms);
        int site=BeipingDistrict.Bridge;
        var japan=C("JAP");var china=C("CHI");
        NegotiatingPosition Wait(string reason,bool assembling=false)=>new(reason,"",site,[],assembling);
        if(!MayFight(japan,china))return Wait("两国已交战或受现有条约约束");
        bool manual=japan==Player && !AI(japan);
        if(terms.Key=="wanping")
        {
            if(!manual && !OnTable(terms.Key) && (japan.Aim!=china.Tag || japan.Pressure<.7))
                return Wait("华北争端尚未引发前线交涉");
            if(!WanpingContact())return Wait("北平、卢沟桥及其附近没有形成可相互观察的驻军对峙");
            return new("","双方仍控制各自阵地。若停火后发现新的大规模部队调动，须另行审议是否动武。",site,[]);
        }
        var local=Note("wanping");
        if(local==null || local.Pending)return Wait("等待平津驻军交涉结果");
        if(local.State!=NoteStatus.Declined && !(local.State==NoteStatus.Signed && WanpingBroken(local)))
            return Wait("前线正在遵守停火，或此次交涉已撤回");
        if(S.Timers.GetValueOrDefault(BeipingDistrict.Cooling,-1)>=local.Closed)return Wait("本轮动员已经解除");
        if(!WanpingContact())return Wait("平津驻军已经脱离接触");
        if(!manual && Ready(BeipingDistrict.Cabinet,14))return Wait("内阁尚未收到可执行的军事方案",true);
        var campaign=StudyCampaign(japan,china);
        int required=campaign.Needed;
        if(!manual)
        {
            var goal=Interests.First(i=>i.Actor==japan.Tag && i.Target==china.Tag);
            var review=Evaluate(japan,goal);
            if(review.Value<38 || review.Forecast is not {SailingKm:0} outlook)
                return Wait("外交或经济条件已改变。"+review.Reason,true);
            required=Math.Min(required,outlook.Required);
        }
        // The general study scales to the size of the requesting army.
        // Dismissing most of it cannot eliminate the opposing frontier.
        required=Math.Max(required,OnApproach(japan,china).needed);
        string evidence=$"北方守军与战线要求至少投入 {required} 师。"+campaign.Summary;
        if(campaign.Staging==0 || Distance(campaign.Staging,site)>600 || campaign.Ready<required ||
            campaign.Delivery<.41 || campaign.ReserveDays<Math.Min(22,campaign.Horizon*.36) ||
            !Means(japan,required))return Wait("北方军队、燃料或补给不足。"+evidence,true);
        string reason=local.State==NoteStatus.Declined?"地方谈判破裂。":"停火后观察到新的调兵。";
        return new("",reason+evidence,site,[]);
    }

    private (bool Yes,string Why) SinoJapaneseInitiative(Negotiation t)
    {
        if(ChinaAidIssue(t.Key))return ChinaAidInitiative(t);
        if(t.Key is "sichuan" or "riverseat")return (true,"确保后方机关与战区交通能继续运作");
        if(t.Key is "huangpu" or "songhu")return (true,"提交内阁审核沿海行动");
        var side=C(t.From);
        return side.VictoryLoss<.16 && side.Stability>=21 && side.Fatigue<62
            ?(true,"请前线代表先行协商，限制交火范围"):(false,"本土与现有战区正承受压力");
    }

    private (bool Yes,string Why) SinoJapaneseChoice(Negotiation t)
    {
        if(ChinaAidIssue(t.Key))return ChinaAidChoice(t);
        if(t.Key is "sichuan" or "riverseat")return GovernmentChoice(t);
        if(t.Key is "huangpu" or "songhu")return RiverChoice(t);
        var japan=C("JAP");var china=C("CHI");
        if(t.Key=="wanping")
        {
            int seen=japan.Armies.Where(u=>AlongRailway(japan,china,u,320)).Sum(u=>u.Divisions);
            int own=china.Armies.Where(u=>AlongRailway(china,china,u,320)).Sum(u=>u.Divisions);
            bool deterrent=china.Support>72 && china.Readiness>.65 && own>seen*1.35 &&
                china.Stability>50 && (china.Bloc!="" || DefensePartners(japan,china).Any());
            return deterrent?(false,$"铁路沿线有 {own} 师，且有外援承诺，拒绝限制驻防"):
                (true,$"此前观察到日方 {seen} 师。争取停火，同时维持现有防区");
        }
        var position=SinoJapaneseTerms(t);
        if(position.Block!="")return (false,position.Block);
        if(japan.AtWar && japan.VictoryLoss>.04 || japan.Fatigue>45 ||
            japan.Stability<33 || japan.Support<49 || japan.Supply<.57 || japan.Opinion(china.Tag)>-25)
            return (false,"后援或国内支持不足，停止扩大冲突");
        return (true,"军事准备已经完成，内阁仍把华北铁路列为行动目标。"+position.Evidence);
    }

    private void HaltNorthernCampaign(DiplomaticNote n,string why)
    {
        if(S.Timers.GetValueOrDefault(BeipingDistrict.Cooling,-1)>=n.Closed)return;
        var japan=C("JAP");var china=C("CHI");
        S.Timers[BeipingDistrict.Cooling]=D;
        S.Timers.Remove(BeipingDistrict.Cabinet);
        DisputePaid(japan,china,180);
        Report("wanrest",japan.Tag,china.Tag,n.At,why);
    }

    private void SinoJapaneseAction(Negotiation t,DiplomaticNote n,bool accepted)
    {
        if(ChinaAidIssue(t.Key)){ChinaAidAction(t,n,accepted);return;}
        if(t.Key is "sichuan" or "riverseat"){GovernmentAction(t,n,accepted);return;}
        if(t.Key is "huangpu" or "songhu"){RiverAction(t,n,accepted);return;}
        var japan=C("JAP");var china=C("CHI");
        if(t.Key=="wanping")
        {
            if(!accepted && china==Player && !AI(china) && TotalHours>=n.DueAt)
            {
                n.State=NoteStatus.Lapsed;n.Outcome="答复期限届满";
                HaltNorthernCampaign(n,n.Outcome);
                return;
            }
            if(accepted)
            {
                S.Tension=Limit(S.Tension-1,0,100);
                Report("wanpeace",japan.Tag,china.Tag,n.At,"双方商定共同调查，未涉及任何领土移交。");
            }
            else
            {
                S.Tension=Limit(S.Tension+2,0,100);
                Report("wanrefusal",japan.Tag,china.Tag,n.At,"两国仍未宣战，日本内阁须另行审议。");
            }
            return;
        }
        if(!accepted){HaltNorthernCampaign(n,"内阁否决了扩大作战的请求。");return;}
        DisputePaid(japan,china);
        OpenWar(japan,china,"平津地区的驻军冲突扩大，日本内阁批准对华作战",true);
    }

    // Only a fully evaluated continental plan can reach this gate. No
    // war starts from the mere expiry of a note or a planning cooldown.
    private bool SinoJapaneseDemand(Country actor,Country target,Interest aim,Assessment review)
    {
        if(actor.Tag!="JAP" || target.Tag!="CHI" || aim.Kind!="expansion")return false;
        var local=Note("wanping");
        if(local==null && !WanpingContact())return false;
        if(review.Forecast is {SailingKm:0})S.Timers[BeipingDistrict.Cabinet]=D;
        actor.PlanReason=local==null || local.Pending?"等待驻军代表提出停火条件":
            local.State==NoteStatus.Signed && !WanpingBroken(local)?"华北停火仍在执行":"扩大军事行动须另获内阁授权";
        return true;
    }

    private bool Concentrating(Country side,Country observer,Army unit)
    {
        if(unit.LastMoved!=D-1 || !AlongRailway(side,observer,unit,320))return false;
        foreach(var order in S.Movements)
        {
            if(order.Start!=unit.LastMoved || order.Id!=unit.Id || order.Side!=side.Tag || order.To!=unit.At)continue;
            // Only an observed approach towards the contested railway or
            // men actually disembarking there can reopen a settlement.
            return order.Kind=="transport" && R(order.To).Port>0 ||
                order.Kind=="march" && InSight(observer,side,order.From) &&
                Distance(order.From,BeipingDistrict.Bridge)>Distance(order.To,BeipingDistrict.Bridge);
        }
        return false;
    }

    private void ReviewSinoJapanese()
    {
        if(D%7==0){ReviewRiverActions();ReviewGovernmentPassage();ReviewChinaAid();}
        var local=Note("wanping");
        bool observing=local is {State:NoteStatus.Signed} && D-local.Closed<=71 && !WanpingBroken(local);
        if(D%7!=0 && !observing)return;
        var japan=C("JAP");var china=C("CHI");
        if(!MayFight(japan,china))return;
        if(local==null){SecureRailway(japan,china);return;}
        var vote=Note("northchina");
        var last=vote??local;
        if(last.Pending)return;
        if(S.Timers.GetValueOrDefault(BeipingDistrict.Cooling,-1)>=local.Closed)
        {
            // Preserve the answer until a genuinely new mobilisation.
            // Earlier public reports remain in the campaign news.
            if(D-last.Closed<180 || japan.Cooldown.GetValueOrDefault(china.Tag)>D ||
                japan!=Player && (japan.Aim!=china.Tag || japan.Pressure<.54))return;
            FileAway(local);
            if(vote!=null)FileAway(vote);
            foreach(string key in new[]{"note/wanping","note/northchina",BeipingDistrict.Cabinet,BeipingDistrict.Breach})
                S.Timers.Remove(key);
            return;
        }
        if(last.State is NoteStatus.Withdrawn or NoteStatus.Lapsed || D%7==0 && !WanpingContact())
        {
            HaltNorthernCampaign(last,"交涉结束或哨所脱离接触。");
            return;
        }
        if(local.State==NoteStatus.Signed && !WanpingBroken(local))
        {
            foreach(var side in new[]{japan,china})
            {
                var observer=side==japan?china:japan;
                var arrivals=side.Armies.Where(u=>u.LastMoved>local.Closed && Concentrating(side,observer,u)).ToArray();
                if(arrivals.Sum(u=>u.Divisions)<3)continue;
                S.Timers[BeipingDistrict.Breach]=D;
                Report("wanreinforce",side.Tag,observer.Tag,arrivals[0].At,
                    $"{At(arrivals[0].At)}附近的调动引发对停火条款的新争议。");
                return;
            }
            if(D-local.Closed>70)HaltNorthernCampaign(local,"观察期内未发现大规模调动，地方交涉继续有效。");
            return;
        }
        if(D-last.Closed>168)HaltNorthernCampaign(last,"军方未能在争端尚未平息时形成可执行的方案。");
    }
}
