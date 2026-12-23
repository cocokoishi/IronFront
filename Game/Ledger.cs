using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private static readonly (string title,string[] paragraphs)[] Handbook=[
        ("先做三件事",[
            "开局暂停。先选一项国家任务，再把科研席位排满，最后在本土开工。顶栏下方的金色提醒可以直达相应面板。",
            "点左上国旗查看内阁。政治点用于修改征兵法、动员经济和展开外交。民用工厂负责建设与进口，军工厂按比例生产。",
            "空格开始或暂停，数字 1 至 5 改变速度，句号单步一天。按 U 看战区态势，左右箭头切换战争。手动进攻首日默认暂停，可在设置关闭。",
            "战争的胜负取决于本土关键地区、抵抗意志和军队存续。点击右侧战事横幅查看全局。主战结束后仍可继续。"]),
        ("地图与视角",[
            "左键选择或框选，Shift 加选，Ctrl 单选。中键或 Alt + 左键拖动地图，WASD 平移，滚轮缩放。",
            "按 G 进入近景。Q / E 俯仰，Z / C 环视，也可按住 Shift 拖动中键。R 恢复视角，Home 回到首都。F 搜索。",
            "Tab 轮换图层。政区斜纹表示占领地。补给视图由红到绿表示到位率，白色虚线表示铁路干线。悬停显示天气和设施。",
            "星标是首都，圆点是城市，锚是港口。点成组军牌放大。Y 切换军牌显示，L 切换中英文国名，F10 隐藏或恢复面板和部队。"]),
        ("从部署到进攻",[
            "点下方头像选中下辖部队，右键查看将领。Shift 加选或拖框，Ctrl + 数字记组，Alt + 数字调回。右键友方地块移动，敌方地块进攻。",
            "按 X 拖出防线，部队沿线分散集结。指定进攻计划并执行后发起攻势。J 查看军官，能调整编组、晋升和下达强行军等限时指令。",
            "默认自动防御。开启委托进攻后，未接到手动指令的部队由参谋部作战。H 保持阵地。外交面板能准备战争理由与宣战。",
            "海军陆战需从港口出发。舰队、运输船、海空优势和燃料决定能否建立桥头堡。空袭会造成工业损坏。"]),
        ("后勤与作战",[
            "点击顶部补给检查超载，点部队的补给条追踪沿线仓库和港口。占领地铁路需要维修和改轨。随军储备耗尽后，断供将明显削弱部队。",
            "按 K 查看战况。点战术命令可安排炮击、包抄等行动，消耗指挥点和携行物资，次日执行。侧翼警戒可以反制包抄。",
            "军工产出依赖钢铁和橡胶。调整生产线比例会付出效率损失。征兵按编制占用兵员、步兵装备和车辆，取消训练可以退还。",
            "陆军损失包括阵亡、伤病、失踪和被俘。战区人口迁移是估算值。游戏数字只描述本次模拟。"]),
        ("观察与存档",[
            "按反引号或 / 打开控制台。observe 移交指挥权，tag CHI 接管中国，why GER 查看德国目标，help 列出所有指令。",
            "annex TAG 等沙盒命令会立即改变战局。建议先按 F5 快存。F9 读取快速存档。系统菜单提供独立存档位，默认每 90 天自动保存。",
            "F2 内阁   F3 生产   F4 科研   F6 陆军   F7 外交   F8 电讯。N 打开近期报纸。Esc 依次取消指令、关闭面板和打开菜单。",
            "命令行用 ./ironfront --json。战斗按日结算，参谋部每四天检视攻势。存档保留随机流、战术和在途命令。"])
    ];
    private void Guide()
    {
        Window(309,111,982,678,"指挥员手册","FIELD MANUAL");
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
                int at=S.BattleReports.LastOrDefault(e=>e.War==w.Id)?.To??Game.C(w.B).Capital;
                if(at>0){CenterOn(at);Select(at);}
            },w.Active?"打开战区态势   U":"定位最近交战地块");
            Bevel(258,y,1084,70,over?Steel:Ink,Steel);
            Flag(w.A,274,y+18,53,33);Flag(w.B,335,y+18,53,33);
            LabelAt(407,y+7,Name(w.A)+"  —  "+Name(w.B),18,White,318,_bold);
            Small(407,y+38,w.Reason,Muted,364);
            LabelAt(779,y+10,Format(w.Start)+"  —  "+(w.Active?"至今":Format(w.End)),15,Gold,260);
            Small(779,y+38,$"损失   {K(w.LossA)} / {K(w.LossB)}",Muted,272);
            Right(1317,y+9,w.Active?$"战斗 {S.Battles.Count(b=>b.War==w.Id)} 处":w.Winner!=""?Name(w.Winner)+"占优":"协定停火",17,Paper,_bold,228);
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

