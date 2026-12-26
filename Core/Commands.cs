using System.Globalization;
using System.Text;
using static IronFront.Core.Catalog;

namespace IronFront.Core;

/// <summary>One command path for the window console, automation and terminal.</summary>
public sealed partial class Desk
{
    private static string[] Tokens(string input)
    {
        if(input.Length>4096)throw new ArgumentException("单条命令不得超过 4096 字符");
        var list=new List<string>();
        bool quoted=false;
        var part=new StringBuilder();
        foreach(char ch in input.Trim())
        {
            if(ch=='"'){quoted=!quoted; continue;}
            if(!quoted && char.IsWhiteSpace(ch))
            {
                if(part.Length>0){list.Add(part.ToString());part.Clear();}
            }
            else part.Append(ch);
        }
        if(quoted)throw new ArgumentException("双引号未闭合");
        if(part.Length>0)list.Add(part.ToString());
        return list.ToArray();
    }
    private bool Toggle(int n,bool current)=>Arg(n)==""?!current:One(n,"on","off","1","0") is "1" or "on";

    public Reply Run(string input)
    {
        try
        {
            _args=Tokens(input);
            var verb=Canonical(Key(0));
            if(verb.Length==0)return Reply.No("请输入命令");
            var topic=Lookup(verb)?.Topic;
            if(topic=="研判")return AnalysisDesk(verb);
            if(topic=="指挥")return StaffDesk(verb);
            if(topic=="编辑")return EditDesk(verb);
            if(topic=="政局")return PoliticalDesk(verb);
            if(topic=="物资" && verb is not ("add_equipment" or "add_latest_equipment" or "manpower" or "pp" or "xp" or "st" or "ws" or "fuel" or "cp"))
                return StockDesk(verb);
            switch(verb)
            {
                case "exercise":return ExerciseDesk();
                case "opening":return OpeningDesk();
                case "fallback":return Game.FallBack(Me,Loc(1));
                case "pockets":
                    var risks=Game.Pockets(Arg(1)==""?Me:NationAt(1));
                    return Reply.Yes(risks.Length==0?"未发现孤立或退路狭窄的部队":string.Join("\n",risks.Select(p=>
                        $"#{p.At} {p.Name}  {p.Divisions} 师  "+(p.Isolated?"已被包围":$"近侧退路 {p.Exits} 条")+
                        $"  组织 {p.Org:P0}  运输 {p.Delivery:P0}  储备 {p.Stocks:0.0} 天  {p.Advice}"+
                        (p.Route.Length==0 || p.Pinned?"":$"  约 {p.Slowest} 天"))),risks);
                case "new":
                    var fresh=new Simulation(Number(1,int.MinValue,int.MaxValue,1936),Arg(2));
                    Game=fresh;return Summary(Game.Player);
                case "observe" or "observer":
                    Game.Switch("");return Reply.Yes("观察员模式，所有政权交由内阁决策");
                case "tag" or "play":
                    var tag=NationAt(1);
                    Game.Switch(tag.Tag);return Summary(tag);
                case "advance" or "step" or "tick" or "run" or "wait":
                    return Step(Duration(1,1,true));
                case "hour":return Step(Number(1,0,876600,1));
                case "until":return Step(HourIndex(string.Join(' ',_args.Skip(1)))-Game.TotalHours);
                case "next":return Step(Duration(2,365),Number(1,0,4,3));
                case "save":
                    var target=PathFor(Arg(1,"quick"));
                    Game.Save(target);return Reply.Yes("已保存 "+Arg(1,"quick"),new{path=target});
                case "load":
                    var loaded=Simulation.Load(PathFor(Arg(1,"quick")));
                    Game=loaded;return Summary(Game.Player);
                case "check":Game.Validate();return Reply.Yes("状态一致性检查通过");
                case "decide":return Game.Decide(Number(1,1),One(2,"a","b"));
                case "build" or "construct":return Game.Construct(Me,Key(1),Loc(2),Number(3,1,10,1));
                case "design" or "draftdesign" or "retiretemplate" or "refit" or "designs":return DesignDesk(verb);
                case "train" or "recruit":return Game.Enlist(Me,Key(1),Number(2,1,24,1),_args.Length>3?Loc(3):0);
                case "ammo":
                    var arsenal=NationAt(1,Game.Player);
                    var ammo=Simulation.Munitions(arsenal);
                    var teams=arsenal.Armies.OrderBy(u=>u.FireDays).ThenBy(u=>u.Id).Select(u=>
                        new {u.Id,u.Name,u.At,u.Divisions,u.Carried,u.FireDays,u.DailyRounds,u.LastIssue,u.Afloat}).ToArray();
                    return Reply.Yes(ammo.Summary+"\n"+string.Join("\n",teams.Take(12).Select(t=>
                        $"#{t.Id} {t.Name}   {Map[t.At].Name}   余 {t.FireDays:0.0} 天   今日领弹 {t.LastIssue*t.Divisions:N1}")),
                        new{summary=ammo,units=teams});
                case "ammoquota":
                    if(_args.Length!=2)return Reply.No("ammoquota auto 或 ammoquota 0 至 60");
                    return Game.AmmunitionPolicy(Me,Key(1)=="auto"?null:Number(1,0,Simulation.AmmunitionLimit));
                case "procure":
                    if(_args.Length==1)return WorkshopReport();
                    if(_args.Length==2 && Key(1) is "auto" or "apply" or "manual")
                        return Game.ProcurementPolicy(Me,Key(1));
                    if(_args.Length==3 && Key(1)=="works")return Game.ProcurementPolicy(Me,"works",Number(2,0,100));
                    return Reply.No("procure [auto / apply / manual / works 百分比]");
                case "production" or "factoryplan" or "dockyards":return FactoryDesk(verb);
                case "warehouses":
                    var proposals=Game.WarehouseOptions(Arg(1)==""?Me:NationAt(1));
                    return Reply.Yes(proposals.Length==0?"当前没有急需扩建的仓库站点":string.Join("\n",proposals.Take(18).Select(p=>
                        $"#{p.At} {p.Name} · 补轨 {p.RailNeeded} 级 · 负载 {p.Demand:0.#}/{p.Capacity:0.#} · "+
                        $"折算 {p.CurrentKm:0} → {p.ProjectedKm:0} km"+(p.Exposed?" · 接敌":""))),proposals);
                case "warehouse":return Game.BuildWarehouse(Me,Loc(1));
                case "motorize":
                    if(Arg(2)!="")return Game.Dispatch(Me,Loc(1),Number(2,0,3));
                    var lift=Game.EstimateLift(Me,Loc(1));
                    return Reply.Yes(lift.Available==0?lift.Reason:
                        $"可派 {lift.Available} 连，约 {lift.Days} 天抵达。每连 {Simulation.LorriesPerCompany} 辆，运力 +{lift.ExtraCapacity:0.0}，日耗 {lift.Fuel:0.00}",lift);
                case "truckfleet":
                    var carrier=Arg(1)==""?Me:NationAt(1);
                    var posts=carrier.Columns.Keys.Order().Select(i=>Game.PostStatus(carrier,i)!).ToArray();
                    return Reply.Yes(posts.Length==0?"没有调派运输连":string.Join("\n",posts.Select(p=>
                        $"#{p.At} {p.Place}  {p.Companies} 连  {p.Trucks} 辆  {p.Stage}  {p.Days} 天  运力 +{p.Capacity:0.0}  油耗 {p.Fuel:0.00}")),posts);
                case "roadmap":return ProgramDesk();
                case "tech" or "research":
                    if(Arg(1)=="")return ProgramsView();
                    if(Key(1)=="all")
                    {
                        Me.Studies.Clear();Me.ResearchTargets.Clear();Me.Technologies=[..Simulation.Techs.Keys];
                        return Reply.Yes("全部科技已解锁");
                    }
                    return Game.Research(Me,Key(1));
                case "cabinet":return CabinetDesk();
                case "homefront":
                    if(Arg(1)!="" && Simulation.Domestic(Key(1)))return Game.Convene(Me,Key(1));
                    var homeSide=NationAt(1,Game.Player);
                    if(S.Fog && Game.Player is {} local && local!=homeSide && !Game.Allies(local,homeSide))
                        return Reply.No("无法查阅外国政府内部会议记录");
                    var home=Game.HomeFront(homeSide);
                    var minutes=home.Record.TakeLast(3).Reverse().Select(m=>$"{Format(m.Day)}  {m.Action}  {m.Evidence}");
                    var homeOffers=home.Available.Select(p=>$"homefront {p.Key}   {p.Review.Decision.Title}   {p.Review.Reason}");
                    return Reply.Yes($"{homeSide.Name}   资金 {home.Bank:N1}  待安置 {home.AwaitingHomes:N0}  每日接待 {home.HousingPerDay:N0}\n"+
                        $"剩余天数   专列 {home.TrainDays}   限行 {home.RationDays}   安置 {home.HousingDays}   轮休 {home.RestDays}   合练 {home.DrillDays}   借调 {home.LabDays}\n"+
                        string.Join("\n",homeOffers.Concat(minutes)),home);
                case "hospitals":
                    var patientCountry=NationAt(1,Game.Player);
                    if(S.Fog && Game.Player is {} own && own!=patientCountry && !Game.Allies(own,patientCountry))
                        return Reply.No("无权查看该国的医院名册");
                    var medical=Game.Hospitals(patientCountry);return Reply.Yes(medical.Summary,medical);
                case "mobilization":
                    var roster=Game.Personnel(NationAt(1,Game.Player));return Reply.Yes(roster.Summary,roster);
                case "law":return Game.ChangeLaw(Me,One(1,"draft","economy")=="draft",Number(2,0,5));
                case "doctrine":
                    var doctrine=One(1,"机动","筑垒","纵深","制海","步兵","游击");
                    if(Me.Experience<20)return Reply.No("更换学说需要 20 陆军经验");
                    Me.Experience-=20;Me.Doctrine=doctrine;return Reply.Yes("采用学说 · "+doctrine);
                case "cancel":return CancelOrder();
                case "prioritize":
                    var jobs=Me.Building; int position=Number(1,1,jobs.Count)-1; var job=jobs[position];
                    jobs.RemoveAt(position); jobs.Insert(0,job);return Reply.Yes("工程已调至队首");
                case "trade":return Game.Buy(Me,NationAt(1),Key(2),Number(3,1,200));
                case "partisans" or "airdrop" or "restoregov":return ResistanceDesk(verb);
                case "relays":return AidDesk(true);
                case "aid" or "lendlease":return AidDesk(false);
                case "embargo":return Game.Embargo(Me,NationAt(1));
                case "proposals":
                    var addressee=NationAt(1);
                    var author=NationAt(2,Game.Player);
                    var notesToSend=Simulation.ForeignActions.Select(act=>Game.Consider(author,addressee,act)).ToArray();
                    return Reply.Yes(string.Join("\n",notesToSend.Select(p=>p.Action+"   "+
                        (p.Available?"可执行":p.Constraint)+$"   {p.Cost} 政治点   "+p.Effect)),notesToSend);
                case "improve":return Game.Improve(Me,NationAt(1));
                case "evacuate":return Game.Evacuate(Me,Arg(1)==""?0:Loc(1));
                case "refuges":
                    var office=NationAt(1,Game.Player);
                    var cities=Game.RefugeSites(office);
                    string transfer=office.Column is {} column?
                        column.Transport>0?$"政府随 #{column.Transport} 船队转移 · {Map[column.Goal].Name} · 预计 {Format(column.Next)} 靠岸":
                        $"车队 {Map[column.At].Name} → {Map[column.Goal].Name} · 剩余 {column.Route.Count} 段":
                        $"政府 {Map[office.GovernmentAt].Name} · 补给总部 {Map[office.Capital].Name}";
                    var alarm=Game.CapitalAlert(office,cities.FirstOrDefault()?.Days??0);
                    return Reply.Yes(transfer+"\n"+alarm.Summary+string.Concat(cities.Select(p=>$"\n{p.Name} {p.Host} · 距前线约 {p.FrontKm} 千米 · {p.Days} 天 · 厂址 {Map[p.Workshop].Name}")),
                        new{office.GovernmentAt,office.Capital,office.Column,cities,alarm});
                case "talks":return TalkFiles();
                case "negotiate":return Game.Propose(Key(1));
                case "coordinate":return Game.Coordinate(Me,NationAt(1));
                case "assist":return Game.AidForces(Me,NationAt(2),NationAt(3),ListOfUnits(1),Arg(4)==""?0:Loc(4));
                case "recall":return Game.RecallAid(Me,Arg(1)=="all"?Me.Armies.Where(u=>u.Host!="").Select(u=>u.Id).ToArray():ListOfUnits(1));
                case "requestforces":return Game.AskForces(Me,NationAt(1),NationAt(2),Arg(3)==""?0:Loc(3));
                case "expeditions":
                    string owner=Arg(1)==""?S.Player:NationAt(1).Tag;
                    var aid=Game.Active.SelectMany(side=>side.Armies.Where(u=>u.Host!="" &&
                        (owner=="" || owner==side.Tag || owner==u.Host)).Select(u=>new{side.Tag,u.Id,u.Name,u.Host,
                        opponent=u.Theatre,u.Divisions,u.At,u.Front,u.To,u.Arrive,u.Route,arrived=u.At==u.Front,blocked=u.At!=u.Front && u.Route.Count==0})).ToArray();
                    return Reply.Yes(aid.Length==0?"暂无跨国协防部队":string.Join("\n",aid.Select(d=>
                        $"{d.Tag} #{d.Id} → {d.Host}   {d.Divisions} 师  {Map[d.At].Name} → {Map[d.Front].Name}   "+(d.arrived?"到达":d.blocked?"道路中断":"在途"))),aid);
                case "ally":return Game.Ally(Me,NationAt(1));
                case "pact":return Game.Pact(Me,NationAt(1));
                case "guarantee":return Game.Guarantee(Me,NationAt(1));
                case "access":return Game.Access(Me,NationAt(1));
                case "leave":
                    if(Me.AtWar || Me.Bloc=="")return Reply.No("需要处于和平时期且已加入阵营");
                    Me.Bloc="";return Reply.Yes("已退出当前阵营");
                case "justify":return Game.Justify(Me,NationAt(1));
                case "war" or "declare":return Game.Declare(Me,NationAt(1));
                case "peace":return Game.Peace(Me,NationAt(1));
                case "whitepeace" or "wp":return _args.Length==3?Game.Peace(NationAt(1),NationAt(2),true):Game.Peace(Me,NationAt(1),true);
                case "annex":
                    var winner=_args.Length>2?NationAt(2):Me;
                    if(Key(1)=="all")
                    {
                        if(!winner.Active)return Reply.No("接收国必须处于活动状态");
                        var others=Game.Active.Where(q=>q!=winner).ToArray();
                        int merged=others.Count(country=>Game.Annex(winner,country).Ok);
                        return Reply.Yes($"{winner.Name}合并 {merged} 个政权");
                    }
                    return Game.Annex(winner,NationAt(1));
                case "release":return Game.Release(Me,NationAt(1));
                case "setcontroller" or "setowner":return Game.SetArea(NationAt(1),Loc(2),verb=="setowner");
                case "leaders" or "generals" or "leader" or "general" or "assign" or "unassign" or "promote"
                    or "ability" or "abilities" or "group" or "order" or "line" or "stance" or "rename"
                    or "unit" or "cp" or "command_power":return StaffDesk(verb);
                case "move" or "attack" or "support" or "front" or "plan" or "land":return Game.Direct(Me,Number(1,1),verb,Loc(2));
                case "execute" or "auto" or "stop" or "hold":return Game.Direct(Me,Number(1,1),verb);
                case "split":return Game.Split(Me,Number(1,1));
                case "merge":return Game.Merge(Me,Number(1,1),Number(2,1));
                case "replacements":
                    return Game.SetReplacements(Me,ListOfUnits(1),One(2,"first","standard","hold"));
                case "deficits":
                    var equipmentCountry=NationAt(1,Game.Player);
                    var shortage=Simulation.Missing(equipmentCountry.Armies);
                    return Reply.Yes($"{equipmentCountry.Name}   缺员 {shortage.Men:N0}    步兵装备 {shortage.Weapons:N0}    坦克 {shortage.Tanks:N0}    车辆 {shortage.Trucks:N0}",
                        new{shortage,units=equipmentCountry.Armies.Select(u=>new{u.Id,u.Name,u.Replacement,u.Kit,u.Rifles,u.ArmorFleet,u.MotorPool,
                            missing=Simulation.Missing([u])}).ToArray()});
                case "priority":Me.Priority=Key(1)=="off"?0:Loc(1);return Reply.Yes("主攻目标 · "+(Me.Priority==0?"无":Map[Me.Priority].Name));
                case "posture":Me.Posture=One(1,"hold","rapid","balanced","cautious");return Reply.Yes("全军姿态 · "+Me.Posture);
                case "transports":
                    var flag=NationAt(1,Game.Player);
                    var atSea=Game.TroopPassages(flag).ToArray();
                    return Reply.Yes($"{flag.Name}    可用运输船 {flag.Convoys:0} 艘    运兵占用 {Simulation.CommittedHulls(flag):0} 艘"+
                        string.Concat(atSea.Select(r=>$"\n#{r.Id} {r.Name}   {Map[r.From].Name} → {Map[r.To].Name}   "+
                        $"{r.Ships} 艘    {r.Status}    {(r.AtSea?Format(r.Arrival):r.Days+" 天")}    沿途威胁 {r.Danger:P0}")),
                        new{free=flag.Convoys,assigned=Simulation.CommittedHulls(flag),trips=atSea});
                case "crossings":
                    var sailing=Game.Crossings(NationAt(1,Game.Player)).ToArray();
                    return Reply.Yes(sailing.Length==0?"目前没有登陆计划":string.Join("\n",sailing.Select(p=>
                        $"#{p.Unit}   {Map[p.From].Name} → {Map[p.To].Name}   {p.Status}   准备 {p.Preparation:P0}   最弱海区 "+
                        (p.Hazard<0?"未通航":Game.MaritimeName(p.Hazard))+$"   制海 {p.Security:P0}")),sailing);
                case "blockade":
                    var dock=NationAt(1,Game.Player);
                    return Reply.Yes($"{dock.Name}   海运可达 {dock.SeaAccess:P0}   封锁 {dock.Blockade:P0}   断运压力 {dock.MaritimeStress:P0}"+
                        string.Concat(dock.Approaches.OrderByDescending(t=>t.Traffic).Select(p=>
                        $"\n{Game.MaritimeName(p.Zone)}   份额 {p.Traffic:P0}   遭拦截 {p.Blocked:P0}   损失 {p.Lost:0.0} 艘")),
                        new{dock.Tag,dock.SeaAccess,dock.Blockade,dock.MaritimeStress,dock.Approaches});
                case "airbases" or "wing" or "airwings" or "sorties" or "aircover":return AirDesk(verb);
                case "air" or "navy":
                    if(Arg(1)=="")
                    {
                        var service=Me;
                        if(verb=="air")return Reply.Yes($"可用飞机 {Simulation.ReadyPlanes(service):N0}/{service.Aircraft:N0} · 机组 {service.Crews:N0} · 场站容量 {Simulation.AirCapacity(service):N0}",
                            new {service.AirMission,service.AirTarget,service.Aircraft,service.Crews,service.AirLosses,
                                intake=Simulation.CrewIntake(service),capacity=Simulation.AirCapacity(service),
                                ready=Simulation.ReadyPlanes(service),service.FuelFulfilled});
                        return Reply.Yes($"舰队 {service.Ships:0} · 运输船 {service.Convoys:0} · 海运可达率 {service.SeaAccess:P0}",
                            new {service.SeaMission,service.SeaTarget,service.Ships,service.Convoys,service.NavalLosses,
                                service.SeaAccess,zone=Game.TargetSea(service)?.Code,range=Simulation.AmphibiousRange(service)});
                    }
                    if(verb=="navy" && Arg(2)!="" && Oceans.Zone(Arg(2)) is {} water)
                        return Game.SetNavalTask(Me,Key(1),0,water.Id);
                    int dest=Arg(2)==""?0:Loc(2);
                    if(verb=="air"){Me.AirMission=One(1,"support","superiority","bomb","reserve");Me.AirTarget=dest;}
                    else return Game.SetNavalTask(Me,Key(1),dest);
                    return Reply.Yes("任务已更新 · "+Key(1)+(dest==0?"":" → "+Map[dest].Name));
                case "delegate":
                    bool old=Me.Decisions.Contains("delegate"),next=Toggle(1,old);
                    if(old && !next)Me.Decisions.Remove("delegate");
                    if(!old && next)Me.Decisions.Add("delegate");
                    return Reply.Yes(next?"自动作战已开启，手动命令仍然优先":"仅自动防御，进攻由玩家下令");
                case "ai":
                    if(_args.Length>1 && Key(1) is not ("on" or "off" or "1" or "0"))
                    {
                        var targetAi=NationAt(1);targetAi.Auto=Toggle(2,targetAi.Auto);
                        return Reply.Yes(targetAi.Name+(targetAi.Auto?" AI 开启":" AI 关闭"));
                    }
                    S.GlobalAI=Toggle(1,S.GlobalAI);return Reply.Yes(S.GlobalAI?"全局 AI 已启用":"全局 AI 已禁用");
                case "allowdiplo" or "ad" or "nocb" or "yesman":
                    S.FreeDiplomacy=Toggle(1,S.FreeDiplomacy);return Reply.Yes("自由外交 "+S.FreeDiplomacy);
                case "instantconstruction" or "ic":
                    S.InstantBuild=Toggle(1,S.InstantBuild);return Reply.Yes("本国快速建设与研究 "+S.InstantBuild);
                case "fow":S.Fog=Toggle(1,S.Fog);return Reply.Yes("地图情报限制 "+S.Fog);
                case "godmode":
                    S.ProtectGround=Toggle(1,S.ProtectGround);
                    if(!S.ProtectGround)S.FreeDiplomacy=S.InstantBuild=S.FastTraining=S.InstantResearch=false;
                    return Reply.Yes("本国陆上交战伤亡豁免 "+S.ProtectGround);
                case "instanttraining":S.FastTraining=Toggle(1,S.FastTraining);return Reply.Yes("本国快速训练 "+S.FastTraining);
                case "research_on_icon_click":S.InstantResearch=Toggle(1,S.InstantResearch);return Reply.Yes("点选即研究 "+S.InstantResearch);
                case "unlock":return Game.Unlock(Me,Key(1));
                case "ai_invasion":S.InvasionAI=Toggle(1,S.InvasionAI);return Reply.Yes("自动登陆 "+S.InvasionAI);
                case "forced_ai":
                    var countryAI=NationAt(1);countryAI.Auto=Toggle(2,countryAI.Auto);
                    return Reply.Yes($"{countryAI.Name} AI {countryAI.Auto}");
                case "tdebug":S.DebugMap=Toggle(1,S.DebugMap);return Reply.Yes("地图调试 "+S.DebugMap);
                case "cheats":
                    var switches=new Dictionary<string,bool> { ["allowdiplo"]=S.FreeDiplomacy,["instantconstruction"]=S.InstantBuild,
                        ["instanttraining"]=S.FastTraining,["research_on_icon_click"]=S.InstantResearch,
                        ["godmode"]=S.ProtectGround,["tdebug"]=S.DebugMap,
                        ["ai_invasion"]=S.InvasionAI,["ai"]=S.GlobalAI,["fow"]=S.Fog };
                    return Reply.Yes(string.Join("\n",switches.Select(p=>p.Key+"   "+(p.Value?"on":"off"))),switches);
                case "add_equipment" or "ae":
                    return Game.AdjustStock(Me,EquipmentCode(Key(2)),Number(1,-100000000,100000000));
                case "ale" or "add_latest_equipment":
                    int n=Number(1,1,1000000,1000);foreach(var good in new[]{"guns","tanks","trucks","planes"})Me.AddStock(good,n);
                    return Reply.Yes("已增加 "+n+" 套装备");
                case "manpower" or "pp" or "political_power" or "xp" or "st" or "ws" or "fuel":
                    int amount=Number(1,-10000000,100000000,verb=="manpower"?100000:verb=="fuel"?5000:100);
                    switch(verb)
                    {
                        case "manpower": Me.Reserves=Math.Max(0,Me.Reserves+amount); break;
                        case "pp" or "political_power": Me.Power=Limit(Me.Power+amount,0,600);break;
                        case "xp": Me.Experience=Limit(Me.Experience+amount,0,500);break;
                        case "st": Me.Stability=Limit(Me.Stability+amount,0,100);break;
                        case "ws": Me.Support=Limit(Me.Support+amount,0,100);break;
                        case "fuel": Me.Fuel=Math.Max(0,Me.Fuel+amount);break;
                    }
                    return Reply.Yes("已修改 · "+verb,Facts(Me));
                default:return Brief(verb);
            }
        }
        catch(Exception e) when(e is ArgumentException or InvalidOperationException or KeyNotFoundException or IOException
            or FormatException or System.Text.Json.JsonException or InvalidDataException or UnauthorizedAccessException or OverflowException)
        {return Reply.No(e.Message);}
    }

    private Reply CancelOrder()
    {
        var c=Me;
        switch(Key(1))
        {
            case "train":return Game.CancelRecruit(c,Number(2,1)-1);
            case "research":return Game.CancelProject(c,Key(2));
            case "build":c.Building.RemoveAt(Number(2,1,c.Building.Count)-1);break;
            case "justify":
                var country=NationAt(2);
                if(S.Orders.RemoveAll(o=>o.Target==country.Tag && o.Side==c.Tag)==0)return Reply.No("没有对应准备命令");
                break;
            case "deal":
                var agreements=S.Agreements.Where(r=>r.A==c.Tag||r.B==c.Tag).ToList();
                var deal=agreements[Number(2,1,agreements.Count)-1];
                if(deal.Kind is "pact" or "truce")return Reply.No("不能单方面取消有效条约");
                Game.Cancel(deal);break;
            default:return Reply.No("请指定要取消的队列类型");
        }
        return Reply.Yes("已取消该项目");
    }

    // Bare limits keep their historical unit of days. Explicit hours let
    // callers put the very same bound on an unconditional step or a wait.
    private int Duration(int n,int days,bool allowZero=false)
    {
        string token=Key(n);
        if(!token.EndsWith('h'))return Number(n,allowZero?0:1,36525,days)*24;
        if(!int.TryParse(token[..^1],NumberStyles.None,CultureInfo.InvariantCulture,out int hours) ||
            hours<(allowZero?0:1) || hours>876600)throw new ArgumentException("请输入有效小时数，如 6h");
        return hours;
    }

    private Reply Step(int hours,int severity=5)
    {
        if(hours<0 || hours>876600)return Reply.No("只能向前推进，单次上限为 36525 天");
        int first=S.NextNotice;
        int stop=first;
        var taken=Game.AdvanceHours(hours,severity>4?null:sim=>
        {
            if(sim.S.NextNotice==stop)return false;
            int low=stop;stop=sim.S.NextNotice;
            for(int j=sim.S.News.Count-1;j>=0 && sim.S.News[j].Id>=low;j--)
                if(sim.S.News[j].Severity>=severity)return true;
            return false;
        });
        return Reply.Yes($"推进 {Elapsed(taken)} · {Game.Timestamp} · {S.News.Count(n=>n.Id>=first)} 条要闻",
            new { days=taken/24,hours=taken,date=Game.Today,Game.Hour,Game.Timestamp, tension=Math.Round(S.Tension,1),wars=Game.Fighting.Count(),S.Ending,S.EndDay,
                headlines=S.News.Where(n=>n.Id>=first && n.Severity>=2).TakeLast(24).Select(n=>new{n.Id,n.Day,n.Hour,n.Title,n.Topic}),
                agenda=S.Choices.Where(q=>q.Tag==S.Player),player=Game.Player==null?null:Facts(Game.Player)});
    }
}

public sealed partial class Simulation
{
    public Result SetArea(Country c,int id,bool owner)
    {
        return Reassign(c,[id],owner);
    }
}

