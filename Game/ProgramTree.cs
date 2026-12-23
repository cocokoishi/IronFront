using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    // A two-unit step is one full row. Half rows let parents sit between
    // their children without ever obscuring the connecting lines.
    private readonly record struct ProjectTile(int Column,int Row,int Art);
    private static readonly Dictionary<string,ProjectTile> Tiles=new()
    {
        ["machine"]=new(0,3,0),["assembly"]=new(1,0,1),["tooling"]=new(2,0,2),
        ["dispersion"]=new(1,2,3),["construction"]=new(0,8,4),["cranes"]=new(1,8,4),
        ["synthetic"]=new(1,4,5),["refining"]=new(2,4,5),["metallurgy"]=new(1,6,6),
        ["radio"]=new(0,4,7),["radar"]=new(1,2,8),["computing"]=new(1,6,9),["operations"]=new(2,6,30),
        ["medic"]=new(0,8,10),["antibiotics"]=new(1,8,11),
        ["infantry"]=new(0,3,12),["artillery"]=new(1,1,13),["antitank"]=new(2,1,13),
        ["automatic"]=new(1,3,34),["engineer"]=new(1,5,14),
        ["armor"]=new(0,4,15),["medium"]=new(1,2,15),["combined"]=new(2,2,35),
        ["repair"]=new(1,6,19),["logistics"]=new(0,4,17),["motorpool"]=new(1,2,16),
        ["gauge"]=new(2,2,17),["winter"]=new(1,6,18),["fighter"]=new(0,4,20),
        ["interceptor"]=new(1,1,21),["closeair"]=new(1,4,22),["bomber"]=new(1,7,23),
        ["jets"]=new(2,1,24),["sonar"]=new(0,1,25),["submarine"]=new(0,4,26),
        ["carrier"]=new(1,7,27),["landing"]=new(1,4,28),["shipyard"]=new(0,7,4),["escorts"]=new(1,1,29),
        ["works"]=new(0,4,4),["electrify"]=new(1,1,3),["heavy"]=new(2,1,6),
        ["reserve"]=new(1,6,34),["oilfields"]=new(2,5,5),["conservation"]=new(2,7,16),
        ["arsenal"]=new(0,2,34),["standard"]=new(1,0,2),["armored"]=new(2,0,15),
        ["airforce"]=new(1,2,20),["shipbuilding"]=new(1,4,29),["staff"]=new(0,7,35),
        ["border"]=new(1,6,36),["depots"]=new(1,8,16),["rails"]=new(2,8,17),
        ["aviation"]=new(2,2,21),["mobilize"]=new(2,4,1),
        ["institute"]=new(0,1,31),["university"]=new(1,1,32),["housing"]=new(0,5,38),
        ["health"]=new(1,4,10),["unity"]=new(1,6,33),["service"]=new(2,4,12),["defense"]=new(2,6,36),
        ["contacts"]=new(0,4,37),["concert"]=new(1,2,30),["relief"]=new(2,2,39),["investment"]=new(1,6,38)
    };
    private static readonly Dictionary<string,string> Fields=new()
    {
        ["工业"]="生产设备与工业分散",["电子"]="通信、侦察与计算",["陆军"]="步兵、炮兵与救护",
        ["装甲"]="机动与装甲作战",["后勤"]="补给及环境适应",["空军"]="制空与对地支援",["海军"]="舰队与远洋行动",
        ["经济"]="建设产能与保障原料",["军备"]="武装、军官与战备",["社会"]="教育、民生与动员",["外交"]="贸易与区域合作"
    };
    private Texture2D[] _technical=[];
    private bool _focusTree;
    private string _treeBranch="",_project="";
    private bool _seeSchedule;
    private Dictionary<string,ProgramSpec> Programs=>_focusTree?Simulation.Focuses:Simulation.Techs;
    private static readonly string[] TechGroups=["工业","电子","陆军","装甲","后勤","空军","海军"];
    private static readonly string[] PolicyGroups=["经济","军备","社会","外交"];
    private string[] Branches=>_focusTree?PolicyGroups:TechGroups;
    private string ProjectOrder=>"roadmap "+(_focusTree?"focus ":"research ");
    private void ProjectArt(string id,Rect2 card,bool locked=false)
    {
        int index=Tiles[id].Art;
        var atlas=_technical[index/20];
        float w=atlas.GetWidth()/5f,h=atlas.GetHeight()/4f;
        _pen.DrawTextureRectRegion(atlas,card,Rect(index%5*w+2,index%20/5*h+2,w-4,h-4),
            locked?new Color(.69f,.71f,.74f):Colors.White);
    }
    private void InspectProject(string id)
    {
        _project=id;_treeBranch=Programs[id].Group;
        _seeSchedule=false;_modalPage=0;RequestRedraw();
    }
    private void Branch(string topic)
    {
        var matches=Programs.Values.Where(t=>t.Group==topic).ToArray();
        var chosen=matches.FirstOrDefault(t=>Simulation.Working(Side,_focusTree,t.Id)) ??
            matches.FirstOrDefault(t=>t.Available(Side))??matches.FirstOrDefault(t=>!Side.Has(t.Id))??matches[0];
        InspectProject(chosen.Id);
    }
    private void OpenTree(bool focus,string id="",bool schedule=false)
    {
        _focusTree=focus;
        var c=Side;
        if(id=="")id=Simulation.Targets(c,focus).FirstOrDefault()??
            (focus?c.Focus:c.Studies.FirstOrDefault()?.Id??"");
        if(Programs.ContainsKey(id))InspectProject(id);
        else Branch(focus?"军备":"工业");
        _seeSchedule=schedule;
        Modal("programs");
    }
    private static string StateOf(Country c,ProgramSpec t,bool focus)
    {
        if(c.Has(t.Id))return "已完成";
        if(Simulation.Working(c,focus,t.Id))return focus?"执行中":"研究中";
        if(Simulation.Targets(c,focus).Contains(t.Id))return "已规划";
        if(t.Needs.Any(id=>!c.Has(id)))return "待解锁";
        return focus?"可执行":"可研究";
    }

    private void ProgramChart()
    {
        bool focus=_focusTree;
        var c=Side;var lib=Programs;
        if(!lib.ContainsKey(_project))Branch(Branches[0]);
        string summary=focus?$"政治点 {c.Power:0}    /    每项 10":$"科研席位 {c.Studies.Count} / {c.ResearchSlots}    ·    效率 {Simulation.ResearchSpeed(c):P0}";
        Window(32,22,1536,856,focus?"国家任务树":"科技树");
        Flag(c.Tag,241,41,54,34);
        LabelAt(315,44,c.Name+"    /    "+summary,17,Paper,626,_bold);
        Button(1035,39,234,40,_seeSchedule?"返回项目路线":"查看排期  ·  "+Simulation.Targets(c,focus).Count,
            ()=>{_seeSchedule=!_seeSchedule;_modalPage=0;},"查看正在执行的项目和长期目标",_seeSchedule,"policy",16);
        Button(1282,39,203,40,focus?"查看科技树":"国家任务树",()=>OpenTree(!focus),"切换规划内容",glyph:focus?"science":"flag",size:16);
        string[] groups=Branches;
        float width=1494f/groups.Length;
        for(int k=0;k<groups.Length;k++)
        {
            string group=groups[k];
            int done=lib.Values.Count(p=>p.Group==group && c.Has(p.Id));
            int size=lib.Values.Count(p=>p.Group==group);
            int active=lib.Values.Count(p=>p.Group==group && Simulation.Working(c,focus,p.Id));
            Button(55+k*width,105,width-6,48,$"{group}    {done} / {size}",()=>Branch(group),
                Fields[group],!_seeSchedule && _treeBranch==group,size:18);
            if(active>0)Dot(55+(k+1)*width-25,129,4,Green);
        }
        var jobs=Game.Schedule(c,focus);
        if(_seeSchedule)ProjectCalendar(jobs);
        else ProjectGraph(c,lib,jobs);
        ProjectInfo(c,lib[_project],jobs);
    }

    private void ProjectGraph(Country c,Dictionary<string,ProgramSpec> lib,List<ProgramJob> jobs)
    {
        bool focus=_focusTree;
        var path=Simulation.Requirements(c,focus,[_project]).Select(p=>p.Id).ToHashSet();
        path.Add(_project);
        var members=lib.Values.Where(p=>p.Group==_treeBranch).ToList();
        var outline=new Color("394a4c");
        Bevel(55,168,1062,687,new Color("172326"),Line,true);
        for(int x=81;x<1112;x+=33)Box(x,232,1,555,Op(outline,.32f));
        for(int y=233;y<787;y+=33)Box(58,y,1056,1,Op(outline,.32f));
        for(int y=233;y<789;y+=132)
            for(int x=81;x<1112;x+=132){Box(x-4,y,9,1,outline);Box(x,y-4,1,9,outline);}
        LabelAt(78,186,Fields[_treeBranch],20,Paper,458,_bold);
        Right(1091,193,"选择项目查看效果   ·   右键加入计划",15,Muted,_zh,538);
        Rule(73,224,1023);
        const float cw=288,ch=87;
        static Vector2 Spot(string id)
        {
            var pos=Tiles[id];return new Vector2(81+361*pos.Column,241+56*pos.Row);
        }
        foreach(var project in members.OrderBy(p=>path.Contains(p.Id)))
        {
            foreach(string need in project.Needs)
            {
                if(lib[need].Group!=_treeBranch)continue;
                Vector2 from=Spot(need)+new Vector2(cw,ch/2),to=Spot(project.Id)+new Vector2(0,ch/2);
                bool lit=path.Contains(project.Id);
                Color color=lit?Gold:c.Has(need)?Green:new Color("687977");
                float elbow=from.X+30f;
                if(project.Id=="mobilize")elbow-=11;
                var route=new Vector2[]{from,new(elbow,from.Y),new(elbow,to.Y),to};
                _pen.DrawPolyline(route,Op(Black,.8f),lit?8:6,true);
                _pen.DrawPolyline(route,color,lit?3:2,true);
                Tri(to,new(to.X-10,to.Y-6),new(to.X-10,to.Y+6),color);
                Dot(from.X+3,from.Y,4,color);
            }
        }
        foreach(var p in members)
        {
            var loc=Spot(p.Id);
            float x=loc.X,y=loc.Y;
            bool done=c.Has(p.Id),active=Simulation.Working(c,focus,p.Id);
            bool selected=_project==p.Id,queued=!active && jobs.Any(job=>job.Id==p.Id);
            bool available=Game.AvailableProgram(c,p,focus);
            string status=queued?"计划中":StateOf(c,p,focus);
            bool hot=HitArea(Rect(x,y,cw,ch),p.Name,()=>InspectProject(p.Id),p.Name+"   ·   "+status+"\n"+p.Effect,
                done || active || queued || Player==null?null:()=>{InspectProject(p.Id);RunFor(ProjectOrder+"add "+p.Id);});
            var accent=active?new Color("70c8c0"):done?Green:queued?PlanGold:available?Brass:Muted;
            var bg=active?new Color("23494a"):done?new Color("2f4339"):hot || selected?Steel:available?new Color("393e3c"):new Color("232e32");
            Box(x+3,y+4,cw,ch,Op(Black,.57f));
            if(selected)_pen.DrawRect(Rect(x-3,y-3,cw+6,ch+6),Gold,false,2.5f);
            Bevel(x,y,cw,ch,bg,selected || hot?Gold:path.Contains(p.Id)?Brass:Line,done);
            Box(x+1,y+1,4,ch-2,accent);
            ProjectArt(p.Id,Rect(x+9,y+8,71,71),!available && !active && !done);
            _pen.DrawRect(Rect(x+8,y+7,73,73),Op(Black,.88f),false,1);
            LabelAt(x+92,y+12,p.Name,18,done?PlanGreen:Paper,cw-103,_bold);
            LabelAt(x+92,y+48,status,15,accent,89,_zh);
            if(done)Icon("check",x+cw-22,y+56,20,Green);
            else Right(x+cw-13,y+47,$"{(active?"余 ":"")}{Simulation.Remaining(c,focus,p)} 天",15,active?White:Muted,_mono,95);
            if(active)Meter(x+92,y+73,cw-105,6,Simulation.Completion(c,focus,p),PlanGreen);
        }
        Rule(73,792,1023);
        string[] words=["已完成",focus?"可执行":"可研究",focus?"执行中":"研究中","计划中","待解锁"];
        Color[] marks=[Green,Brass,new Color("70c8c0"),PlanGold,Muted];
        for(int i=0;i<words.Length;i++)
        {
            Box(86+i*138,818,11,11,marks[i]);
            Small(105+i*138,811,words[i],Paper,111);
        }
        Right(1092,811,"←   →   切换分支",15,Muted,_zh,272);
    }

    private void ProjectInfo(Country c,ProgramSpec p,List<ProgramJob> scheduled)
    {
        const float x=1132,w=412,inner=x+17,span=w-34;
        bool focus=_focusTree;
        Bevel(x,168,w,687,Gun,Line);
        bool active=Simulation.Working(c,focus,p.Id),done=c.Has(p.Id);
        var goals=Simulation.Targets(c,focus);
        bool goal=goals.Contains(p.Id);
        bool can=Game.AvailableProgram(c,p,focus);
        string name=focus?"国家任务":"科研课题";
        ProjectArt(p.Id,Rect(inner,187,101,101));
        _pen.DrawRect(Rect(inner-1,186,103,103),Bronze,false,1.5f);
        Small(inner+118,186,p.Group+"   /   "+name,Gold,245);
        LabelAt(inner+118,215,p.Name,22,Paper,253,_bold);
        LabelAt(inner+118,258,StateOf(c,p,focus)+"   ·   基础 "+p.Days+" 天",16,done?Green:White,254);
        Rule(inner,305,span);
        Para(inner,320,span,p.Effect,18,White,3);
        Section(inner,412,span,"直接前置",p.Needs.Length==0?"可独立立项":$"{p.Needs.Count(c.Has)} / {p.Needs.Length}");
        for(int i=0;i<p.Needs.Length;i++)
        {
            var req=Programs[p.Needs[i]];
            string desc=req.Group==p.Group?req.Name:req.Group+"   /   "+req.Name;
            Button(inner,451+i*42,span,36,desc,()=>InspectProject(req.Id),"查看前置项目",c.Has(req.Id),
                c.Has(req.Id)?"check":"prev",16);
        }
        if(p.Needs.Length==0)Small(inner,462,"本项目没有前置要求。",Muted,span);
        var plan=scheduled.FirstOrDefault(job=>job.Id==p.Id);
        var trial=plan==null && !done?Game.Schedule(c,focus,p.Id).FirstOrDefault(item=>item.Id==p.Id):plan;
        string estimate=done?"已应用":trial==null?"—":Format(trial.Finish);
        Section(inner,555,span,plan!=null?"预计完成":"若现在规划，预计完成",estimate);
        string chain=done?"效果已经生效。":active?$"进度 {Simulation.Completion(c,focus,p):P0}   ·   尚需 {Simulation.Remaining(c,focus,p)} 天":
            $"尚需 {Simulation.Requirements(c,focus,[p.Id]).Count} 项工作   ·   按当前速度估算";
        Small(inner,594,chain,Muted,span);
        if(active)Meter(inner,625,span,8,Simulation.Completion(c,focus,p),PlanGreen);
        else if(focus && !done)Small(inner,622,"每项开工时花费 10 政治点。余额不足将等待。",Gold,span);
        if(done)
        {
            var next=Programs.Values.Where(t=>t.Needs.Contains(p.Id) && !c.Has(t.Id)).ToArray();
            Section(inner,676,span,"后续项目",next.Length.ToString());
            if(next.Length==0)Small(inner,721,"已完成这条路线。",Muted,span);
            for(int i=0;i<Math.Min(4,next.Length);i++)
            {
                var child=next[i];
                Button(inner+i%2*192,715+i/2*47,186,40,child.Name,()=>InspectProject(child.Id),child.Effect,size:15);
            }
            return;
        }
        if(active)
        {
            Button(inner,667,span,48,"查看排期",()=>{_seeSchedule=true;_modalPage=0;},active:true,glyph:"policy");
            Button(inner,730,span,43,"取消当前项目",Player==null?null:()=>RunFor(focus?"focus cancel":"cancel research "+p.Id),
                "已投入的时间和政治点不返还，同时移除依赖它的目标",size:16);
            Para(inner,788,span,"取消将清除已投入进度和依赖它的目标。",15,Muted,2);
            return;
        }
        if(goal)
        {
            Button(inner,667,span,46,goals[0]==p.Id?"已是首要目标":"优先完成",Player!=null && goals[0]!=p.Id?
                ()=>RunFor(ProjectOrder+"first "+p.Id):null,"当前已开工的项目会继续",true,"next");
            Button(inner,729,span,42,"移出计划",Player!=null?()=>RunFor(ProjectOrder+"remove "+p.Id):null,"保留已经立项的工作");
            Small(inner,793,"更改计划不会丢失已经投入的进度。",Muted,span);
            return;
        }
        bool busy=focus?c.Focus!="":c.Studies.Count>=c.ResearchSlots;
        bool funds=!focus || c.Power>=10;
        bool direct=can && !busy && funds;
        string directText=!can?"需完成前置项目":busy?focus?"已有进行中的任务":"研究席位已满":!funds?"政治点不足":
            focus?"立即执行    10 政治点":"立即研究";
        Button(inner,665,span,48,directText,direct && Player!=null?
            ()=>RunFor((focus?"focus ":"research ")+p.Id):null,"立即开始，保留其他排期",direct,focus?"flag":"science");
        Button(inner,728,span,48,"规划至此",Player!=null?()=>RunFor(ProjectOrder+"add "+p.Id):null,
            "安排全部前置项目，席位空出时自动开始",!direct,"next");
        Small(inner,795,"规划会自动加入所缺前置项目，空闲时开工。",Muted,span);
    }

    private void ProjectCalendar(List<ProgramJob> jobs)
    {
        const int pageSize=6;
        int count=Math.Max(1,(jobs.Count+pageSize-1)/pageSize);
        _modalPage=Math.Clamp(_modalPage,0,count-1);
        Bevel(55,168,1062,687,new Color("19252a"),Line,true);
        LabelAt(80,188,"执行排期",21,Paper,323,_bold);
        Small(265,192,"按当前速度和席位估算，前置完成后自动接续",Muted,688);
        Rule(74,229,1024);
        if(jobs.Count==0)
        {
            CenterText(82,436,1006,"尚未安排工作",24,Gold,_bold);
            CenterText(82,487,1006,"选择上方分支，点选项目后选择「规划至此」。",17,White);
            return;
        }
        int finish=jobs.Max(p=>p.Finish);
        int length=Math.Max(30,finish-Game.D);
        const int bar=441,span=616;
        int day=Game.D;
        LabelAt(81,256,"项目与状态",16,Muted,274);
        for(int i=0;i<=4;i++)
        {
            float xx=bar+span*i/4f;
            CenterText(xx-54,256,108,Format(day+i*length/4),14,Muted,_mono);
            Box(xx,290,1,435,Op(Line,.65f));
        }
        for(int n=0;n<pageSize && n+_modalPage*pageSize<jobs.Count;n++)
        {
            var project=jobs[n+_modalPage*pageSize];
            int y=293+n*72;
            bool chosen=project.Id==_project;
            bool over=HitArea(Rect(75,y,1020,68),"排期 "+project.Name,()=>{_project=project.Id;_treeBranch=Programs[_project].Group;},
                project.Name+"   "+Format(project.Start)+" 至 "+Format(project.Finish));
            if(chosen || over)Bevel(76,y,1017,68,Op(chosen?Olive:Steel,.7f),chosen?Brass:Line);
            ProjectArt(project.Id,Rect(84,y+7,54,54));
            LabelAt(154,y+5,project.Name,17,White,250,_bold);
            Small(154,y+35,project.Active?"进行中":project.Goal?"长期目标":"前置项目",project.Active?Green:project.Goal?Gold:Muted,216);
            float left=bar+(project.Start-day)*span/(float)length;
            float width=Math.Max(3,(project.Finish-project.Start)*span/(float)length);
            Color fill=project.Active?new Color("4b887f"):project.Goal?new Color("9a7742"):Steel;
            Bevel(left,y+18,width,30,fill,Op(Black,.82f));
            string duration=(project.Finish-project.Start)+" 天";
            if(width>68)CenterText(left,y+23,width,duration,14,Paper,_bold,1);
            else if(left+width+61<bar+span)Small(left+width+9,y+23,duration,Muted,61);
            Rule(80,y+69,1010);
        }
        Small(81,747,"点击条目查看详情。优先调整后续目标时，已开始的工作会继续。",Muted,980);
        Pager(79,796,1010,_modalPage,jobs.Count,pageSize,v=>_modalPage=v);
    }

    private void TreeKey(Key key)
    {
        if(key is Key.Right or Key.Left)
        {
            int index=Array.IndexOf(Branches,_treeBranch)+(key==Key.Right?1:-1);
            Branch(Branches[(index+Branches.Length)%Branches.Length]);
        }
        if(key is Key.Tab){_seeSchedule=!_seeSchedule;_modalPage=0;RequestRedraw();}
    }
}
