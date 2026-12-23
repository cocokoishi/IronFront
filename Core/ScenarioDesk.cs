using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    public bool IsCore(string tag,int i)
    {
        if(S.CoreOverrides.Count!=0 && S.CoreOverrides.TryGetValue(i,out var regions))return regions.Contains(tag);
        return Map[i].Tag==tag || tag=="SPA" && Map[i].Tag=="SPR";
    }
    public IReadOnlyList<string> Cores(int i)
    {
        if(S.CoreOverrides.TryGetValue(i,out var owners))return owners;
        return Map[i].Tag=="SPR"?["SPR","SPA"]:[Map[i].Tag];
    }
    public Result ChangeCore(string tag,int id,bool grant)
    {
        if(!Nations.ContainsKey(tag) || id<1 || id>=Map.Length)return Result.No("无效的地块或政权");
        if(IsCore(tag,id)==grant)return Result.No(grant?"该地已有核心主张":"该地没有此项主张");
        var list=Cores(id).ToList();
        if(grant)list.Add(tag);else list.Remove(tag);
        S.CoreOverrides[id]=list;
        UpdateIndustry(Controller(id));S.Revision++;
        return Result.Yes($"{Name(tag)} · {At(id)} · "+(grant?"已取得核心主张":"已移除核心主张"));
    }
    public Result Reassign(Country to,int[] ids,bool title)
    {
        if(!to.Active || ids.Length==0 || ids.Any(id=>id<=0 || id>=Map.Length))return Result.No("无效的地块或目标政权");
        var parcels=ids.Distinct().ToArray();
        var affected=parcels.GroupBy(Controller).Where(g=>g.Key!=to).ToArray();
        foreach(var previous in affected)
            if(previous.Count()>=Lands(previous.Key.Tag).Count)
                return Result.No($"这会占用{previous.Key.Name}的全部地块，请使用 annex 单独处理");
        foreach(int i in parcels)Transfer(i,to.Tag,title);
        foreach(var previous in affected)
        {
            var side=previous.Key;
            if(R(side.Capital).Control!=side.Tag)side.Capital=Lands(side.Tag).MaxBy(i=>Map[i].Value);
            ReturnForces(side);UpdateIndustry(side);
        }
        foreach(var battle in S.Battles.Where(e=>R(e.To).Control!=e.Defender || !Friendly(C(e.Attacker),e.From)).ToArray())
            Record(battle,"cancel","地块控制权改变");
        _networks.Clear();UpdateIndustry(to);
        return Result.Yes($"{parcels.Length} 个地块 → {to.Name}");
    }
    public Result ChangeCapital(Country c,int id)
    {
        if(!c.Active || id<=0 || id>=Map.Length || R(id).Control!=c.Tag)return Result.No("请指定本国仍控制的地块");
        if(c.Column!=null || c.WartimeSeat>0)DemobilizeGovernment(c);
        c.Capital=c.OriginalCapital=id;c.CapitalLostDay=-1;
        _networks.Clear();S.Revision++;
        return Result.Yes(c.Name+"首都移至 "+At(id));
    }
    public Result EditSite(string key,int id,int level)
    {
        var r=R(id);
        if(key is "damage" or "resistance")
        {
            if(level is <0 or >100)return Result.No("百分比超出范围");
            if(key=="damage")r.Damage=level*.01;else r.Resistance=level;
        }
        else
        {
            if(!Buildings.TryGetValue(key,out var def) || level<0 || level>def.Max)
                return Result.No("请用 buildings 查询类型与允许等级");
            switch(key)
            {
                case "arms":r.Arsenal=level;break;
                case "civil":r.Industry=level;break;
                case "rail":r.Rail=level;break;
                case "depot":r.Depot=level;break;
                case "fort":r.Fort=level;break;
                case "refinery":r.Refinery=level;break;
                case "radar":r.Radar=level;break;
                case "aa":r.Flak=level;break;
                case "airfield":r.Airfield=level;break;
                case "port" when Map[id].Port:r.Port=level;break;
                default:return Result.No("该设施不能设在这里");
            }
            var c=Controller(id);
            int capacity=def.Max-level;
            c.Building.RemoveAll(job=>job.At==id && job.Kind==key && capacity--<=0);
        }
        _networks.Clear();S.Revision++;UpdateIndustry(Controller(id));
        return Result.Yes($"{At(id)} · {key} = {level}");
    }
    public Result Spawn(Country c,string kind,int at,int divisions)
    {
        if(!c.Active || !Divisions.ContainsKey(kind) || divisions is <1 or >24 || R(at).Control!=c.Tag)
            return Result.No("请指定本国地块、有效编制和 1 至 24 个师");
        var army=Raise(c,kind,divisions,at);army.Org=1;army.Order="hold";
        c.Mobilized+=army.Men;
        return Result.Yes($"已部署 #{army.Id} {army.Name} · {divisions} 师 · {At(at)}");
    }
    public Result MoveNow(Country c,Army a,int target)
    {
        if(!c.Armies.Contains(a) || target<=0 || target>=Map.Length || !Friendly(c,target))return Result.No("瞬移目标必须为可通行的友军地块");
        if(a.Withdrawing(D))return Result.No("部队正在撤退整编，暂时无法调动");
        S.Battles.RemoveAll(e=>e.Lead==a.Id);
        S.Movements.RemoveAll(m=>m.Id==a.Id);
        ReleaseShipping(c,a);ResetOrder(a);a.Order="hold";a.At=target;a.Dig=0;a.RestUntil=D;a.LastMoved=D;
        _berthDay=-1;_networks.Remove(c.Tag);
        CargoChanged(c);a.Issued=Issue(c,a);a.Supply=ReadySupply(c,a);
        a.Distance=Math.Min(40000,TransitKm(c,target));
        return Result.Yes(a.Name+" → "+At(target));
    }
    public Result RemoveUnits(Country c,int id,bool recover)
    {
        var units=c.Armies.Where(a=>id==0 || a.Id==id).ToArray();
        if(units.Length==0)return Result.No("找不到指定编制");
        if(recover && units.Any(a=>a.To!=0 || a.Regrouping(D) || S.Battles.Any(b=>b.Lead==a.Id || b.To==a.At)))
            return Result.No("部队正在移动或交战，暂时无法解散");
        foreach(var a in units)
        {
            CloseColumn(a);ReleaseShipping(c,a);
            c.Mobilized=Math.Max(0,c.Mobilized-a.Men);
            if(!recover)continue;
            var spec=a.Needs;
            double salvage=a.Divisions*.82;
            ReleasePersonnel(c,a.Men);
            c.Guns+=spec.Guns*salvage*a.Rifles;c.Tanks+=spec.Tanks*salvage*a.ArmorFleet;
            c.Trucks+=spec.Trucks*salvage*a.MotorPool;
        }
        var removed=units.Select(a=>a.Id).ToHashSet();
        c.Armies.RemoveAll(a=>removed.Contains(a.Id));
        CargoChanged(c);
        S.Battles.RemoveAll(b=>removed.Contains(b.Lead));S.Movements.RemoveAll(m=>removed.Contains(m.Id));
        return Result.Yes($"已移除 {units.Length} 支部队"+(recover?"，人员退役并回收可用装备":""));
    }

    public Result AdjustStock(Country c,string key,int change)
    {
        if(!c.Active)return Result.No("目标政权已经战败");
        switch(key)
        {
            case "crew":c.Crews=Math.Max(0,c.Crews+change);break;
            case "basecoal":c.BaseCoal=Math.Max(0,checked(c.BaseCoal+change));break;
            case "baseoil":c.BaseOil=Math.Max(0,checked(c.BaseOil+change));break;
            case "basesteel":c.BaseSteel=Math.Max(0,checked(c.BaseSteel+change));break;
            case "baserubber":c.BaseRubber=Math.Max(0,checked(c.BaseRubber+change));break;
            case "civ":c.CivBonus=Limit(c.CivBonus+change,-c.IndustryBase,100000);break;
            case "mil":c.ArmsBonus=Limit(c.ArmsBonus+change,-c.ArmsBase,100000);break;
            case "dockyard":c.Yards=Limit(c.Yards+change,0,100000);break;
            case "fatigue":c.Fatigue=Limit(c.Fatigue+change,0,100);break;
            case "pp":c.Power=Limit(change,0,600);break;
            default:
                double before=c.Stock(key);
                c.AddStock(key,Limit(before+change,0,1e10)-before);
                if(key is "ships" or "convoys")DeployFleets();
                break;
        }
        c.Consumption=Burn(c);c.OilFlow=Extraction(c,"oil")-c.Consumption;
        c.FactoryFlow=MillRate(c);_networks.Clear();
        return Result.Yes($"{c.Name} · {Goods(key)} 已调整");
    }
}

public sealed partial class Desk
{
    private Army MyArmy(int n=1)
    {
        int id=Number(n,1);
        return Me.Armies.Find(a=>a.Id==id)??throw new ArgumentException("请选择本国现役部队的军号");
    }
    private Reply EditDesk(string verb)
    {
        switch(verb)
        {
            case "set_state_owner" or "set_state_controller":
                return Game.Reassign(NationAt(1),Districts[RegionOf(2)],verb=="set_state_owner");
            case "setcapital":return Game.ChangeCapital(NationAt(2,Game.Player),Loc(1));
            case "add_core" or "remove_core":return Game.ChangeCore(NationAt(2,Game.Player).Tag,Loc(1),verb=="add_core");
            case "cores":
                int where=Loc(1);
                var tags=Game.Cores(where);
                return Reply.Yes($"{Map[where].Name} · 核心主张 {string.Join(' ',tags)}",tags);
            case "damage" or "resistance":return Game.EditSite(verb,Loc(1),Number(2,0,100));
            case "repair":return Game.EditSite("damage",Loc(1),0);
            case "setbuilding":return Game.EditSite(Key(1),Loc(2),Number(3,0,10));
            case "spawn":return Game.Spawn(NationAt(4,Game.Player),Key(1),Loc(2),Number(3,1,24,1));
            case "teleport":return Game.MoveNow(Me,MyArmy(),Loc(2));
            case "deleteallunits":return Game.RemoveUnits(NationAt(1),0,false);
            case "deleteunit" or "disband":return Game.RemoveUnits(Me,Number(1,1),verb=="disband");
            case "setstrength" or "org":
                var army=MyArmy();double level=Number(2,verb=="org"?0:1,100)*.01;
                if(verb=="org")army.Org=level;else army.Strength=level;
                return Reply.Yes($"{army.Name} · {verb} {level:P0}");
            case "gain_xp" or "set_trait":
                var officer=Me.Officers[Number(1,1,12)-1];
                if(verb=="gain_xp")officer.Merit=Limit(officer.Merit+Number(2,-10000,10000),0,100000);
                else if(Simulation.Specialties.ContainsKey(Key(2)))officer.Trait=Key(2);
                else return Reply.No("未知专长，请输入 traits");
                return Reply.Yes($"{officer.Name} · {Simulation.Specialties[officer.Trait].Name} · 战功 {officer.Merit:0.0}");
            case "traits":
                var traits=Simulation.Specialties.Select(p=>new {id=p.Key,name=p.Value.Name,effect=p.Value.Text}).ToArray();
                return Reply.Yes(string.Join("\n",traits.Select(t=>$"{t.id}   {t.name}   {t.effect}")),traits);
        }
        return Reply.No("未知地块或军队编辑命令");
    }

    private static string EquipmentCode(string key)=>key switch
    {
        "infantry_equipment_1" or "infantry_equipment_2" or "infantry_equipment_3" or "infantry_equipment" or "rifle"=>"guns",
        "light_tank" or "medium_tank" or "medium_tank_equipment_1" or "light_tank_equipment_1" or "armor"=>"tanks",
        "motorized_equipment_1" or "motorized" or "truck"=>"trucks",
        "fighter_equipment_1" or "fighter" or "aircraft"=>"planes",
        "convoy_1" or "convoy"=>"convoys","ship"=>"ships",_=>key
    };
    private Reply StockDesk(string verb)
    {
        if(verb=="stock")return Game.AdjustStock(NationAt(3,Game.Player),EquipmentCode(Key(1)),Number(2,-100000000,100000000));
        var target=verb switch {
            "add_oil"=>"baseoil","add_coal"=>"basecoal","add_steel"=>"basesteel","add_rubber"=>"baserubber",
            "add_aircraft"=>"planes","set_political_power"=>"pp","war_exhaustion"=>"fatigue",_=>verb[4..]};
        return Game.AdjustStock(Me,target,Number(1,-1000000,1000000));
    }
}
