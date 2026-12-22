using static IronFront.Core.Catalog;
namespace IronFront.Core;

/// <summary>Stable, serializable views shared by the terminal and the in-game console.</summary>
public sealed record Reply(bool Ok,string Message,object? Data=null)
{
    public static Reply Yes(string message,object? data=null)=>new(true,message,data);
    public static Reply No(string message)=>new(false,message);
    public static implicit operator Reply(Result r)=>new(r.Ok,r.Message);
}

public sealed partial class Desk
{
    public Simulation Game { get; private set; }
    private GameState S=>Game.S;
    private string[] _args=[];
    private string Arg(int n,string fallback="") => _args.Length>n?_args[n]:fallback;
    private string Key(int n,string fallback="") => Arg(n,fallback).ToLowerInvariant();
    private Country Me => Game.Player is { Active:true } c?c:throw new ArgumentException("请用 tag 选择仍在运作的政权");
    private Country NationAt(int n,Country? fallback=null)
    {
        if(_args.Length<=n && fallback!=null)return fallback;
        string tag=Arg(n).ToUpperInvariant();
        if(S.Countries.TryGetValue(tag,out var c))return c;
        return S.Countries.Values.FirstOrDefault(c=>c.Name==tag)??throw new ArgumentException("未知政权，请使用 nations 查看代号");
    }
    private int Number(int n,int min=0,int max=10000000,int? fallback=null)
    {
        if(_args.Length<=n && fallback.HasValue)return fallback.Value;
        if(!int.TryParse(Arg(n).TrimStart('#'),out int x)||x<min||x>max)
            throw new ArgumentException($"第 {n} 项参数应在 {min} 至 {max} 之间");
        return x;
    }
    private int Loc(int n)
    {
        int i=Find(Arg(n),S.Player);
        if(i==0)throw new ArgumentException("未知地区，请使用 find 搜索名称或编号");
        return i;
    }
    private string One(int n,params string[] valid) => valid.Contains(Key(n))?Key(n):
        throw new ArgumentException("可用参数 "+string.Join(" / ",valid));
    private static int I(double d) => (int)Math.Round(d);
    public Desk(Simulation game,string? folder=null)
    {
        Game=game;DirectoryPath=folder??SharedPath();
    }
    public string DirectoryPath {get;}
    public static string SharedPath()
    {
        string? custom=Environment.GetEnvironmentVariable("IRONFRONT_SAVE_DIR");
        if(!string.IsNullOrWhiteSpace(custom))return Path.GetFullPath(custom);
        string data=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if(OperatingSystem.IsWindows())data=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        else if(OperatingSystem.IsMacOS())data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Library","Application Support");
        return Path.Combine(data,OperatingSystem.IsLinux()?"godot":"Godot","app_userdata","IronFront","saves","v2");
    }
    public string PathFor(string slot)
    {
        if(string.IsNullOrWhiteSpace(slot)|| slot.Length>72 || slot.Any(ch=>!char.IsLetterOrDigit(ch) && ch!='_' && ch!='-'))
            throw new ArgumentException("存档名只能使用文字、数字、下划线和连字符");
        return Path.Combine(DirectoryPath,slot+".save.json");
    }
    public string[] Saves()=>!Directory.Exists(DirectoryPath)?[]:Directory.GetFiles(DirectoryPath,"*.save.json")
        .OrderByDescending(File.GetLastWriteTimeUtc).Select(p=>Path.GetFileName(p)[..^10]).ToArray();

    public static readonly Dictionary<string,string[]> Topics = new()
    {
        ["世界"]=["status [TAG]","nations [all]","state","wars","battles","news [N] [TAG]","archive [关键词…]","clip ID","unclip ID","clips [关键词…]","article ID","history [N]","why [TAG]","objectives 敌方代号 [我方代号]","operations [TAG]","occupation [local|standard|guard]","relations [TAG]","map [TAG]","find 名称","province ID","path 起点 终点"],
        ["地图"]=["tile 地块","neighbors 地块","nearby 地块 [公里]","distance 起点 终点","districts [TAG]","district 省名或地块","tiles 省名或地块","catchment 城市","ports [TAG]","border TAG [TAG]"],
        ["时间"]=["observe","tag TAG","step [天数]","until YYYY-MM-DD","next [重要度] [最多天数]","new [seed] [TAG]","saves","save [名称]","load [名称]","check"],
        ["内政"]=["agenda","decide ID a|b","focus [ID|cancel]","tech","research ID","cancel research ID","law economy|draft 等级","doctrine 机动|筑垒|纵深|制海|步兵|游击","production [步兵% 装甲% 运输% 战机%]","industry","build 类型 地块 [数目]","cancel build 序号","prioritize 序号","train 编制 [师数] [地块]","cancel train 序号","suppliers oil|steel|rubber","corridors [TAG|all]","trade TAG oil|steel|rubber 数量","aid TAG 物资 数量","deals","cancel deal 序号"],
        ["外交"]=["improve TAG","guarantee TAG","ally TAG","access TAG","pact TAG","justify TAG","declare TAG","peace TAG","embargo TAG","cancel justify TAG","leave"],
        ["指挥"]=["leaders [TAG]","leader 军官号 [TAG]","assign 军号列表 军官号","unassign 军号列表","promote 军官号","ability 军官号 march|stand|assault|rally","abilities","group 军官号 指令 [地块]","order 军号列表 指令 [地块]","line 军号列表 起点 终点","stance 军号列表 rapid|balanced|cautious","rename 军号 新名","unit 军号","cp 数量"],
        ["军事"]= ["armies [TAG]","move 军号 地块","attack 军号 地块","front 军号 地块","plan 军号 地块","execute 军号","land 军号 敌港","hold 军号","auto 军号","split 军号","merge 军号 军号","priority 地块|off","posture rapid|balanced|hold|cautious","air support|superiority|bomb|reserve [地块]","navy escort|raid|supremacy|reserve [海区|地块]","seas [海区]","searoute 起点 终点 [TAG]","delegate [on|off]","ai [TAG]"],
        ["沙盒"]=["annex TAG [目标接收国]","release TAG","setcontroller TAG 地块","add_equipment 数量 物资","manpower 数量","pp 数量","xp 数量","st 数量","ws 数量","fuel 数量","research all","instantconstruction","allowdiplo","whitepeace TAG","fow","godmode off"]
    };
    public object Facts(Country c) => new {
        c.Tag,c.Name,c.Active,c.Government,c.Bloc,c.Overlord,c.Defeated,c.DefeatedDay,c.Auto,c.Capital,
        capitalName=Map[c.Capital].Name,c.Doctrine,c.Posture,c.Rivals,c.Guarantees,c.Policies,c.Technologies,
        territories=Game.Lands(c.Tag).Count,stability=I(c.Stability),support=I(c.Support),pp=I(c.Power),
        cp=I(c.CommandPower),xp=I(c.Experience),manpower=I(c.Reserves),deployed=I(c.Fielded),losses=I(c.Losses),divisions=c.Divisions,
        readiness=Math.Round(c.Readiness,3),supply=Math.Round(c.Supply,3),casualtyFatigue=Math.Round(c.Fatigue,2),
        c.Economy,c.Conscription,c.Factories,c.Mills,yards=I(c.Yards),c.Production,efficiency=Math.Round(c.Efficiency,3),
        stock=new {guns=I(c.Guns),tanks=I(c.Tanks),trucks=I(c.Trucks),fuel=I(c.Fuel),planes=I(c.Aircraft),
            ships=I(c.Ships),convoys=I(c.Convoys),steel=I(c.Steel),rubber=I(c.Rubber)},
        output=Simulation.Output(c).Select(x=>Math.Round(x,2)),c.AirMission,c.AirTarget,readyPlanes=Simulation.ReadyPlanes(c),airCapacity=Simulation.AirCapacity(c),c.Crews,c.SeaMission,c.SeaTarget,c.Occupation,c.SecurityNeed,c.SecurityFraction,c.OccupiedPopulation,
        c.Focus,c.FocusProgress,c.ResearchSlots,c.Studies,c.Building,c.Recruits,c.Priority,c.Plan,c.PlanReason,c.Aim,
        c.VictoryLoss,breakPoint=Game.BreakingPoint(c),c.Decisions };
    private Reply Summary(Country? c)
    {
        if(c==null)return Reply.Yes($"全球观察 · {Game.Today} · {Game.Active.Count()} 个政权 · {Game.Fighting.Count()} 组交战 · 紧张度 {S.Tension:0}%",
            new {date=Game.Today,S.Seed,S.Day,S.Tension,S.Player,S.GlobalAI,S.WorldWarDay,S.Ending,S.EndDay,S.Displaced,
                active=Game.Active.Count(),wars=Game.Fighting.Select(w=>new{w.Id,w.A,w.B,w.Start,w.Reason,w.Occupied}),
                greatPowers=S.Countries.Values.Where(c=>c.Def.GreatPower).Select(x=>new{x.Tag,x.Name,x.Active,x.Divisions,x.Mills,x.Bloc})});
        return Reply.Yes($"{c.Name}  {c.Tag} · {c.Divisions} 师，后备 {c.Reserves:N0}，军工厂 {c.Mills}，稳定 {c.Stability:0}% · {c.Plan}",Facts(c));
    }
    public object Area(int id)
    {
        var p=Map[id];var r=Game.R(id);var c=Game.Controller(id);
        return new {id,p.Name,p.District,p.DistrictName,p.Hub,p.IsHub,p.Coastal,core=p.Tag,r.Owner,r.Control,p.Terrain,p.Value,p.Port,p.River,p.Adjacent,
            p.Longitude,p.Latitude,r.Rail,r.Industry,r.Arsenal,r.Airfield,portLevel=r.Port,
            r.Fort,r.Flak,r.Radar,r.Refinery,r.Damage,r.Resistance,r.Entrenchment,resources=Deposits[id],extracted=Game.Accessible(id),through=Game.Passing(id),
            corridors=Departures[id].Concat(Junctions[id]).Select(x=>x.Name),
            weather=Game.Weather(id),supply=Math.Round(Game.SupplyAt(c,id),3),
            orders=c.Armies.Where(a=>a.At==id).Select(a=>new{a.Id,a.Divisions,a.Type,a.Order}),
            battles=S.Battles.Where(b=>b.To==id)};
    }
    private Reply Province(int i)
    {
        var r=Game.R(i);var p=Map[i];
        return Reply.Yes($"#{i} {p.Name}（{p.DistrictName}） · {Name(r.Control)}控制 · {p.Terrain}，{Game.Weather(i)} · 铁路 {r.Rail}，要塞 {r.Fort} · 日产 {Game.Accessible(i).Summary} · 相邻 {string.Join(',',p.Adjacent)}",Area(i));
    }
    private Reply ProgramsView(bool focus)
    {
        var c=Me;
        var lib=focus?Simulation.Focuses:Simulation.Techs;
        var entries=lib.Values.Select(p=>new {p.Id,p.Name,p.Group,p.Days,p.Needs,p.Effect,
            unlocked=c.Has(p.Id),available=p.Available(c),
            progress=focus?(c.Focus==p.Id?c.FocusProgress:0):c.Studies.Find(t=>t.Id==p.Id)?.Progress??0}).ToArray();
        return Reply.Yes(string.Join("  ",entries.Where(t=>t.available).Select(t=>t.Id+" "+t.Name)),entries);
    }
    private Reply Industry()
    {
        var c=Me;
        return Reply.Yes($"建设产能 {Game.CivilCapacity(c):0.0} · 工程 {c.Building.Count} · 训练 {c.Recruits.Count}",new
        {
            c.Factories,c.Mills,c.Yards,construction=Game.CivilCapacity(c),c.Building,c.Recruits,c.Production,
            output=Simulation.Output(c),c.Efficiency,c.FactoryFlow,c.TradeSlots,c.Imports,c.Exports,c.Consumption,c.FuelFulfilled,oilRisk=Simulation.OilRisk(c),
            resources=Simulation.Raw.Select(x=>new {id=x,stock=c.Stock(x),supply=Simulation.Extraction(c,x),demand=Simulation.Demand(c,x)}),
            buildings=Simulation.Buildings.Values,templates=Simulation.Divisions
        });
    }

    private Reply Brief(string verb)
    {
        Country? side=_args.Length>1 && verb is "status" or "why" or "explain" or "operations" or "relations" or "armies" or "map" ? NationAt(1) : Game.Player;
        switch(verb)
        {
            case "help" or "?" or "commands":
                if(_args.Length>1 && Topics.TryGetValue(Arg(1),out var topic))return Reply.Yes(string.Join("\n",topic),topic);
                return Reply.Yes(string.Join("\n",Topics.Select(p=>p.Key+"   "+string.Join("  ·  ",p.Value))),Topics);
            case "status" or "info":return Summary(side);
            case "state":return Reply.Yes("完整推演状态",S);
            case "nations" or "countries":
                var roster=S.Countries.Values.Where(c=>c.Active||Key(1)=="all").ToArray();
                return Reply.Yes(string.Join("  ",roster.Select(c=>c.Tag+" "+c.Name)),roster.Select(c=>new{c.Tag,c.Name,c.Bloc,c.Government,c.Active,c.Capital,c.Rivals,c.Divisions,c.Mills}));
            case "map":
                var list=(side==null && Arg(1)==""?Map.Skip(1).Select(p=>p.Id):Game.Lands((side??Me).Tag)).ToArray();
                return Reply.Yes($"陆地区域 {list.Length}",list.Select(i=>new {id=i,Map[i].Name,core=Map[i].Tag,Game.R(i).Control,Game.R(i).Owner,Map[i].Value,Map[i].Terrain,Map[i].X,Map[i].Y,Map[i].Adjacent,Map[i].Port}));
            case "province" or "region" or "show" or "tile" or "cell": return Province(Loc(1));
            case "district" or "districts" or "tiles" or "cells" or "catchment" or "neighbors" or "adjacent"
                or "nearby" or "distance" or "border" or "ports": return Survey(verb);
            case "find":
                var matches=Map.Skip(1).Where(p=>p.Name.Contains(Arg(1)) || p.Province==Arg(1) || p.Tag==Arg(1).ToUpperInvariant()).Take(150).ToArray();
                return Reply.Yes(string.Join("  ",matches.Select(p=>$"#{p.Id} {p.Name}")),matches.Select(p=>new {p.Id,p.Name,p.Tag,Game.R(p.Id).Control,p.Port}));
            case "path":
                var route=Game.Route(Me,Loc(1),Loc(2),true);
                return route.Count>0?Reply.Yes(string.Join(" → ",route.Select(i=>Map[i].Name)),route):Reply.No("路线不可达");
            case "seas" or "sea":
                if(Arg(1)=="")
                    return Reply.Yes(string.Join("   ",Oceans.Waters.Select(z=>z.Code+" "+z.Name)),Oceans.Waters);
                var area=Oceans.Zone(Arg(1))??throw new ArgumentException("未知海区，请用 seas 查询代号");
                var squadrons=Game.AtSea(area.Id).Select(n=>new{n.Tag,n.Name,power=Game.LocalPower(n,area.Id),
                    share=n.FleetShare[area.Id],n.SeaMission}).ToArray();
                return Reply.Yes(area.Name+"  "+string.Join("   ",squadrons.Select(q=>$"{q.Name} {q.power:0.0}")),new
                {
                    area,squadrons,
                    neighbors=Oceans.Lanes.Where(p=>p.From==area.Id || p.To==area.Id).Select(p=>new {
                        next=Oceans.Waters[p.From==area.Id?p.To:p.From].Code,gate=p.Lock==0?"":Map[p.Lock].Name,
                        controller=p.Lock==0?"":Game.R(p.Lock).Control,km=p.Km}),
                    battles=S.SeaBattles.Where(b=>b.At==area.Id)
                });
            case "searoute":
                var captain=Arg(3)==""?Me:NationAt(3);
                var from=Oceans.Zone(Arg(1))??throw new ArgumentException("未知起点海区");
                var to=Oceans.Zone(Arg(2))??throw new ArgumentException("未知终点海区");
                var proposed=Game.SeaRoute(captain,from.Id,to.Id).Select(i=>Oceans.Waters[i]).ToArray();
                return proposed.Length==0?Reply.No("航道被封锁"):Reply.Yes(string.Join(" → ",proposed.Select(q=>q.Name)),proposed);
            case "objectives":
                var opponent=NationAt(1);
                var planner=_args.Length>2?NationAt(2):Me;
                var ranked=Game.Objectives(planner,opponent).Take(20).ToArray();
                return Reply.Yes(ranked.Length==0?"没有可达的经济目标":string.Join("\n",ranked.Select(o=>
                    $"{o.Score:0.0} · #{o.At} {o.Name} · {o.Reason}")),ranked);
            case "occupation":
                if(Arg(1)!="")return Game.AssignGuards(Me,Key(1));
                return Reply.Yes($"守备任务 {Me.Occupation} · 占用野战兵力 {Me.SecurityFraction:P1}",new
                {
                    Me.Occupation,Me.SecurityNeed,Me.SecurityFraction,Me.OccupiedPopulation,
                    districts=Game.Lands(Me.Tag).Where(i=>Game.R(i).Owner!=Me.Tag).Select(i=>new {
                        id=i,Map[i].Name,Game.R(i).Owner,Game.R(i).Damage,Game.R(i).Resistance
                    }).OrderByDescending(x=>x.Resistance)
                });
            case "operations":
                var command=side??Me;
                var plans=Game.Fighting.Where(w=>w.Involves(command.Tag)).Select(w=>w.For(command.Tag)).Where(x=>x.Active).ToArray();
                return Reply.Yes(plans.Length==0?"暂无集中进攻计划":string.Join("\n",plans.Select(op=>
                    $"{op.Stage} {op.Preparation:P0} · {Game.At(op.Staging)} → {Game.At(op.Goal)} · {op.Reason}")),Game.OperationsOf(command));
            case "why" or "explain":
                var c=side??Me;
                return Reply.Yes(c.Plan+" · "+c.PlanReason,new{c.Plan,c.Aim,c.PlanReason,c.Pressure,c.LastAction,operations=Game.OperationsOf(c),alternatives=Game.Assess(c)});
            case "armies" or "army":
                var units=(side??Me).Armies;
                return Reply.Yes(string.Join("  ",units.Select(a=>$"#{a.Id} {a.Divisions}师 {Map[a.At].Name}")),units);
            case "relations":
                var diplomat=side??Me;
                return Reply.Yes($"{diplomat.Name}外交关系",new{diplomat.Bloc,diplomat.Trust,diplomat.Rivals,diplomat.Guarantees,
                    neighbors=Game.Neighbors(diplomat.Tag),relations=S.Agreements.Where(x=>x.A==diplomat.Tag||x.B==diplomat.Tag),
                    justifications=S.Orders.Where(x=>x.Side==diplomat.Tag || x.Target==diplomat.Tag)});
            case "news":
                int n=Number(1,1,1000,8);
                var news=S.News.AsEnumerable().Reverse().Where(x=>Arg(2)=="" || x.Actor==Arg(2).ToUpperInvariant() || x.Other==Arg(2).ToUpperInvariant()).Take(n).ToList();
                return Reply.Yes(string.Join("\n",news.Select(e=>$"#{e.Id} {Format(e.Day)}  {e.Title}")),news);
            case "clip":case "unclip":return Game.Clip(Number(1,1),verb=="clip");
            case "archive":case "clips":
                var items=Game.Archive(string.Join(' ',_args.Skip(1)),verb=="clips"?4:0).Take(250).ToList();
                return Reply.Yes(items.Count==0?"无匹配电讯":string.Join("\n",items.Select(e=>
                    $"#{e.Id}  {Format(e.Day)}  {e.Category}  {e.Title}")),items);
            case "article":
                var notice=S.News.Find(p=>p.Id==Number(1,1));
                return notice==null?Reply.No("没有这期报纸"):Reply.Yes(notice.Title+"\n"+notice.Text,notice);
            case "wars":
                var wars=Key(1)=="all"?S.Wars:Game.Fighting.ToList();
                return Reply.Yes(string.Join("  ",wars.Select(w=>$"#{w.Id} {w.A}—{w.B}")),wars);
            case "battles":
                return Reply.Yes(string.Join("  ",S.Battles.Select(b=>$"{b.Attacker} → {Map[b.To].Name} {b.Progress:P0}")),S.Battles);
            case "corridors":
                string filter=Key(1)=="all"?"":Arg(1)==""?S.Player:NationAt(1).Tag;
                var lines=Corridors.Where(p=>filter=="" || filter==p.Tag).Select(p=>new {
                    p.Name,p.Tag,p.Source,p.Hubs,p.Goods,p.Gross,efficiency=Game.Throughput(p)
                }).ToArray();
                return Reply.Yes(string.Join("\n",lines.Select(p=>
                    $"{p.Tag} {p.Name} · {Game.At(p.Source)} → {string.Join(" → ",p.Hubs.Select(Game.At))} · {Simulation.Goods(p.Goods)} {p.Gross*p.efficiency:0.#}/{p.Gross:0.#}")),lines);
            case "suppliers":
                var suppliers=Game.Suppliers(Me,One(1,"oil","steel","rubber")).ToArray();
                return Reply.Yes(string.Join("\n",suppliers.Select(t=>
                    $"{t.Tag} {t.Name} · {t.Route} {t.Efficiency:P0} 可供 {t.Offered:0.0}"+(t.Existing?" · 合同中":""))),suppliers);
            case "deals":
                var deals=S.Agreements.Where(r=>side==null || r.A==side.Tag || r.B==side.Tag).Select((r,i)=>new{number=i+1,deal=r});
                return Reply.Yes(string.Join("\n",deals.Select(p=>$"{p.number}. {p.deal.Kind} {p.deal.A} {p.deal.B} {p.deal.Goods} {p.deal.Route} 实收 {p.deal.Delivered:0.#}/{p.deal.Amount:0.#}")),deals);
            case "agenda" or "decisions":
                var topics=S.Choices.Where(i=>i.Tag==S.Player).Select(i=>new{i.Id,i.Tag,i.At,i.Key,i.Other,deadline=Format(i.Expire),decision=Simulation.Dilemmas[i.Key]});
                return Reply.Yes(string.Join("\n",topics.Select(t=>$"#{t.Id} {t.decision.Title}  A {t.decision.First}  B {t.decision.Second}")),topics);
            case "history":return Reply.Yes($"共 {S.History.Count} 个月度快照",S.History.TakeLast(Number(1,1,360,12)));
            case "industry" or "queue":return Industry();
            case "saves":return Reply.Yes(string.Join("  ",Saves()),Saves());
            default: return Reply.No("未知命令，请使用 help");
        }
    }
}

