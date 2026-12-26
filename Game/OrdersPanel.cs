using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    // Prefer a contested post. Use the arrival estimate when all
    // selected formations are still approaching.
    private Engagement? SelectedContact(IEnumerable<Army> troops)
    {
        Engagement? first=null;
        foreach(var unit in troops)
            if(Game.Encounter(unit.Id) is {} contact)
            {
                if(!contact.Unopposed)return contact;
                first??=contact;
            }
        return first;
    }

    private void OrdersPanel()
    {
        var units=Chosen;
        Plate(14,103,448,781);
        HitArea(Rect(14,103,448,781),"");
        if(units.Length==0 || Unit is not {} lead)
        {
            Section(Left,134,Pane,"部队已撤编");
            Button(Left,192,Pane,42,"返回陆军",()=>Panel("military"),glyph:"prev");return;
        }
        var c=Side;int divisions=units.Sum(u=>u.Divisions);
        bool single=units.Length==1;
        int commanders=units.Select(u=>u.Leader).Distinct().Count();
        var o=Simulation.Commander(c,lead);
        var rank=Ribbon(lead.Leader);
        Casting(22,110,432,140,Iron,true);
        Box(25,112,426,4,rank);
        var portrait=Rect(Left+3,126,80,95);
        bool appointment=HitArea(portrait,"军官档案",()=>OpenStaff(lead.Leader),
            o==null?"任命将领   J":o.Name+" · "+Simulation.Specialties[o.Trait].Text+"\n点击查看军官档案   J");
        if(o!=null)
        {
            Portrait(o,portrait,appointment);
            RankPips(portrait.GetCenter().X,212,o.Rank);
        }
        else
        {
            Bevel(portrait.Position.X,portrait.Position.Y,80,95,Inset,Line);
            Badge(5,76,173,45);
        }
        string title=single?lead.Name:commanders==1 && o!=null?o.Name+"军团":"联合编组";
        LabelAt(130,122,title,21,Paper,217,_bold);
        Button(354,122,39,32,"",()=>LocateSelection(units),"定位所选部队",glyph:"target");
        Button(401,122,40,32,"",()=>Panel(""),"取消选中   Esc",glyph:"close");
        string captain=commanders>1?$"{commanders} 名将领":o?.Name??"未任命将领";
        LabelAt(130,154,captain,16,Bone,166,_bold);
        Right(End-3,155,$"兵力 {K(units.Sum(u=>u.Men))}",16,Muted,_zh,149);
        LabelAt(130,183,$"{units.Length} 军   {divisions} 师",19,Gold,166,_bold);
        Button(304,184,136,35,"调整编组",()=>OpenStaff(lead.Leader),"选将、编组及战场能力   J",glyph:"person",size:15);
        int ready=units.Where(ReadyInField).Sum(u=>u.Divisions);
        Meter(Left+3,231,255,7,(double)ready/Math.Max(1,divisions),ready==0?Rust:Green);
        Right(End-3,223,$"就绪 {ready}/{divisions} 师",14,ready==0?Gold:Bone,_zh,139);
        HitArea(Rect(Left,222,Pane,25),"可用兵力",hint:"已停驻、组织度至少 30%、结束交战与整编的部队。左键点下方就绪筛选可单独选中。");

        double Mean(Func<Army,double> value)=>units.Sum(u=>u.Divisions*value(u))/Math.Max(1,divisions);
        void Readiness(float x,string name,double n,Color ink,string hint)
        {
            bool hot=HitArea(Rect(x,259,133,45),name,name=="补给"?()=>OpenSupplies(lead.Retreat?.To??lead.At,true):null,hint);
            if(hot)Box(x,259,133,45,Worn);
            LabelAt(x+3,261,name,15,Muted,66);
            Right(x+128,261,n.ToString("P0"),15,n<.36?Red:Bone,_mono,62);
            Meter(x+2,286,128,8,n,n<.36?Rust:ink);
        }
        Readiness(Left,"组织度",Mean(u=>u.Org),Green,"组织度过低会停止进攻，留在补给充足的阵地能恢复组织度");
        Readiness(Left+139,"兵力",Mean(u=>u.Strength),Gold,"已上阵人员占编制人数的比例。脱离交战后从后备人力和库存补入");
        Readiness(Left+278,"补给",Mean(u=>u.Supply),Blue,$"申请运量 {units.Sum(u=>u.RequestedCargo):0.0}   到货 {Mean(u=>u.Issued):P0}   储备约 {Mean(u=>u.Stocks):0.0} 天\n点击追查仓库、每站运力和沿线拥堵");
        string[] tabs=["部队","作战计划","编制与姿态","补充"];
        for(int i=0;i<tabs.Length;i++)
        {
            int index=i;
            Button(Left+104*i,310,98,36,tabs[i],()=>{_tab=index;_page=0;},active:_tab==i,size:15);
        }
        var plan=ActivePlan();
        if(_tab==0 && (!single || _rosterPool.Length>1))
        {
            ArmyRoster(units,plan);return;
        }
        if(_tab==1)PlanSheet(plan,units);
        else if(_tab==2)CompositionSheet(units,lead);
        else if(_tab==3)Replenishment(units);
        else FormationSheet(lead);

        if(units.Any(u=>u.Withdrawing(S.Day)))
        {
            WithdrawalActions(units);
            return;
        }
        if(units.FirstOrDefault(u=>u.Afloat) is {} transport)
        {
            Section(Left,670,Pane,"部队正在海运");
            Small(Left,710,$"{transport.Name} 预计 {Format(transport.Arrive)} 靠港。",Bone,Pane);
            Button(Left,756,Pane,43,"追踪运输船队",()=>ShippingDesk(transport.Id,true),glyph:"target");
            Button(Left,813,Pane,43,"仅选陆上部队",units.Any(CanRetask)?()=>SelectForces(units.Where(CanRetask).Select(u=>u.Id)):null,glyph:"army");
            return;
        }
        var battle=SelectedContact(units);
        if(battle!=null)
        {
            bool approach=battle.Unopposed;
            Button(Left,664,Pane,42,(approach?"查看推进    ":"查看战斗    ")+AtName(battle.To)+"    "+battle.Progress.ToString("P0"),
                ()=>BattleView(battle.Id),ContactHint(battle),true,approach?"next":"army");
            if(battle.Attacker!=Side.Tag && units.All(u=>u.At==battle.To)){DepartureOrders(battle);return;}
            var active=units.Where(u=>battle.TakingPart(u.Id)).ToArray();
            Small(Left,728,approach?"未遇守军   "+ApproachTime(battle):$"本次投入 {active.Length} 军    合计 {active.Sum(a=>a.Divisions)} 师",Bone,Pane);
            Button(Left,767,Pane,40,approach?"只选本路部队":"只选本场参战部队",()=>SelectForces(active.Select(a=>a.Id)),glyph:"target");
            if(battle.Attacker==Side.Tag)Button(Left,818,Pane,43,approach?"停止本路推进":"撤回本场进攻",
                ()=>RunFor("breakoff "+battle.To),"停止本战场的主攻和支援，各军在原阵地整顿",glyph:"prev");
            else Button(Left,818,Pane,43,"查看撤退路线",()=>BattleView(battle.Id),glyph:"prev");
            return;
        }
        if(plan!=null)
        {
            var status=Game.Inspect(plan);
            string action=plan.Finished>=0?"查看战果":plan.Offensive?plan.Running?"暂停推进":"执行计划":
                plan.Kind=="guard"?"追加守备区":"标绘进攻线";
            void Operate()
            {
                if(plan.Finished>=0)CenterOn(plan.Goals.FirstOrDefault(plan.Line[0]));
                else if(plan.Offensive)PlanAction("toggle");
                else if(plan.Kind=="guard"){Order("guard");_addingDistrict=true;}
                else Order("plan");
            }
            bool dawn=plan.Offensive && plan.Finished<0 && !plan.Running;
            Button(Left,664,dawn?122:231,42,action,Operate,plan.Note,true,plan.Running?"pause":"play",16);
            if(dawn)
            {
                int hour=Game.TotalHours+Game.ToDawn(plan.Goals[plan.Goals.Length/2]);
                Button(Left+128,664,103,42,"黎明出击",()=>PlanAction("dawn"),
                    $"目标当地 06:00 同步进攻   Shift + Enter\n战役时间 {Simulation.AtHour(hour)}，未交战时只集结",size:15);
            }
            Button(Left+237,664,173,42,"撤销计划",()=>PlanAction("erase"),$"{status.Title} · 整份计划撤销后各军就地驻守   Delete",size:16);
        }
        else if(units.All(Game.CanSchedule))ScheduleBar(units);
        else
        {
            bool allReady=units.All(ReadyInField);
            if(single)
                Button(Left,664,201,42,"定位部队",()=>LocateSelection(units),"将镜头移到军牌",glyph:"target",size:16);
            else if(allReady && units.Any(u=>u.Type is "armor" or "motor") && units.Any(u=>u.Type is not ("armor" or "motor")))
                Button(Left,664,201,42,"只选机动部队",()=>SelectForces(units.Where(u=>u.Type is "armor" or "motor").Select(a=>a.Id)),
                    "只保留当前选择中的装甲和摩托化编组",glyph:"tank",size:16);
            else
                Button(Left,664,201,42,$"只选就绪 {ready} 师",ready>0 && !allReady?()=>SelectForces(units.Where(ReadyInField).Select(u=>u.Id)):null,
                    allReady?"全部就绪":"保留已经停驻、完成整编且组织度充足的部队",glyph:"army",size:16);
            Button(Left+209,664,201,42,single?"同一将领部队":"选择一半",single?
                ()=>SelectForces(Side.Armies.Where(a=>a.Leader==lead.Leader).Select(a=>a.Id)):
                ()=>SelectForces(units.OrderBy(a=>a.Id).Take((units.Length+1)/2).Select(a=>a.Id)),single?"选中同一将领麾下的所有部队":"缩小当前选择，不改变现有军令",glyph:"person",size:16);
        }
        string start=units.Any(u=>u.ExecuteAt>0)?units.All(u=>u.ExecuteAt==lead.ExecuteAt)?
            "行动  "+Simulation.AtHour(lead.ExecuteAt):"不同时刻行动":"";
        Section(Left,724,Pane,"进攻姿态",start!=""?start:units.Select(a=>a.Stance).Distinct().Count()>1?"多种姿态":"");
        string[] tips=["减少伤亡，及早停止受阻的进攻，召回追兵","兼顾损失和推进速度","保持进攻压力，优先追击溃散的敌军"];
        for(int i=0;i<Stances.Length;i++)
        {
            string key=Stances[i];
            Button(Left+139*i,760,132,39,StanceNames[i],()=>RunFor($"stance {Ids} {key}"),tips[i],
                units.All(u=>u.Stance==key),size:16);
        }
        if(single && Game.MayDivide(lead))
            Button(Left,819,201,43,"抽调 1 师",TakeDivision,
                "抽调一师并选中，可立即右键另下命令。原部队继续执行计划，抽出的部队可用 Ctrl + Enter 归队。   S",glyph:"army",size:16);
        else Button(Left,819,201,43,"指定进攻",()=>Order("attack"),"点选敌方地块进攻。右键敌格也能直接下令。",
            _order=="attack","army",16);
        if(units.All(a=>a.ReturnPlan>0))
            Button(Left+209,819,201,43,"返回战线",()=>Rejoin(),"恢复原计划的调度，Ctrl + Enter 归队",true,"flag",16);
        else Button(Left+209,819,201,43,"自动调度",()=>GroupOrder("auto"),"交还参谋部调动。主动进攻需要开启委托。",glyph:"policy",size:16);
    }
    private void ScheduleBar(Army[] units)
    {
        int target=units.MinBy(u=>u.Id)!.Objective;
        int dawn=Game.ToDawn(target);
        int wait=Math.Max(0,units.Max(u=>u.ExecuteAt)-Game.TotalHours);
        void Set(int hours)=>RunFor($"delay {Ids} {hours}");
        string hint="各军使用同一个行动时刻，受阻的部队会等待道路或整编。\n";
        Button(Left,664,79,42,"立即",wait>0?()=>Set(0):null,"取消定时，下个整点执行原令",active:wait==0,size:16);
        Button(Left+85,664,55,42,"−1时",wait>0?()=>Set(wait-1):null,"提前一小时",size:15);
        Button(Left+146,664,55,42,"+1时",wait<8760?()=>Set(wait+1):null,"推迟一小时",size:15);
        Button(Left+207,664,78,42,"+6 小时",wait<=8754?()=>Set(wait+6):null,hint+"向后推迟六小时",size:15);
        Button(Left+291,664,119,42,"拂晓 "+Simulation.AtHour(Game.TotalHours+dawn)[11..],()=>Set(dawn),
            hint+$"按{AtName(target)}当地 06:00 同步行动，距今 {dawn} 小时。",active:wait==dawn,size:15);
    }

    private string UnitTask(Army a)
    {
        if(a.Retreat is {} r)return r.Diverted>0?"改道撤退":r.Forced?"溃退":"撤离中";
        if(a.Regrouping(S.Day))return "撤后整编";
        if(a.Convoy is {} sea)return "海运 · "+Oceans.Waters[sea.Zone].Name;
        if(Game.Encounter(a.Id) is {} e)
        {
            if(e.Attacker!=Side.Tag)return "阵地防御";
            if(e.Unopposed)return e.Troops.Exists(t=>t.Unit==a.Id && t.Left<0 && t.Role=="support")?"支援待命":"推进中";
            if(e.Troops.Any(t=>t.Unit==a.Id && t.Left<0 && t.Role=="support"))return "火力支援";
            return e.Lead==a.Id?"主攻":"协同进攻";
        }
        if(a.ExecuteAt>Game.TotalHours)return $"{Orders.GetValueOrDefault(a.Order,a.Order)} · 等待 {a.ExecuteAt-Game.TotalHours} 时";
        if(Game.FormationPlan(a) is {} plan)
        {
            if(plan.Finished>=0)return "计划结束";
            if(plan.Kind=="guard")return "区域防卫";
            if(plan.Kind=="thrust" && a.Order=="front")return "侧翼警戒";
            if(plan.ContactLost)return "战线中断";
            if(a.Route.Count>0 && a.Front!=a.Station)return "沿线补位";
            if(plan.Started>=0 && !plan.Running)return "暂停推进";
            if(plan.Kind=="thrust" && a.At==plan.Pivot && a.To==0 && a.Route.Count==0 && !plan.Running)return "突破口待命";
            string restraint=Game.AdvanceRestraint(Side,a);
            if(restraint!="")return restraint;
            if(plan.Running && a.At==a.Front && !plan.Line.Contains(a.At) &&
                Map[a.At].Adjacent.Any(n=>Side.Hostile(Game.Controller(n).Tag)))return "掩护侧翼";
        }
        if(a.Order=="auto" && a.Duty=="bunker")return "防线驻守";
        if(a.Order=="auto" && a.Duty=="mission")return "协定驻军";
        if(a.Order=="auto" && a.Duty=="returning")return "向港口集结归航";
        if(a.Order=="auto" && a.Duty=="expedition")return "增援盟军战线";
        if(Game.InspectRecovery(Side,a) is {} rest)return rest.Title;
        if(a.Order=="auto" && a.Duty=="reserve")return "二线待命";
        if(a.Order=="auto" && a.Duty=="guard")return "守卫要地";
        if(a.Order=="auto" && a.Duty=="relief")return "驰援";
        if(a.Order=="plan")return a.Executing?Side.Hostile(a.Theatre)?"向目标推进":"等待开战":"计划待命";
        return Orders.GetValueOrDefault(a.Order,a.Order);
    }
    private void FormationSheet(Army a)
    {
        if(a.Withdrawing(S.Day)){WithdrawalSheet(a);return;}
        var captain=Simulation.Commander(Side,a);
        Section(Left,361,Pane,UnitTask(a),"#"+a.Id);
        UnitMark(a.Type,Left+15,410,25,Paper);
        var rotation=Game.InspectRecovery(Side,a);
        int target=rotation?.Post??(a.Order=="front" && a.FieldPlan>0?a.Front:
            a.Order=="attack"?a.Route.LastOrDefault(a.Objective):a.Objective);
        LabelAt(Left+39,396,AtName(a.At)+(target>0 && target!=a.At?"   →   "+AtName(target):""),
            18,Bone,356,_bold);
        int guard=Game.RequiredGuard(Side,a);
        string path=a.ExecuteAt>Game.TotalHours?$"约定行动   {Simulation.AtHour(a.ExecuteAt)}    {Simulation.LocalWatch(a.Objective,a.ExecuteAt)}":a.To>0?$"下一站 {AtName(a.To)}   ·   {Format(a.Arrive,a.ArriveHour)} 到达":
            guard>0?"需要守住 "+AtName(guard)+"    点击定位退路":
            Game.Encounter(a.Id) is {} contact?(contact.Unopposed?ApproachTime(contact):"接敌 "+Elapsed(Game.TotalHours-contact.BeganAt))+"   ·   "+AtName(contact.To):
            a.RestUntil>S.Day?"整顿至 "+Format(a.RestUntil):
            a.Order=="attack" && a.Objective!=target?$"首攻 {AtName(a.Objective)}    余 {a.Route.Count} 段    Shift + 右键追加":
            a.Route.Count>0?"下一站 "+AtName(a.Route[0])+"    共 "+a.Route.Count+" 段":
            rotation is {} rest?$"到货 {a.Issued:P0}   储备 {a.Stocks:0.0} 天    {Format(rest.Review)} 例行复查":
            a.Post>0?"受命前往 "+AtName(a.Post):"右键移动或进攻    Ctrl + 右键支援";
        LabelAt(Left+3,430,path,15,guard>0?Gold:Muted,Pane-8);
        if(guard>0)HitArea(Rect(Left,425,Pane,28),"定位等待接应的位置",()=>CenterOn(guard),
            "友军抵达并停驻后，前锋将继续前进。也可右键敌格并直接下达进攻令。");
        else if(rotation is {Travelling:false} at && Game.Encounter(a.Id)==null && a.RestUntil<=S.Day)
            HitArea(Rect(Left,425,Pane,28),"查看休整地补给",()=>OpenSupplies(a.At,true),
                $"按今日到货率继续停驻，{at.Forecast}。\n"+
                "恢复战力后可提前调回。敌军接近时可就地应战。点击检查运输线路。");
        void Stat(float y,string label,double ratio,Color ink)
        {
            LabelAt(Left+2,y,label,15,Muted,94);Meter(Left+88,y+6,237,10,ratio,ink);
            Right(End-3,y,ratio.ToString("P0"),15,Paper,_mono);
        }
        Stat(459,"装备齐备",a.Kit,a.Kit<.62?Rust:Brass);
        HitArea(Rect(Left,456,Pane,25),"查看装备缺口",()=>_tab=3,"点击检查装备、人员或调整补充优先级");
        Stat(485,"战斗经验",a.Experience,Brass);
        if(a.FireDays<1)Stat(511,"弹药余量",a.FireDays,Rust);
        else Stat(511,"计划准备",a.Prepared,Green);
        Stat(537,"阵地掘壕",a.Dig,Blue);
        if(a.Supply<.38)
        {
            Button(Left,571,Pane,48,"补给不足    查看运输网络",()=>OpenSupplies(a.At,true),"检查被切断的路线和损坏设施",true,"target",16,Rust.Darkened(.32f));
            return;
        }
        string[] skill=["march","stand","assault","rally"];
        float x=Left;
        foreach(var k in skill)
        {
            var d=Simulation.Directives[k];var o=captain;
            bool ready=o!=null && o.Cooldown<=S.Day && Side.CommandPower>=d.Cost;
            string hint=o==null?"请先任命将领":o.Cooldown>S.Day?"冷却至 "+Format(o.Cooldown):
                $"{d.Cost} 指挥点 · {d.Days} 天 · 效果覆盖 {o.Name} 麾下各军\n{d.Effect}";
            Button(x,565,99,39,d.Name,ready?()=>RunFor($"ability {o!.Id} {k}"):null,hint,o?.Using(k,S.Day)==true,size:14);
            x+=104;
        }
        string stock=$"订单到货 {a.Issued:P0}    随军储备 {a.Stocks:0.0} / {Simulation.StorageLimit(Side,a):0} 天";
        if(HitArea(Rect(Left,608,Pane,35),"随军储备",()=>OpenSupplies(a.At,true),
            $"订货量 {a.RequestedCargo:0.0}，实际到货 {a.RequestedCargo*a.Issued:0.0}。储备按作战天数计算。\n点击追查运力。"))
            Box(Left,609,Pane,31,Worn);
        Icon("truck",Left+13,624,17,Brass);
        Small(Left+33,614,stock,a.Issued<.45?Gold:Bone,Pane-33);
    }

    private void PlanSheet(FieldPlan? p,Army[] units)
    {
        var plans=S.FieldPlans.Where(plan=>plan.Tag==Side.Tag).Select(Game.Inspect).Where(s=>s.Units.Length+s.Detached.Length>0).ToArray();
        if(p==null)
        {
            bool manual=units.Any(u=>u.ReturnPlan>0);
            bool mixed=units.Any(u=>u.FieldPlan>0);
            if(mixed)plans=plans.Where(p=>p.Units.Any(_team.Contains)).ToArray();
            Section(Left,364,Pane,manual?"独立手操":mixed?"不同任务":"选中部队尚无计划",plans.Length+" 份计划");
            Small(Left,402,manual?"Ctrl + Enter 归队，也可 Ctrl 单击战线改编。":mixed?"点击一份计划，或按 Enter 统一启停攻势。":"沿界布防后，可以点选一座城市或拖出进攻线。",Muted,Pane);
            Small(Left,430,"按 Enter 执行或暂停，开战前部队只集结。",Muted,Pane);
            int first=LimitPage(plans.Length,3);
            for(int i=0;i<3 && first+i<plans.Length;i++)
            {
                var item=plans[first+i];
                Button(Left,467+i*47,Pane,42,$"#{item.Id}   {item.Title}    {item.Phase}",()=>ChoosePlan(item),
                    $"{item.Mode} · {item.Divisions} 师 · {item.Note}",glyph:"flag",size:15);
            }
            if(plans.Length>3)Pager(Left,613,Pane,_page,plans.Length,3,v=>_page=v);
            return;
        }
        var datum=Game.Inspect(p);
        string stage=datum.Stage>1 || datum.Following.Length>0?$"   第 {datum.Stage}/{datum.Stage+datum.Following.Length} 段":"";
        Section(Left,359,Pane,"#"+p.Id+"  "+p.Mode+stage,datum.Phase);
        LabelAt(Left+2,395,datum.Title,19,White,Pane-3,_bold);
        Small(Left+2,427,$"就绪 {datum.Ready}/{datum.Divisions} 师   交战 {datum.Fighting} 军"+
            (datum.Advancing>0?$"   推进 {datum.Advancing} 军":"")+
            (p.Offensive?$"   目标 {datum.Taken}/{p.Goals.Length}":""),Paper,Pane-2);
        LabelAt(Left+2,460,"战役准备",15,Muted,100);
        Meter(Left+84,467,224,10,datum.Preparation,Green);
        Right(End-1,460,datum.Preparation.ToString("P0"),15,Paper,_mono);
        string summary=datum.ExecuteAt>Game.TotalHours?$"{Simulation.AtHour(datum.ExecuteAt)} 发起，距今 {datum.ExecuteAt-Game.TotalHours} 时":
            datum.Detached.Length>0?$"另有 {datum.Detached.Length} 军手操中。"+datum.Note:datum.Note;
        if(datum.Coverage is {} posts)
        {
            string detail=posts.Vacant.Length==0?"沿线已全部部署":
                "空位   "+string.Join(" · ",posts.Vacant.Take(7).Select(AtName))+(posts.Vacant.Length>7?" …":"");
            Small(Left+2,487,posts.Status,posts.Vacant.Length>0?Gold:PlanGreen,271);
            Small(Left+2,513,summary,Muted,271);
            HitArea(Rect(Left,484,270,61),"接防进度",null,detail+"\n"+summary);
            if(posts.CanFill)
                Button(Left+278,491,132,43,"补齐防线",()=>ReinforceLine(p),
                    $"从这份计划的现有部队分出最多 {Math.Min(posts.Detachable,posts.Vacant.Length)} 支分队，经陆路接防。不会改变进攻时间或调用手操部队。\n"+detail,true,"army",15);
            else if(posts.Vacant.Length>0)
                Button(Left+278,491,132,43,"查看空位",()=>CenterOn(posts.Vacant[0]),detail+"\n暂无能分兵的部队，选预备队后右键增援。",glyph:"target",size:15);
            else Right(End-3,497,"全线已部署",16,PlanGreen,_bold,125);
        }
        else Para(Left+2,493,Pane-4,summary,15,datum.Running?Green:Gold,2,4);
        Button(Left,550,130,38,p.Pivot>0?"定位突破口":"定位防线",()=>CenterOn(p.Pivot>0?p.Pivot:p.Line[p.Line.Length/2]),glyph:"target",size:15);
        Button(Left+139,550,130,38,"定位目标",p.Goals.Length>0?()=>CenterOn(p.Goals[p.Goals.Length/2]):null,glyph:"flag",size:15);
        Button(Left+278,550,132,38,"选择全军",()=>ChoosePlan(datum),"选中执行同一计划的所有部队",size:15);
        if(p.Offensive && p.Finished<0)StageSheet(p);
        else if(plans.Length>1)
        {
            int current=Array.FindIndex(plans,item=>item.Id==p.Id);
            Button(Left,602,61,37,"",()=>ChoosePlan(plans[(current+plans.Length-1)%plans.Length]),"上一份计划",glyph:"prev");
            CenterText(Left+67,607,276,$"本国计划  {current+1} / {plans.Length}",15,Bone);
            Button(End-61,602,61,37,"",()=>ChoosePlan(plans[(current+1)%plans.Length]),"下一份计划",glyph:"next");
        }
        else
        {
            Small(Left,606,p.Offensive?"Enter 执行或暂停    Delete 撤销整份计划":p.Kind=="guard"?"点击追加守备区，按住 Shift 可连续添加。":
                _classicKeys?"X 标绘进攻线    Z 重新部署    Delete 撤销":"P 标绘进攻线    X 重新部署    Delete 撤销",Muted,Pane);
        }
    }
    private void ChoosePlan(PlanStatus status)
    {
        SelectForces(status.Units.Length>0?status.Units:status.Detached);_tab=1;
        CenterOn(status.Line[status.Line.Length/2]);
    }

    private void Replenishment(Army[] units)
    {
        var demand=Simulation.Missing(units);var c=Side;
        Section(Left,362,Pane,"选中部队的缺额",units.Sum(u=>u.Divisions)+" 师");
        void Row(int y,string name,double required,double missing,double stock)
        {
            float x=Left;
            double holding=required>0?1-missing/required:0;
            if(HitArea(Rect(x,y,Pane,40),name,null,required>0?
                $"编制需求 {required:N0}   实有 {required-missing:N0}   国家库存 {stock:N0}":"当前编制无需该类物资"))
                Box(x,y,Pane,40,Worn);
            LabelAt(x+5,y+4,name,16,White,97);
            if(required<=0){Small(x+114,y+5,"无需配备",Dim,209);return;}
            Meter(x+95,y+13,128,8,holding,holding<.60?Red:Green);
            Right(x+282,y+5,holding.ToString("P0"),15,White,_mono,58);
            Right(End-5,y+4,missing>=.5?$"缺 {missing:N0}":"齐备",16,missing>stock?Red:missing>=.5?Gold:Green,_zh,123);
        }
        Row(397,"现役人员",units.Sum(u=>u.Divisions*u.Establishment),demand.Men,c.Reserves);
        Row(435,"步兵装备",units.Sum(u=>u.Divisions*u.Needs.Guns),demand.Weapons,c.Guns);
        Row(473,"坦克",units.Sum(u=>u.Divisions*u.Needs.Tanks),demand.Tanks,c.Tanks);
        Row(511,"车辆",units.Sum(u=>u.Divisions*u.Needs.Trucks),demand.Trucks,c.Trucks);
        string[] codes=["first","standard","hold"],labels=["优先补充","正常补充","暂停补充"];
        for(int i=0;i<codes.Length;i++)
        {
            string code=codes[i];
            Button(Left+139*i,555,132,38,labels[i],()=>RunFor($"replacements {Ids} {code}"),
                "从仓库实际扣除已送达的装备。交战、补给不足或被包围时暂停。",units.All(u=>u.Replacement==code),size:15);
        }
        int blocked=units.Count(u=>u.Issued<.21 || u.Distance>=39999 || S.Day-u.LastCombat<=1);
        Small(Left+4,607,blocked>0?$"{blocked} 个编组因战斗或断供无法接收补充":"补充速度受补给、运输距离与行军状态影响",blocked>0?Gold:Muted,Pane-8);
    }

    private void CompositionSheet(Army[] units,Army lead)
    {
        Section(Left,362,Pane-111,lead.ModelName,"× "+lead.Divisions);
        Button(End-104,355,104,34,"改编",()=>OpenDesigner(true,lead.Design?.Id??lead.Type),"查看目标编制与改编物资差额",glyph:"army",size:15);
        var profile=Game.Characteristics(Side,lead.Type,lead.Design);
        void Row(int y,string name,string value,string hint)
        {
            if(HitArea(Rect(Left,y,Pane,30),name,null,hint))Box(Left,y,Pane,30,Worn);
            LabelAt(Left+4,y+3,name,15,Muted,236);
            Right(End-2,y+3,value,15,Paper,_mono);
        }
        Row(392,"每师正面宽度",profile.Width.ToString(),"战场满员后，多余的师留在预备队，多个进攻方向能拓宽战场");
        Row(422,"对软目标 / 对硬目标",$"{profile.Soft:0.0} / {profile.Hard:0.0}","分别对应步兵等软目标与车辆等硬目标");
        Row(452,"防御 / 突破",$"{profile.Guard:0.0} / {profile.Breakthrough:0.0}","守军依靠防御，进攻方依靠突破减轻敌方火力伤害");
        Row(482,"装甲 / 穿甲",$"{profile.Armor:0} / {profile.Piercing:0}","装甲高于对方穿甲能力时可以降低损失");
        string[] values=["cautious","balanced","rapid"];
        string[] labels=["谨慎","均衡","快速"];
        string[] hints=["减少损失，推进受阻时尽早停止","保持均衡的进攻强度","在进攻中提高压力，延长坚持时间"];
        for(int i=0;i<3;i++)
        {
            string key=values[i];
            Button(Left+139*i,527,132,40,labels[i],()=>RunFor($"stance {Ids} {key}"),hints[i],
                units.All(u=>u.Stance==key),size:16);
        }
        var match=units.Length==2?units.First(u=>u!=lead):
            Side.Armies.FirstOrDefault(u=>u!=lead && u.At==lead.At && u.Type==lead.Type && u.Design==lead.Design && u.Divisions+lead.Divisions<=24);
        bool able=Game.Encounter(lead.Id)==null && lead.To==0 && !lead.Withdrawing(S.Day);
        Button(Left,584,201,46,"拆分",able && lead.Divisions>=2?()=>RunFor("split "+lead.Id):null,
            "将主选部队一分为二，分出的部队就地驻守",size:16);
        Button(Left+209,584,201,46,"合并同类",able && match!=null && match.To==0 && !match.Withdrawing(S.Day) && match.At==lead.At && match.Type==lead.Type && match.Design==lead.Design?
            ()=>RunFor($"merge {lead.Id} {match.Id}"):null,"同地、同类型的两支部队最多合并为 24 师",size:16);
    }
}
