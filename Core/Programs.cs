using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed record ProgramSpec(string Id,string Name,string Group,int Days,string[] Needs,string Effect,string Role)
{
    public bool Available(Country c) => !c.Has(Id) && Needs.All(c.Has);
    public static Dictionary<string,ProgramSpec> Read(string source) => Rows(source)
        .Select(p=>new ProgramSpec(p[0],p[1],p[2],int.Parse(p[3]),p[4].Split(',',StringSplitOptions.RemoveEmptyEntries),p[5],p[6]))
        .ToDictionary(p=>p.Id);
}

public readonly record struct Result(bool Ok,string Message)
{
    public static Result Yes(string text) => new(true,text);
    public static Result No(string text) => new(false,text);
}

public sealed partial class Simulation
{
    public static readonly Dictionary<string,ProgramSpec> Techs = ProgramSpec.Read("Tech");
    public static readonly Dictionary<string,ProgramSpec> Focuses = ProgramSpec.Read("Focus");
    public static double ResearchSpeed(Country c) => (1+(c.Has("institute")?.1:0)+(c.Has("computing")?.14:0))
        * (.87+c.Stability*.0017) * (c.Fatigue>65?.86:1);
    public Result Research(Country c,string id)
    {
        if(!Techs.TryGetValue(id,out var t)) return Result.No("未知研究课题");
        if(S.InstantResearch && c.Tag==S.Player)return Unlock(c,id);
        if(c.Studies.Any(s=>s.Id==id) || c.Has(id))return Result.No("该技术已在研究或已经掌握");
        if(c.Studies.Count>=c.ResearchSlots) return Result.No("研究席位已满");
        if(!t.Available(c))return Result.No("需要先研究 "+string.Join("、",t.Needs.Where(n=>!c.Has(n)).Select(n=>Techs[n].Name)));
        c.Studies.Add(new Study{Id=id});
        return Result.Yes("研究已立项 · "+t.Name);
    }
    public Result StartFocus(Country c,string id)
    {
        if(!Focuses.TryGetValue(id,out var p) || !AvailableProgram(c,p,true))return Result.No("该国家任务不可用，请核对前置任务");
        if(c.Focus!="")return Result.No("已有国家任务，取消后才能变更");
        if(c.Power<10)return Result.No("需要 10 政治点");
        c.Focus=id; c.FocusProgress=0; c.Power-=10;
        if(S.FastFocus && c.Tag==S.Player)return GrantFocus(c,id);
        return Result.Yes("内阁批准 · "+p.Name);
    }
    public bool AvailableProgram(Country c,ProgramSpec spec,bool focus)=>
        spec.Available(c) || c.Tag==S.Player && (focus?S.FreeFocus:S.InstantResearch) && !c.Has(spec.Id);
    public Result Unlock(Country c,string id)
    {
        if(!Techs.TryGetValue(id,out var tech) || c.Has(id))return Result.No("找不到科技或已掌握");
        c.Studies.RemoveAll(t=>t.Id==id);c.ResearchTargets.Remove(id);c.Technologies.Add(id);c.LastTech=D;
        Report("research",c.Tag,note:tech.Effect+"。",amount:tech.Name);
        return Result.Yes("已掌握 "+tech.Name);
    }
    public Result GrantFocus(Country c,string id)
    {
        if(!Focuses.TryGetValue(id,out var f) || c.Has(id))return Result.No("国家任务不存在或已完成");
        if(c.Focus!="" && c.Focus!=id)return Result.No("已有其他国家任务，请先取消或完成");
        c.Focus=id;CompleteFocus(c);UpdateIndustry(c);S.Revision++;
        return Result.Yes("国家任务完成 · "+f.Name);
    }
    private void CompleteFocus(Country c)
    {
        var f=Focuses[c.Focus];
        c.Policies.Add(c.Focus);
        c.NationalTargets.Remove(c.Focus);
        switch(c.Focus)
        {
            case "works": c.CivBonus+=2; break;
            case "electrify": c.CivBonus+=3; c.Stability+=3; break;
            case "heavy": c.ArmsBonus+=3; c.BaseSteel+=12; break;
            case "reserve": c.Fuel+=1600; c.Steel+=900; c.Rubber+=400;break;
            case "oilfields":c.BaseOil+=5;break;
            case "arsenal":c.ArmsBonus+=2;c.Support+=5;break;
            case "standard":c.Guns+=4500;c.Efficiency+=.07;break;
            case "armored":c.Tanks+=440;c.Trucks+=800;break;
            case "airforce":c.Aircraft+=180;R(c.Capital).Flak+=2;break;
            case "aviation":c.Aircraft+=150;break;
            case "shipbuilding":c.Yards+=3;c.Convoys+=24;break;
            case "staff":c.Training=Math.Min(1,c.Training+.08);c.Experience+=18;break;
            case "border":
                foreach(int i in Lands(c.Tag).Where(i=>Map[i].Tag==c.Tag && Map[i].Adjacent.Any(j=>R(j).Control!=c.Tag))
                    .OrderByDescending(i=>Map[i].Value).Take(6)) R(i).Fort=Math.Min(10,R(i).Fort+2);
                break;
            case "depots":
                foreach(int i in Lands(c.Tag).OrderByDescending(i=>Map[i].Value).Take(6))
                    R(i).Rail=Math.Min(10,R(i).Rail+2);
                c.Trucks+=450;break;
            case "rails":c.Trucks+=1000;break;
            case "university":c.ResearchSlots++;break;
            case "housing":c.Stability+=9;c.Fatigue=Math.Max(0,c.Fatigue-8);break;
            case "health":c.Stability+=5;break;
            case "unity":c.Support+=9;c.Stability+=4;c.Unity=Limit(c.Unity+.06);break;
            case "service":
                c.DraftBalance+=c.Population*.006;
                c.DraftBatch=Math.Max(0,c.DraftBalance);
                break;
            case "contacts":c.Convoys+=30;break;
            case "concert":
                foreach(var t in Neighbors(c.Tag).Where(t=>!c.Hostile(t)))
                {
                    c.Trust[t]=Limit(c.Opinion(t)+15,-100,100);
                    C(t).Trust[c.Tag]=Limit(C(t).Opinion(c.Tag)+15,-100,100);
                }
                c.Power+=40;break;
            case "investment":c.CivBonus+=2;c.BaseRubber+=6;break;
            case "mobilize":c.ArmsBonus+=3;break;
        }
        if(c.Tag==S.Player || c.Def.GreatPower && Mark("plan/"+f.Id,400))
            Report("focus",c.Tag,note:f.Effect+"。",amount:f.Name);
        c.Stability=Limit(c.Stability,0,100);c.Support=Limit(c.Support,0,100);c.Power=Limit(c.Power,0,600);
        c.Focus=""; c.FocusProgress=0;
    }
    public IEnumerable<string> Neighbors(string tag) => Lands(tag).SelectMany(i=>Map[i].Adjacent)
        .Select(i=>R(i).Control).Where(t=>t!=tag).Distinct();

    private void Programs(Country c)
    {
        if(c.Focus!="")
        {
            c.FocusProgress+=c.FocusSpeed;
            if(c.FocusProgress>=Focuses[c.Focus].Days || (c.Tag==S.Player && S.InstantBuild))CompleteFocus(c);
        }
        if(c.NationalTargets.Count>0)ServiceTargets(c,true);
        if(c.Studies.Count==0 && c.ResearchTargets.Count==0)return;
        var speed=ResearchSpeed(c);
        for(int k=c.Studies.Count-1;k>=0;k--)
        {
            var project=c.Studies[k];
            project.Progress+=speed;
            var t=Techs[project.Id];
            if(project.Progress<t.Days && !(c.Tag==S.Player && S.InstantBuild))continue;
            c.Technologies.Add(t.Id);c.ResearchTargets.Remove(t.Id);
            c.Studies.RemoveAt(k);
            c.LastTech=D;
            if(c.Tag==S.Player || c.Def.GreatPower && Mark("scientific/"+t.Id,720))
                Report("research",c.Tag,note:t.Effect+"。",amount:t.Name);
        }
        if(c.ResearchTargets.Count>0)ServiceTargets(c,false);
    }

    private double ProgramValue(Country c,ProgramSpec p)
    {
        var crisis=c.AtWar || c.Hostile("GER") || c.Support>63;
        bool navy=c.Yards>=4;
        double score=p.Role switch
        {
            "研究" => D<1450?2.4:.6,
            "建设" => crisis?1.2:D<1300?2.3:1.3,
            "防御" => c.Def.Expansionist?1.05:crisis||c.Doctrine=="筑垒"?2.15:1.3,
            "作战" => c.Def.Expansionist||crisis?2.1:1.35,
            "生产" => c.Mills>=5?1.94:1.12,
            "能源" => c.BaseOil<c.Mills*.48?1.9:.42,
            "钢铁" => c.BaseSteel<c.Mills*1.2?1.7:.87,
            "装甲" => c.Doctrine=="机动"?2.25:c.Mills>15?1.6:.42,
            "补给" => c.Supply<.7?2.45:c.Tag is "GER" or "SOV" or "USA" or "CHI"?1.8:1.18,
            "民生" => c.Stability<51?2.28:1,
            "兵源" => c.Reserves<30000?2.55:1.15,
            "海军" => c.Doctrine=="制海" && navy?2.14:navy?1:.1,
            "空军" or "防空" => c.Aircraft>800?1.87:c.Aircraft>100?1.21:.51,
            "贸易" => c.RubberSupply<.86 || c.SteelSupply<.8?2:1,
            _ => .9,
        };
        // Small economies cannot finance every large force program.
        if(p.Id=="shipbuilding" && !Origins[c.Tag].Any(i=>Map[i].Port))return -1;
        if(p.Group=="海军" && c.Yards==0)return -1;
        if(p.Id=="winter" && Math.Abs(Map[c.Capital].Latitude)<38)return .15;
        if(p.Id=="service" && c.Population>50000000)score*=.7;
        if(p.Id=="landing" && c.Doctrine=="制海")score*=1.32;
        return score*Range(.88,1.13)*Math.Pow(160.0/p.Days,.13);
    }

    private void PlanPrograms(Country c)
    {
        if(c.Focus=="" && c.Power>=13)
        {
            var f=Focuses.Values.Where(f=>f.Available(c)).MaxBy(f=>ProgramValue(c,f));
            if(f!=null && ProgramValue(c,f)>0)StartFocus(c,f.Id);
        }
        while(c.Studies.Count<c.ResearchSlots)
        {
            var tech=Techs.Values.Where(t=>t.Available(c) && !c.Studies.Any(p=>p.Id==t.Id)).MaxBy(t=>ProgramValue(c,t));
            if(tech==null || ProgramValue(c,tech)<=0)break;
            Research(c,tech.Id);
        }
    }
}

