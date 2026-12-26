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

    public object Facts(Country c) => new {
        c.Tag,c.Name,c.Active,c.Government,c.Bloc,c.Overlord,c.Popularity,c.Autonomy,c.Defeated,c.DefeatedDay,c.Auto,c.Capital,
        capitalName=Map[c.Capital].Name,c.GovernmentAt,seatName=Map[c.GovernmentAt].Name,c.Column,c.Doctrine,c.Posture,c.Rivals,c.Guarantees,c.Technologies,
        territories=Game.Lands(c.Tag).Count,stability=I(c.Stability),support=I(c.Support),pp=I(c.Power),
        cp=I(c.CommandPower),xp=I(c.Experience),manpower=I(c.Reserves),pending=I(Math.Max(0,c.DraftBalance)),overQuota=I(Math.Max(0,-c.DraftBalance)),deployed=I(c.Fielded),losses=I(c.Losses),divisions=c.Divisions,
        readiness=Math.Round(c.Readiness,3),supply=Math.Round(c.Supply,3),casualtyFatigue=Math.Round(c.Fatigue,2),
        c.Economy,c.Conscription,c.Factories,c.Mills,yards=I(c.Yards),c.Production,efficiency=Math.Round(c.Efficiency,3),
        stock=new {guns=I(c.Guns),tanks=I(c.Tanks),trucks=I(c.Trucks),fuel=I(c.Fuel),planes=I(c.Aircraft),
            ships=I(c.Ships),convoys=I(c.Convoys),steel=I(c.Steel),rubber=I(c.Rubber),coal=I(c.Coal)},
        output=Simulation.Output(c).Select(x=>Math.Round(x,2)),c.AirMission,c.AirTarget,c.Wings,readyPlanes=Simulation.ReadyPlanes(c),airCapacity=Simulation.AirCapacity(c),c.Crews,c.SeaMission,c.SeaTarget,c.Blockade,c.SeaAccess,c.MaritimeStress,c.Occupation,c.SecurityNeed,c.SecurityFraction,c.OccupiedPopulation,
        c.ResearchSlots,c.Studies,c.ResearchTargets,c.Building,c.Recruits,c.Priority,c.Plan,c.PlanReason,c.Aim,
        c.VictoryLoss,breakPoint=Game.BreakingPoint(c),c.Decisions };
    private Reply Summary(Country? c)
    {
        if(c==null)return Reply.Yes($"全球观察 · {Game.Timestamp} · {Game.Active.Count()} 个政权 · {Game.Fighting.Count()} 组交战 · 紧张度 {S.Tension:0}%",
            new {date=Game.Today,Game.Timestamp,Game.Hour,S.Seed,S.Day,S.Tension,S.Player,S.GlobalAI,S.WorldWarDay,S.Ending,S.EndDay,S.Displaced,
                active=Game.Active.Count(),wars=Game.Fighting.Select(w=>new{w.Id,w.A,w.B,w.Start,w.Reason,w.Occupied}),
                greatPowers=S.Countries.Values.Where(c=>c.Def.GreatPower).Select(x=>new{x.Tag,x.Name,x.Active,x.Divisions,x.Mills,x.Bloc})});
        return Reply.Yes($"{c.Name}  {c.Tag} · {c.Divisions} 师，后备 {c.Reserves:N0}，军工厂 {c.Mills}，稳定 {c.Stability:0}% · {c.Plan}",Facts(c));
    }
    private static string Channel(int id)
    {
        var rivers=Rivers.At(id);
        var links=Rivers.Exits(id).Select(e=>(e.A==id?e.B:e.A)+"·"+e.Name).ToArray();
        return (rivers.Count==0?"":"，沿岸 "+string.Join("、",rivers.Select(r=>r.Name)))+
            (links.Length==0?"":"，渡河方向 "+string.Join("、",links));
    }
    public object Area(int id)
    {
        var p=Map[id];var r=Game.R(id);var c=Game.Controller(id);
        var contact=Game.ReportedGround(id);
        if(!contact.Shared)
            return new {id,p.Name,p.District,p.DistrictName,p.Hub,p.IsHub,p.Coastal,core=p.Tag,r.Owner,r.Control,
                p.Terrain,p.Value,p.Port,p.River,rivers=Rivers.At(id),crossings=Rivers.Exits(id),p.Adjacent,p.Longitude,p.Latitude,contact,
                resources=Deposits[id],weather=Game.Weather(id),localHour=Game.LocalHour(id),daylight=Game.Daylight(id),dawnIn=Game.ToDawn(id),
                corridors=Departures[id].Concat(Junctions[id]).Select(x=>x.Name),
                orders=c.Armies.Where(a=>contact.Visible && !a.Afloat && a.At==id).Select(a=>new{a.Divisions,a.Type}),
                battles=S.Battles.Where(b=>b.To==id && Game.GroundBattleVisible(b)).Select(b=>new{b.Attacker,b.Defender,b.To,b.Begin,b.BeginHour})};
        return new {contact,id,p.Name,p.District,p.DistrictName,p.Hub,p.IsHub,p.Coastal,core=p.Tag,r.Owner,r.Control,p.Terrain,p.Value,p.Port,p.River,rivers=Rivers.At(id),crossings=Rivers.Exits(id),p.Adjacent,
            p.Longitude,p.Latitude,r.Rail,warehouse=r.Depot,r.Industry,r.Arsenal,r.Airfield,portLevel=r.Port,
            r.Fort,r.Flak,r.Radar,r.Refinery,r.Damage,r.Resistance,r.Entrenchment,resources=Deposits[id],extracted=Game.Accessible(id),through=Game.Passing(id),
            corridors=Departures[id].Concat(Junctions[id]).Select(x=>x.Name),
            weather=Game.Weather(id),localHour=Game.LocalHour(id),daylight=Game.Daylight(id),dawnIn=Game.ToDawn(id),supply=Math.Round(Game.SupplyAt(c,id),3),depot=Game.Junction(c,id),
            orders=c.Armies.Where(a=>!a.Afloat && a.At==id).Select(a=>new{a.Id,a.Divisions,a.Type,a.Order}),
            battles=S.Battles.Where(b=>b.To==id && Game.GroundBattleVisible(b)).Select(VisibleEngagement)};
    }
    private object VisibleEngagement(Engagement battle)
    {
        if(Game.GroundBattleShared(battle))return battle;
        return new {battle.Id,battle.From,battle.To,battle.Attacker,battle.Defender,battle.Begin,battle.BeginHour,contactOnly=true};
    }
    private string ContactText(Engagement battle)=>$"{battle.Attacker} → {Map[battle.To].Name}   目视交火，详报未共享";
    private Reply Province(int i)
    {
        var r=Game.R(i);var p=Map[i];
        var contact=Game.ReportedGround(i);
        if(!contact.Shared)
        {
            var report=contact.Visible?$"目视 {contact.Divisions} 师":"守军未明";
            if(contact.Sighting is {} sighting)report+=$" · {Format(sighting.Day)} 航报 {sighting.Divisions} 师，铁路 {sighting.Rail}，要塞 {sighting.Fort}";
            return Reply.Yes($"#{i} {p.Name}（{p.DistrictName}） · {Name(r.Control)}控制 · {p.Terrain}{Channel(i)}，{Game.Weather(i)} · {Game.LocalWatch(i)} · "+
                $"{report} · 资源分布 {Deposits[i].Summary} · 相邻 {string.Join(',',p.Adjacent)}",Area(i));
        }
        return Reply.Yes($"#{i} {p.Name}（{p.DistrictName}） · {Name(r.Control)}控制 · {p.Terrain}{Channel(i)}，{Game.Weather(i)} · {Game.LocalWatch(i)} · 铁路 {r.Rail}，仓库 {r.Depot}，要塞 {r.Fort} · 日产 {Game.Accessible(i).Summary} · 相邻 {string.Join(',',p.Adjacent)}",Area(i));
    }
    private Reply ProgramsView()
    {
        var c=Me;
        var lib=Simulation.Techs;
        var entries=lib.Values.Select(p=>new {p.Id,p.Name,p.Group,p.Days,p.Needs,p.Effect,
            queued=c.ResearchTargets.Contains(p.Id),active=Simulation.Working(c,p.Id),
            unlocked=c.Has(p.Id),available=Game.AvailableProgram(c,p),
            progress=c.Studies.Find(t=>t.Id==p.Id)?.Progress??0}).ToArray();
        return Reply.Yes(string.Join("  ",entries.Where(t=>t.available).Select(t=>t.Id+" "+t.Name)),entries);
    }
    private Reply WorkshopReport()
    {
        var c=Me;var p=Game.Procurement(c);
        string header=$"当前{(c.AutoIndustry?"按需托管":"手动分配")}   工程 {c.Engineering}%   {p.Reason}";
        return Reply.Yes(header+"\n"+string.Join("\n",p.Needs.Select(n=>$"{Simulation.Goods(n.Item)}   可用 {n.Stock:N0}  "+
            $"目标 {n.Target:N0}  待补 {n.Missing:N0}  预计征训 {n.Training:N0}  建议占比 {n.Share}%"))+
            $"\n建议拨出 {p.Engineering}% 支援工程，预计增加建设能力 {p.Construction:N1}",p);
    }
    private Reply FactoryDesk(string verb)
    {
        var c=Me;
        if(verb=="production" && _args.Length==1)return Industry();
        bool navy=verb=="dockyards";
        if(navy && _args.Length>2 || !navy && _args.Length is not (1 or 5 or 6))
            return Reply.No(navy?"dockyards [运输船百分比]":"用四个百分比分配军工，可附加独立的运输船占比");
        int[] mix=navy || _args.Length==1?c.Production:[Number(1,0,100),Number(2,0,100),Number(3,0,100),Number(4,0,100)];
        int share=navy && _args.Length>1?Number(1,0,100):_args.Length>5?Number(5,0,100):c.MerchantShare;
        if(verb!="factoryplan" && _args.Length>1)return Game.Allocate(c,mix,share);
        if(!Simulation.ValidMix(mix))return Reply.No("四条产线总和须为 100");
        var plan=Game.PreviewIndustry(c,mix,share);
        var yard=$"船坞 {c.Yards:0}  运输船 {share}%  ·  30 天预计下水军舰 {plan.MonthShips:0.00}  运输船 {plan.MonthConvoys:0.00}";
        if(navy)return Reply.Yes(yard,plan);
        string Material(MaterialFlow f)=>$"{Simulation.Goods(f.Item)}  日需 {f.Demand:0.0}  "+
            (f.FirstShortage>0?$"第 {f.FirstShortage} 天短缺":$"30 天后余 {f.AfterMonth:0.0}");
        string lines=string.Join("\n",plan.Lines.Select(line=>
            $"{Simulation.Goods(line.Item)}  {line.Share}%  熟练 {line.Tooling:P0}  日产 {line.Daily:0.00}  "+
            $"30 天 {line.Month:0.#}  存量 {line.Stock:0}  待补 {line.Missing:0}"));
        return Reply.Yes($"{lines}\n{yard}\n{Material(plan.Steel)}  {Material(plan.Rubber)}  {Material(plan.Coal)}\n按当前厂况、法令和上次到货量试算",plan);
    }
    private Reply Industry()
    {
        var c=Me;
        return Reply.Yes($"建设产能 {Game.CivilCapacity(c):0.0} · 工程 {c.Building.Count} · 训练 {c.Recruits.Count}",new
        {
            c.Factories,c.Mills,c.Yards,construction=Game.CivilCapacity(c),schedule=Game.ConstructionSchedule(c),c.Building,c.Recruits,c.Production,
            c.AutoIndustry,c.Engineering,engineeringWork=Simulation.EngineeringCapacity(c),inventory=Simulation.Statements(c),output=Simulation.Output(c),c.Tooling,c.MerchantShare,plan=Game.PreviewIndustry(c),ammo=Simulation.Munitions(c),c.Efficiency,c.FactoryFlow,c.TradeSlots,c.Imports,c.Exports,c.Refineries,c.CoalSupply,c.Consumption,c.FuelFulfilled,oilRisk=Simulation.OilRisk(c),
            resources=Simulation.Raw.Select(x=>new {id=x,stock=c.Stock(x),supply=Simulation.Extraction(c,x),source=Simulation.SourceOutput(c,x),demand=Simulation.Demand(c,x)}),
            buildings=Simulation.Buildings.Values,templates=Simulation.Divisions
        });
    }

    private Reply Brief(string verb)
    {
        Country? side=_args.Length>1 && verb is "status" or "why" or "explain" or "operations" or "relations" or "armies" or "map" ? NationAt(1) : Game.Player;
        switch(verb)
        {
            case "help" or "catalog" or "search" or "complete":return Manual(verb);
            case "status" or "info":return Summary(side);
            case "state":return Reply.Yes("完整推演状态",S);
            case "nations" or "countries":
                var roster=S.Countries.Values.Where(c=>c.Active||Key(1)=="all").ToArray();
                return Reply.Yes(string.Join("  ",roster.Select(c=>c.Tag+" "+c.Name)),roster.Select(c=>new{c.Tag,c.Name,c.Bloc,c.Government,c.Active,c.Capital,c.Rivals,c.Divisions,c.Mills}));
            case "map":
                var list=(side==null && Arg(1)==""?Map.Skip(1).Select(p=>p.Id):Game.Lands((side??Me).Tag)).ToArray();
                return Reply.Yes($"陆地区域 {list.Length}",list.Select(i=>new {id=i,Map[i].Name,core=Map[i].Tag,cores=Game.Cores(i),Game.R(i).Control,Game.R(i).Owner,Map[i].Value,Map[i].Terrain,Map[i].X,Map[i].Y,Map[i].Adjacent,Map[i].Port}));
            case "province" or "region" or "show" or "tile" or "cell": return Province(Loc(1));
            case "district" or "districts" or "tiles" or "cells" or "catchment" or "neighbors" or "adjacent"
                or "nearby" or "distance" or "border" or "ports": return Survey(verb);
            case "find":
                var matches=Map.Skip(1).Where(p=>p.Name.Contains(Arg(1)) || p.Province==Arg(1) || p.Tag==Arg(1).ToUpperInvariant()).Take(150).ToArray();
                return Reply.Yes(string.Join("  ",matches.Select(p=>$"#{p.Id} {p.Name}")),matches.Select(p=>new {p.Id,p.Name,p.Tag,Game.R(p.Id).Control,p.Port}));
            case "path":
                var route=Game.CommandRoute(Me,Loc(1),Loc(2));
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
                    merchantLosses=Game.LossesAtSea(area.Id),battles=S.SeaBattles.Where(b=>b.At==area.Id)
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
                return Reply.Yes(ranked.Length==0?"没有可达的战役目标":string.Join("\n",ranked.Select(o=>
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
                if(!Game.SharesGround(command))return Reply.No("无法取得对方的作战计划");
                var plans=Game.Fighting.Where(w=>w.Involves(command.Tag) && w.For(command.Tag).Active).Select(w=>
                {
                    var op=w.For(command.Tag);
                    var usage=Simulation.OperationFuel(command,w.Other(command.Tag),op);
                    return $"{op.Stage} {op.Preparation:P0} · {Game.At(op.Staging)} → {Game.At(op.Goal)} · {op.Reason}"+
                        (op.Waiting==""?"":" · "+op.Waiting)+$"\n{usage.Summary} · 累计 {op.FuelCost:0.0}";
                }).ToArray();
                return Reply.Yes(plans.Length==0?"暂无集中进攻计划":string.Join("\n",plans),Game.OperationsOf(command));
            case "why" or "explain":return ExplainStrategy(side??Me);
            case "armies" or "army":
                var units=(side??Me).Armies;
                if(side!=null && !Game.SharesGround(side))
                {
                    var seen=units.Where(a=>!a.Afloat && Game.GroundContact(side,a.At)).Select(a=>new{a.At,a.Divisions,a.Type}).ToArray();
                    return Reply.Yes(seen.Length==0?"未发现该国军队，使用 intel 查询估计兵力":
                        string.Join("  ",seen.Select(a=>$"{Map[a.At].Name}  {a.Divisions} 个{Simulation.UnitName(a.Type)}师")),seen);
                }
                return Reply.Yes(string.Join("  ",units.Select(a=>$"#{a.Id} {a.Divisions}师 {Map[a.At].Name}")),units);
            case "relations":
                var diplomat=side??Me;
                return Reply.Yes($"{diplomat.Name}外交关系",new{diplomat.Bloc,diplomat.Trust,diplomat.Rivals,diplomat.Guarantees,
                    neighbors=Game.Neighbors(diplomat.Tag),relations=S.Agreements.Where(x=>x.A==diplomat.Tag||x.B==diplomat.Tag),
                    justifications=S.Orders.Where(x=>x.Side==diplomat.Tag || x.Target==diplomat.Tag)});
            case "news":case "journal":
                int n=Number(1,1,1000,8);
                var news=(verb=="journal"?Game.JournalEntries():S.News.AsEnumerable().Reverse()).Where(x=>Arg(2)=="" || x.Actor==Arg(2).ToUpperInvariant() || x.Other==Arg(2).ToUpperInvariant()).Take(n).ToList();
                return Reply.Yes(string.Join("\n",news.Select(e=>$"#{e.Id} {e.Timestamp}  {e.Title}")),news);
            case "clip":case "unclip":return Game.Clip(Number(1,1),verb=="clip");
            case "archive":case "clips":
                var items=Game.Archive(string.Join(' ',_args.Skip(1)),verb=="clips"?4:0).Take(250).ToList();
                return Reply.Yes(items.Count==0?"无匹配电讯":string.Join("\n",items.Select(e=>
                    $"#{e.Id}  {e.Timestamp}  {e.Category}  {e.Title}")),items);
            case "article":
                var notice=Game.Article(Number(1,1));
                return notice==null?Reply.No("没有这期报纸"):Reply.Yes(
                    notice.Title+"\n"+notice.Timestamp+"  #"+notice.Id+"\n"+notice.Text+
                    (notice.Evidence==""?"":"\n"+notice.Evidence),notice);
            case "wars":
                var wars=Key(1)=="all"?S.Wars:Game.Fighting.ToList();
                return Reply.Yes(string.Join("  ",wars.Select(w=>$"#{w.Id} {w.A}—{w.B}")),wars);
            case "battles":
                var known=S.Battles.Where(Game.GroundBattleVisible).OrderBy(b=>Game.GroundBattleShared(b) && b.Unopposed).ToArray();
                return Reply.Yes(string.Join("  ",known.Select(b=>Game.GroundBattleShared(b)?
                    $"#{b.Id} {b.Attacker} → {Map[b.To].Name} {(b.Unopposed?"未接敌":"交战")} {b.Progress:P0}"+
                    (b.Unopposed && Game.ApproachHours(b) is {} h?$" 约 {h} 时":""):ContactText(b))),known.Select(VisibleEngagement).ToArray());
            case "corridors":
                string filter=Key(1)=="all"?"":Arg(1)==""?S.Player:NationAt(1).Tag;
                var lines=Corridors.Where(p=>filter=="" || filter==p.Tag).Select(p=>new {
                    p.Name,p.Tag,p.Source,p.Hubs,p.Goods,p.Gross,efficiency=Game.ReportedThroughput(p)
                }).ToArray();
                return Reply.Yes(string.Join("\n",lines.Select(p=>
                    $"{p.Tag} {p.Name} · {Game.At(p.Source)} → {string.Join(" → ",p.Hubs.Select(Game.At))} · {Simulation.Goods(p.Goods)} "+(p.efficiency==null?"运量未明":$"{p.Gross*p.efficiency:0.#}/{p.Gross:0.#}"))),lines);
            case "suppliers":
                var suppliers=Game.Suppliers(Me,One(1,Simulation.Raw)).ToArray();
                return Reply.Yes(string.Join("\n",suppliers.Select(t=>
                    $"{t.Tag} {t.Name} · {t.Route} {t.Efficiency:P0} 可供 {t.Offered:0.0}"+(t.Existing?" · 合同中":""))),suppliers);
            case "freight":return FreightDesk();
            case "deals":
                var deals=S.Agreements.Where(r=>side==null || r.A==side.Tag || r.B==side.Tag).Select((r,i)=>new{number=i+1,deal=r});
                return Reply.Yes(string.Join("\n",deals.Select(p=>$"{p.number}. {p.deal.Kind} {p.deal.A} {p.deal.B} {p.deal.Goods} {p.deal.Route} 实收 {p.deal.Delivered:0.#}/{p.deal.Amount:0.#}")),deals);
            case "agenda" or "decisions":
                var topics=S.Choices.Where(i=>i.Tag==S.Player).Select(i=>
                {
                    var r=Game.Examine(i);
                    return new{i.Id,i.Tag,i.At,i.Key,i.Brief,i.Other,i.Requester,deadline=Format(i.Expire,i.ExpireHour),i.Expire,i.ExpireHour,decision=r.Decision,
                        r.Recommended,r.Reason,r.FirstAllowed,r.SecondAllowed,r.FirstBlock,r.SecondBlock,r.FirstDetail,r.SecondDetail,r.Expiry};
                }).ToArray();
                return Reply.Yes(string.Join("\n",topics.Select(t=>$"#{t.Id} {t.decision.Title}   截止 {t.deadline}   建议 {t.Recommended.ToUpperInvariant()}  {t.Reason}\n"+
                    $"{t.decision.Body}\n  A {t.decision.First}   {(t.FirstAllowed?t.FirstDetail:t.FirstBlock)}\n"+
                    $"  B {t.decision.Second}   {(t.SecondAllowed?t.SecondDetail:t.SecondBlock)}")),topics);
            case "history":return Reply.Yes($"共 {S.History.Count} 个月度快照",S.History.TakeLast(Number(1,1,360,12)));
            case "industry" or "queue":return Industry();
            case "saves":return Reply.Yes(string.Join("  ",Saves()),Saves());
            default:
                var hints=Search(verb).Take(4).Select(i=>i.Name);
                return Reply.No($"未知命令 {verb}，用 help 查看目录。  "+string.Join("  ",hints));
        }
    }
}

