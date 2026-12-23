using static IronFront.Core.Catalog;
namespace IronFront.Core;

// The same quote drives the order, cabinet entry, recommendation and CLI.
// Nothing in a quote reserves stock. Re-evaluate immediately before signing.
public sealed record ChoiceReview(Dilemma Decision,string Recommended,string Reason,
    string FirstBlock="",string SecondBlock="",string FirstDetail="",string SecondDetail="")
{
    public bool FirstAllowed=>FirstBlock=="";
    public bool SecondAllowed=>SecondBlock=="";
    public string Block(bool first)=>first?FirstBlock:SecondBlock;
    public string Expiry=>Block(Decision.Default=="a")==""?Decision.Default:SecondAllowed?"b":FirstAllowed?"a":"";
}
public sealed record HomeOffer(string Key,int At,int Priority,ChoiceReview Review);
public sealed record CabinetMinute(int Day,string Key,string Title,string Answer,string Action,string Evidence,bool Delegated);
public sealed record HomeReport(string Tag,double Bank,double AwaitingHomes,double Settled,double HousingPerDay,
    int TrainDays,int RationDays,int HousingDays,int RestDays,int DrillDays,int LabDays,
    HomeOffer[] Available,CabinetMinute[] Record);

public sealed partial class Simulation
{
    public static bool Domestic(string key)=>key is "shelter" or "refugee" or "officers" or "strike" or "ration"
        or "university" or "airraid" or "refit" or "grain" or "election";
    private static double AwaitingHomes(Country c)=>Math.Max(0,c.Displaced-c.Home.Settled);
    private static double Housing(Country c)=>
        Math.Max(2,Math.Floor((c.Population*.000002+9*c.Factories)*Limit(c.IndustryHealth)*(1-.7*c.VictoryLoss)));
    private static int ReliefCost(Country c)=>(int)Math.Ceiling(8+Housing(c)*.12);
    private static int MedicalFuel(Country c)=>(int)Math.Ceiling(8+HospitalCapacity(c)*.31);
    private static int MedicalFunds(Country c)=>(int)Math.Ceiling(6+HospitalCapacity(c)*.08);
    private static int ResearchFunds(Country c)=>12+c.Studies.Count*14;
    private static (int fuel,int ammo) ManeuverCost(Country c)=>
        ((int)Math.Ceiling(1+FuelUse(c).Ground*25),
         (int)Math.Ceiling(c.Armies.Sum(u=>u.Divisions*u.DailyRounds)*.64));
    private static double SurplusDays(Country c)=>c.Fuel/Math.Max(1,c.Consumption);
    private static int Reconsider(string key)=>key switch
    {
        "ration"=>200,"university"=>270,"officers"=>300,"shelter"=>40,"refugee"=>56,"strike"=>135,
        "airraid"=>80,"refit"=>95,_=>240
    };

    private void DomesticDay(Country c)
    {
        var h=c.Home;
        // A backlog of families without accommodation gradually strains
        // local administration. The historic count remains cumulative.
        double need=AwaitingHomes(c);
        if(need>0)
        {
            double cleared=Math.Min(need,Housing(c)*(h.HousingDays>0?5:1));
            h.Settled+=cleared;
            double burden=Limit((need-cleared)/Math.Max(2000,c.Population*.006));
            c.Stability=Limit(c.Stability-.018*burden,1,100);
        }
        if(h.HousingDays>0)h.HousingDays=AwaitingHomes(c)>0?h.HousingDays-1:0;
        if(h.DrillDays>0)
        {
            if(c.AtWar || c.Armies.Count==0)h.DrillDays=0;
            else
            {
                h.DrillDays--;
                c.Training=Limit(c.Training+.003*(1-c.Training));
                c.Experience=Limit(c.Experience+Math.Min(.62,c.Divisions*.018),0,500);
            }
        }
        if(h.RestDays>0)
        {
            h.RestDays--;
            c.Fatigue=Math.Max(0,c.Fatigue-.078);
            c.Stability=Limit(c.Stability+.046,1,100);
        }
        if(h.LabDays>0)h.LabDays--;
    }

    private static string Budget(Country c,int bank,int fuel=0,int ammo=0)=>
        c.Bank<bank?$"资金不足，还差 {bank-c.Bank:N1}":c.Fuel<fuel?$"燃料不足，还差 {fuel-c.Fuel:N1}":
        c.Ordnance.Stock<ammo?$"中央弹药库还差 {ammo-c.Ordnance.Stock:N1} 份":"";

    private ChoiceReview HomeQuote(Country c,string key,int at)
    {
        var d=Dilemmas[key];
        var h=c.Home;
        ChoiceReview Quote(string body,string a,string b,string blocked,bool support,string why,string effect,string keep)
        {
            string recommendation=blocked=="" && support?"a":"b";
            return new(d with{Body=body,First=a,Second=b},recommendation,blocked!=""?"保留现有安排，条件满足后可再议":why,blocked,"",effect,keep);
        }
        switch(key)
        {
            case "ration":
                double saved=FuelUse(c).Civil*.65;
                string stock=c.Fuel<1?"燃料库已经见底":$"燃料库存 {c.Fuel:N0}，相当于当前 {SurplusDays(c):0.0} 天用量";
                bool urgent=SurplusDays(c)<20 || c.OilFlow<-.25*c.Consumption;
                return Quote($"{stock}。每天消耗 {c.Consumption:N1}，其中民用 {FuelUse(c).Civil:N2}。交通部门申请减少非必要班次。",
                    "限行 90 天 · 民用油耗减少 65%","维持通勤服务",
                    c.RationDays>0?"已经实施限行":SurplusDays(c)>=50?"燃料储备已回升":"",
                    urgent,urgent?"油料短缺正在影响战备":"现有储备可以维持通勤",
                    $"稳定度下降 4 点。按当前需求每天约省 {saved:N2} 燃料。","燃料按正常需求发放，库存耗尽会限制机动。");
            case "officers":
                var (fuel,ammo)=ManeuverCost(c);
                bool affordable=c.Fuel>=fuel+25*c.Consumption && c.Ordnance.Stock>=3*ammo;
                return Quote($"全军 {c.Divisions} 个师，训练水平 {c.Training:P1}，战备率 {c.Readiness:P1}。\n参谋部申请合练。仓库现有燃料 {c.Fuel:N0}，弹药 {c.Ordnance.Stock:N1} 份。",
                    $"组织 14 天合练 · 燃料 {fuel}，弹药 {ammo} 份","保留实弹与油料",
                    c.AtWar || c.Divisions==0?"部队无法脱离战备任务":h.DrillDays>0?"已有部队在合练":Budget(c,0,fuel,ammo),
                    affordable,affordable?"扣除消耗后仍留有战备储备":"为一线保留燃料和弹药",
                    $"先领料，每天增加 {Math.Min(.62,c.Divisions*.018):0.##} 陆军经验并改善训练。开战会中止合练。","按现行训练计划执勤，不额外领料。");
            case "shelter":
                int money=MedicalFunds(c),diesel=MedicalFuel(c);
                double beds=HospitalCapacity(c);
                bool queue=h.Waiting>1.5*beds && (c.Supply>.58 || h.Waiting>6*beds) && c.Fuel>=diesel+4*c.Consumption;
                return Quote($"后方还有 {h.Waiting:N0} 名伤员等候入院，常规每日收治 {beds:N0} 人。拖延会使部分伤员无法重返岗位。铁路局可以增派专列。",
                    $"增派 21 天医疗专列 · 资金 {money}，燃料 {diesel}","保留原有军需车次",
                    h.TrainDays>0?"专列已经开行":h.Waiting<=0?"伤员已经全部入院":Budget(c,money,diesel),
                    queue,queue?"候诊积压，铁路能支持调车":"暂按常规收治，保障前线运输",
                    $"每天最多收治 {beds*3:N0} 人，按实载占用至多 12% 铁路运力。","医院照常接收伤员，剩余人员继续等候。");
            case "refugee" or "grain":
                int relief=ReliefCost(c);
                double homes=Housing(c),pending=AwaitingHomes(c);
                bool help=pending>homes*16 && (c.Bank>=relief*1.4 || c.Stability<50);
                return Quote($"战区累计迁出 {c.Displaced:N0} 人次，还有 {pending:N0} 人等待安置。本地救济站每天可以接待 {homes:N0} 人。",
                    $"拨款扩建临时住房 · 资金 {relief}","继续由地方接济",
                    h.HousingDays>0?"临时安置计划正在执行":pending<=0?"已完成安置":Budget(c,relief),
                    help,help?"现有接待量无法及时消化积压":"保留建设和进口预算",
                    $"至多 30 天内安置量提高至每日 {homes*5:N0} 人，民用工时减少 8%。","营地长期拥挤会降低稳定度。");
            case "strike":
                bool rest=c.Fatigue>=42 || c.Stability<48;
                return Quote($"工厂已连续支援战争 {c.WarDays} 天，战争疲劳 {c.Fatigue:0.0}，稳定度 {c.Stability:0.0}。工会和厂方正在商议轮休。",
                    "推行 30 天轮班休整","保持现有班次",
                    h.RestDays>0?"已经推行轮班":c.Mills==0 || !c.AtWar?"战时生产已结束":"",
                    rest,rest?"疲劳已影响持续生产":"优先满足现有装备订单",
                    "军工产能暂降 12%，职工休息可逐日缓解疲劳并改善稳定。","按现行工时生产，战时疲劳继续积累。");
            case "university":
                int grant=ResearchFunds(c);
                bool research=c.Bank>=grant*1.6 && (c.Building.Count==0 || !c.AtWar || c.VictoryLoss<.035 && c.IndustryHealth>.94);
                string field=string.Join("、",c.Studies.Take(2).Select(s=>Techs[s.Id].Name));
                return Quote($"大学希望借调工程师协助试制。正在推进 {c.Studies.Count} 项研究"+(field==""?"。":$"，包括{field}。")+
                    $"当前民用工时每天 {CivilCapacity(c):N1}。",
                    $"借调工程师 45 天 · 资金 {grant}","工程师留在建设部门",
                    h.LabDays>0?"已有借调计划":c.Studies.Count==0?"没有在研项目":Budget(c,grant),
                    research,research?"现有项目可以利用这批人员":"急需恢复建设能力或保障进口",
                    "研究速度提高 15%，民用工时减少 8%。人员随到期日回岗。","保持研究和工程的现有进度。");
            case "airraid":
                var r=R(at);
                int raids=S.Strikes.Count(b=>b.At==at && b.Target==c.Tag && b.Kind=="bomb" && D-b.Day<=42);
                var build=CanBuild(c,"aa",at);
                bool risk=raids>=2 || r.Damage>.2;
                return Quote($"{Map[at].Name}近六周遭遇 {raids} 次轰炸，破坏程度 {r.Damage:P0}。当地已有 {r.Flak} 级防空阵地。",
                    $"优先修建{Map[at].Name}防空阵地","维持工程顺序",
                    !build.Ok?build.Message:raids==0?"近期没有新的轰炸记录":c.Building.Any(b=>b.At==at && b.Kind=="aa")?"防空工程已经在列":"",
                    risk,risk?"当地屡遭空袭或设施受损严重":"先完成现有工程",
                    $"将一项造价 {Buildings["aa"].Cost} 的工程排在队首，竣工后加强防空。","维修和其他项目按既定优先级施工。");
            case "refit" or "election":
                var p=Procurement(c);
                bool trucks=key=="refit";
                bool valid=trucks?p.Mix[2]>c.Production[2]:p.Engineering>c.Engineering;
                return Quote(trucks?$"现役部队还缺 {Missing(c.Armies).Trucks:N0} 辆卡车，仓库有 {c.Trucks:N0} 辆。军需处建议调整排产。":
                    $"建设队列有 {c.Building.Count} 个项目。按现役缺装和战损核算后，军工可调出 {p.Engineering}% 工时。",
                    trucks?$"调整排产 · 车辆线 {c.Production[2]}% → {p.Mix[2]}%":$"军工支援工程提高至 {p.Engineering}%",
                    "维持当前排产",c.Mills<=0?"没有军工产能":c.AutoIndustry?"正在自动调整产线":!valid?"供需已经改变，无须调配":"",
                    valid,p.Reason,$"步兵、装甲、运输、飞机按 {string.Join("/",p.Mix)} 分配，工程 {p.Engineering}%。","保留当前工装和产线比例。");
        }
        throw new ArgumentException("未知国内议题");
    }

    private List<HomeOffer> DomesticNeeds(Country c)
    {
        var offers=new List<HomeOffer>();
        if(!c.Active || S.Exercise!=null)return offers;
        var h=c.Home;
        void Add(string key,int priority,int where=0)
        {
            if(!Ready(c.Tag+"/choice/"+key,Reconsider(key)) ||
                S.Choices.Any(q=>q.Tag==c.Tag && q.Key==key))return;
            if(where==0)where=c.GovernmentAt;
            var review=HomeQuote(c,key,where);
            offers.Add(new(key,where,priority,review));
        }
        if(c.RationDays==0 && c.Consumption>.12 && SurplusDays(c)<42 &&
            (c.OilFlow<-.04 || c.FuelFulfilled<.8))
            Add("ration",SurplusDays(c)<12?110:80);
        if(h.TrainDays==0 && h.Waiting>Math.Max(8,HospitalCapacity(c)))
            Add("shelter",h.Waiting>3*HospitalCapacity(c)?103:83);
        if(h.HousingDays==0 && AwaitingHomes(c)>Math.Max(1500,Housing(c)*14))
            Add("refugee",AwaitingHomes(c)>.003*c.Population?94:74);
        if(c.AtWar && c.Mills>0 && h.RestDays==0 && c.WarDays>=75 && (c.Fatigue>=32 || c.Fatigue>14 && c.Stability<44))
            Add("strike",c.Fatigue>60?97:71);
        if(c.AtWar && S.Strikes.Count>0)
        {
            var threat=S.Strikes.Where(b=>b.Target==c.Tag && b.Kind=="bomb" && b.Damage>0 && D-b.Day<=28)
                .GroupBy(b=>b.At).Where(gr=>R(gr.Key).Control==c.Tag && CanBuild(c,"aa",gr.Key).Ok &&
                    !c.Building.Any(j=>j.At==gr.Key && j.Kind=="aa"))
                .MaxBy(gr=>gr.Sum(b=>b.Damage)+R(gr.Key).Damage);
            if(threat!=null)Add("airraid",threat.Count()>=3?89:64,threat.Key);
        }
        if(c.Mills>0 && !c.AutoIndustry)
        {
            var gaps=Missing(c.Armies);
            if(gaps.Trucks-c.Trucks>Math.Max(10,c.Divisions*2) && c.Production[2]<50 &&
                Procurement(c).Mix[2]>c.Production[2])Add("refit",77);
            if(c.Building.Count>0 && !c.AtWar && c.Guns>c.Divisions*840 &&
                Procurement(c).Engineering>=c.Engineering+15)Add("election",41);
        }
        if(!c.AtWar && h.DrillDays==0 && c.Armies.Count>0 && c.Training<.95 &&
            (c.Def.Expansionist || Alarm(c) || c.Training<.6) && c.Readiness<.89)Add("officers",58);
        if(h.LabDays==0 && c.Studies.Count>0 && c.Factories>0 &&
            c.Studies.Any(s=>Techs[s.Id].Days-s.Progress>20))Add("university",44);
        offers.Sort((a,b)=>b.Priority.CompareTo(a.Priority));
        return offers;
    }

    public HomeReport HomeFront(Country side)
    {
        var h=side.Home;
        return new(side.Tag,side.Bank,AwaitingHomes(side),h.Settled,Housing(side)*(h.HousingDays>0?5:1),
            h.TrainDays,side.RationDays,h.HousingDays,h.RestDays,h.DrillDays,h.LabDays,
            [..DomesticNeeds(side)],[..h.Minutes]);
    }

    public Result Convene(Country c,string key)
    {
        if(c!=Player || AI(c))return Result.No("需要亲自主持本国内阁");
        var proposal=DomesticNeeds(c).Find(p=>p.Key==key);
        if(proposal==null)return Result.No("该议题没有新的需求，或仍在审议中");
        Propose(c,proposal);
        return Result.Yes("已提请内阁审议 · "+proposal.Review.Decision.Title);
    }

    private void Propose(Country c,HomeOffer item)
    {
        S.Timers[c.Tag+"/choice/"+item.Key]=D;
        AddIncident(c,item.Key,item.At);
    }

    private Result DomesticOrder(Country c,Incident item,ChoiceReview quote,bool first,bool delegated)
    {
        var h=c.Home;
        string denied=quote.Block(first);
        if(denied!="")return Result.No(denied);
        if(first)switch(item.Key)
        {
            case "shelter":
                c.Bank-=MedicalFunds(c);c.Fuel-=MedicalFuel(c);h.TrainDays=21;break;
            case "refugee" or "grain":
                c.Bank-=ReliefCost(c);h.HousingDays=30;break;
            case "officers":
                var (fuel,ammo)=ManeuverCost(c);
                c.Fuel-=fuel;c.Ordnance.Stock-=ammo;h.DrillDays=14;break;
            case "ration":
                c.RationDays=90;c.Stability=Math.Max(1,c.Stability-4);break;
            case "strike":h.RestDays=30;break;
            case "university":
                c.Bank-=ResearchFunds(c);h.LabDays=45;break;
            case "refit" or "election":
                var revision=ProcurementPolicy(c,"apply");if(!revision.Ok)return revision;
                break;
            case "airraid":
                var added=Construct(c,"aa",item.At);if(!added.Ok)return added;
                var project=c.Building[^1];c.Building.RemoveAt(c.Building.Count-1);c.Building.Insert(0,project);
                break;
        }
        var d=quote.Decision;
        string action=first?d.First:d.Second;
        string evidence=d.Body;
        h.Minutes.Add(new(D,item.Key,d.Title,first?"a":"b",action,evidence,delegated));
        if(h.Minutes.Count>12)h.Minutes.RemoveAt(0);
        S.Timers[c.Tag+"/choice/"+item.Key]=D;
        if(c.Tag==S.Player)
            Report("decision",c.Tag,at:item.At,note:action+"。"+(first?quote.FirstDetail:quote.SecondDetail),amount:d.Title).Photo=CabinetPhoto(item.Key);
        return Result.Yes(action);
    }

    private void ReviewDomesticAffairs(Country c)
    {
        bool govern=AI(c);
        if(!govern && c!=Player || D<c.NextInitiative)return;
        c.NextInitiative=D+10;
        var offer=DomesticNeeds(c).FirstOrDefault();
        if(offer==null)return;
        // One ordinary paper at a time. A fuel or hospital crisis can
        // interrupt a long-running routine consultation.
        if(!govern && offer.Priority<90 &&
            (S.Choices.Any(q=>q.Tag==c.Tag && Domestic(q.Key)) ||
             c.Home.Minutes.LastOrDefault() is {} last && D-last.Day<55))return;
        if(govern)
        {
            var item=new Incident{Key=offer.Key,Tag=c.Tag,At=offer.At};
            DomesticOrder(c,item,offer.Review,offer.Review.Recommended=="a",true);
        }
        else Propose(c,offer);
    }
}
