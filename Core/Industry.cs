using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed record BuildingSpec(string Id,string Name,int Cost,int Max,string Hint);
public sealed record DivisionSpec(int Guns,int Tanks,int Trucks,int Days,string Requires);
public sealed partial class Simulation
{
    public static readonly Dictionary<string,BuildingSpec> Buildings = new BuildingSpec[]{
        new("civil","民用工厂",3100,8,"增加建设能力和进口额度"),
        new("arms","军工厂",2240,10,"按当前比例生产装备"),
        new("rail","铁路",820,10,"提高本地与过境补给"),
        new("fort","陆上要塞",990,10,"提高防御，阻滞敌军"),
        new("refinery","炼油厂",2640,5,"每日增加燃料，合成橡胶需要技术"),
        new("airfield","空军基地",890,10,"延长空中任务的有效航程"),
        new("port","港口",1640,10,"提高登陆、护航与海外运输能力"),
        new("radar","雷达站",1470,5,"增加探测和防空效率"),
        new("aa","防空炮阵地",760,8,"减轻轰炸损失"),
        new("repair","维修队",360,1,"修复区域损坏，恢复交通和生产"),
    }.ToDictionary(x=>x.Id);
    public static readonly Dictionary<string,DivisionSpec> Divisions = new(){
        ["infantry"]=new(3600,0,55,85,""),["armor"]=new(1750,172,150,136,"armor"),
        ["motor"]=new(2850,0,335,105,"machine"),["militia"]=new(1550,0,0,52,""),
        ["marines"]=new(3300,0,75,116,"landing")
    };

    public static int Level(Region r,string kind) => kind switch {
        "civil"=>r.Industry,"arms"=>r.Arsenal,"rail"=>r.Rail,"fort"=>r.Fort,"refinery"=>r.Refinery,
        "port"=>r.Port,"airfield"=>r.Airfield,"radar"=>r.Radar,"aa"=>r.Flak,"repair"=>0,_=>0 };

    public Result Construct(Country c,string kind,int at,int count=1)
    {
        if(!Buildings.TryGetValue(kind,out var spec))return Result.No("工程类型错误");
        if(at<=0 || at>=Map.Length || R(at).Control!=c.Tag) return Result.No("需要控制该地块");
        if(count<1 || count>10 || c.Building.Count+count>60)return Result.No("工程数量超出范围");
        if(kind=="port" && !Map[at].Port) return Result.No("这里没有港址");
        if(kind=="radar" && !c.Has("radar")) return Result.No("需要早期警戒雷达科技");
        if(kind=="repair" && R(at).Damage<.02)return Result.No("该地没有显著损坏");
        if(Level(R(at),kind)+c.Building.Count(p=>p.Kind==kind && p.At==at)+count>spec.Max)
            return Result.No("当地可用建设槽不足");
        for(int j=0;j<count;j++) c.Building.Add(new Build{At=at,Kind=kind});
        return Result.Yes($"{At(at)} · {spec.Name} ×{count} 已加入建设队列");
    }

    public Result Enlist(Country c,string kind,int count=1,int at=0)
    {
        if(at==0)at=c.Capital;
        var design=c.Designs.Find(d=>d.Id==kind);
        if(design==null && !Divisions.ContainsKey(kind))return Result.No("未知编制");
        if(design!=null)
        {
            if(design.Missing(c).Length>0)return Result.No("自定义方案需要的科技尚未解锁");
            kind=design.Type;
        }
        var div=design?.Model??Divisions[kind];
        int personnel=design?.Men??Army.Size(kind);
        if(count<1 || count>24 || c.Recruits.Count>=20)return Result.No("每次可训练 1 至 24 个师，最多 20 条队列");
        if(div.Requires!="" && !c.Has(div.Requires))return Result.No("需要 "+Techs[div.Requires].Name);
        if(at<1 || at>=Map.Length || R(at).Control!=c.Tag)return Result.No("请选择己方部署区");
        if(c.Reserves<personnel*count)return Result.No("后备人力不足");
        if(c.Guns<div.Guns*count || c.Tanks<div.Tanks*count || c.Trucks<div.Trucks*count)
            return Result.No($"每师需要步兵装备 {div.Guns}、坦克 {div.Tanks}、卡车 {div.Trucks}");
        c.Reserves-=personnel*count;
        c.Guns-=div.Guns*count; c.Tanks-=div.Tanks*count; c.Trucks-=div.Trucks*count;
        c.Recruits.Add(new Recruit{Kind=kind,Design=design,Count=count,At=at,Days=div.Days,Raised=D});
        return Result.Yes($"开始训练 {count} 个{design?.Name??UnitName(kind)+"师"} · {div.Days} 天");
    }

    public Result CancelRecruit(Country c,int index)
    {
        if(index<0||index>=c.Recruits.Count)return Result.No("队列不存在");
        var r=c.Recruits[index];
        var def=r.Design?.Model??Divisions[r.Kind];
        c.Reserves+=(r.Design?.Men??Army.Size(r.Kind))*r.Count;
        c.Guns+=def.Guns*r.Count; c.Tanks+=def.Tanks*r.Count; c.Trucks+=def.Trucks*r.Count;
        c.Recruits.RemoveAt(index);
        return Result.Yes("训练取消，人员与预留装备已退回");
    }

    public Result Allocate(Country c,int[] mix)
    {
        if(mix.Length!=4 || mix.Any(p=>p<0 || p>100) || mix.Sum()!=100)
            return Result.No("步兵、装甲、运输、飞机四条生产线之和必须为 100");
        var difference=mix.Zip(c.Production).Sum(x=>Math.Abs(x.First-x.Second))*.005;
        c.Efficiency=Math.Max(.4,c.Efficiency-difference*(c.Has("assembly")?.13:.28));
        c.Production=[..mix];
        return Result.Yes($"产线比例 {string.Join(" / ",mix)} · 当前效率 {c.Efficiency:P0}");
    }

    public Result ChangeLaw(Country c,bool draft,int level)
    {
        int old=draft?c.Conscription:c.Economy;
        if(level<0 || level>=(draft?DraftRates.Length:EconomyNames.Length))return Result.No("法律等级错误");
        if(old==level)return Result.No("已经实施该法令");
        int cost=35+15*Math.Abs(level-old);
        if(c.Power<cost)return Result.No($"法案需要 {cost} 政治点");
        if(level>=3 && !c.AtWar && c.Support<65 && !S.FreeDiplomacy)return Result.No("需要战争支持度 65 或处于战争中");
        if(level>old && level>=4 && !c.AtWar && !S.FreeDiplomacy)return Result.No("只有战争期间能全面动员");
        if(draft)
        {
            c.Reserves=Math.Max(0,c.Reserves+(DraftRates[level]-DraftRates[old])*c.Population);
            c.Conscription=level;
            c.LastDraft=D;
            c.Stability=Limit(c.Stability-2.3*(level-old),5,98);
        }
        else
        {
            c.Economy=level;
            c.Stability=Limit(c.Stability-1.7*(level-old),5,98);
        }
        c.Power-=cost;
        string desc=(draft?DraftNames:EconomyNames)[level];
        if(c.Tag==S.Player || c.Def.GreatPower && level>=3)
            Report(draft?"mobilize":"economy",c.Tag,note:"现行法令为“"+desc+"”。");
        return Result.Yes("法令生效 · "+desc);
    }
    public double CivilCapacity(Country c) => Math.Max(.5,c.Factories*(.56+.075*c.Economy)-c.TradeSlots)
        * (1+(c.Has("construction")?.16:0)+(c.Has("cranes")?.18:0))
        * Limit(c.IndustryHealth,.18,1.55) * (.65+.0045*c.Stability)
        * (1-.042*Math.Max(0,c.Conscription-1));
    public static double BuildCost(Build b) => Buildings[b.Kind].Cost;
    private void Construction(Country c)
    {
        if(c.Building.Count==0)return;
        double points=CivilCapacity(c)*1.38;
        for(int i=0;i<c.Building.Count && points>0;)
        {
            var job=c.Building[i];
            var r=R(job.At);
            if(r.Control!=c.Tag){c.Building.RemoveAt(i);continue;}
            double use=Math.Min(20,points);
            points-=use;
            job.Done+=use;
            if(job.Done<BuildCost(job) && !(S.InstantBuild && c.Tag==S.Player)){i++;continue;}
            switch(job.Kind)
            {
                case "arms": r.Arsenal++;break;
                case "civil": r.Industry++;break;
                case "fort":r.Fort=Math.Min(10,r.Fort+1);break;
                case "rail":r.Rail=Math.Min(10,r.Rail+1);break;
                case "port":r.Port++;break;
                case "airfield":r.Airfield++;break;
                case "refinery":r.Refinery++;break;
                case "radar":r.Radar++;break;
                case "aa":r.Flak=Math.Min(8,r.Flak+1);break;
                case "repair":r.Damage=0;break;
            }
            c.Building.RemoveAt(i);
            if(c.Tag==S.Player)
                Report(job.Kind switch {"civil" or "arms" or "refinery"=>"factory","rail" or "repair"=>"rail",_=>"fort"},
                    c.Tag,at:job.At,note:$"{Buildings[job.Kind].Name}工程已交付。");
            S.Revision++;
            UpdateIndustry(c);
        }
    }

    // Initial factories are distributed by local strategic weight. Occupation
    // only transfers a fraction of that capacity; damaged plants need repairs.
    private static readonly Dictionary<string,double> IndustryWeight=Nations.Keys.ToDictionary(
        t=>t,t=>Origins[t].Sum(i=>Weight(Map[i])));
    private static double Weight(Place p)
    {
        if(!p.IsHub)return 0;
        double share=p.Value*(p.Flags.Contains('i')?2.0:1);
        if(Capitals.TryGetValue(p.Tag,out var cap) && Distance(p.Id,cap)>2350)share*=.2;
        return share;
    }
    public Result AssignGuards(Country c,string level)
    {
        if(level is not ("local" or "standard" or "guard"))return Result.No("驻防方式应为 local、standard 或 guard");
        c.Occupation=level;
        UpdateIndustry(c);
        return Result.Yes($"守备任务占用野战兵力 {c.SecurityFraction:P1}");
    }

    private void UpdateIndustry(Country c)
    {
        double civ=0,mill=0,damage=0,weight=0,occupation=0,own=0,refineries=0;
        Yield output=default;
        double security=0,controlled=0;
        foreach(int i in Lands(c.Tag))
        {
            var p=Map[i]; var r=R(i);
            double w=Weight(p);
            bool home=IsCore(c.Tag,i);
            double integration=home?1:r.Owner==c.Tag?.51:.31;
            integration*=1-r.Resistance*.007;
            var old=Nations[p.Tag];
            double part=w/Math.Max(1,IndustryWeight[p.Tag]);
            if(r.Owner!=c.Tag && !home)
            {
                // Estimate rear-area duties from population and local damage.
                // Newly occupied districts rely first on the passing armies,
                // then on permanent protection of railways and supply stores.
                double population=part*old.Population*1e6;
                double turnover=Limit((D-r.LastChange)/555.0,.06,1);
                controlled+=population;
                security+=turnover*((p.IsHub?205:18)+population*(.00053+.00017*r.Resistance+.002*r.Damage));
            }
            civ+=integration*(r.Industry+part*old.Civil+r.MovedCivil);
            mill+=integration*(r.Arsenal+part*old.Arms+r.MovedArms);
            if(home)own+=w;
            else
            {
                occupation+=w;
            }
            damage+=r.Damage*w;
            weight+=w;
            refineries+=r.Refinery*integration*(1-r.Damage);
            output+=Accessible(i);
        }
        c.AirStations=Stations(c);
        c.IndustryBase=civ; c.ArmsBase=mill;
        c.OccupiedPopulation=controlled;
        c.SecurityNeed=security;
        double share=c.Occupation switch { "local"=>.55,"guard"=>1.35,_=>1.0 };
        c.SecurityFraction=Limit(security*share/Math.Max(1,c.Fielded),0,.42);
        c.IndustryHealth=Limit(1-damage/Math.Max(1,weight)-Math.Min(.15,occupation/(own+50)*.036),.25,1)*
            (1-.55*c.MaritimeStress);
        c.OilDelta=Math.Round(output.Oil-c.Def.Oil,6);
        c.SteelDelta=Math.Round(output.Steel-c.Def.Steel,6);
        c.RubberDelta=Math.Round(output.Rubber-c.Def.Rubber,6);
        c.StoredOil=refineries*(c.Has("synthetic")?6:3);
        c.RailStock=refineries;
    }
    private void Supplies(Country c)
    {
        double weighted=0,divs=0;
        foreach(var a in c.Armies)
        {
            DrawRations(c,a);
            weighted+=a.Supply*a.Divisions;
            divs+=a.Divisions;
            bool quiet=D-a.LastMoved>8;
            var commander=Commander(c,a);
            bool engaged=D-a.LastCombat<=1;
            if(!engaged && quiet && a.Order is "front" or "plan" or "auto")
                a.Prepared=Limit(a.Prepared+(.021+(c.Has("radio")?.008:0))*a.Supply);
            if(a.To!=0)a.Prepared=Limit(a.Prepared-.022);
            // A stationary, supplied formation can reassemble stragglers
            // faster than a column which is still on the road.
            double recovery=engaged?0:(.012+.012*c.Training)*a.Supply*
                (a.To!=0?.31:quiet?1:.73)*(a.Org<.42 && a.To==0?1.30:1);
            if(commander?.Trait=="reserve")recovery*=1.22;
            if(commander?.Using("rally",D)==true)recovery*=1.7;
            if(a.To>0 && commander?.Using("march",D)==true)recovery-=.012;
            a.Org=Limit(a.Org+recovery-(a.Supply<.33?.012:0),.04,1);
            double dig=.022*(commander?.Trait=="fort"?1.4:1)*(commander?.Using("stand",D)==true?2:1);
            a.Dig=Limit(a.Dig+(quiet && a.To==0 && !engaged?dig:-.04));
        }
        ReplaceLosses(c,D);
        c.Supply=divs>0?weighted/divs:1;
    }

    public static double MillRate(Country c)
    {
        double technology=1+(c.Has("machine")?.09:0)+(c.Has("assembly")?.12:0)+(c.Has("tooling")?.12:0)+(c.Has("mobilize")?.1:0);
        return c.Mills*c.Efficiency*c.IndustryHealth*technology*(.61+c.Economy*.17)*
            (.71+.004*c.Stability)*(1-.04*Math.Max(0,c.Conscription-2))*(1-c.Fatigue*.0025);
    }
    public static double[] Output(Country c)
    {
        double units=c.FactoryFlow*.01;
        return [c.Production[0]*units*36,c.Production[1]*units*(c.Has("armor")?.77:.67),
            c.Production[2]*units*1.88,c.Production[3]*units*.84];
    }
    public static double Demand(Country c,string item) => item switch {
        "oil"=>c.Consumption,"steel"=>Math.Max(.2,MillRate(c)*.98+c.Yards*.29),
        "rubber"=>Math.Max(.12,MillRate(c)*(c.Production[2]+c.Production[3]+c.Production[1]*.42)*.003),
        _=>0 };
    public static double Extraction(Country c,string item) => item switch {
        "oil"=>Math.Max(0,c.BaseOil+c.OilDelta+c.StoredOil)*(c.Has("refining")?1.2:1),
        "steel"=>Math.Max(0,c.BaseSteel+c.SteelDelta)*(c.Has("metallurgy")?1.25:1),
        "rubber"=>Math.Max(0,c.BaseRubber+c.RubberDelta)+(c.Has("synthetic")?c.RailStock:0),
        _=>0 };
    public static double Burn(Country c)
    {
        double flying=ReadyPlanes(c);
        if(c.AirMission=="reserve")flying=Math.Min(flying,c.Wings.Where(w=>w.Mission!="reserve").Sum(w=>w.Size));
        else if(c.Wings.Count>0)flying=Math.Max(0,flying-c.Wings.Where(w=>w.Mission=="reserve").Sum(w=>w.Size));
        double mechanized=c.Divisions*.06+Math.Min(c.Tanks,300*c.Divisions)*.00175+
            Math.Min(c.Trucks,230*c.Divisions)*.00065+(.18*ReadyPlanes(c)+.82*flying)*.0022+c.Ships*.085;
        double sea=c.SeaMission switch { "reserve"=>.75,"supremacy"=>1.15,_=>1 };
        return (c.AtWar?1.03:.25)*mechanized*(c.Posture=="rapid"?1.12:1)*sea*(c.Has("conservation")?.85:1);
    }

    // Today's deliveries can still power vehicles when storage is empty.
    // Sustained operations additionally require a reserve for shortfalls.
    public static double FuelReadiness(Country c,double days=16) =>
        Limit(.57*c.FuelFulfilled+.43*Limit(c.Fuel/Math.Max(1,c.Consumption*days)),.06,1);

    private void EconomyDay(Country c)
    {
        if(Every(c,10) || D==1)UpdateIndustry(c);
        c.Power=Limit(c.Power+.65+c.Stability*.004-(c.Focus!=""?.25:0)-(c.AtWar?.06:0),0,600);
        c.Bank=Limit(c.Bank+.07*c.Factories-.015*c.Mills,0,20000);
        c.Training=Limit(c.Training+.000033,.18,1);
        c.Efficiency=Limit(c.Efficiency+.00066,.35,.98);
        c.Reserves+=c.Population*.000023*c.DraftFraction;
        if(c.AtWar)
        {
            c.WarDays++; c.PeaceDays=0;
            c.Fatigue=Limit(c.Fatigue+.014+.013*c.VictoryLoss,0,100);
            bool invaded=c.Rivals.Any(t=>Conflict(c.Tag,t)?.B==c.Tag);
            c.Support=Limit(c.Support+(invaded?.061:.014)-c.Fatigue*.00018,8,96);
        }
        else
        {
            c.PeaceDays++;c.WarDays=0;
            c.Fatigue=Math.Max(0,c.Fatigue-.09);
            c.Support=Limit(c.Support+(S.Tension>25?.014:.0015),5,90);
        }
        c.Stability=Limit(c.Stability+(.0034-c.Fatigue*.000135-.0012*Math.Max(c.Conscription-2,0))
            +(c.AtWar?-.0025:.003),5,96);
        double readinessTarget=(c.AtWar?.98:c.Def.Expansionist?.92:.45+S.Tension*.0036)+(c.Has("staff")?.03:0);
        c.Readiness=Limit(c.Readiness+(readinessTarget-c.Readiness)*(c.AtWar?.005:.00136),.08,1);
        c.Planning=Limit(c.Planning+(c.Has("radio")?.0042:.003));
        PrepareAir(c);
        c.Consumption=Burn(c);
        c.OilFlow=Extraction(c,"oil")-c.Consumption;
        c.FuelFulfilled=c.Consumption<=0?1:Limit((c.Fuel+Extraction(c,"oil"))/c.Consumption);
        c.Fuel=Limit(c.Fuel+c.OilFlow,0,3600+c.TotalFactories*105+c.BaseOil*160);
        c.Steel+=Extraction(c,"steel");
        c.Rubber+=Extraction(c,"rubber");
        double steel=Demand(c,"steel"),rubber=Demand(c,"rubber");
        c.SteelSupply=Limit(c.Steel/steel);
        c.RubberSupply=Limit(c.Rubber/rubber);
        c.Steel=Limit(c.Steel-steel,0,1200+c.Mills*60+c.BaseSteel*35);
        c.Rubber=Limit(c.Rubber-rubber,0,600+c.Mills*20+c.BaseRubber*40);
        c.FactoryFlow=MillRate(c)*(.52+.32*c.SteelSupply+.16*c.RubberSupply);
        var output=Output(c);
        c.Guns+=output[0]; c.Tanks+=output[1]; c.Trucks+=output[2]; c.Aircraft+=output[3];
        double shipWork=c.Yards*c.IndustryHealth*(c.Has("shipyard")?1.28:1)*(.72+.28*c.SteelSupply);
        c.Ships+=shipWork*.0034;
        c.Convoys+=shipWork*.006;
        if(c.Fuel<c.Consumption*20 && (c.Tag==S.Player||c.Def.GreatPower) && Mark("fuel/"+c.Tag,270))Report("fuel",c.Tag);
        if((c.SteelSupply<.6 || c.RubberSupply<.6) && c.Tag==S.Player && Mark("short/"+c.Tag,150))
            Report("shortage",c.Tag,note:$"钢材到位率 {c.SteelSupply:P0}，橡胶到位率 {c.RubberSupply:P0}。");
        Programs(c);
        Construction(c);
        for(int j=c.Recruits.Count-1;j>=0;j--)
        {
            var r=c.Recruits[j];
            if(c.Besieged!=0 && LocalStores(c,r.At)<.45 && !(S.FastTraining && S.Player==c.Tag))continue;
            if(--r.Days>0 && !((S.FastTraining || S.InstantBuild) && S.Player==c.Tag))continue;
            if(R(r.At).Control!=c.Tag) r.At=c.Capital;
            if(R(r.At).Control!=c.Tag)continue;
            int personnel=r.Design?.Men??Army.Size(r.Kind);
            var target=c.Armies.Where(a=>a.Type==r.Kind && a.Design==r.Design && a.Order=="auto" && a.Divisions+r.Count<=10 && !InAction(a.Id) &&
                (!c.AtWar || a.At==r.At)).OrderBy(a=>Distance(a.At,r.At)).FirstOrDefault();
            if(target!=null)
            {
                target.BlendEquipment(r.Count/(double)(target.Divisions+r.Count));
                target.Strength=Limit((target.Men+r.Count*personnel)/((target.Divisions+r.Count)*personnel));
                target.Request=(target.Request*target.Divisions+r.Count)/(target.Divisions+r.Count);
                target.Stocks=(target.Stocks*target.Divisions+4*r.Count)/(target.Divisions+r.Count);
                target.Divisions+=r.Count;
                CargoChanged(c);
                target.Org*=.91;
            }
            else
            {
                var unit=Raise(c,r.Kind,r.Count,r.At);unit.Design=r.Design;
                if(r.Design!=null)unit.Name=$"第 {unit.Id} {r.Design.Name}";
            }
            c.Mobilized+=personnel*r.Count;
            c.Recruits.RemoveAt(j);
            if(c.Tag==S.Player) Report("train",c.Tag,at:r.At,note:$"编制为 {r.Count} 个{UnitName(r.Kind)}师。");
        }
        Supplies(c);
        if(c.Supply<.56 && (c.Tag==S.Player || c.Def.GreatPower) && Mark("supply/"+c.Tag,180))Report("supply",c.Tag);
    }
}

