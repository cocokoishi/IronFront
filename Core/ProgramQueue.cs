namespace IronFront.Core;

public sealed record ProgramJob(string Id,string Name,int Start,int Finish,bool Active,bool Goal);
public sealed partial class Simulation
{
    public static List<string> Targets(Country c,bool focus)=>focus?c.NationalTargets:c.ResearchTargets;
    public static bool Working(Country c,bool focus,string id)=>focus?c.Focus==id:c.Studies.Any(s=>s.Id==id);
    public static double Completion(Country c,bool focus,ProgramSpec p)=>Math.Clamp(
        (focus?(c.Focus==p.Id?c.FocusProgress:0):c.Studies.Find(t=>t.Id==p.Id)?.Progress??0)/p.Days,0,1);
    public static int Remaining(Country c,bool focus,ProgramSpec p)=>
        (int)Math.Ceiling((1-Completion(c,focus,p))*p.Days/Math.Max(.01,focus?c.FocusSpeed:ResearchSpeed(c))-1e-8);

    // Resolve goals in player order. A shared prerequisite appears once, and
    // existing work stays in its own slot even when priorities are changed.
    public static List<ProgramSpec> Requirements(Country c,bool focus,IEnumerable<string> goals)
    {
        var lib=focus?Focuses:Techs;
        var seen=new HashSet<string>();
        var path=new List<ProgramSpec>();
        void Add(string id)
        {
            if(c.Has(id) || !seen.Add(id))return;
            var p=lib[id];
            foreach(string key in p.Needs)Add(key);
            path.Add(p);
        }
        foreach(string id in goals)Add(id);
        return path;
    }

    // Earliest starts at current speed and current capacity. The forecast
    // assumes enough political power at each start. It never rolls the RNG.
    public List<ProgramJob> Schedule(Country c,bool focus,string preview="")
    {
        var goals=Targets(c,focus);
        IEnumerable<string> requested=preview==""?goals:goals.Append(preview);
        var lib=focus?Focuses:Techs;
        var tasks=Requirements(c,focus,requested);
        var output=new List<ProgramJob>();
        var finish=new Dictionary<string,int>();
        void Assign(string id,int start,bool running)
        {
            int end=start+Math.Max(1,Remaining(c,focus,lib[id]));
            finish[id]=end;
            output.Add(new ProgramJob(id,lib[id].Name,start,end,running,goals.Contains(id) || id==preview));
        }
        if(focus && c.Focus!="")Assign(c.Focus,D,true);
        if(!focus)foreach(var s in c.Studies)Assign(s.Id,D,true);
        tasks.RemoveAll(p=>finish.ContainsKey(p.Id));
        int today=D,capacity=focus?1:c.ResearchSlots;
        while(tasks.Count>0)
        {
            int used=output.Count(s=>s.Finish>today);
            for(int i=0;i<tasks.Count && used<capacity;)
            {
                var entry=tasks[i];
                if(entry.Needs.Any(key=>!c.Has(key) && finish.GetValueOrDefault(key,int.MaxValue)>today))
                {i++;continue;}
                Assign(entry.Id,today,false);
                tasks.RemoveAt(i);used++;
            }
            int next=output.Where(s=>s.Finish>today).Select(s=>s.Finish).DefaultIfEmpty(0).Min();
            if(next<=today)break;
            today=next;
        }
        return output;
    }

    public Result SetTarget(Country c,bool focus,string action,string id="")
    {
        var lib=focus?Focuses:Techs;
        var goals=Targets(c,focus);
        if(!c.Active)return Result.No("国家无法继续执行项目");
        if(action=="clear")
        {
            goals.Clear();
            return Result.Yes("已清空后续目标，已立项的工作会继续");
        }
        if(!lib.TryGetValue(id,out var spec))return Result.No("没有此项目，请查询科研或国家任务列表");
        if(action is "first" or "remove")
        {
            if(!goals.Remove(id))return Result.No("此项目不在目标列表中");
            if(action=="remove")return Result.Yes("已移出目标 · "+spec.Name+"，已开始的项目会继续");
            goals.Insert(0,id);
        }
        else if(action=="add")
        {
            if(c.Has(id) || Working(c,focus,id) || goals.Contains(id))return Result.No("项目已完成、执行中或已列入目标");
            goals.Add(id);
        }
        else return Result.No("有效操作为 add、first、remove、clear");
        ServiceTargets(c,focus);
        return Result.Yes((c.Has(id)?"已完成":Working(c,focus,id)?"已开始":"已列入计划")+" · "+spec.Name);
    }

    private void ServiceTargets(Country c,bool focus)
    {
        var goals=Targets(c,focus);
        if(goals.Count==0)return;
        goals.RemoveAll(c.Has);
        if(focus?c.Focus!="" || c.Power<10:c.Studies.Count>=c.ResearchSlots)return;
        foreach(var p in Requirements(c,focus,goals))
        {
            if(!p.Available(c) || Working(c,focus,p.Id))continue;
            if(focus)StartFocus(c,p.Id);
            else Research(c,p.Id);
            if(focus?c.Focus!="" || c.Power<10:c.Studies.Count>=c.ResearchSlots)break;
        }
        goals.RemoveAll(c.Has);
    }

    private void RemoveDependents(Country c,bool focus,string id)
    {
        Targets(c,focus).RemoveAll(key=>Requirements(c,focus,[key]).Any(p=>p.Id==id));
    }
    public Result CancelProject(Country c,bool focus,string id)
    {
        if(id=="" || !Working(c,focus,id))return Result.No("该项目尚未开始");
        if(focus){c.Focus="";c.FocusProgress=0;}
        else c.Studies.RemoveAll(s=>s.Id==id);
        RemoveDependents(c,focus,id);
        return Result.Yes("已取消当前项目和依赖它的后续目标");
    }
}

public sealed partial class Desk
{
    private Reply ProgramDesk()
    {
        bool focus=One(1,"research","focus")=="focus";
        string action=Key(2);
        if(action is not ("" or "show" or "preview"))
            return Game.SetTarget(Me,focus,action,Key(3));
        string preview=action=="preview"?Key(3):"";
        if(action=="preview" && !(focus?Simulation.Focuses:Simulation.Techs).ContainsKey(preview))
            return Reply.No("请指定有效的项目代号");
        var jobs=Game.Schedule(Me,focus,preview);
        var rows=jobs.Select(p=>$"{(p.Active?"进行中":"计划")}  {p.Id}  {p.Name}  {Catalog.Format(p.Start)} → {Catalog.Format(p.Finish)}");
        return Reply.Yes(jobs.Count==0?"暂无项目":string.Join("\n",rows),
            new{goals=Simulation.Targets(Me,focus),jobs,focus,preview});
    }
}
