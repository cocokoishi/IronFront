using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private static readonly (string title,string key,string panel,int tab,int image,string hint)[] Offices=[
        ("内阁","Q","nation",0,0,"国内局势、法令、内阁议题与政党"),
        ("科研","W","research",0,1,"安排课题、技术路线和研究席位"),
        ("外交","E","diplomacy",0,2,"签订协定、请求援军或准备战争理由"),
        ("贸易","R","industry",1,20,"选择供应方，检查合同与货运损失"),
        ("建设","T","build",0,3,"修建工厂、铁路、机场和防御设施"),
        ("生产","Y","industry",0,4,"分配军工产线、船坞和弹药份额"),
        ("招募","U","military",1,5,"编制、征召和部署新部队"),
        ("后勤","I","industry",3,17,"检查装备与原料结余，右键追踪运输线"),
        ("将领","J","command",0,12,"任命将领、编组、晋升与限时命令"),
        ("电讯","F9","wire",0,8,"检索、收藏与重读新闻。右键打开最新一期")
    ];
    private static readonly string[] LegacyLetters=["F2","F4","F7","T","B","F3","","","J","F8"];

    private void Indicator(int x,int w,int badge,string value,string label,string tip,Action click,Color? tint=null,string name="")
    {
        bool hot=HitArea(Rect(x,0,w,39),label,click,label+"\n"+tip);
        if(hot){Box(x+1,2,w-2,36,Op(Gold,.13f));Box(x+2,37,w-4,2,Gold);}
        Badge(badge,x+16,19,27,hot);
        string caption=name==""?label:name;
        LabelAt(x+31,0,caption,12,hot?Gold:new Color("c2beac"),w-32,_bold,outline:1);
        int fs=value.Length>9?16:value.Length>7?17:18;
        LabelAt(x+30,14,value,fs,tint??Paper,w-31,_mono,outline:2);
        Box(x+w-1,4,1,30,Op(Black,.94f));Box(x+w,5,1,28,Op(White,.12f));
    }
    private void Standard(Country c)
    {
        bool over=HitArea(Rect(0,0,124,98),"国家",()=>TogglePanel("nation"),
            $"查看{c.Name}内阁   {Binding("Q","F2")}\n{c.Government}    {(c.Bloc==""?"未结盟":c.Bloc)}\n右键回到首都",()=>CenterOn(c.Capital));
        Dashboard(-3,-3,130,102,over?Bronze:Iron);
        Frame(5,5,115,88,Op(Black,.75f));
        Face(Finish.Brass,6,6,113,86,.54f);
        Box(8,8,109,82,Ink);
        Flag(Player==null?"":c.Tag,10,10,105,57);
        Face(Finish.Cloth,11,11,103,55,.13f);
        for(int i=0;i<35;i++)
        {
            float d=.11f*Mathf.Sin(i*.39f)+.09f*Mathf.Cos(i*.24f);
            Box(11+i*2.93f,11,3,55,d<0?Op(White,-d*.59f):Op(Black,d));
        }
        _pen.DrawTextureRect(_edge,Rect(10,10,105,57),false,Op(White,.3f));
        Box(11,69,103,1,Op(Copper,.69f));
        string title=Player==null?"观察员":c.Name;
        CenterText(11,69,103,title,title.Length>5?12:15,over?White:Gold,_bold,1);
        Bolt(6,7);Bolt(119,7);Bolt(6,91);Bolt(119,91);
    }
    private void CommandBar(Country p)
    {
        Dashboard(117,-4,1486,46,new Color("252a25"));
        HitArea(Rect(0,0,1600,42),"");
        Standard(p);
        Indicator(128,80,0,$"{p.Power:0}","政治点","修改法律、开展外交和争取政党支持",()=>TogglePanel("nation"));
        Indicator(208,79,13,$"{p.Stability:0}%","稳定度","影响生产效率、施工和征召",()=>TogglePanel("nation"),p.Stability>=50?Green:Red);
        Indicator(287,78,14,$"{p.Support:0}%","战争支持","影响动员、指挥点恢复与抵抗意志",()=>ToggleDesk("nation",2),p.Support>=50?Paper:Red,"战意");
        Indicator(365,109,15,K(p.Reserves),"后备人力",$"现役 {p.Fielded:N0} 人   {p.Divisions} 师\n训练中 {p.Recruits.Sum(t=>t.Count)} 师，待报到 {Math.Max(0,p.DraftBalance):N0} 人\n查看征召进度与法案",()=>ToggleDesk("nation",2));
        Indicator(474,127,4,$"{p.Factories}/{p.Mills}/{p.Yards:0}","民用 / 军工 / 船坞",$"可用建设能力 {Game.CivilCapacity(p):N1}   贸易占用 {p.TradeSlots:N0} 座\n点击调整生产线",()=>ToggleDesk("industry"),name:"民工  军工  船坞");
        double domestic=p.OilFlow,external=Game.ContractBalance(p,"oil");
        Indicator(601,102,16,K(p.Fuel),"燃料",$"日需 {p.Consumption:N1}    国内产出 {Simulation.Extraction(p,"oil"):N1}\n净到货 {external:+0.0;-0.0;0}    日结余 {domestic+external:+0.0;-0.0;0}\n点击安排进口",
            ()=>{ToggleDesk("industry",1);_goods="oil";},p.Fuel<Math.Max(200,p.Consumption*18)?Red:Paper);
        Indicator(703,84,17,$"{p.Supply*100:0}%","陆军补给","含随军储备的全军补给率。点击追查运输线路和拥堵",()=>{if(_panel=="supply")Panel("");else OpenSupplies();},p.Supply>.7?Green:Red,"补给");
        Indicator(787,89,20,K(p.Convoys),"运输船",$"当前航线可达率 {p.SeaAccess:P0}\n已拨给运兵船队 {Simulation.CommittedHulls(p):N0} 艘",()=>ToggleDesk("fleet",1));
        Indicator(876,79,12,$"{p.Experience:0}","陆军经验","调整学说或编制",()=>ToggleDesk("military",3),Gold,"经验");
        Indicator(955,80,19,$"{p.CommandPower:0}","指挥点","供将领晋升和限时命令使用，最高 100 点",OpenCommander,Gold);
        Indicator(1035,84,5,$"{p.Divisions}","现役师","检查部队部署和状态",OpenCorpsSummary);
        Indicator(1119,91,7,K(Simulation.ReadyPlanes(p)),"可用飞机",$"飞机总数 {p.Aircraft:N0}   合格机组 {p.Crews:N0}",()=>ToggleDesk("fleet"),name:"可出动");

        Dashboard(126,40,686,58,new Color("363a32"));
        HitArea(Rect(126,40,686,58),"");
        for(int n=0;n<Offices.Length;n++)OfficeKey(n);
        if(S.Exercise is {} m)Button(824,48,313,42,"演练  ·  "+m.Brief.Title,()=>CenterOn(m.Goal),"查看演练目标",active:true,size:16);
        else if(Player!=null)Advisories(p);
        ClockPanel();
        if(S.Exercise==null)Services(p);
    }
    private void OpenCommander()
    {
        if(_panel=="command")Panel("");else OpenStaff();
    }
    private void OfficeKey(int i)
    {
        var office=Offices[i];
        string key=Binding(office.key,LegacyLetters[i]);
        float x=129+i*68;
        bool active=_panel==office.panel && (office.panel switch {
            "industry" when office.tab==0=>_tab is 0 or 4,"industry" when office.tab==1=>_tab is 1 or 2,
            "industry"=>_tab==3,"military"=>_tab is 1 or 2,_=>true });
        void Open()
        {
            if(office.panel=="command")OpenCommander();
            else if(office.panel is "industry" or "military")ToggleDesk(office.panel,office.tab);
            else TogglePanel(office.panel);
        }
        Action? right=office.key switch {
            "Q"=>()=>ToggleDesk("nation",1),"W"=>()=>OpenTree(),"Y"=>OpenAmmunition,
            "I"=>()=>OpenSupplies(),"R"=>()=>ToggleDesk("industry",2),"U"=>OpenCorpsSummary,
            "F9" when S.News.Count>0=>()=>OpenArticle(S.News[^1].Id),_=>null
        };
        string action=office.key switch {
            "Q"=>"右键查看内阁建议","W"=>"右键直接打开科技树","Y"=>"右键分配弹药",
            "U"=>"右键查看现役部队","R"=>"右键查看合同",_=>""};
        bool hot=HitArea(Rect(x,42,67,53),office.title,Open,$"{office.title}   {key}\n{office.hint}"+
            (action==""?"":"\n"+action),right);
        SwitchFace(x,42,67,53,true,active,hot);
        if(key!="")LabelAt(x+5,45,key,11,hot?Gold:Tan,18,_mono,outline:1);
        Badge(office.image,x+34,59,29,hot||active);
        CenterText(x+2,70,63,office.title,16,active || hot?White:Paper,_bold,1);
        if(active)Lamp(x+56,52,Gold,true);
    }
    private void Services(Country p)
    {
        const int x=1246,y=76;
        Dashboard(x,y,352,42,Iron);
        HitArea(Rect(x,y,352,42),"");
        BranchKey(0,5,"陆军",Binding("O","F6"),_panel=="military" && _tab==0,OpenCorpsSummary,$"在役 {p.Divisions} 师");
        BranchKey(1,6,"舰队",Binding("P","V"),_panel=="fleet" && _tab is 1 or 3 or 4,()=>ToggleDesk("fleet",1),$"水面舰艇 {K(p.Ships)}");
        BranchKey(2,7,"空军",Binding("L","V"),_panel=="fleet" && _tab==0,()=>ToggleDesk("fleet"),$"可用飞机 {K(Simulation.ReadyPlanes(p))}");
        BranchKey(3,9,"战区",Binding("Alt + U","U"),false,()=>OpenWarBriefing(),"战争、主攻方向和兵力分布");
        void BranchKey(int index,int badge,string label,string key,bool active,Action click,string tip)
        {
            int at=x+4+index*86;
            bool over=HitArea(Rect(at,y+3,85,35),label,click,$"{label}   {key}\n{tip}");
            SwitchFace(at,y+3,85,35,true,active,over);
            Badge(badge,at+20,y+20,27,over||active);
            CenterText(at+33,y+9,46,label,16,over?White:Paper,_bold,1);
        }
    }

    private void ClockStamp()=>CenterText(1241,7,166,Game.Timestamp,16,Paper,_mono,1);
    private void ClockPanel()
    {
        Dashboard(1210,-3,393,78,new Color("34382f"));
        HitArea(Rect(1210,0,390,75),"");
        bool stopped=_paused || _modal!="";
        bool hot=HitArea(Rect(1217,4,199,33),"日期",TogglePause,"空格暂停或继续，右键推进一天",()=>{_paused=true;Jump(1);});
        Bevel(1217,4,199,33,Inset,hot?Brass:Black,true);
        Lamp(1230,20,stopped?Red:Green,true);
        if(!SeparateClock)ClockStamp();
        Button(1419,3,55,34,stopped?"暂停":"运行",TogglePause,"空格暂停或继续",true,size:15,accent:stopped?Rust.Darkened(.36f):Olive);
        Button(1217,39,36,30,"",TogglePause,stopped?"继续推演   空格":"暂停   空格",stopped,stopped?"play":"pause");
        Button(1255,39,29,30,"",()=>Speed(_clockSpeed-1),"减速   −",glyph:"minus");
        Bevel(1286,39,109,30,Inset,Black,true);
        for(int i=0;i<Rates.Length;i++)
        {
            int t=i;float x=1288+i*21;
            bool over=HitArea(Rect(x,39,21,30),"速度 "+(i+1),()=>Speed(t),i==4?"速度 5    全速推演，优先响应操作":$"速度 {i+1}   每秒约 {Rates[i]} 小时");
            Color hue=over?White:i<=_clockSpeed?(stopped?Gold:Green):Line;
            if(i<=_clockSpeed)Box(x,42,20,24,Op(hue,.085f));
            Tri(new(x+4,45),new(x+17,54),new(x+4,63),hue);
            Tri(new(x+3,46),new(x+8,54),new(x+3,62),Gun);
        }
        Button(1397,39,30,30,"",()=>Speed(_clockSpeed+1),"加速   +",glyph:"plus");
        Button(1429,39,45,30,"+1时",SingleHour,"推进一小时   Shift + .\n推进一天   . 或右键日期",size:14);
        bool global=HitArea(Rect(1477,3,50,68),"世界紧张度",()=>Modal("world"),"世界紧张度会改变军备、制裁与联盟政策\n查看各国实力、战争和战损");
        Dot(1501,28,25,Black);Ring(1501,28,24,global?Gold:Copper,2);
        Badge(2,1501,26,42,global);
        Bevel(1479,47,45,20,S.Tension>50?Rust:Inset,Copper);
        CenterText(1479,47,45,$"{S.Tension:0}%",13,Gold,_mono);
        Button(1530,5,29,30,"",()=>Modal("help"),"玩法指南   "+Binding("F12","F1"),glyph:"news");
        Button(1562,5,29,30,"",()=>Modal("pause"),"系统菜单   Esc",glyph:"gear");
        Button(1530,38,29,30,"",()=>Modal("search"),"查找地名   F",glyph:"search");
        Button(1562,38,29,30,"",()=>Modal("console"),"指挥控制台   ` 或 /",glyph:"console");
    }

    private void Advisories(Country p)
    {
        float x=820;
        void Tag(int image,string title,string hint,Action click,bool urgent=false,int count=0)
        {
            float width=title.Length<=4?101:115;
            if(x+width>1204)width=42;
            if(x+width>1207)return;
            bool hover=HitArea(Rect(x,43,width,44),title,click,title+"\n"+hint);
            var rim=urgent?new Color("b46b51"):Copper;
            var color=urgent?new Color("642e23"):new Color("46412a");
            Chamfer(x+2,43,width,47,Op(Black,.5f));
            Chamfer(x,41,width,46,rim);
            Chamfer(x+1,42,width-2,44,hover?color.Lightened(.12f):color);
            Face(Finish.Cloth,x+2,43,width-4,42,.26f);
            Box(x+2,43,width-4,2,Op(Black,.71f));
            Box(x+2,82,width-4,1,rim);
            Badge(image,x+20,63,30,hover);
            if(width>45)CenterText(x+33,51,width-36,title,15,urgent?new Color("ffd5a3"):Paper,_bold,1);
            if(count>=2)
            {
                Dot(x+7,79,10,Black);Dot(x+7,79,9,Rust);
                CenterText(x-3,70,20,count.ToString(),13,White,_mono);
            }
            x+=width+5;
        }
        if(S.Choices.Any(q=>q.Tag==p.Tag))Tag(21,"内阁待议","处理有期限的内阁议题",()=>{_issue=S.Choices.First(q=>q.Tag==p.Tag).Id;Modal("decision");},true);
        if(p.AtWar && Warnings.Length>0)
        {
            int trapped=Warnings.Where(r=>r.Isolated).Sum(r=>r.Divisions);
            Tag(13,trapped>0?"部队被围":"退路告急",$"共 {Warnings.Length} 处警报，被围 {trapped} 师\n检查退路和解围方向   "+Binding("Alt + O","O"),()=>InspectPocket(),true,Warnings.Length);
        }
        if(p.AtWar && !p.Decisions.Contains("delegate") && !p.Armies.Any(u=>u.Executing))Tag(5,"前线待命","目前自动防守，可委托作战或亲自指挥",()=>ToggleDesk("military",3),true);
        if(p.Fuel<Math.Max(100,p.Consumption*10))Tag(16,"燃料短缺","安排石油进口",()=>{ToggleDesk("industry",1);_goods="oil";},true);
        int shortfall=p.Armies.Sum(u=>u.FireDays<1?u.Divisions:0);
        if(shortfall>0 && p.AtWar)Tag(19,"前线缺弹",$"{shortfall} 师携弹不足一天，核对领弹与运输",OpenAmmunition,true,shortfall);
        int slots=p.ResearchSlots-p.Studies.Count;
        if(slots>0 && p.Technologies.Count<Simulation.Techs.Count)Tag(1,"空闲科研","研究席位尚未利用",()=>Panel("research"),count:slots);
        if(p.Building.Count==0 && p.Factories>0)Tag(3,"工厂空闲","在本国领土安排建设",()=>Panel("build"));
    }
}
