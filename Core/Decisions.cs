using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed record Dilemma(string Title,string Body,string First,string Second,string Default);
public sealed partial class Simulation
{
    public static readonly Dictionary<string,Dilemma> Dilemmas=new()
    {
        ["strike"]=new("船坞与工厂要求调整工时","连续加班之后，熟练工的缺勤开始影响订单。调解员要求内阁承诺每周休息日。","安排轮班 · 稳定 +6，生产效率 −5%","维持订单 · 政治点 +24，稳定 −4","a"),
        ["shelter"]=new("战区医院申请列车","救护列车与前线弹药将争用同一批机车。医疗部门承诺下周归还车皮。","先运伤员 · 稳定 +4，疲劳 −4，燃料 −160","先保前线 · 获得 850 步兵装备，疲劳 +3","a"),
        ["grain"]=new("粮仓里的最后一批余粮","一批合同粮即将运往城市。合作社希望为下一季留出足量种子，用财政补贴填补缺口。","补贴农户 · 政治点 −20，稳定 +6","优先征集 · 战争支持 +4，稳定 −3","a"),
        ["university"]=new("大学实验室的申请","大学希望向同行分享试验结果，工业部门则希望直接接手试制。","增拨研究费 · 政治点 −25，各在研项目 +25 天","交给工厂 · 效率 +6%","b"),
        ["refit"]=new("铁路局提出车队改装计划","军方和邮政部门都希望得到一批翻修车辆。第一批车辆只能交由一方使用。","补强后勤 · 卡车 +220，钢铁 −100","恢复邮运 · 稳定 +3，政治点 +12","b"),
        ["airraid"]=new("防空演习的费用","空袭警报系统需要更新。城市议会提出在每个工厂附近增设临时避难点。","首都设防 · 政治点 −24，防空 +2","先行疏散 · 稳定 +2","a"),
        ["refugee"]=new("边界上的临时营地","迫于战事离开家园的平民仍未得到安置。救济机构愿意与军队共用运输工具。","开放军车 · 卡车 −80，稳定 +5，疲劳 −3","增拨救济经费 · 政治点 −15，稳定 +2","b"),
        ["officers"]=new("参谋部兵棋会","一批新任军官要求延长合练时间，主张用演习改善协调。老参谋希望尽快轮换值勤。","组织演习 · 燃料 −250，经验 +18，训练 +3%","安排休整 · 各军组织度 +12%","b"),
        ["ration"]=new("燃油票要优先发给谁","公共汽车公司正在缩减班次，军需仓库也报告了可用油料下降。","限行 90 天 · 民用油耗 −65%，稳定 −4","维持通勤 · 稳定 +4，战争支持 −2","a"),
        ["election"]=new("预算案进入最后表决","议会就民用基建和国防采购展开辩论。两个委员会都表示只要得到支持，就会撤回其余修正案。","支持建设 · 建造进度 +260，稳定 +2","批准采购 · 获得 1200 步兵装备","a"),
        ["relocate"]=new("疏散政府及设备","前线正在逼近首都。车队将携带可拆卸设备，沿陆路迁往后方。成功转移后，即使首都失守，政府仍能正常运转。","组织撤离 · 政治点 −20，稳定 −2","留在原地 · 半年内不再提议","b"),
        ["joint"]=new("召开联合防务会议","外部军队已经发动进攻。各地指挥部提议共同防守铁路和战略城市。参与者各自掌握部队，并允许友军通过辖境。","成立统一战线 · 支出 25 政治点","保留独立调度 · 暂不组建联合防线","b"),
        ["joinfront"]=new("收到联合抗战邀请","中央政府请求建立共同防线。参加意味着对外参战并开放军队通行权，是否派遣援军仍由你决定。","加入统一战线并共同防御","暂不参加，维持当前关系","b"),
        ["call"]=new("盟友请求援助","外交部门收到紧急照会。盟友要求我们履行防御义务，立即投入战斗。","履约参战","保持中立 · 失去保障，政治点 −15","b"),
        ["ultimatum"]=new("最后通牒","对方政府要求接管我们的行政和军事机构。接受意味着本局失去独立指挥权。","拒绝，组织抵抗","接受，转入观察","a")
    };

    public static Dilemma ChoiceDetails(Incident item)
    {
        var choice=Dilemmas[item.Key];
        return item.Key switch
        {
            "relocate"=>choice with{Title=$"政府转往{Map[item.At].Name}？",Body=$"拟迁至{Map[item.At].Name}。"+choice.Body},
            "call"=>choice with{Body=$"{Name(Map[item.At].Tag)}请求共同对抗{Name(item.Other)}。"+choice.Body},
            "joinfront"=>choice with{Body=$"共同对手为{Name(item.Other)}。"+choice.Body},
            _=>choice
        };
    }

    private void AddIncident(Country c,string key,int at,string actor="")
    {
        if(c.Tag!=S.Player || !c.Active || S.Choices.Any(q=>q.Key==key && q.Tag==c.Tag && q.Other==actor))return;
        var choice=ChoiceDetails(new Incident{Key=key,Tag=c.Tag,At=at,Other=actor});
        int deadline=D+(key is "call" or "ultimatum"?12:35);
        var n=Report("local",c.Tag,actor,at,choice.Body+" 请在 "+Format(deadline)+" 前答复。",severity:2);
        n.Title=choice.Title;
        S.Choices.Add(new Incident {Id=n.Id,Key=key,Tag=c.Tag,Other=actor,At=at,Expire=deadline});
    }
    private void InviteToWar(Country c,Country ally,Country invader) => AddIncident(c,"call",ally.Capital,invader.Tag);
    public Result Decide(int id,string answer)
    {
        var q=S.Choices.Find(q=>q.Id==id);
        if(q==null)return Result.No("议题已经结束");
        if(q.Tag!=S.Player)return Result.No("不属于本国内阁的议题");
        if(answer is not ("a" or "b"))return Result.No("选择 a 或 b");
        return Resolve(q, answer=="a");
    }

    private Result Resolve(Incident q,bool first)
    {
        S.Choices.Remove(q);
        Country c=C(q.Tag);
        if(!c.Active)return Result.No("国家已经停止运作");
        switch(q.Key)
        {
            case "relocate":
                if(first)return Evacuate(c,q.At);
                S.Timers["relocate/"+c.Tag]=D;
                break;
            case "joint" or "joinfront":
                if(first)
                {
                    var combined=Coordinate(c,C(q.Other));
                    if(!combined.Ok)
                    {
                        if(Conflict("CHI",q.Other)!=null && q.Expire>D)S.Choices.Add(q);
                        return combined;
                    }
                }
                else if(Conflict("CHI",q.Other) is {} refusal)c.Decisions.Add("declined/"+refusal.Id);
                break;
            case "call":
                if(first && MayFight(c,C(q.Other)))OpenWar(c,C(q.Other),"响应盟友求援",false);
                else if(!first){c.Power-=15;c.Guarantees.Remove(Map[q.At].Tag);}
                break;
            case "ultimatum":
                if(C(q.Other).Active)
                {
                    if(first)OpenWar(C(q.Other),c,"拒绝最后通牒",true);
                    else {Annex(C(q.Other),c,"union"); if(S.Player==c.Tag)Switch("");}
                }
                break;
            case "strike":
                if(first){c.Stability+=6;c.Efficiency-=.05;}
                else {c.Power+=24;c.Stability-=4;}
                break;
            case "shelter":
                if(first){c.Stability+=4;c.Fatigue-=4;c.Fuel-=160;}
                else {c.Guns+=850;c.Fatigue+=3;}
                break;
            case "grain":
                if(first){c.Power-=20;c.Stability+=6;}
                else {c.Support+=4;c.Stability-=3;}
                break;
            case "university":
                if(first){c.Power-=25;foreach(var t in c.Studies)t.Progress+=25;}
                else c.Efficiency+=.06;
                break;
            case "refit":
                if(first){c.Trucks+=220;c.Steel-=100;}
                else {c.Power+=12;c.Stability+=3;}
                break;
            case "airraid":
                if(first){R(c.Capital).Flak=Math.Min(8,R(c.Capital).Flak+2);c.Power-=24;}
                else c.Stability+=2;
                break;
            case "refugee":
                if(first){c.Trucks-=80;c.Stability+=5;c.Fatigue-=3;}
                else {c.Power-=15;c.Stability+=2;}
                break;
            case "officers":
                if(first){c.Fuel-=250;c.Experience+=18;c.Training+=.03;}
                else foreach(var a in c.Armies)a.Org=Limit(a.Org+.12);
                break;
            case "ration":
                if(first){c.RationDays=90;c.Stability-=4;}
                else {c.Stability+=4;c.Support-=2;}
                break;
            case "election":
                if(first){if(c.Building.Count>0)c.Building[0].Done+=260;c.Stability+=2;}
                else c.Guns+=1200;
                break;
        }
        c.Power=Math.Max(0,c.Power);c.Stability=Limit(c.Stability,1,100);c.Support=Limit(c.Support,0,100);
        c.Fuel=Math.Max(0,c.Fuel);c.Trucks=Math.Max(0,c.Trucks);c.Steel=Math.Max(0,c.Steel);
        c.Fatigue=Limit(c.Fatigue,0,100);c.Efficiency=Limit(c.Efficiency,.4,1);c.Training=Limit(c.Training);
        var problem=ChoiceDetails(q);string action=first?problem.First:problem.Second;
        Report("decision",c.Tag,at:c.Capital,note:action+"。",amount:problem.Title);
        return Result.Yes(action);
    }

    partial void Decisions()
    {
        if(S.Choices.Count>0)
            foreach(var prior in S.Choices.Where(q=>q.Expire<=D || q.Tag!=S.Player || AI(C(q.Tag))).ToArray())
                Resolve(prior,Dilemmas[prior.Key].Default=="a");
        if(Player is not { Active:true, Auto:false } c || D<c.NextInitiative)return;
        c.NextInitiative=D+71+Select(c.Tag,D,39);
        var eligible=new List<string>{"grain","refit","officers"};
        if(c.Mills>=5)eligible.Add("strike");
        if(c.Studies.Count>0)eligible.Add("university");
        if(c.Building.Count>0)eligible.Add("election");
        if(c.RationDays==0 && c.Fuel<c.Consumption*50)eligible.Add("ration");
        if(c.AtWar)eligible.AddRange(["shelter","refugee","airraid"]);
        string? pick=eligible.Where(k=>Ready(c.Tag+"/choice/"+k,200)).MaxBy(k=>Select(k,D*29,12345));
        if(pick!=null){Mark(c.Tag+"/choice/"+pick,200);AddIncident(c,pick,c.Capital);}
    }
}

