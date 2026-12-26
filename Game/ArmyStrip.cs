using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    // The foreground menu receives hits before the map. Keep the whole
    // backing plate in the hit list, including gaps between portraits.
    private const float OrdersLeft=482,OrdersWidth=764;
    private bool ArmyTools=>_screen==Screen.Campaign && !_atlasOnly && _modal=="" &&
        !WideDesk && _panel=="army" && Player!=null && _team.Count>0 && Unit!=null;
    private bool CanRetask(Army u)=>!u.Afloat && !u.Withdrawing(S.Day);
    private bool ReadyInField(Army u)=>CanRetask(u) && u.To==0 && u.Route.Count==0 && u.RestUntil<=S.Day &&
        u.Org>=.3 && u.Strength>.08 && Game.Encounter(u.Id)==null;
    private void CreateArmy()
    {
        if(!ArmyTools)return;
        var reply=Send("formarmy "+Ids);
        if(!reply.Ok || reply.Data is not Officer commander)return;
        _leader=commander.Id;
        int page=_tab;
        SelectForces(_team.ToArray());
        _tab=page;
    }

    private void CommandStrip()
    {
        if(_atlasOnly || _modal!="" || WideDesk || _panel is "battle" or "forecast" || PassageOpen || WaybillOpen)return;
        var c=Side;
        if(Player==null)
        {
            const int start=616;
            Casting(start,839,369,57);
            HitArea(Rect(start,839,369,57),"");
            Badge(18,start+29,866,37);
            LabelAt(start+56,853,"观察中   "+c.Name,17,Paper,171,_bold);
            Button(start+230,849,129,37,"接管 "+c.Tag,()=>Send("tag "+c.Tag),active:true,size:16);
            return;
        }
        var groups=c.Armies.GroupBy(a=>a.Leader).OrderBy(g=>g.Key==0?int.MaxValue:g.Key).ToArray();
        const int limit=7;
        int pages=Math.Max(1,(groups.Length+limit-1)/limit);
        _armyPage=Math.Clamp(_armyPage,0,pages-1);
        int n=Math.Min(limit,groups.Length-_armyPage*limit);
        float width=136+Math.Max(1,n)*89;
        float x=OrdersLeft+(OrdersWidth-width)*.5f;
        Casting(x,811,width,89,Iron,true);
        HitArea(Rect(x,811,width,89),"军团栏",hint:"左键选择，Shift 增减，右键编入所选部队。点三角标志启停计划。");
        void SideButton(float at,string label,int stamp,Action open,string tip,Action? secondary=null)
        {
            bool small=pages>1;
            float h=small?49:76;
            bool hot=HitArea(Rect(at,818,54,h),label,open,tip,secondary);
            Bevel(at,818,54,h,hot?Worn:stamp<0?Olive:Gun,Black);
            if(stamp<0)Icon("plus",at+27,small?833:842,small?20:27,hot?White:Gold);
            else Badge(stamp,at+27,small?833:842,small?23:32,hot);
            CenterText(at+1,small?847:864,52,label,14,hot?Gold:Bone,_bold);
        }
        SideButton(x+7,"陆军",5,()=>ToggleDesk("military"),"现役部队、训练与学说   "+Binding("O","F6")+"\n右键选择全部陆军    Ctrl + A",
            ()=>SelectForces(c.Armies.Select(a=>a.Id)));
        if(ArmyTools && Game.VacantCommand(c,Chosen) is {} idle)
            SideButton(x+width-61,"新军团",-1,CreateArmy,
                $"由{idle.Name}带领选中部队   {Chosen.Sum(u=>u.Divisions)}/{idle.Capacity} 师\n"+
                $"{Simulation.Specialties[idle.Trait].Name}    不改变行军和计划\nShift + J 组建    右键或 J 查看全部将领",()=>OpenStaff());
        else SideButton(x+width-61,"将领",12,()=>OpenStaff(),"编组、任命和限时指令   J\n选军后按 Shift + J 交给待命将领");
        if(pages>1)
        {
            Button(x+7,871,54,24,"",_armyPage==0?null:()=>_armyPage--,$"上一页   {_armyPage+1}/{pages}",glyph:"prev");
            Button(x+width-61,871,54,24,"",_armyPage>=pages-1?null:()=>_armyPage++,$"下一页   {_armyPage+1}/{pages}",glyph:"next");
        }
        if(n==0)CenterText(x+61,844,103,"尚无部队",15,Muted,_bold);
        for(int i=0;i<n;i++)
        {
            var group=groups[_armyPage*limit+i];
            var o=group.Key==0?null:c.Officers[group.Key-1];
            CorpsCard(x+69+89*i,o,group.ToArray());
        }
        if(ArmyTools)OrderTools();
    }

    private void CorpsCard(float x,Officer? officer,Army[] troops)
    {
        int id=officer?.Id??0;
        string name=officer?.Name??"未编组";
        int selected=troops.Count(u=>_team.Contains(u.Id));
        bool full=selected==troops.Length;
        float top=selected>0?814:818;
        int divisions=troops.Sum(u=>u.Divisions);
        bool excess=officer!=null && divisions>officer.Capacity;
        int fighting=0,advancing=0;
        foreach(var u in troops)
            if(Game.Encounter(u.Id) is {} b)
            {
                if(b.Unopposed)advancing++;
                else fighting++;
            }
        int locked=troops.Count(u=>!CanRetask(u));
        double org=troops.Sum(u=>u.Divisions*u.Org)/divisions;
        double supply=troops.Sum(u=>u.Divisions*u.Supply)/divisions;
        string title=officer==null?"未编组部队":name+"   "+Simulation.Specialties[officer.Trait].Name;
        int? slot=_savedTeams.Where(g=>g.Value.Length==troops.Length && troops.All(u=>g.Value.Contains(u.Id)))
            .Select(g=>(int?)g.Key).Min();
        if(slot.HasValue)title+="    快捷组 "+slot.Value;
        var names=troops.Select(a=>AtName(a.Retreat!=null?a.To:a.At)).Distinct().Take(3);
        int add=_team.Count>selected?Chosen.Where(u=>u.Leader!=id).Sum(u=>u.Divisions):0;
        string right=add==0?"右键查看将领":officer==null?$"右键解除 {add} 师的隶属关系":
            $"右键编入 {add} 师，编入后 {divisions+add}/{officer.Capacity} 师"+(divisions+add>officer.Capacity?"（超出上限）":"");
        string hint=$"{title}\n{troops.Length} 军   {divisions} 师   交战 {fighting} 军   推进 {advancing} 军   在途或整编 {locked} 军"+
            $"\n组织 {org:P0}    补给 {supply:P0}    {string.Join("、",names)}\n左键选军，再点定位   Shift 增减\n{right}";
        if(excess)hint+="\n现有编制超出上限。选中一部分部队，按 Shift + J 单独组建军团。";
        void Choose()
        {
            if(full && _extend)SelectForces(_team.Except(troops.Select(a=>a.Id)));
            else SelectForces(troops.Select(a=>a.Id),!_extend && full,_extend);
        }
        void Assign()
        {
            if(add==0 || _extend){OpenStaff(id);return;}
            var reply=Send(id>0?$"assign {Ids} {id}":$"unassign {Ids}");
            if(reply.Ok && id>0)_leader=id;
        }
        bool hot=HitArea(Rect(x,top,85,896-top),"选中 "+name,Choose,hint,Assign);
        var color=id==0?Line:Ribbon(id);
        Bevel(x,top,85,896-top,selected>0?Bronze:hot?Worn:Gun,full?Gold:Black);
        Box(x+2,top+1,81,4,color);
        if(selected>0)Box(x+2,top+1,81f*selected/troops.Length,3,Gold);
        if(officer!=null)Portrait(officer,Rect(x+4,top+6,44,46),hot || selected>0);
        else Badge(5,x+26,top+28,33,hot);
        CenterText(x+48,top+5,35,divisions.ToString(),18,excess?Red:full?Gold:White,_bold);
        CenterText(x+48,top+29,35,officer==null?"师":"/"+officer.Capacity,13,excess?Red:Muted,_mono);
        if(fighting>0 || advancing>0 || locked>0)
        {
            Dot(x+12,top+14,9,Ink);
            Icon(fighting>0?"army":advancing>0?"next":"prev",x+12,top+14,15,fighting>0?Red:advancing>0?Blue:Gold);
        }
        else if(officer?.Until>S.Day){Dot(x+12,top+14,9,Olive);Star(x+12,top+14,6,Gold);}
        else if(slot.HasValue)
        {
            Bevel(x+4,top+6,17,18,Ink,Brass);
            CenterText(x+4,top+6,17,slot.Value.ToString(),13,Gold,_mono);
        }
        var plans=OrderedPlans(troops);
        CenterText(x+3,top+52,plans.Length==0?79:56,name,13,selected>0?Paper:Bone,_bold);
        if(plans.Length!=0)
        {
            bool run=plans.All(p=>p.Running);
            var control=Rect(x+58,top+45,25,25);
            string description=string.Join("\n",plans.Select(p=>$"#{p.Id}  {p.Mode}   {AtName(p.Goals[0])}"));
            bool focus=HitArea(control,(run?"暂停 ":"执行 ")+name+" 的计划",()=>SignalPlans(plans,"toggle"),
                description+"\n切换整份计划，包括其他将领协同的部队。右键约定黎明发起。",
                ()=>SignalPlans(plans,"dawn"));
            var at=control.GetCenter();
            Dot(at.X,at.Y,12,Ink);
            Ring(at.X,at.Y,10,focus?Gold:run?PlanGreen:Brass,1.7f);
            Icon(run?"pause":"play",at.X,at.Y,14,focus?White:run?PlanGreen:Gold);
        }
        Meter(x+4,889,77,5,org,supply<.45?Red:Green);
    }

    private void OrderMark(string key,float x,float y,Color ink,bool running)
    {
        void L(float a,float b,float c,float d,float width=2)=>Stroke(x+a,y+b,x+c,y+d,ink,width);
        switch(key)
        {
            case "move":
                foreach(int offset in new[]{-8,2})
                {L(offset,-9,offset+8,0,3);L(offset+8,0,offset,9,3);}
                break;
            case "support":
                Ring(x+7,y-6,5,ink,2);
                L(-12,9,-6,5);L(-4,3,2,-1);L(-7,-8,-3,-7);L(-1,-7,1,-6);
                break;
            case "border":
                L(-14,3,-3,-4,3);L(-3,-4,5,1,3);L(5,1,14,-4,3);
                L(-10,1,-8,6);L(-4,-3,-2,2);L(3,0,5,5);L(10,-2,12,3);
                break;
            case "plan":Icon("flag",x,y,23,ink);break;
            case "thrust":
                L(-9,8,2,-3,5);L(-14,2,-8,-4);L(-2,12,4,6);
                Tri(new(x+11,y-11),new(x-3,y-8),new(x+8,y+3),ink);break;
            case "line":
                L(-14,1,14,1,3);
                for(int p=-11;p<14;p+=7)L(p,-6,p,5);
                break;
            case "guard":Icon("shield",x,y,24,ink);break;
            case "land":Icon("navy",x,y,24,ink);break;
            case "hold":Box(x-8,y-8,16,16,ink);Frame(x-10,y-10,20,20,Op(ink,.5f),1);break;
            case "execute":Icon(running?"pause":"play",x,y,23,ink);break;
        }
    }

    private void OrderTools()
    {
        const float left=OrdersLeft;
        HitArea(Rect(left,705,OrdersWidth,31),"当前指令",hint:"在地图上悬停可检查路线和指令条件");
        Casting(left,740,OrdersWidth,68,Iron,true);
        HitArea(Rect(left,740,OrdersWidth,68),"作战指令");
        var selected=Chosen;
        var operations=OrderedPlans(selected);
        int busy=selected.Count(u=>!CanRetask(u));
        if(busy>0 && busy==selected.Length)
        {
            const string message="部队正在撤退、整编或海运";
            bool planned=operations.Length>0;
            LabelAt(left+21,750,message,17,Gold,planned?240:424,_bold);
            Small(left+21,777,planned?"整份计划仍可启停":"抵达并完成整编后可接令，当前任务继续执行。",Muted,planned?240:449);
            if(planned)
            {
                bool going=operations.All(p=>p.Running);
                Button(left+270,751,198,45,going?"暂停计划":"执行计划",()=>SignalPlans(operations,"toggle"),
                    "按现有计划下达信号，撤退和整编中的部队不会被调走",true,going?"pause":"play",16);
            }
            Button(left+478,751,268,45,"定位当前部队",()=>CenterOn(selected[0].To>0?selected[0].To:selected[0].At),
                glyph:"target",size:16);
            return;
        }
        var plan=ActivePlan();
        bool live=operations.Length>0;
        bool running=live && operations.All(p=>p.Running);
        bool planning=selected.All(u=>!CanRetask(u) || Game.Encounter(u.Id)==null);
        bool adjust=SelectedAdvance()!=null;
        int i=0;
        void Tool(string label,string key,string help,string shortcut="",bool enabled=true,string? hit=null)
        {
            float x=left+7+i*73+(i>=2?9:0)+(i>=8?10:0);
            i++;
            bool active=key==_order || key=="plan" && _order=="phase" || key=="execute" && running;
            void Use()
            {
                if(key=="hold")GroupOrder("hold");
                else if(key=="execute")PlanAction("toggle");
                else Order(key);
            }
            bool hot=HitArea(Rect(x,745,71,57),hit??label,enabled?Use:null,help+
                (shortcut!=""?"   "+shortcut:""));
            var face=!enabled?Inset:active?Bronze:hot?Worn:key=="execute"?Olive:Gun;
            var text=!enabled?Dim:active || hot?Gold:Bone;
            Bevel(x,745,71,57,face,active?Gold:Black,active);
            var ink=key switch
            {
                "plan" or "thrust" or "hold"=>new Color("e19775"),
                "border" or "line" or "guard"=>PlanGreen,
                "land" or "support"=>new Color("95c9db"),_=>Gold
            };
            OrderMark(key,x+35,762,!enabled?Dim:active || hot?White:ink,running);
            if(enabled && shortcut!="")Right(x+66,746,shortcut,11,Muted,_mono,42);
            CenterText(x+1,778,69,label,14,text,_bold);
        }
        const string engaged="交战中的编组须先脱离接触";
        Tool("移动","move","点击友军地块移动，敌方地块进攻。右键也可直接下令。");
        Tool("支援","support","相邻、未交战的部队提供火力，其他部队保持原令。攻克后不跟进   Ctrl + 右键");
        Tool("前线","border",adjust?"重画本次攻势的出发战线，保留进攻目标和当前交战。按 Ctrl 则另设前线":
            planning?"左键布置整段，右键拖出一段。按住 Ctrl 可保持整编":engaged,_classicKeys?"Z":"",planning || adjust);
        Tool(!planning && plan?.Offensive==true?"追加":"进攻线","plan",planning?"点选或拖出目标线。已有进攻线时按住 Shift 可追加下一段":live?"交火时标绘后续目标，保留本场战斗":engaged,
            _classicKeys?"X":"P",planning || plan is {Offensive:true,Finished:<0});
        Tool("突破","thrust",planning?"从己方前线向敌方纵深拖动，指定突破口并集中机动部队":engaged,_classicKeys?"⇧X":"I",planning);
        Tool("防御线","line",planning?"在友军陆地拖出一条防线，部队抵达后守备":engaged,_classicKeys?"C":"X",planning,"布置防线");
        Tool("区域防卫","guard",planning?"点本国地区保护交通要地，按住 Shift 可继续添加地区":engaged,_classicKeys?"V":"",planning);
        bool port=selected.All(a=>Map[a.At].Port && Game.R(a.At).Port>0);
        Tool("登陆","land",port?"点击敌方港口，开始准备登陆行动":"所选部队需在可用港口集结","",port);
        Tool("停止","hold","停止机动和进攻，保留归队入口   Ctrl + Enter 归队","H");
        string toggle=running?"暂停":"执行";
        if(operations.Length>1)toggle+=" "+operations.Length;
        Tool(toggle,"execute",!live?"先绘制进攻线或突破目标":running?"停止推进，保留原计划":"执行攻势。尚未开战时只集结，Shift + Enter 黎明发起","↵",live);
    }
}
