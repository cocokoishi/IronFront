using static IronFront.Core.Catalog;

namespace IronFront.Core;

// A recommendation is a read-only explanation of an existing order. It owns
// no clock, reward, unlock flag or AI privilege. Issuance is always validated
// by the normal department when the command reaches it.
public sealed record CabinetNote(string Key,string Title,string Evidence,string Tradeoff,
    string Action,string Command,string Panel,int Priority,int Place=0,string Partner="",int Amount=0);

public sealed partial class Simulation
{
    public CabinetNote[] Council(Country c)
    {
        if(!c.Active)return [];
        List<CabinetNote> notes=[];
        foreach(var q in S.Choices.Where(q=>q.Tag==c.Tag))
        {
            var matter=Examine(q).Decision;
            notes.Add(new("incident/"+q.Id,matter.Title,matter.Body,
                $"须在 {Format(q.Expire,q.ExpireHour)} 前答复。\n{matter.First}\n{matter.Second}",
                "查看两个方案","","decision",115,q.At,Amount:q.Id));
        }
        var enemy=S.Orders.Where(o=>o.Target==c.Tag && !c.Hostile(o.Side)).MinBy(o=>o.Due);
        if(enemy!=null)notes.Add(new("threat",Name(enemy.Side)+"正在施压",
            $"外交部门已经收到照会。{enemy.Reason}",
            "调动部队需要时间。检查边境、既有协定及可提供援助的国家。",
            "查看对方外交","","diplomacy",92,Partner:enemy.Side));
        if(c.AtWar)
        {
            var crisis=Pockets(c).OrderByDescending(p=>p.Isolated).ThenByDescending(p=>p.Divisions).FirstOrDefault();
            if(crisis!=null)notes.Add(new("relief",crisis.Name+"的退路",
                $"{crisis.Divisions} 师，{crisis.Exits} 条出口。组织度 {crisis.Org:P0}，补给 {crisis.Supply:P0}。",
                crisis.Advice,"查看退路","","pockets",crisis.Isolated?111:98,crisis.At));
            var weak=c.Armies.Where(a=>a.Retreat==null && !a.Afloat && a.Supply<.55)
                .MaxBy(a=>a.Divisions*(1-a.Supply));
            if(weak!=null)notes.Add(new("supply","前线补给吃紧",
                $"{weak.Name}在{At(weak.At)}的补给为 {weak.Supply:P0}，受影响 {weak.Divisions} 师。",
                weak.Distance>=39999?"后方线路已断，需先恢复交通。":"检查沿途车站。修轨要占用民用工厂，调派卡车则需要现有车辆和燃料。",
                "追查补给线","","supply",89,weak.At));
        }
        var rounds=Munitions(c);
        if(rounds.Short>0 || rounds.Horizon is >=0 and <=20)
        {
            bool change=rounds.Suggested>c.Ordnance.Share && c.Mills>0;
            notes.Add(new("ammunition","弹药供应不足",
                $"{rounds.Short} 师随军弹药不足一天。中央库存 {rounds.Stock:N1} 份，近期日均消耗 {rounds.Average:N1} 份。",
                change?$"建议将弹药份额从 {c.Ordnance.Share}% 提至 {rounds.Suggested}%。自动模式会随战况调整，装备产量将相应变化。":
                    "中央库存充足时，随军弹药仍可能因铁路或港口受阻而耗尽。",
                change?"按建议自动调配":"核对领弹",change?"ammoquota auto":"","ammo",87));
        }
        foreach(string raw in Raw)
        {
            double daily=Demand(c,raw);
            double net=Extraction(c,raw)+ContractBalance(c,raw);
            // Do not keep recommending more contracts while new ones have
            // not even had their first dispatch.
            if(net>=daily-.05 || S.Agreements.Any(r=>r.Kind=="trade" && r.Goods==raw && r.A==c.Tag && r.Route==""))continue;
            double shortage=daily-net;
            double days=c.Stock(raw)/shortage;
            if(days>150)continue;
            var seller=Suppliers(c,raw).FirstOrDefault(s=>MaxPurchase(c,s,raw)>0);
            string what=Goods(raw);
            string facts=$"日需 {daily:N1}，国内产出与昨日净到货合计 {net:N1}。库存按当前消耗可维持 {Math.Floor(days):N0} 天。";
            int priority=days<=15?94:days<=60?72:40;
            if(seller==null)
            {
                notes.Add(new(raw,what+"有缺口",facts,FreeContracts(c)==0?"贸易额度已经用尽。检查现有合同是否值得续用。":
                    "当前没有可签约的供应国。检查航线、封锁及国内生产。","查看供应","","trade",priority));continue;
            }
            int n=Math.Clamp((int)Math.Ceiling(shortage/seller.Efficiency),1,MaxPurchase(c,seller,raw));
            notes.Add(new(raw,what+"有缺口",facts,
                $"向{seller.Name}每日订购 {n} 单位，占用 {SlotCost(raw,n)} 座民用工厂。按{seller.Route}现况预计每天收到 {n*seller.Efficiency:N1}，实际按签收结算。",
                "签订"+what+"合同",$"trade {seller.Tag} {raw} {n}","trade",priority,Partner:seller.Tag,Amount:n));
        }
        var personnel=Personnel(c);
        if(c.Conscription<DraftNames.Length-1 && personnel.Pending<=0 &&
            (personnel.Balance30<0 || c.AtWar && c.Reserves<Math.Max(1000,c.Fielded*.04)))
        {
            int level=c.Conscription+1;var bill=Bill(c,true,level);
            notes.Add(new("draft","后备人力不足",
                $"可用 {c.Reserves:N0} 人，现役缺员 {personnel.Needed:N0} 人，30 天后预计结余 {personnel.Balance30:N0} 人。",
                bill.Available?$"{bill.Name}需 {bill.Cost} 政治点。新增待报到 {bill.Pending:N0} 人，约需 {bill.Days} 天。":"调整征兵法受限。"+bill.Restriction,
                "比较征兵法","","laws",84,Amount:level));
        }
        int vacancies=c.ResearchSlots-c.Studies.Count;
        if(vacancies>0)
        {
            var available=Techs.Values.Where(t=>t.Available(c) && !Working(c,t.Id)).ToArray();
            if(available.Length>0)
            {
                string[] needs=c.Supply<.76?["logistics","motorpool","gauge"]:
                    c.AtWar?["infantry","artillery","radio","medic","fighter"]:
                    ["machine","construction","assembly","tooling","radio"];
                var pick=needs.Select(id=>available.FirstOrDefault(t=>t.Id==id)).FirstOrDefault(t=>t!=null)??available[0];
                notes.Add(new("laboratory","空闲科研席位",
                    $"{vacancies} 个席位空闲。可立即研究{pick.Name}，预计 {Remaining(c,pick)} 天完成。",
                    $"{pick.Effect}。占用一个席位，取消研究会失去该课题的进度。",
                    "研究"+pick.Name,"research "+pick.Id,"research",57));
            }
        }
        double civil=CivilCapacity(c);
        if(c.Building.Count==0 && c.Factories>0)
        {
            int repair=Lands(c.Tag).Where(i=>R(i).Damage>.24 && Map[i].IsHub)
                .OrderByDescending(i=>Map[i].Value*R(i).Damage).FirstOrDefault();
            string kind=repair>0?"repair":FuelPlantGap(c)>0?"refinery":c.AtWar && c.Factories>=4?"arms":"civil";
            int site=repair>0?repair:Map[c.Capital].Tag==c.Tag && CanBuild(c,kind,c.Capital).Ok?c.Capital:
                Lands(c.Tag).Where(i=>Map[i].IsHub && CanBuild(c,kind,i).Ok).OrderByDescending(i=>Map[i].Value).FirstOrDefault();
            if(site>0 && CanBuild(c,kind,site).Ok)
            {
                var project=Buildings[kind];
                notes.Add(new("works",repair>0?"修复受损工业区":"施工队空闲",
                    $"当前建设能力 {civil:N1}，没有在建工程。可以在{At(site)}安排{project.Name}。",
                    $"{project.Hint}。需要 {project.Cost:N0} 建设点，将占用民用工厂的工时。",
                    repair>0?"开始修复":"建设"+project.Name,$"build {kind} {site}","build",repair>0?79:53,site));
            }
        }
        if(c.AtWar && c.Economy<3 && c.Fatigue<60)
        {
            var bill=Bill(c,false,3);
            notes.Add(new("economy","战时生产能力",
                $"当前实行{EconomyNames[c.Economy]}。军事产能 {MillRate(c):N1}，民用建设能力 {civil:N1}。",
                bill.Available?$"{bill.Name}需 {bill.Cost} 政治点。签署后军事产能约 {bill.Military:N1}，稳定度 {bill.Stability:N1}%。":bill.Restriction,
                "比较经济法","","laws",62,Amount:3));
        }
        if(notes.Count==0)notes.Add(new("review","部门运行正常",
            $"现役 {c.Divisions} 师，库存燃料 {c.Fuel:N0}，民用建设能力 {civil:N1}。",
            "无需额外下令。可继续推进时间，或检查部队部署、备件和后备力量。",
            "查看陆军","","military",0));
        return notes.OrderByDescending(n=>n.Priority).ToArray();
    }
}

public sealed partial class Desk
{
    private Reply CabinetDesk()
    {
        var notes=Game.Council(Me);
        return Reply.Yes(string.Join("\n",notes.Select(item=>item.Title+" · "+item.Evidence+"\n  "+item.Tradeoff+
            (item.Command!=""?"\n  "+item.Command:""))),notes);
    }
}
