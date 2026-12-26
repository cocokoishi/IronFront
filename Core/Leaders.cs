using System.Text.Json.Serialization;
using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed class Officer
{
    public int Id,Portrait,Rank,Until,Cooldown,Engagements;
    public string Name="",Trait="",Ability="";
    public double Merit;
    [JsonIgnore] public int Capacity=>12+Rank*4;
    [JsonIgnore] public int Required=>Rank*25;
    public bool Using(string key,int day)=>Ability==key && Until>day;
}
public sealed record Directive(string Name,int Cost,int Days,int Cooldown,string Effect);

public sealed partial class Simulation
{
    public static readonly Dictionary<string,(string Name,string Text)> Specialties=new()
    {
        ["armor"]=("装甲指挥","装甲与摩托化部队主攻时，攻击提高 10%"),
        ["supply"]=("兵站调度","线路畅通时弥补 20% 补给缺口，行军速度提高 8%"),
        ["fort"]=("阵地防御","驻守阵地的防御贡献提高 18%，构筑工事快 40%"),
        ["engineer"]=("工兵协同","进攻要塞或渡河时攻击提高 10%"),
        ["infantry"]=("步兵协同","步兵与民兵主攻时，攻击提高 7%"),
        ["reserve"]=("预备队","组织度恢复提高 22%"),
        ["mountain"]=("山地行军","山地、丘陵进攻提高 12%，行军速度提高 20%"),
        ["marine"]=("登陆指挥","两栖登陆攻击提高 18%"),
        ["scout"]=("前锋侦察","行军速度提高 12%，进攻损失减少 5%"),
        ["winter"]=("冬季作战","雨雪或严寒下的进攻提高 12%")
    };
    public static readonly Dictionary<string,Directive> Directives=new()
    {
        ["march"]=new("强行军",15,12,28,"陆路速度提高 45%，行军每天额外消耗 1.2% 组织度"),
        ["stand"]=new("固守待援",25,14,42,"驻守部队防御贡献提高 40%，构筑工事快一倍，主攻能力降低 25%"),
        ["assault"]=new("集中突击",30,10,44,"主攻提高 22%，进攻损失增加 25%，额外消耗组织度"),
        ["rally"]=new("轮换休整",18,14,32,"组织度恢复提高 70%，主攻能力降低 30%")
    };
    private static readonly Dictionary<string,(int family,string[] names)> Lists=Rows("Staff")
        .SelectMany(line=>line[0].Split(' ').Select(tag=>(tag,int.Parse(line[1]),line[2].Split(' '))))
        .ToDictionary(x=>x.tag,x=>(x.Item2,x.Item3));
    // Portrait and name choices are presentation data. They never draw from
    // the campaign RNG or change a recruitment date.
    private static readonly int[][] Galleries=[
        [0,1,2,3,4,5,14,15,12,16,11,8],
        [6,7,8,9,10,11,2,4,12,14,15,17],
        [12,14,15,16,17,13,2,4,1,5,3,0],
        [24,25,26,27,28,29,30,31,32,33,34,35],
        [36,37,38,39,40,41,42,43,44,45,46,47],
        [10,8,11,7,6,9,2,4,14,16,20,33]
    ];
    private static void Staff(Country c)
    {
        var list=Lists[c.Tag];
        var faces=Galleries[list.family];
        int shift=Shift(c.Tag);
        var keys=Specialties.Keys.ToArray();
        for(int i=0;i<12;i++)
        {
            c.Officers.Add(new Officer {
                Id=i+1,Name=list.names[(i+shift)%12],Rank=i<2?3:i<6?2:1,
                Portrait=faces[i/6*6+(i+shift)%6],Trait=keys[i%keys.Length]
            });
        }
    }

    public static Officer? Commander(Country c,Army army)=>army.Leader<=0 || army.Leader>c.Officers.Count?
        null:c.Officers[army.Leader-1];
    public static int Assigned(Country c,int officer)
    {
        int n=0;
        foreach(var army in c.Armies)if(army.Leader==officer)n+=army.Divisions;
        return n;
    }
    private static void PlaceUnderCommand(Country c,Army a)
    {
        int first=Math.Min(c.Def.GreatPower?6:4,c.Officers.Count);
        double high=double.NegativeInfinity;
        a.Leader=0;
        foreach(var person in c.Officers)
        {
            if(person.Id>first && high>=0)break;
            int load=Assigned(c,person.Id);
            if(load>0 && load+a.Divisions>person.Capacity)continue;
            double fit=(person.Trait,a.Type) switch
            {
                ("armor","armor" or "motor")=>8,("marine","marines")=>8,
                ("infantry","infantry" or "militia")=>3,("supply","motor")=>4,_=>0
            };
            double merit=fit+person.Rank-load*.37+(load==0?10:0);
            if(merit<=high)continue;
            high=merit;a.Leader=person.Id;
        }
    }
    // Recommend only an idle officer. A quick appointment never borrows a
    // commander from another formation or changes an active directive.
    public Officer? VacantCommand(Country c,Army[] selection)
    {
        if(selection.Length==0)return null;
        int size=0,motor=0,infantry=0,naval=0;
        foreach(var u in selection)
        {
            if(Commander(c,u)?.Until>D)return null;
            size+=u.Divisions;
            if(Mobile(u))motor+=u.Divisions;
            if(u.Type is "infantry" or "militia")infantry+=u.Divisions;
            if(u.Type=="marines")naval+=u.Divisions;
        }
        Officer? best=null;
        double high=double.NegativeInfinity;
        foreach(var o in c.Officers)
        {
            if(o.Capacity<size || o.Until>D || Assigned(c,o.Id)>0)continue;
            int fit=o.Trait switch {"armor"=>motor,"infantry"=>infantry,"marine"=>naval,_=>0};
            double merit=3d*fit/size+o.Rank*.4+(o.Cooldown>D?0:.6);
            if(merit<=high)continue;
            best=o;high=merit;
        }
        return best;
    }

    public Reply FormArmy(Country c,int[] ids)
    {
        var units=c.Armies.Where(u=>ids.Contains(u.Id)).ToArray();
        if(!Deployable(c,units,ids))return Reply.No("请选择本国现役部队");
        if(units.Any(u=>Commander(c,u)?.Until>D))return Reply.No("限时指令尚未结束，暂时不能改编军团");
        if(VacantCommand(c,units) is not {} officer)
        {
            int capacity=c.Officers.Where(o=>o.Until<=D && Assigned(c,o.Id)==0).Select(o=>o.Capacity).DefaultIfEmpty(0).Max();
            return Reply.No(capacity==0?"没有待命将领，右键现任将领可编入部队":$"待命将领最多接管 {capacity} 师，请缩小选区");
        }
        var change=Appoint(c,ids,officer.Id);
        if(!change.Ok)return change;
        return Reply.Yes($"组建军团 · {officer.Name}   {units.Sum(u=>u.Divisions)} / {officer.Capacity} 师   {Specialties[officer.Trait].Name}",officer);
    }

    public Result Appoint(Country c,int[] ids,int officer)
    {
        if(officer<0 || officer>c.Officers.Count)return Result.No("军官编号无效");
        var units=c.Armies.Where(a=>ids.Contains(a.Id)).ToArray();
        if(units.Length==0 || units.Length!=ids.Distinct().Count())return Result.No("请选择本国部队");
        if(units.All(u=>u.Leader==officer))return Result.No("编组没有变化");
        if(units.Any(u=>Commander(c,u)?.Until>D) || officer>0 && c.Officers[officer-1].Until>D)
            return Result.No("限时指令生效期间不能调动编制");
        if(officer>0)
        {
            var o=c.Officers[officer-1];
            if(Assigned(c,officer)+units.Where(a=>a.Leader!=officer).Sum(a=>a.Divisions)>o.Capacity)
                return Result.No($"{o.Name} 的指挥上限为 {o.Capacity} 师，可先拆分编制或晋升");
        }
        foreach(var a in units)a.Leader=officer;
        return Result.Yes(officer==0?$"已解除 {units.Length} 支部队的隶属关系":
            $"{c.Officers[officer-1].Name} 接管 {units.Length} 支部队");
    }

    public Result Promote(Country c,int id)
    {
        if(id<1 || id>c.Officers.Count)return Result.No("军官编号无效");
        var person=c.Officers[id-1];
        if(person.Rank>=5)return Result.No("已达到最高等级");
        if(person.Merit<person.Required)return Result.No($"还需 {person.Required-person.Merit:0.0} 点战功");
        if(c.CommandPower<20)return Result.No("晋升需要 20 指挥点");
        c.CommandPower-=20;person.Merit-=person.Required;person.Rank++;
        return Result.Yes($"{person.Name} 晋升至 {person.Rank} 级，指挥上限 {person.Capacity} 师");
    }
    public Result Invoke(Country c,int id,string action)
    {
        if(id<1 || id>c.Officers.Count || !Directives.TryGetValue(action,out var ability))
            return Result.No("请指定军官和能力 march / stand / assault / rally");
        var o=c.Officers[id-1];
        if(Assigned(c,id)==0)return Result.No("这名军官尚未指挥部队");
        if(o.Cooldown>D)return Result.No("需等待至 "+Format(o.Cooldown));
        if(c.CommandPower<ability.Cost)return Result.No("指挥点不足");
        c.CommandPower-=ability.Cost;
        o.Ability=action;o.Until=D+ability.Days;o.Cooldown=D+ability.Cooldown;
        return Result.Yes($"{o.Name} 下达「{ability.Name}」，有效至 {Format(o.Until)} · {ability.Effect}");
    }
    private void CommandDay(Country c)
    {
        c.CommandPower=Limit(c.CommandPower+.19+.0024*c.Support+(c.AtWar?.08:0),0,100);
        if(!AI(c) || !Every(c,8))return;
        foreach(var o in c.Officers)
        {
            if(o.Rank<5 && o.Merit>=o.Required && c.CommandPower>=42)Promote(c,o.Id);
            if(!c.AtWar || o.Cooldown>D || c.CommandPower<18)continue;
            double org=0;int divisions=0;bool offense=false,defense=false;
            foreach(var a in c.Armies)
            {
                if(a.Leader!=o.Id)continue;
                org+=a.Org*a.Divisions;divisions+=a.Divisions;
                foreach(var b in S.Battles)
                {
                    if(b.Lead==a.Id && a.Supply>.65)offense=true;
                    if(b.To==a.At && b.Defender==c.Tag)defense=true;
                }
            }
            if(divisions==0)continue;
            if(defense && c.CommandPower>=25)Invoke(c,o.Id,"stand");
            else if(org/divisions<.4)Invoke(c,o.Id,"rally");
            else if(offense && c.Posture!="cautious" && org/divisions>.72 && c.CommandPower>=45)
                Invoke(c,o.Id,"assault");
        }
    }

    private double AttackCommand(Country c,Army unit,Engagement battle,Place p)
    {
        var o=Commander(c,unit);
        if(o==null)return 1;
        double skill=o.Trait switch
        {
            "armor" when unit.Type is "armor" or "motor"=>.10,
            "infantry" when unit.Type is "infantry" or "militia"=>.07,
            "marine" when battle.Landing=>.18,
            "mountain" when p.Terrain is "山地" or "丘陵"=>.12,
            "engineer" when Rivers.Crosses(unit.At,p.Id) || R(p.Id).Fort>0=>.10,
            "winter" when battle.Weather.Contains('雪') || battle.Weather.Contains('寒') || battle.Weather.Contains('雨')=>.12,
            _=>0
        };
        double command=o.Using("assault",D)?1.22:o.Using("rally",D)?.70:o.Using("stand",D)?.75:1;
        return (1+o.Rank*.016+skill)*command;
    }
    private double DefenseCommand(Country c,Army unit)
    {
        var o=Commander(c,unit);
        return o==null?1:(1+o.Rank*.018+(o.Trait=="fort"?.18:0))*(o.Using("stand",D)?1.4:1);
    }
    public double Pace(Country c,Army unit,int next)
    {
        var o=Commander(c,unit);
        double talent=o?.Trait switch {
            "supply"=>1.08,"scout"=>1.12,"mountain" when Map[next].Terrain is "山地" or "丘陵"=>1.2,_=>1};
        double speed=unit.Design is {} d && (d.Infantry+d.Marine>0 || d.Artillery>1)?31:
            unit.Type is "armor" or "motor"?47:31;
        return speed*(speed>31?.46+.54*unit.Mobility:.92+.08*unit.Mobility)*(c.Has("motorpool")?1.15:1)*Limit(unit.Supply,.45)*
            talent*(o?.Using("march",D)==true?1.45:1);
    }
}
