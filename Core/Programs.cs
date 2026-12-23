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
    public static double ResearchSpeed(Country c) => (1+(c.Has("computing")?.14:0))
        * (.87+c.Stability*.0017) * (c.Fatigue>65?.86:1)*(c.Home.LabDays>0?1.15:1);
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
    public bool AvailableProgram(Country c,ProgramSpec spec)=>
        spec.Available(c) || c.Tag==S.Player && S.InstantResearch && !c.Has(spec.Id);
    public Result Unlock(Country c,string id)
    {
        if(!Techs.TryGetValue(id,out var tech) || c.Has(id))return Result.No("找不到科技或已掌握");
        c.Studies.RemoveAll(t=>t.Id==id);c.ResearchTargets.Remove(id);c.Technologies.Add(id);c.LastTech=D;
        Report("research",c.Tag,note:tech.Effect+"。",amount:tech.Name);
        return Result.Yes("已掌握 "+tech.Name);
    }
    public IEnumerable<string> Neighbors(string tag) => Lands(tag).SelectMany(i=>Map[i].Adjacent)
        .Select(i=>R(i).Control).Where(t=>t!=tag).Distinct();

    private void ResearchDay(Country c)
    {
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
        if(c.ResearchTargets.Count>0)ServiceTargets(c);
    }

    private double ProgramValue(Country c,ProgramSpec p)
    {
        var crisis=Alarm(c) || c.Support>63;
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
            "补给" => c.Supply<.7?2.45:c.Divisions>24 || c.Columns.Count>0?1.8:1.18,
            "民生" => c.Stability<51?2.28:1,
            "兵源" => c.Reserves<30000?2.55:1.15,
            "海军" => c.Doctrine=="制海" && navy?2.14:navy?1:.1,
            "空军" or "防空" => c.Aircraft>800?1.87:c.Aircraft>100?1.21:.51,
            "贸易" => c.RubberSupply<.86 || c.SteelSupply<.8?2:1,
            _ => .9,
        };
        if(p.Group=="海军" && c.Yards==0)return -1;
        if(p.Id=="winter" && Math.Abs(Map[c.Capital].Latitude)<38)return .15;
        if(p.Id=="landing" && c.Doctrine=="制海")score*=1.32;
        return score*Range(.88,1.13)*Math.Pow(160.0/p.Days,.13);
    }

    private void AssignLaboratories(Country c)
    {
        while(c.Studies.Count<c.ResearchSlots)
        {
            var tech=Techs.Values.Where(t=>t.Available(c) && !Working(c,t.Id) && (t.Group!="海军" || c.Yards>0))
                .MaxBy(t=>ProgramValue(c,t));
            if(tech==null)break;
            Research(c,tech.Id);
        }
    }
}

