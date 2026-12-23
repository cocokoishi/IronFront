using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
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
        Casting(22,111,432,143,Iron,true);
        Box(28,114,420,4,rank);
        string title=single?lead.Name:commanders==1 && o!=null?o.Name+"指挥部":"联合编组";
        LabelAt(Left+4,122,title,21,Paper,269,_bold);
        Button(354,122,38,30,"",()=>CenterOn(lead.At),"定位到当前部队",glyph:"target");
        Button(403,122,38,30,"",()=>Panel(""),"取消选中   Esc",glyph:"close");
        var portrait=Rect(Left+2,159,71,85);
        bool appointment=HitArea(portrait,"军官档案",()=>OpenStaff(lead.Leader),
            o==null?"任命将领   J":o.Name+" · "+Simulation.Specialties[o.Trait].Text+"\n点击打开军官档案   J");
        if(o!=null)
        {
            Portrait(o,portrait,appointment);
            RankPips(portrait.GetCenter().X,234,o.Rank);
        }
        else
        {
            Bevel(portrait.Position.X,portrait.Position.Y,71,85,Inset,Line);
            Badge(5,70,201,41);
        }
        LabelAt(119,159,commanders>1?$"{commanders} 名将领":o?.Name??"未任命将领",17,White,178,_bold);
        LabelAt(119,186,$"{units.Length} 军   /   {divisions} 师",17,Gold,182,_bold);
        LabelAt(119,213,$"兵力 {K(units.Sum(u=>u.Men))}",16,Muted,181);
        Button(309,160,129,37,"调整编组",()=>OpenStaff(lead.Leader),"选将、编组、晋升和战场能力   J",glyph:"person",size:15);
        Button(309,205,129,36,"陆军总览",()=>Panel("military"),"现役编制、训练和学说   F6",glyph:"army",size:15);

        double Mean(Func<Army,double> value)=>units.Sum(u=>u.Divisions*value(u))/Math.Max(1,divisions);
        void Readiness(float x,string name,double n,Color ink,string hint)
        {
            bool hot=HitArea(Rect(x,259,133,45),name,name=="补给"?()=>OpenSupplies(lead.At,true):null,hint);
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
        if(_tab==1)PlanSheet(plan,units);
        else if(_tab==2)CompositionSheet(units,lead);
        else if(_tab==3)Replenishment(units);
        else if(single)FormationSheet(lead);
        else FormationList(units);

        if(units.Any(u=>u.Withdrawing(S.Day)))
        {
            WithdrawalActions(units);
            return;
        }
        var b=units.Select(u=>Game.Encounter(u.Id)).FirstOrDefault(b=>b!=null);
        if(b!=null)
            Button(Left,664,Pane,42,"查看战斗    "+AtName(b.To)+"    "+b.Progress.ToString("P0"),
                ()=>BattleView(b.Id),ContactHint(b),active:true,glyph:"army");
        else if(plan!=null)
        {
            var status=Game.Inspect(plan);
            string action=plan.Finished>=0?"查看战果":plan.Offensive?plan.Running?"暂停推进":"执行计划":"标绘进攻线";
            Button(Left,664,231,42,action,()=>{if(plan.Finished>=0)CenterOn(plan.Goals.FirstOrDefault(plan.Line[0]));else if(plan.Offensive)PlanAction("toggle");else Order("plan");},
                plan.Note,true,plan.Running?"pause":"play",16);
            Button(Left+237,664,173,42,"撤销计划",()=>PlanAction("erase"),$"{status.Title} · 删除部署，各军就地驻守   Delete",size:16);
        }
        else
        {
            Button(Left,664,201,42,"沿界布防",()=>Order("border"),"再点击邻国，在共同边界集结",_order=="border","shield",16);
            Button(Left+209,664,201,42,"布置防线",()=>Order("line"),"在友方陆地上拖出集结线   X",_order=="line","flag",16);
        }
        if(b!=null && b.Attacker!=Side.Tag && units.All(u=>u.At==b.To))
        {
            DepartureOrders(b);
            return;
        }
        string[] keys=["move","attack","support","plan","thrust","land"];
        string[] labels=["移动","进攻","支援进攻","进攻线","集中突破","两栖登陆"];
        string[] tips=["右键目的地，Shift 加右键追加路径点","选择一个接壤或可沿友方领土抵达的敌方地块",
            "选择相邻战场，只支援火力，胜利后不移驻   Ctrl 加右键","点击或拖动敌方地块，等待执行命令   P",
            "集中到较窄的正面，向单一目标突进   I","部队须在港口，选择射程内的敌方港口"];
        for(int i=0;i<keys.Length;i++)
        {
            string key=keys[i];
            Button(Left+139*(i%3),716+44*(i/3),132,39,labels[i],()=>Order(key),tips[i],_order==key,size:16);
        }
        Rule(Left,809,Pane);
        Button(Left,821,201,41,"保持阵地",()=>GroupOrder("hold"),"暂停当前行动并留在原地   H",glyph:"shield",size:16);
        Button(Left+209,821,201,41,"自动调度",()=>GroupOrder("auto"),"交还参谋部。主动进攻需要在陆军指令里开启委托",glyph:"policy",size:16);
    }
    private string UnitTask(Army a)
    {
        if(a.Retreat is {} r)return r.Diverted>0?"改道撤退":r.Forced?"溃退":"撤离中";
        if(a.Regrouping(S.Day))return "撤后整编";
        if(a.Convoy is {} sea)return "海运 · "+Oceans.Waters[sea.Zone].Name;
        if(a.Order=="auto" && a.Duty=="expedition")return "增援盟军战线";
        if(a.Order=="auto" && a.Duty=="recover")return "轮换休整";
        if(a.Order=="auto" && a.Duty=="reserve")return "二线待命";
        if(a.Order=="auto" && a.Duty=="guard")return "守卫要地";
        if(a.Order=="auto" && a.Duty=="relief")return "驰援";
        if(a.Order=="plan")return a.Executing?"向目标推进":"计划待命";
        return Orders.GetValueOrDefault(a.Order,a.Order);
    }
    private void FormationList(Army[] units)
    {
        int start=LimitPage(units.Length,5);
        for(int i=0;i<5 && start+i<units.Length;i++)
        {
            var u=units[start+i];float y=356+i*52;
            bool hot=HitArea(Rect(Left,y,Pane,49),u.Name,()=>SelectArmy(u.Id,true),
                $"{u.Name} · {u.Divisions} 师   组织度 {u.Org:P0}   兵力 {u.Strength:P0}\n左键单选，右键移出当前选择",
                ()=>SelectForces(_team.Where(id=>id!=u.Id)));
            Bevel(Left,y,Pane,49,hot?Worn:Inset,hot?Gold:Line);
            Box(Left+1,y+1,4,47,Ribbon(u.Leader));
            UnitMark(u.Type,Left+27,y+24,22,Paper);
            LabelAt(Left+48,y+1,u.Name,16,Bone,212,_bold);
            LabelAt(Left+48,y+23,(u.Retreat!=null?"→ "+AtName(u.To):AtName(u.At))+" · "+UnitTask(u),14,Muted,222);
            Right(End-10,y+2,u.Divisions+" 师",15,Gold,_bold);
            Meter(End-134,y+26,123,7,u.Org,Green);Meter(End-134,y+36,123,7,u.Strength,Gold);
        }
        if(units.Length>5)Pager(Left,620,Pane,_page,units.Length,5,v=>_page=v);
        else
        {
            float top=363+units.Length*52;
            if(units.Length<5)
            {
                Small(Left+3,top,"左键单选一支部队，右键从编组移除。",Muted,Pane);
                if(units.Length<=3)Small(Left+3,top+29,"Ctrl + 数字记住编组，Alt + 数字调回。",Muted,Pane);
            }
        }
    }

    private void FormationSheet(Army a)
    {
        if(a.Withdrawing(S.Day)){WithdrawalSheet(a);return;}
        var captain=Simulation.Commander(Side,a);
        Section(Left,361,Pane,UnitTask(a),"#"+a.Id);
        UnitMark(a.Type,Left+15,410,25,Paper);
        LabelAt(Left+39,396,AtName(a.At)+(a.Objective>0 && a.Objective!=a.At?"   →   "+AtName(a.Objective):""),
            18,Bone,356,_bold);
        string path=a.To>0?$"下一站 {AtName(a.To)}   ·   {Format(a.Arrive)} 到达":
            a.RestUntil>S.Day?"整顿至 "+Format(a.RestUntil):
            a.Post>0?"受命前往 "+AtName(a.Post):"右键下令，左键点相邻敌格评估攻势";
        LabelAt(Left+3,430,path,15,Muted,Pane-8);
        void Stat(float y,string label,double ratio,Color ink)
        {
            LabelAt(Left+2,y,label,15,Muted,94);Meter(Left+88,y+6,237,10,ratio,ink);
            Right(End-3,y,ratio.ToString("P0"),15,Paper,_mono);
        }
        Stat(459,"装备齐备",a.Kit,a.Kit<.62?Rust:Brass);
        HitArea(Rect(Left,456,Pane,25),"查看装备缺口",()=>_tab=3,"点击检查装备、人员或调整补充优先级");
        Stat(485,"战斗经验",a.Experience,Brass);
        Stat(511,"计划准备",a.Prepared,Green);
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
        var plans=S.FieldPlans.Where(plan=>plan.Tag==Side.Tag).Select(Game.Inspect).Where(s=>s.Units.Length>0).ToArray();
        if(p==null)
        {
            Section(Left,364,Pane,units.Any(u=>u.FieldPlan>0)?"多份计划":"选中部队尚无计划",plans.Length+" PLANS");
            Small(Left,402,"沿界布防后，可以点选一座城市或拖出进攻线。",Muted,Pane);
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
        Section(Left,359,Pane,"#"+p.Id+"  "+p.Mode,datum.Phase);
        LabelAt(Left+2,395,datum.Title,19,White,Pane-3,_bold);
        Small(Left+2,427,$"就绪 {datum.Ready} / {datum.Divisions} 师     {datum.Fighting} 军交战"+
            (p.Offensive?$"     目标 {datum.Taken} / {p.Goals.Length}":""),Paper,Pane-2);
        LabelAt(Left+2,460,"战役准备",15,Muted,100);
        Meter(Left+84,467,224,10,datum.Preparation,Green);
        Right(End-1,460,datum.Preparation.ToString("P0"),15,Paper,_mono);
        Para(Left+2,493,Pane-4,datum.Note,15,datum.Running?Green:Gold,2,4);
        Button(Left,550,130,38,"定位防线",()=>CenterOn(p.Line[p.Line.Length/2]),glyph:"target",size:15);
        Button(Left+139,550,130,38,"定位目标",p.Goals.Length>0?()=>CenterOn(p.Goals[p.Goals.Length/2]):null,glyph:"flag",size:15);
        Button(Left+278,550,132,38,"选择全军",()=>ChoosePlan(datum),"选中执行同一计划的所有部队",size:15);
        if(plans.Length>1)
        {
            int current=Array.FindIndex(plans,item=>item.Id==p.Id);
            Button(Left,602,61,37,"",()=>ChoosePlan(plans[(current+plans.Length-1)%plans.Length]),"上一份计划",glyph:"prev");
            CenterText(Left+67,607,276,$"本国计划  {current+1} / {plans.Length}",15,Bone);
            Button(End-61,602,61,37,"",()=>ChoosePlan(plans[(current+1)%plans.Length]),"下一份计划",glyph:"next");
        }
        else
        {
            Small(Left,606,p.Offensive?"Enter 执行或暂停    Delete 撤销整份计划":"P 标绘进攻线    X 重新部署    Delete 撤销",Muted,Pane);
        }
    }
    private void ChoosePlan(PlanStatus status)
    {
        SelectForces(status.Units);_tab=1;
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
