using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private static readonly (string title,string key,string panel,int tab,int image)[] Offices=[
        ("内阁","F2","nation",0,0),("科研","F4","research",0,1),("外交","F7","diplomacy",0,2),
        ("贸易","T","industry",1,20),("建设","B","build",0,3),("生产","F3","industry",0,4),
        ("陆军","F6","military",0,5),("海空","V","fleet",0,6),("将领","J","command",0,12),("电讯","F8","wire",0,8)
    ];
    private static readonly string[] OfficeLetters=["Q","W","E","R","T","Y","O","L","J","F9"];
    private void Indicator(int x,int w,int badge,string value,string label,string tip,Action click,Color? tint=null)
    {
        string text=label switch {
            "政治点"=>"政治点","稳定度"=>"稳定","战争支持"=>"战意","后备人力"=>"后备人力",
            "民用 / 军工 / 船坞"=>"民工 军工 船坞","陆军补给"=>"补给","陆军经验"=>"经验",
            "运输船"=>"运输","现役师"=>"陆军","可用飞机"=>"飞机",_=>label};
        bool over=HitArea(Rect(x,1,w,40),label,click,label+"\n"+tip);
        if(over)Box(x+1,2,w-3,39,Op(Gold,.14f));
        Badge(badge,x+15,21,24,over);
        LabelAt(x+30,1,text,13,over?Gold:Muted,w-31,_bold,HorizontalAlignment.Left,1);
        LabelAt(x+30,17,value,16,tint??Bone,w-31,_mono,HorizontalAlignment.Left,2);
        Box(x+w-2,5,1,32,Black);Box(x+w-1,5,1,32,Op(Bone,.17f));
    }
    private void Standard(Country c)
    {
        bool over=HitArea(Rect(0,0,105,89),"国家",()=>TogglePanel("nation"),
            $"查看{c.Name}内阁   {Binding("Q","F2")}\n{c.Government}    {(c.Bloc==""?"未结盟":c.Bloc)}\n右键回到首都",()=>CenterOn(c.Capital));
        Casting(-2,-2,108,94,over?Bronze:Iron,true);
        Bevel(9,9,86,54,Black,Copper,true);
        Flag(Player==null?"":c.Tag,12,12,80,48);
        // Fold shading on the small staff standard.
        for(int j=0;j<10;j++)
            Box(12+j*8,12,8,48,Op(Black,.07f+.052f*Mathf.Cos(j*1.39f)));
        _pen.DrawTextureRect(_edge,Rect(12,12,80,48),false,Op(White,.42f));
        CenterText(8,64,87,Player==null?"观察员":c.Name,c.Name.Length>4?13:15,over?White:Gold,_bold);
    }
    private void CommandBar(Country p)
    {
        Casting(0,-4,1601,49,new("1e2527"));
        HitArea(Rect(0,0,1600,44),"");
        Standard(p);
        Indicator(110,80,0,$"{p.Power:0}","政治点","用于法律、国内政治与外交",()=>TogglePanel("nation"));
        Indicator(190,82,13,$"{p.Stability:0}%","稳定度","关系到生产与社会秩序",()=>TogglePanel("nation"),p.Stability>=50?Green:Red);
        Indicator(272,82,14,$"{p.Support:0}%","战争支持","影响动员、指挥点恢复与抵抗意志",()=>TogglePanel("nation"),p.Support>=50?Bone:Red);
        Indicator(354,111,15,K(p.Reserves),"后备人力",$"现役 {p.Fielded:N0} 人，共 {p.Divisions} 师\n训练中 {p.Recruits.Sum(t=>t.Count)} 师，待报到 {Math.Max(0,p.DraftBalance):N0} 人\n点击查看征召进度与法案",()=>ToggleDesk("nation",2));
        Indicator(465,125,4,$"{p.Factories}/{p.Mills}/{p.Yards:0}","民用 / 军工 / 船坞",$"可用民用产能 {Game.CivilCapacity(p):0.0}",()=>TogglePanel("industry"));
        Indicator(590,106,16,K(p.Fuel),"燃料",$"本土生产减消耗 {p.OilFlow:+0.0;-0.0;0} / 日\n另计贸易与援助",()=>ToggleDesk("industry",1),p.Fuel<Math.Max(200,p.Consumption*18)?Red:Bone);
        Indicator(696,86,17,$"{p.Supply*100:0}%","陆军补给","含随军储备的全军补给率。点击追查运输线路和拥堵",()=>{if(_panel=="supply")Panel("");else OpenSupplies();},p.Supply>.7?Green:Red);
        Indicator(782,94,20,K(p.Convoys),"运输船",$"航线可用率 {p.SeaAccess:P0}",()=>ToggleDesk("fleet",1));
        Indicator(876,79,12,$"{p.Experience:0}","陆军经验","换用学说或调整编制",()=>ToggleDesk("military",3),Gold);
        Indicator(955,79,19,$"{p.CommandPower:0}","指挥点","将领晋升和限时命令，最高 100",()=>OpenStaff(),Gold);
        Indicator(1034,86,5,$"{p.Divisions}","现役师","查看部署与训练",()=>ToggleDesk("military"));
        Indicator(1120,90,7,K(Simulation.ReadyPlanes(p)),"可用飞机",$"飞机总数 {p.Aircraft:N0}   合格机组 {p.Crews:N0}",()=>ToggleDesk("fleet"));
        Casting(104,41,606,53);
        HitArea(Rect(105,41,604,53),"");
        for(int i=0;i<Offices.Length;i++)
        {
            var item=Offices[i];
            float x=108+i*59.8f;
            bool active=_panel==item.panel && (item.panel!="industry" || _tab==item.tab);
            void Go()
            {
                if(item.panel=="command"){if(_panel=="command")Panel("");else OpenStaff();return;}
                if(item.panel=="industry")ToggleDesk(item.panel,item.tab);else TogglePanel(item.panel);
            }
            string explain=item.panel switch
            {
                "nation"=>"国内局势、法令、内阁议题与政党",
                "research"=>"选择研究方向、查看前置技术和剩余天数",
                "diplomacy"=>"改善关系、签约、准备战争理由与宣战",
                "industry" when item.tab==1=>"进口资源、检查合同和航运",
                "industry"=>"分配军工产能与检查库存",
                "build"=>"选择地块、修建铁路与工厂",
                "military"=>"部队、训练、作战姿态和自动防守",
                "fleet"=>"分配空军与舰队任务，查看作战记录",
                "command"=>"任命将领、编组、升职和战场能力",
                _=>"检索、筛选、收藏与重读前线电讯"
            };
            bool hot=HitArea(Rect(x,44,59,47),item.title,Go,item.title+"   "+Binding(OfficeLetters[i],item.key)+"\n"+explain);
            Bevel(x,44,59,47,active?Bronze:hot?Worn:new("2d322f"),hot || active?Copper:Black,active);
            Badge(item.image,x+29.5f,57,25,hot || active);
            CenterText(x+1,67,57,item.title,15,hot || active?White:Bone,_bold);
            if(active)Box(x+3,88,53,2,Gold);
        }
        if(S.Exercise is {} m)Button(721,49,262,37,"假想演练 · "+m.Brief.Title,()=>CenterOn(m.Goal),"查看演练目标",active:true,size:15);
        else if(Player!=null)Advisories(p);
        ClockPanel();
    }
    private void ClockPanel()
    {
        Casting(1210,-2,393,76,Iron);
        HitArea(Rect(1210,0,390,74),"");
        bool stopped=_paused || _modal!="";
        Bevel(1217,6,239,30,Inset,Black,true);
        string label=$"{Game.Date.Year}年 {Game.Date.Month:00}月 {Game.Date.Day:00}日";
        CenterText(1218,7,171,label,17,White,_bold);
        float speed=Recording?_captureRate:Rates[_clockSpeed];
        Right(1450,10,stopped?"暂停":$"×{speed}",14,stopped?Red:Green,_bold,66);
        HitArea(Rect(1217,6,239,30),"日期",TogglePause,"空格暂停或继续，句号推进一天",()=>{_paused=true;Jump(1);});
        Button(1217,39,40,27,"",TogglePause,stopped?"继续推演   空格":"暂停   空格",stopped,stopped?"play":"pause");
        Button(1259,39,27,27,"",()=>Speed(_clockSpeed-1),"减速   −",glyph:"minus");
        for(int i=0;i<Rates.Length;i++)
        {
            int t=i;
            float x=1289+i*20;
            bool over=HitArea(Rect(x,39,20,27),"速度 "+(i+1),()=>Speed(t),$"速度 {i+1}   每秒约 {Rates[i]} 天");
            Bevel(x,39,19,27,over?Steel:Dark,i==_clockSpeed?Copper:Black);
            var tint=over?White:i<=_clockSpeed?(stopped?Brass:Green):Line;
            Tri(new(x+5,45),new(x+14,52),new(x+5,60),tint);
        }
        Button(1391,39,27,27,"",()=>Speed(_clockSpeed+1),"加速   +",glyph:"plus");
        Button(1420,39,36,27,"单日",()=>{_paused=true;Jump(1);},"暂停并推进一天   .",size:13);
        bool hot=HitArea(Rect(1460,4,61,65),"世界紧张度",()=>Modal("world"),"世界紧张度会改变军备、制裁与联盟政策\n查看各国实力、战争和战损");
        Dot(1490,31,26,Black);Ring(1490,31,25,hot?Gold:Copper,2.2f);
        Badge(2,1490,28,45,hot);
        Bevel(1467,46,47,20,S.Tension>50?Rust:Inset,Copper);
        CenterText(1468,47,45,$"{S.Tension:0}%",13,Gold,_mono);
        Button(1525,6,31,28,"",()=>Modal("help"),"玩法指南   "+Binding("F12","F1"),glyph:"news");
        Button(1559,6,31,28,"",()=>Modal("pause"),"系统菜单   Esc",glyph:"gear");
        Button(1525,38,31,28,"",()=>Modal("search"),"查找地名   F",glyph:"search");
        Button(1559,38,31,28,"",()=>Modal("console"),"指挥控制台   ` 或 /",glyph:"console");
    }

    private void Advisories(Country p)
    {
        float x=718;
        void Tag(int image,string title,string hint,Action click,bool urgent=false,int count=0)
        {
            float width=Math.Min(110,Measure(_zh,14,title)+46);
            if(x+width>1202)width=39;
            if(x+width>1207)return;
            bool hover=HitArea(Rect(x,48,width,36),title,click,title+"\n"+hint);
            var rim=urgent?new Color("b26853"):Copper;
            Bevel(x,48,width,36,hover?Worn:urgent?new("543931"):new("38372d"),rim);
            Badge(image,x+17,65,26,hover);
            if(width>45)CenterText(x+32,55,width-35,title,14,urgent?Red:Gold,_bold);
            if(count>=2)
            {
                Dot(x+8,79,9,Black);Dot(x+8,79,8,Rust);
                CenterText(x-1,70,19,count.ToString(),13,White,_mono);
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
        if(p.Fuel<Math.Max(100,p.Consumption*10))Tag(16,"燃料短缺","安排石油进口",()=>ToggleDesk("industry",1),true);
        int slots=p.ResearchSlots-p.Studies.Count;
        if(slots>0 && p.Technologies.Count<Simulation.Techs.Count)Tag(1,"空闲科研","研究席位尚未利用",()=>Panel("research"),count:slots);
        if(p.Building.Count==0)Tag(3,"工厂空闲","在本国领土安排建设",()=>Panel("build"));
    }
}
