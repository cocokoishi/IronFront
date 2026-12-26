using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private Engagement? _projection;
    private void InspectTarget(int tile)
    {
        if(Player==null || _team.Count==0)return;
        var result=Game.Estimate(Side,_team.ToArray(),tile,out var projection);
        if(!result.Ok || projection==null)
        {
            Notify(result.Message+"。右键下令接近，或标绘进攻计划。",true);return;
        }
        _paused=true;_area=tile;_projection=projection;
        Panel("forecast");
    }
    private void CommitAttack(string command)
    {
        if(_projection==null || S.Day!=_projection.Begin){Panel("army");return;}
        var into=_projection.To;
        Panel("army");
        GroupOrder(command,into);
    }

    private int[] _returnAfterContact=[];
    private void LeaveContact()
    {
        if(_returnAfterContact.Length>0 && Player!=null)SelectForces(_returnAfterContact);
        else Panel("");
    }
    private int _engagement;
    private bool _allContacts;
    private static readonly Color AttackInk=new("ce7151"),DefenseInk=new("65a9b6");
    private Engagement? KnownContact(int id)
    {
        var battle=S.Battles.Find(b=>b.Id==id)??S.BattleReports.FindLast(b=>b.Id==id);
        return battle!=null && CanSee(battle)?battle:null;
    }
    private Engagement? CurrentContact=>KnownContact(_engagement);
    private bool LocalReport(Engagement e)=>Player==null || e.Involves(S.Player);
    private void BattleView(int id=0,bool center=true)
    {
        var item=id>0?KnownContact(id):S.Battles.FirstOrDefault(b=>LocalReport(b) && !b.Unopposed)??
            S.Battles.FirstOrDefault(LocalReport)??S.BattleReports.LastOrDefault(LocalReport);
        _engagement=item?.Id??0;
        _allContacts=Player==null || item!=null && !LocalReport(item);
        Panel("battle");
        if(item==null){_tab=3;return;}
        _area=item.To;
        if(center)LookAtContact(item);
    }
    private void LookAtContact(Engagement item)
    {
        _flight=null;
        _map.Focus(item.To,Math.Clamp(_map.Zoom,4.45f,12f),new Vector2(925,430));
        _map.Selected=item.To;_map.Dirty=true;RequestRedraw();
    }
    private void CycleContact(int step)
    {
        var available=Contacts();
        if(available.Length==0)return;
        int index=Array.FindIndex(available,b=>b.Id==_engagement);
        BattleView(available[(Math.Max(index,0)+step+available.Length)%available.Length].Id);
    }
    private Engagement[] Contacts()=>S.Battles.OrderBy(t=>Game.GroundBattleShared(t) && t.Unopposed)
        .Concat(S.BattleReports.AsEnumerable().Reverse()).Where(t=>_allContacts?CanSee(t):LocalReport(t)).ToArray();
    private string ContactResult(Engagement e)
    {
        if(!Game.GroundBattleShared(e))return "目视接触";
        if(e.Active)return e.Landing?"抢滩中":e.Unopposed?"未接敌":e.RoadColumns>0?"追击中":"交战中";
        return e.Outcome switch
        {
            "taken"=>e.Unopposed?"进驻":"攻方占领","repelled"=>"守军击退",_=>"接触中断"
        };
    }
    private string ApproachTime(Engagement b)=>Game.ApproachHours(b) is {} span?
        $"预计 {Simulation.AtHour(Game.TotalHours+span)} 抵达":"等待道路通报";
    private static bool TakingOffense(Engagement e,string player)=>player=="" || e.Attacker==player ||
        player!=e.Defender && !e.Troops.Any(p=>p.Tag==player && p.Role=="defend");
    private static string PressureTip(Engagement b)
    {
        var front=b.Assault;var rear=b.Garrison;
        if(!b.Active)return b.Reason;
        if(b.RoadDelay>0)return $"追越撤退纵队，道路阻滞 {b.RoadDelay:P0}";
        if(b.RearDelay>0)return $"{b.Rearguard} 师后卫阻滞，推进减慢 {b.RearDelay:P0}";
        if(front.CutOff)return "进攻方与补给网失联";
        if(rear.CutOff)return "守军失去后方补给";
        if(rear.Divisions==0)return "未发现守军，攻方正在接近";
        if(b.LineState(true).Org<.24)return "进攻方组织度过低";
        if(b.LineState(false).Org<.24)return "守军可能即将撤退";
        if(front.Ammo<.52)return "攻方缺少弹药";
        if(rear.Ammo<.52)return "守军缺少弹药";
        if(front.Supply<.45)return "进攻方补给不足";
        if(rear.ArmorFactor>1.08)return "进攻方难以击穿守军装甲";
        if(front.ArmorFactor>1.08)return "守军缺乏反装甲火力";
        if(b.Terrain>=1.75 && b.Forecast<.49)return "工事与地形阻滞进攻";
        if(b.Assault.Weather<.76)return b.Weather+"削弱攻势";
        if(b.Directions>1 && b.Forecast>.53)return "多方向夹击扩大了正面";
        if(b.LastChange>.06)return "攻方正在推进";
        if(b.Forecast<.42)return "守军火力占优";
        return "双方仍在争夺阵地";
    }
    private string ContactHint(Engagement b)
    {
        string heading=$"{Map[b.To].Name}  ·  {Name(b.Attacker)} → {Name(b.Defender)}\n";
        if(!Game.GroundBattleShared(b))return heading+"目视接触   点击查看战场位置";
        if(b.Unopposed && b.Active)return heading+$"未遇守军   攻方 {b.Assault.Divisions} 师   推进 {b.Progress:P0}\n"+
            ApproachTime(b)+"   ·   道路、昼夜和接防会改变进度\n点击查看部队或派遣援军";
        bool attack=TakingOffense(b,S.Player);
        string balance=attack?"攻方":"守方";
        string relief=b.Handovers>0?$"\n主攻换手 {b.Handovers} 次   最近 {Simulation.AtHour(b.LastHandover)}   #{b.FormerLead} → #{b.Lead}":"";
        return heading+$"中心数字   {balance}火力 {(attack?b.Forecast:1-b.Forecast):P0}    外圈   攻方推进 {b.Progress:P0}\n"+
            $"{ContactResult(b)}   双方投入 {b.Assault.Divisions} / {b.Garrison.Divisions} 师"+relief+"\n"+
            PressureTip(b)+"   ·   点击查看战斗";
    }

    // A nearby observer may see the engagement without knowing either
    // army's reserves, tactical orders, losses or readiness. Reuse the
    // contact list so cycling never bypasses the same visibility rule.
    private void SightedBattle(Engagement battle)
    {
        Bevel(31,176,503,91,Inset,Black);
        Flag(battle.Attacker,46,193,73,44);
        Flag(battle.Defender,446,193,73,44);
        CenterText(126,189,313,Name(battle.Attacker)+"  →  "+Name(battle.Defender),18,White,_bold);
        CenterText(126,222,313,"目视接触   "+Format(S.Day),15,Gold);
        var p=Map[battle.To];
        Section(31,285,503,"战地观察",p.Terrain+" · "+Game.Weather(p.Id)+"    "+Game.LocalWatch(p.Id));
        Para(35,326,495,"附近部队报告这里正在交战。双方均未共享战报，无法核实兵力、战术和补给情况。",16,Paper,3,4);
        Button(31,397,246,43,"查看地块",()=>{LeaveContact();_area=p.Id;Panel("area");},glyph:"target",size:16);
        Button(286,397,248,43,"返回地图",LeaveContact,glyph:"prev",size:16);
        ContactHistory(467,6);
    }

    private void BattlePanel()
    {
        const float x=14,w=537;
        Plate(x,102,w,783);
        HitArea(Rect(x,102,w,783),"");
        bool preview=_panel=="forecast";
        var b=preview?_projection:CurrentContact;
        Casting(22,110,521,50,Iron);
        if(b==null)_tab=3;
        Badge(5,48,135,32);
        LabelAt(72,116,b==null?"战斗记录":AtName(b.To)+" · "+(preview?"战前评估":b.Type),22,Bone,282,_bold);
        Button(361,119,35,32,"",b!=null?()=>LookAtContact(b):null,"定位战场",glyph:"target");
        Button(403,119,35,32,"",b!=null?()=>CycleContact(-1):null,"上一场战斗",glyph:"prev");
        Button(440,119,35,32,"",b!=null?()=>CycleContact(1):null,"下一场战斗",glyph:"next");
        Button(493,118,39,34,"",()=>{if(preview)Panel("army");else LeaveContact();},"关闭战斗窗口   Esc",glyph:"close");
        if(b==null){ContactHistory(175,12);return;}
        if(!preview && !Game.GroundBattleShared(b)){SightedBattle(b);return;}
        string place=b.Ground==""?Map[b.To].Terrain:b.Ground;
        if(b.Urban)place+=" · 城区";
        if(b.River)place+=" · 渡"+(Rivers.Crossing(b.From,b.To)?.Name??"河");
        if(b.Fort>0)
        {
            place+=$" · 工事 {b.Works:0.#}/{b.Fort}";
            string name=Simulation.FortLine(b.To);
            HitArea(Rect(31,162,289,23),name==""?"固定工事":name,null,
                $"本次进攻有效防护 {b.Works:0.0}  /  现有工事 {b.Fort} 级\n按设施损毁程度和各进攻方向投入兵力折算。"+(name==""?"":"从防线后方进攻可避开主要射界。"));
        }
        LabelAt(32,165,place+"  /  "+b.Weather,15,Muted,292);
        int span=(b.Active?Game.TotalHours:b.Finish*24+b.FinishHour)-b.BeganAt;
        Right(534,165,preview?Game.LocalWatch(b.To):b.Active?
            $"{(Game.Daylight(b.To)?"昼":"夜")} {Game.LocalHour(b.To):00} 时  ·  {Elapsed(span)}":Elapsed(span)+"  ·  已结束",15,Paper,_zh,202);
        HitArea(Rect(325,162,209,24),preview?"战前评估":$"接敌  {Format(b.Begin,b.BeginHour)}",null,
            b.Landing?"登陆按海运与滩头情况结算。":"目标当地 06 至 18 时为白昼。陆上战线白昼推进速度为 125%，夜间为 75%。");
        WingHeader(b,true,31);WingHeader(b,false,287);
        float f=(float)b.Forecast;
        Bevel(31,293,503,22,Black,Line,true);
        bool approaching=b.Unopposed && b.Active && !preview;
        if(approaching)
        {
            Box(34,296,497*(float)b.Progress,16,Blue.Darkened(.30f));
            CenterText(31,292,503,"未接敌    "+ApproachTime(b),15,White,_bold,2);
            HitArea(Rect(30,292,505,25),"抵达时间",null,
                "按当前推进速度和当地昼夜换算，尚未形成交火。\n守军抵达后会重新评估火力和推进速度。");
        }
        else if(b.Attack+b.Defense>0)
        {
            Box(34,296,497*f,16,AttackInk.Darkened(.17f));
            Box(34+497*f,296,497*(1-f),16,DefenseInk.Darkened(.21f));
            float cursor=34+497*f;
            Box(cursor-1,294,2,20,White);
            Tri(new(cursor-5,290),new(cursor+5,290),new(cursor,297),Gold);
        }
        if(!approaching)
        {
            LabelAt(40,293,$"{b.Attack:0.0}",15,White,98,_mono,outline:2);
            Right(524,293,$"{b.Defense:0.0}",15,White,_mono);
            CenterText(125,292,316,"有效火力",15,White,_bold,2);
            HitArea(Rect(30,292,505,25),"有效火力",null,
                $"攻方份额 {b.Forecast:P0}，按当前火力、装甲与防护计算\n火力随部署更新，交火损失与阵地推进按小时累计。");
        }
        var first=b.LineState(true);var second=b.LineState(false);
        BattleMeter(317,"组织度",first.Org,second.Org,Green);
        BattleMeter(338,"兵力",first.Strength,second.Strength,Gold);
        HitArea(Rect(31,317,503,42),"当前战斗力",null,"条形图为上次交火后的前线师均值。逐日战况保留交火开始时的数据。");
        BattleMeter(359,"补给",b.Assault.Supply,b.Garrison.Supply,Blue);
        BattleMeter(380,"弹药",b.Assault.Ammo,b.Garrison.Ammo,new Color("d89e76"));
        string expense=preview?$"本次预计用弹 {b.Assault.AvailableRounds:N1} / {b.Garrison.AvailableRounds:N1} 份":
            b.Pending is {} live?$"今天已交火 {live.Hours} 小时   耗弹 {live.SpentA:N1} / {live.SpentB:N1} 份":
            $"上次交火耗弹 {b.Assault.Expended:N1} / {b.Garrison.Expended:N1} 份";
        HitArea(Rect(31,380,503,22),"战斗弹药",Player==null?null:OpenAmmunition,
            expense+"\n按参战师和战术需求计算的弹药满足率。不足时降低火力。\n点击查看本国弹药生产、库存和各部队领弹情况。");
        Rule(31,403,503);
        LabelAt(31,410,$"正面 {b.Assault.Width} / {b.Width}    预备 {b.Assault.Reserve} 师",15,Paper,220);
        Button(226,405,113,30,_showLine?"收起梯队":"展开梯队",()=>{
            if(_showLine)_showLine=false;else InspectLine(b);
        },$"{b.Directions} 个进攻方向 · 查看正面、轮换师和参战次序",active:_showLine,size:15);
        Right(534,410,b.RoadColumns>0?$"在途 {b.RoadColumns} 师    阻滞 {b.RoadDelay:P0}":b.RearDelay>0?$"后卫 {b.Rearguard} 师    阻滞 {b.RearDelay:P0}":
            $"预备 {b.Garrison.Reserve} 师    正面 {b.Garrison.Width} / {b.Width}",15,b.RearDelay>0 || b.RoadDelay>0?Gold:Paper,_zh,202);
        if(b.RoadDelay>0)HitArea(Rect(345,404,191,32),"道路阻滞",null,
            "进攻方正在追越同一条路上的撤退纵队。道路通行时间、纵队规模和掩护都会影响追击速度。撤退部队不计入接收地守军。");
        else if(b.RearDelay>0)HitArea(Rect(345,404,191,32),"临时后卫",null,
            "无常规守军时，已在接收地过夜且仍有体力的整编部队可拖慢敌人推进。\n他们要等整编完毕才能作为整师投入正面。");
        LabelAt(31,438,"损失 "+K(b.LossA)+" 人",16,Red,192,_bold);
        Button(222,438,121,27,_showSupport?"收起战报":"空地战报",()=>{
            if(_showSupport)_showSupport=false;else OpenSupport();
        },(b.Prisoners>0?$"被俘 {K(b.Prisoners)} 人\n":"")+"检查航空兵、指派支援联队并核对装备损耗",_showSupport,"air",14);
        Right(534,438,"损失 "+K(b.LossB)+" 人",16,Red,_bold,191);
        Bevel(31,468,503,51,Inset,Black,true);
        string cause=b.Landing && b.LandingTonnage>0?$"出航 {b.LandingTonnage:0} 艘   船损 {b.LandingLost:0.#}":PressureTip(b);
        LabelAt(42,473,(preview?"战前评估":ContactResult(b))+"   "+cause,16,Bone,349,_bold);
        Right(523,473,preview?$"火力 {b.Forecast:P0}":$"推进 {b.Progress:P0}",16,Gold,_bold,128);
        Meter(42,501,481,8,preview?b.Forecast:b.Progress,AttackInk);
        if(!preview)HitArea(Rect(31,468,503,51),"进度曲线",()=>{_tab=5;_page=0;},
            ContactHint(b)+"\n点击查看每天的组织变化、参战师、推进和伤亡");
        string[] labels=["参战部队","攻防因素","战术命令","调集增援","逐日战况","战斗记录"];
        int[] tabs=[0,1,4,2,5,3];
        float width=preview?127:84.66f;
        for(int i=0;i<(preview?2:6);i++)
        {
            int index=tabs[i];
            Button(31+width*i,527,width-5,35,labels[i],()=>{_tab=index;_page=0;},active:_tab==index,size:preview?16:15);
        }
        if(preview)Right(533,534,"未计入后续增援与天气变化",15,Muted);
        ReadLine(b,preview);
        SupportDesk(b,preview);
        if(_tab==3){ContactHistory(573,4);return;}
        if(_tab==5)BattleHistory(b);
        else if(_tab==4)ContactMethods(b);
        else if(_tab==2)ReinforceList(b);
        else if(_tab==1)ContactFactors(b);
        else ContactTroops(b);
        if(preview)
        {
            Rule(31,783,503);
            Small(33,789,"火力占比不代表胜率。下令后推进时间，战斗才会开始。",Gold,500);
            Button(31,819,158,45,"返回部队",()=>Panel("army"),glyph:"prev",size:16);
            Button(196,819,161,45,"仅支援",()=>CommitAttack("support"),"等待主攻部队，获胜后留守原地",size:16);
            Button(364,819,170,45,"下令进攻",()=>CommitAttack("attack"),"所有选中部队发起进攻，获胜后进入目标地块",active:true,glyph:"army",size:16);
        }
        else BattleDecisions(b);
    }

    private void WingHeader(Engagement battle,bool attack,float x)
    {
        var wing=attack?battle.Assault:battle.Garrison;
        var nation=Game.C(attack?battle.Attacker:battle.Defender);
        var shade=attack?AttackInk:DefenseInk;
        var group=battle.Troops.Where(u=>u.Role=="defend"!=attack)
            .OrderBy(u=>u.Left>=0).ThenByDescending(u=>u.Role=="lead").ThenByDescending(u=>u.Committed).FirstOrDefault();
        var captain=group is {Leader:>0}?Game.C(group.Tag).Officers[group.Leader-1]:null;
        var rc=Rect(attack?x+4:x+175,195,67,83);
        Bevel(x,191,247,91,shade.Darkened(.67f),Black);
        Box(x+1,191,245,3,shade);
        if(captain!=null)
        {
            Portrait(captain,rc);
            RankPips(rc.GetCenter().X,268,captain.Rank);
            HitArea(rc,captain.Name,Player!=null && group!.Tag==S.Player?()=>OpenStaff(captain.Id):null,
                captain.Name+" · "+Simulation.Specialties[captain.Trait].Name+"\n"+Simulation.Specialties[captain.Trait].Text);
        }
        else Badge(attack?5:13,rc.GetCenter().X,236,45);
        float tx=attack?x+79:x+12;
        Flag(nation.Tag,tx,201,38,23);
        LabelAt(tx+46,199,nation.Name,17,White,112,_bold);
        LabelAt(tx,228,(attack?"攻":"守")+"  "+(group==null?"无驻军":group.Officer),15,Paper,157);
        LabelAt(tx,251,$"{wing.Divisions} 师投入战斗",17,shade.Lightened(.45f),164,_bold);
    }
    private void BattleMeter(float y,string name,double west,double east,Color ink)
    {
        LabelAt(31,y,$"{west:P0}",15,west<.31?Red:White,60,_mono);
        CenterText(227,y,110,name,15,Muted,_bold);
        Right(534,y,$"{east:P0}",15,east<.31?Red:White,_mono,61);
        Meter(86,y+6,152,10,west,west<.31?Rust:ink);
        Meter(327,y+6,152,10,east,east<.31?Rust:ink);
    }

    private void ContactTroops(Engagement b)
    {
        var troops=b.Troops.OrderBy(t=>t.Left>=0).ThenByDescending(t=>t.Committed>0).ToArray();
        int total=Math.Max(troops.Count(u=>u.Role=="defend"),troops.Count(u=>u.Role!="defend"));
        int start=LimitPage(total,3);
        foreach(bool west in new[]{true,false})
        {
            float x=west?31:287;
            var units=troops.Where(t=>(t.Role!="defend")==west).ToArray();
            for(int n=0;n<3 && start+n<units.Length;n++)
            {
                var t=units[start+n];float y=572+57*n;
                var u=Game.C(t.Tag).Armies.Find(s=>s.Id==t.Unit);
                string role=t.Left>=0?"撤出":t.Committed==0?"预备":t.Role switch
                    {"lead"=>"主攻","attack"=>"协攻","support"=>"支援",_=>"防守"};
                bool hot=HitArea(Rect(x,y,247,53),t.Name,()=>InspectLine(b,t),
                    $"{t.Name} · {t.Officer}   {AtName(t.At)}\n投入 {t.Committed} / {t.Divisions} 师 · 正面 {t.Width}  损失 {t.Loss:N0} 人\n"+
                    $"组织度 {t.Org:P0}  兵力 {t.Strength:P0}  装备 {t.Kit:P0}  补给 {t.Supply:P0}"+
                    (t.Crossing==""?"":$"\n渡{t.Crossing}   攻击与突破 −{1-t.CrossingFactor:P0}")+"\n点击查看师级梯队"+(t.Tag==S.Player && u!=null?"，右键选择此军":""),
                    t.Tag==S.Player && u!=null?()=>SelectArmy(t.Unit,true):null);
                Bevel(x,y,247,53,hot?Worn:Inset,hot?Brass:Black);
                Box(x+1,y+1,3,51,west?AttackInk:DefenseInk);
                Flag(t.Tag,x+10,y+8,27,17);
                LabelAt(x+44,y+3,t.Name,15,t.Left>=0?Muted:White,139,_bold);
                Right(x+237,y+3,t.Committed+"/"+t.Divisions,15,Brass,_mono,52);
                LabelAt(x+10,y+27,role,14,t.Left>=0?Muted:Gold,34);
                Meter(x+49,y+30,92,6,t.Org,Green);Meter(x+49,y+40,92,6,t.Strength,Gold);
                Right(x+237,y+27,"−"+K(t.Loss),14,t.Loss>0?Red:Muted,_bold,87);
            }
            if(units.Length==0)CenterText(x,609,247,"没有部署在此的部队",15,Muted);
        }
        if(total>3)Pager(31,748,503,_page,total,3,v=>_page=v);
        else Small(34,748,"点击查看每个师，右键己方部队直接指挥。",Muted,498);
    }

    private void ContactFactors(Engagement b)
    {
        var l=b.Assault;var r=b.Garrison;
        (string key,string left,string right,string hint)[] lines=[
            ("将领加成",Delta(l.Command),Delta(r.Command),"参战将领的等级、专长和限时指令，按投入师数计算"),
            ("计划 / 阵地",Delta(l.Planning*l.Position),Delta(r.Position),"静止准备可以积累进攻计划。守军受益于部队的就地掘壕"),
            ("天气",Delta(l.Weather),Delta(r.Weather),b.Weather+"，严寒装备与熟悉本土降低恶劣天气影响"),
            ("协同",Delta(l.Coordination),Delta(r.Coordination),"由攻击方向、学说、部署准备、优先方向与奇袭等因素共同决定"),
            ("空中支援",Delta(l.Air),Delta(r.Air),$"本地航空力量 {l.AirPower:N0} / {r.AirPower:N0}，场站距离和任务会影响覆盖"),
            ("装甲 / 穿甲",$"{l.Armor:0} / {l.Pierce:0}",$"{r.Armor:0} / {r.Pierce:0}","对方穿甲能力不足时，装甲同时保护部队、提高火力"),
            ("装备齐备",l.Kit.ToString("P0"),r.Kit.ToString("P0"),"实际投入部队的枪械、坦克和车辆配备比例，缺少装甲会降低硬度、穿甲与掩护"),
            ("补给线",l.CutOff?"中断":"可用",r.CutOff?"中断":"可用",$"隔绝后的战力修正 {Delta(l.Encirclement)} / {Delta(r.Encirclement)}")
        ];
        for(int i=0;i<lines.Length;i++)
        {
            var (key,left,right,tip)=lines[i];float y=571+i*25;
            int detail=key=="空中支援"?0:key=="装备齐备"?1:-1;
            bool over=HitArea(Rect(31,y,503,24),key,detail<0?null:()=>OpenSupport(detail),
                tip+(detail>=0?"\n点击展开空地战报":""));
            Box(31,y,503,24,over?Worn:i%2==0?Inset:Op(Black,.25f));
            Color Shade(string label)=>label.StartsWith("−") || label=="中断"?Red:label.StartsWith('+')?Green:Paper;
            CenterText(37,y+2,139,left,15,Shade(left),_bold);
            CenterText(184,y+2,197,key,15,detail>=0?Gold:Muted);
            if(detail>=0)Icon("next",347,y+12,13,Brass);
            CenterText(389,y+2,139,right,15,Shade(right),_bold);
        }
        static string Delta(double n)=>Math.Abs(n-1)<.004?"—":(n>1?"+":"−")+Math.Abs(n-1).ToString("P0");
    }

    private void ReinforceList(Engagement b)
    {
        if(Player is not {} c || !b.Active || !b.Involves(c.Tag))
        {
            Small(38,584,b.Active?"只有交战方能调集增援。":"战斗已经结束。",Muted,471);return;
        }
        bool attack=b.Attacker==c.Tag;
        var eligible=c.Armies.Where(u=>!b.TakingPart(u.Id) && u.At!=b.To && u.RestUntil<=S.Day &&
            u.To==0 && u.Org>.14 && u.Strength>.08 && Game.Encounter(u.Id)==null &&
            (!attack || Map[b.To].Adjacent.Contains(u.At)) && Distance(u.At,b.To)<(attack?700:410))
            .OrderBy(u=>Distance(u.At,b.To)).ThenByDescending(u=>u.Org).ToArray();
        bool evacuation=!attack && Map[b.To].Port;
        int slots=evacuation?2:3;
        int start=LimitPage(eligible.Length,slots);
        if(evacuation)
        {
            var lift=Game.SeaExit(c,b.To);
            Bevel(31,686,503,56,Inset,Line);
            LabelAt(41,690,lift.Available?"海撤至"+AtName(lift.To):"海运撤离",16,Paper,318,_bold);
            Small(41,715,lift.Available?$"{lift.Ships} 艘   燃料 {lift.Fuel:0}   约 {lift.Days} 天   风险 {lift.Danger:P0}":lift.Issue,
                lift.Available?Bone:Red,337);
            Button(382,692,143,44,"登船撤离",!lift.Available?null:()=>EmbarkDefenders(c,b,lift),
                lift.Summary,active:lift.Available,glyph:"navy",size:15);
        }
        if(eligible.Length==0)
        {
            Para(39,594,489,attack?"没有待命的相邻部队。先调一支部队到战场旁，再从这里命令它提供支援。":
                "战场周围四百公里内没有待命部队。可在地图上选择远方部队，右键前往战场。",16,Muted,4,5);return;
        }
        for(int j=0;j<slots && start+j<eligible.Length;j++)
        {
            var unit=eligible[start+j];float y=572+j*57;
            Bevel(31,y,503,53,Inset,Black);
            Badge(unit.Type=="armor"?9:5,55,y+26,31);
            LabelAt(80,y+3,unit.Name+"   "+unit.Divisions+" 师",16,White,221,_bold);
            Small(80,y+26,$"{AtName(unit.At)}   组织度 {unit.Org:P0}",Muted,218);
            void Dispatch(string task)
            {
                var result=Send($"{task} {unit.Id} {b.To}");
                if(result.Ok){_tab=0;_page=0;}
            }
            Button(307,y+8,104,37,attack?"支援":"增援",()=>Dispatch(attack?"support":"move"),
                attack?"只提供火力，胜利后留在原地":"立即行军，抵达后加入防守",active:true,size:16);
            Button(418,y+8,106,37,attack?"跟进":"定位",()=>{if(attack)Dispatch("attack");else CenterOn(unit.At);},
                attack?"协同进攻，攻克时一起推进":"定位该部队",size:16);
        }
        if(eligible.Length>slots)Pager(31,748,503,_page,eligible.Length,slots,v=>_page=v);
    }

    private void ContactHistory(float y,int per)
    {
        var contacts=Contacts();
        Button(31,y,174,34,"本国战斗",Player!=null?()=>{_allContacts=false;_page=0;}:null,active:!_allContacts,size:15);
        Button(211,y,174,34,S.Fog && Player!=null?"已知战斗":"全部战斗",()=>{_allContacts=true;_page=0;},active:_allContacts,size:15);
        Right(532,y+6,contacts.Length+" 场",15,Muted);
        int start=LimitPage(contacts.Length,per);
        if(contacts.Length==0)Small(39,y+68,"暂无战斗。进行中的交战和最近战报会显示在这里。",Muted,489);
        for(int i=0;i<per && start+i<contacts.Length;i++)
        {
            var a=contacts[start+i];float top=y+41+i*50;
            bool hot=HitArea(Rect(31,top,503,47),AtName(a.To)+"战报",()=>BattleView(a.Id),ContactHint(a),()=>LookAtContact(a));
            Bevel(31,top,503,47,hot?Worn:Inset,hot?Gold:Line);
            Flag(a.Attacker,40,top+7,26,16);Flag(a.Defender,40,top+25,26,16);
            LabelAt(78,top+1,AtName(a.To)+" · "+ContactResult(a),16,hot?Gold:White,280,_bold);
            LabelAt(78,top+23,Name(a.Attacker)+" → "+Name(a.Defender),14,Muted,270);
            Right(524,top+3,a.Active?"正在交战":Format(a.Finish,a.FinishHour)[5..],14,a.Active?Gold:Muted);
            Right(524,top+23,Game.GroundBattleShared(a)?"损失 "+K(a.LossA+a.LossB):"目视接触",14,Paper);
        }
        Pager(31,827,503,_page,contacts.Length,per,v=>_page=v);
    }
    private void BattleDecisions(Engagement b)
    {
        bool own=Player!=null && b.Involves(S.Player);
        bool attack=b.Attacker==S.Player;
        string skill=attack?"assault":"stand";
        var spec=Simulation.Directives[skill];
        var first=b.Troops.FirstOrDefault(t=>t.Left<0 && t.Tag==S.Player && t.Leader>0);
        Officer? o=first!=null?Side.Officers[first.Leader-1]:null;
        bool ready=own && b.Active && o!=null && o.Cooldown<=S.Day && Side.CommandPower>=spec.Cost;
        string reason=o==null?"没有可用的战地指挥官":o.Cooldown>S.Day?$"{o.Name} 可在 {Format(o.Cooldown)} 再次下令":
            o.Name+" · "+spec.Cost+" 指挥点，持续 "+spec.Days+" 天\n"+spec.Effect;
        Rule(31,782,503);
        TacticsLine(b);
        Right(533,788,own && b.Active?"可用指挥点  "+(int)Side.CommandPower:"战斗编号  #"+b.Id,15,Gold);
        Button(31,819,158,45,own && b.Active?spec.Name:"定位战场",
            !own || !b.Active?()=>LookAtContact(b):ready?()=>RunFor($"ability {o!.Id} {skill}"):null,
            own && b.Active?reason:"回到交战地块",active:ready,size:17);
        Button(196,819,161,45,"地块详情",()=>{_area=b.To;Panel("area");},glyph:"target",size:16);
        if(own && b.Active && attack)
            Button(364,819,170,45,"停止进攻",()=>RunFor("breakoff "+b.To),
                "所有参战部队停止进攻，休整两天",active:true,accent:Rust.Darkened(.28f),size:16);
        else if(own && b.Active && Side.Armies.Any(a=>a.At==b.To && !a.Afloat && !a.Withdrawing(S.Day)))
            Button(364,819,170,45,"撤出守军",()=>OpenSupport(3),
                "左键选择退路，比较行军日数和接应掩护。右键按参谋建议立即撤离。",active:true,
                accent:Rust.Darkened(.28f),size:16,secondary:()=>RunFor("breakoff "+b.To));
        else if(b.Retreats.Count>0 && (own || !S.Fog || Player==null))
            Button(364,819,170,45,"查看撤退",()=>OpenSupport(3),"追击和途中损失",glyph:"prev",size:16);
        else Button(364,819,170,45,"下一场",()=>CycleContact(1),glyph:"next",size:16);
    }
}
