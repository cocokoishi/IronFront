using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed record Dilemma(string Title,string Body,string First,string Second,string Default);
public sealed partial class Simulation
{
    public static readonly Dictionary<string,Dilemma> Dilemmas=new()
    {
        ["negotiation"]=new("外交照会","","","","b"),
        ["eastpact"]=new("互不侵犯谈判","","","","b"),
        ["eastentry"]=new("东部边境干预","","","","b"),
        ["eastline"]=new("协商军队分界线","","","","b"),
        ["strike"]=new("工厂提出轮休方案","","","","b"),
        ["shelter"]=new("战地医院申请专列","","","","b"),
        ["university"]=new("大学申请借调工程师","","","","b"),
        ["refit"]=new("运输部门报告车辆缺额","","","","b"),
        ["airraid"]=new("遇袭城市申请增设防空阵地","","","","b"),
        ["refugee"]=new("救济站申请增设临时住房","","","","b"),
        ["officers"]=new("参谋部提请合练","","","","b"),
        ["ration"]=new("交通部门申请限行","","","","a"),
        ["election"]=new("拨出军工工时支援建设","","","","b"),
        // An open relief question from older saves remains answerable.
        ["grain"]=new("地方救济申请","","","","b"),
        ["relocate"]=new("疏散政府及设备","前线正在逼近首都。车队将携带可拆卸设备，沿陆路迁往后方。成功转移后，即使首都失守，政府仍能正常运转。","组织撤离 · 政治点 −20，稳定 −2","留在原地 · 半年内不再提议","b"),
        ["joint"]=new("召开联合防务会议","外部军队已经发动进攻。各地指挥部提议共同防守铁路和战略城市。参与者各自掌握部队，并允许友军通过辖境。","成立统一战线 · 支出 25 政治点","保留独立调度 · 暂不组建联合防线","b"),
        ["joinfront"]=new("收到联合抗战邀请","中央政府请求建立共同防线。参加意味着对外参战并开放军队通行权，是否派遣援军仍由你决定。","加入统一战线并共同防御","暂不参加，维持当前关系","b"),
        ["call"]=new("盟友请求援助","外交部门收到紧急照会。盟友要求我们履行防御义务，立即投入战斗。","履约参战","保持中立 · 失去保障，政治点 −15","b"),
        ["ultimatum"]=new("最后通牒","对方政府要求接管我们的行政和军事机构。接受意味着本局失去独立指挥权。","拒绝，组织抵抗","接受，转入观察","a")
    };

    private static Dilemma ForeignDilemma(Incident item)
    {
        var choice=Dilemmas[item.Key];
        return item.Key switch
        {
            "relocate"=>choice with{Title=$"政府转往{Map[item.At].Name}？",Body=$"拟迁至{Map[item.At].Name}。"+choice.Body},
            "call"=>choice with{Body=$"{Name(item.Requester!=""?item.Requester:Map[item.At].Tag)}请求共同对抗{Name(item.Other)}。"+choice.Body},
            "joinfront"=>choice with{Body=$"共同对手为{Name(item.Other)}。"+choice.Body},
            _=>choice
        };
    }

    public ChoiceReview Examine(Incident item)
    {
        if(item.Key=="negotiation")return ReviewNote(item);
        if(IsEasternIncident(item.Key))return EasternReview(item);
        var c=C(item.Tag);
        if(Domestic(item.Key))return HomeQuote(c,item.Key,item.At);
        var d=ForeignDilemma(item);
        Result valid=item.Key switch
        {
            "relocate"=>EvacuationCheck(c,item.At,out _),
            "joint" or "joinfront"=>CanCoordinate(c,C(item.Other)),
            "call" when !MayFight(c,C(item.Other))=>Result.No("条约或交战状态不允许再次参战"),
            "ultimatum" when !C(item.Other).Active=>Result.No("发出通牒的政府已经停止运作"),
            _=>Result.Yes("")
        };
        bool accept=item.Key switch
        {
            "relocate"=>c.VictoryLoss>.08 || c.Besieged>0 || Incursion(c).Any(id=>Distance(id,c.Capital)<255),
            "joint"=>true,
            "joinfront"=>c.Stability>=19 && c.VictoryLoss<.38,
            "call"=>!c.AtWar && c.Readiness>.5 || Contact(c,C(item.Other)) && c.VictoryLoss<.1,
            _=>d.Default=="a"
        };
        string reason=item.Key switch
        {
            "relocate"=>accept?"敌军威胁行政中枢":"现阶段可以继续就地办公",
            "joint" or "joinfront"=>accept?"需要友军共同守卫边境":"地方防务吃紧",
            "call"=>accept?"战备允许履行共同防御义务":"本国战备暂时难以支撑新的战线",
            _=>"接受将失去本国指挥权"
        };
        return new(d,valid.Ok && accept?"a":"b",valid.Ok?reason:valid.Message,valid.Ok?"":valid.Message);
    }

    private void AddIncident(Country c,string key,int at,string actor="",string requester="")
    {
        if(c.Tag!=S.Player || !c.Active || S.Choices.Any(q=>q.Key==key && q.Tag==c.Tag && q.Other==actor))return;
        var item=new Incident{Key=key,Tag=c.Tag,At=at,Other=actor,Requester=requester,
            Expire=D+(key is "call" or "ultimatum"?12:35),ExpireHour=Hour};
        var choice=Examine(item).Decision;
        var n=Report("local",c.Tag,actor,at,choice.Body+" 请在 "+Format(item.Expire,item.ExpireHour)+" 前答复。",severity:2);
        n.Title=choice.Title;n.Photo=CabinetPhoto(key);item.Id=n.Id;
        S.Choices.Add(item);
    }

    private void InviteToWar(Country c,Country ally,Country invader) =>
        AddIncident(c,"call",ally.Capital,invader.Tag,ally.Tag);

    public Result Decide(int id,string answer)
    {
        var q=S.Choices.Find(q=>q.Id==id);
        if(q==null)return Result.No("议题已经结束");
        if(q.Tag!=S.Player)return Result.No("不属于本国内阁的议题");
        if(answer is not ("a" or "b"))return Result.No("选择 a 或 b");
        return Resolve(q,answer=="a",Examine(q));
    }

    private Result Resolve(Incident q,bool first,ChoiceReview review,bool delegated=false)
    {
        Country c=C(q.Tag);
        if(!c.Active)return Result.No("国家已经停止运作");
        if(review.Block(first)!="")return Result.No(review.Block(first));
        var result=Domestic(q.Key)?DomesticOrder(c,q,review,first,delegated):Respond(c,q,first,review.Decision);
        // Evacuation and coalition orders can also be given directly and
        // clear their own notice. A failed order must never lose a choice.
        if(result.Ok)S.Choices.Remove(q);
        return result;
    }

    private Result Respond(Country c,Incident q,bool first,Dilemma question)
    {
        if(q.Key=="negotiation")return AnswerNote(q,first);
        if(IsEasternIncident(q.Key))return AnswerEastern(q,first);
        switch(q.Key)
        {
            case "relocate":
                if(first)return Evacuate(c,q.At);
                S.Timers["relocate/"+c.Tag]=D;
                break;
            case "joint" or "joinfront":
                if(first)return Coordinate(c,C(q.Other));
                if(Conflict("CHI",q.Other) is {} refusal)c.Decisions.Add("declined/"+refusal.Id);
                break;
            case "call":
                if(first)OpenWar(c,C(q.Other),"响应盟友求援",false);
                else
                {
                    c.Power=Math.Max(0,c.Power-15);
                    c.Guarantees.Remove(q.Requester!=""?q.Requester:Map[q.At].Tag);
                }
                break;
            case "ultimatum":
                if(!C(q.Other).Active)return Result.No("通牒已经失效");
                if(first)OpenWar(C(q.Other),c,"拒绝最后通牒",true);
                else {Annex(C(q.Other),c,"union");if(S.Player==c.Tag)Switch("");}
                break;
        }
        string action=first?question.First:question.Second;
        Report("decision",c.Tag,at:q.At,note:action+"。",amount:question.Title).Photo=CabinetPhoto(q.Key);
        return Result.Yes(action);
    }

    partial void Decisions()
    {
        if(S.Choices.Count>0)
            foreach(var q in S.Choices.ToArray())
            {
                var c=C(q.Tag);
                if(!c.Active || q.Key=="ultimatum" && !C(q.Other).Active ||
                    q.Key=="call" && q.Requester!="" && Conflict(q.Requester,q.Other)==null)
                {
                    S.Choices.Remove(q);continue;
                }
                bool delegateToCabinet=AI(c);
                if(q.ExpiresAt>TotalHours && q.Tag==S.Player && !delegateToCabinet)continue;
                var review=Examine(q);
                string answer=delegateToCabinet?review.Recommended:review.Expiry;
                if(answer=="" || !Resolve(q,answer=="a",review,delegateToCabinet).Ok)S.Choices.Remove(q);
            }
    }

    private void CabinetSession()
    {
        if(S.Exercise!=null)return;
        foreach(var c in Active)
            if(D>=c.NextInitiative && (AI(c) || c==Player))ReviewDomesticAffairs(c);
    }
}
