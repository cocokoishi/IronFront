using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private void Guide()
    {
        (string title,string[] paragraphs)[] Handbook=[
            ("开局三步",[
                "开局先暂停。点国旗查看「局势」，挑一项需要处理的事。右侧会列出代价与影响，你也可以直接打开相关部门。",
                "点击空闲科研提示，选一门课题。点击施工提示，在本土选择建设项目。民用工厂负责建设和进口，军工厂负责装备和弹药。",
                "左键选中一支部队，右键友方地块移动。空格开始或暂停，句号推进一天，Shift + 句号推进一小时。可在设置中开启接敌暂停。",
                "首都、工业、兵力和抵抗意志共同影响战局。点右侧的战争横幅或按 "+Binding("Alt + U","U")+" 查看战区态势。"]),
            ("地图与视角",[
                "方向键平移，滚轮缩放，也可以按住中键或 Alt + 左键拖动。F 搜地名，Home 回首都，G 拉近。F11 隐藏界面看部队，右键返回。",
                Binding("按住 Alt，用 Q / E 俯仰，Z / C 环视，R 复位。","Q / E 俯仰，Z / C 环视，R 复位。")+"按住 Shift 拖动中键可同时调整方向和高度。",
                "Tab 轮换地图。政区斜纹表示占领地。补给图从红到绿表示物资到位率，白色虚线表示铁路干线。悬停查看设施和天气。",
                "星标是首都，圆点是城市，锚是港口。"+Binding("M 切换军牌，Alt + L 切换中英文国名，Ctrl + F9 切换纯地图。","Y 切换军牌，L 切换国名，F10 切换纯地图。")]),
            ("从部署到进攻",[
                "左键点军牌或将领头像，Shift 加选或拖框，Ctrl + 数字记组，"+Binding("数字键调回，再按一次居中。","Alt + 数字调回。")+"右键敌方地块进攻，Ctrl + 右键支援。",
                Binding("Z 前线，X 进攻，Shift + X 突破，C 防线，V 守备。按住右键拖线。","X 布置防线，P 标绘进攻，I 突破。")+"Enter 执行或暂停，Shift + Enter 黎明出击。",
                "Ctrl + A 选择陆军，S 选一半或抽调一师。H 停止，Ctrl + Enter 归队。Shift + 右键追加路线，Backspace 撤回末段计划。",
                "J 管理将领。陆军部门可委托参谋部进攻。"+Binding("F6 查看战线和进攻时刻。","用战线地图查看进攻时刻。")+"登陆需从港口出发。"]),
            ("后勤与作战",[
                "点击顶部补给检查超载，点部队的补给条追踪沿线仓库和港口。占领地铁路需要维修和改轨，断供后依靠随军储备。",
                "战斗圆标中心为本方火力占比，外圈为攻方推进。按 K 查看战况，协攻部队可接替主攻。守军撤离前先核对退路。",
                "军工消耗钢铁和橡胶，燃料厂需要煤。转产时熟练度会下降。征兵需要人力和装备。弹药不足时，查看工厂分配和各军携行量。",
                "陆军损失包括阵亡、伤病、失踪和被俘。战区人口迁移是估算值。游戏数字只描述本次模拟。"]),
            ("操作与存档",[
                Binding("Q 内阁，W 科研，E 外交，R 贸易，T 建设，Y 生产，U 招募，I 后勤，O 陆军，P 舰队，L 空军，F9 电讯。","F2 内阁，F3 生产，F4 科研，F6 陆军，F7 外交，F8 电讯。")+"Esc 返回上一级。",
                "按反引号或 / 打开控制台。observe 移交指挥权，tag CHI 接管中国，cabinet 查看当前局势，help 列出指令。",
                "annex TAG 等沙盒命令会立即改变版图。"+Binding("Ctrl + F5 快存，Ctrl + L 快读。","F5 快存，F9 快读。")+"系统菜单提供独立存档位，默认每 90 天自动保存。",
                "命令行使用 ./ironfront --json。存档保留随机流、战斗进程和在途命令。按 Esc 进入设置可以切换键位。"])
        ];
        Window(309,111,982,678,"指挥员手册",Binding("经典键位","旧版键位"));
        _modalPage=Math.Clamp(_modalPage,0,Handbook.Length-1);
        for(int i=0;i<Handbook.Length;i++)
        {
            int n=i;
            Button(341,210+i*62,225,48,$"0{i+1}    {Handbook[i].title}",()=>_modalPage=n,active:_modalPage==i);
        }
        _pen.DrawTextureRectRegion(_press,Rect(343,546,220,140),Rect(516,262,500,240),Tan);
        Box(594,208,1,521,Line);
        var page=Handbook[_modalPage];
        LabelAt(633,211,page.title,25,Gold,565,_bold);
        float y=282;
        foreach(string s in page.paragraphs)
        {
            Diamond(636,y+14,4,Brass);
            y=Para(652,y,576,s,17,White,4,9)+22;
        }
        Pager(635,699,590,_modalPage,Handbook.Length,1,v=>_modalPage=v);
    }

    private void WorldView()
    {
        Window(219,65,1162,769,"世界局势","SITUATION REPORT");
        string[] tabs=["当前战争","国家排名","历史战绩","工业曲线"];
        for(int i=0;i<tabs.Length;i++)
        {
            int n=i;Button(256+i*274,155,261,42,tabs[i],()=>{_yearIndex=n;_modalPage=0;},active:_yearIndex==i);
        }
        LabelAt(258,214,"世界紧张度",16,Muted);
        Meter(365,222,225,11,S.Tension/100,S.Tension>60?Red:Brass);
        LabelAt(608,214,S.Tension.ToString("0.0")+"%",16,Paper,100,_mono);
        Right(1342,213,$"军事损失 {S.Countries.Values.Sum(c=>c.Losses):N0} 人     流离失所 {S.Displaced:N0} 人次",16,Paper,_zh,640);
        Rule(256,249,1089);
        if(_yearIndex==3){HistoryGraph();return;}
        if(_yearIndex==1)
        {
            var ranked=Game.Active.OrderByDescending(Game.Potential).ToList();
            _modalPage=Math.Clamp(_modalPage,0,(ranked.Count-1)/9);
            string[] titles=["政权","阵营","师数","工厂","飞机","舰艇","损失","战争支持"];
            int[] columns=[276,503,701,811,919,1027,1134,1232];
            for(int i=0;i<titles.Length;i++)Small(columns[i],263,titles[i],Brass);
            for(int i=0;i<9 && _modalPage*9+i<ranked.Count;i++)
            {
                var c=ranked[_modalPage*9+i];int y=301+i*47;
                bool over=HitArea(Rect(258,y,1080,42),c.Name,()=>{Close();_foreign=c.Tag;_area=c.Capital;CenterOn(c.Capital);Panel("diplomacy");});
                Box(258,y,1080,42,over?Steel:i%2==0?Gun:Ink);
                Flag(c.Tag,271,y+7,44,28);LabelAt(327,y+8,c.Name,16,Paper,162,_bold);
                string[] vals=[c.Bloc==""?"未结盟":c.Bloc,c.Divisions.ToString(),K(c.Factories+c.Mills),K(c.Aircraft),K(c.Ships),K(c.Losses),c.Support.ToString("0")+"%"];
                for(int k=0;k<vals.Length;k++)LabelAt(columns[k+1],y+9,vals[k],16,White,k==0?189:97,k==0?_zh:_mono);
            }
            Pager(257,751,1082,_modalPage,ranked.Count,9,v=>_modalPage=v);return;
        }
        var wars=(_yearIndex==0?Game.Fighting:S.Wars.Where(w=>!w.Active)).Reverse().ToArray();
        if(wars.Length==0)CenterText(250,414,1080,_yearIndex==0?"各方暂时处于和平状态":"还没有结束的战争",24,Muted);
        _modalPage=Math.Clamp(_modalPage,0,Math.Max(0,(wars.Length-1)/6));
        for(int i=0;i<6 && _modalPage*6+i<wars.Length;i++)
        {
            var w=wars[_modalPage*6+i];
            int y=267+78*i;
            bool over=HitArea(Rect(258,y,1084,70),w.Reason,()=>
            {
                if(w.Active){OpenWarBriefing(w);return;}
                Close();
                int at=S.BattleReports.LastOrDefault(e=>e.War==w.Id && CanSee(e))?.To??Game.C(w.B).Capital;
                if(at>0){CenterOn(at);Select(at);}
            },w.Active?"打开战区态势   U":"定位最近交战地块");
            Bevel(258,y,1084,70,over?Steel:Ink,Steel);
            Flag(w.A,274,y+18,53,33);Flag(w.B,335,y+18,53,33);
            LabelAt(407,y+7,Name(w.A)+"  —  "+Name(w.B),18,White,318,_bold);
            Small(407,y+38,w.Reason,Muted,364);
            LabelAt(779,y+10,Format(w.Start)+"  —  "+(w.Active?"至今":Format(w.End)),15,Gold,260);
            Small(779,y+38,$"损失   {K(w.LossA)} / {K(w.LossB)}",Muted,272);
            Right(1317,y+9,w.Active?$"已知战斗 {S.Battles.Count(b=>b.War==w.Id && CanSee(b))} 处":w.Winner!=""?Name(w.Winner)+"占优":"协定停火",17,Paper,_bold,228);
            if(w.Active)Meter(1099,y+43,216,10,w.EffortA/Math.Max(1,w.EffortA+w.EffortB),Brass);
        }
        Pager(257,751,1082,_modalPage,wars.Length,6,v=>_modalPage=v);
    }
    private void HistoryGraph()
    {
        float x=313,y=321,w=831,h=352;
        double max=Math.Max(100,S.History.SelectMany(m=>m.Powers.Values).Max(s=>s.Industry)*1.1);
        Cap(282,271,"INDUSTRIAL CAPACITY",Gold,15);
        for(int i=0;i<=5;i++)
        {
            float yy=y+i*h/5;
            Right(x-13,yy-11,(max*(5-i)/5).ToString("0"),14,Muted,_mono,74);Rule(x,yy,w);
        }
        int key=0;
        foreach(string tag in KeyPowers)
        {
            Color tint=_map.Tint(tag).Lightened(.28f);
            Box(1175,y+key*40+6,24,10,tint);
            Small(1211,y+key*40,Name(tag),White);
            key++;
            Vector2? last=null;
            for(int i=0;i<S.History.Count;i++)
            {
                if(!S.History[i].Powers.TryGetValue(tag,out var sample)){last=null;continue;}
                Vector2 p=new(x+w*i/Math.Max(1,S.History.Count-1),y+h-h*(float)(sample.Industry/max));
                if(last is Vector2 from)_pen.DrawLine(from,p,tint,2.6f,true);
                last=p;
            }
            if(last.HasValue)Dot(last.Value.X,last.Value.Y,4,tint);
        }
        Cap(x,689,Format(S.History[0].Day));Right(x+w,689,Format(S.History.Last().Day),14,Brass,_mono);
        Small(312,751,"曲线记录各主要政权每月实际掌握的军工厂、民用工厂与船坞总数。",Paper,913);
    }
    private void SummaryView()
    {
        bool lost=Player is {Defeated:true};
        Window(393,151,814,591,lost?"政府停止抵抗":S.Ending,"AFTER ACTION");
        CenterText(429,239,742,DateCn(S.Day),28,Gold,_display);
        CenterText(429,296,742,lost?Side.Name+"失去独立指挥权，可以观察余下战局。":"主要战争结束，仍可继续这场推演。",20,Paper,_bold);
        string[] titles=["经历天数","军事人员损失","流离失所人次","已结束的战争"];
        string[] values=[S.Day.ToString("N0"),S.Countries.Values.Sum(c=>c.Losses).ToString("N0"),S.Displaced.ToString("N0"),S.Wars.Count(w=>!w.Active).ToString()];
        for(int i=0;i<4;i++)
        {
            int y=359+i*51;
            Small(479,y,titles[i],Muted);Right(1119,y-5,values[i],22,Paper,_mono);
            Rule(477,y+34,645);
        }
        Button(451,611,212,53,lost?"进入观察":"继续推演",()=>{Close();if(lost)Send("observe");},active:true);
        Button(690,611,215,53,"查看战绩",()=>SubWindow("world"));
        Button(929,611,216,53,"返回主菜单",Title);
    }
}

