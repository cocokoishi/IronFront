using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private static readonly string[] MenuTitles=["内阁","生产","建设","科研","陆军","外交","海空","电讯"];
    private static readonly string[] MenuIcons=["policy","factory","build","science","army","world","navy","news"];
    private static readonly string[] MenuKeys=["F2","F3","B","F4","F6","F7","","F8"];
    private static readonly string[] ModesIcon=["flag","globe","world","trade","factory","army","air","fuel","navy"];
    private ImageTexture? _mini;
    private int _miniChange=-1;
    private GameState? _miniOwner;
    private bool _reports=true;
    private int _armyPage;
    private void Stat(int x,int w,string icon,string value,string label,string hint,Color? color=null,Action? action=null)
    {
        bool over=HitArea(Rect(x,4,w,46),label,action,hint);
        if(over)Box(x+1,4,w-3,45,Op(Gold,.07f));
        Icon(icon,x+18,26,21,color??Brass);
        LabelAt(x+34,5,value,19,color??Paper,w-34,_mono);
        LabelAt(x+34,27,label,13,Muted,w-33);
        Box(x+w-1,10,1,31,Op(Line,.84f));
    }
    partial void Hud()
    {
        var p=Side;
        Box(0,0,1600,52,Ink);
        Box(0,50,1600,2,Op(Brass,.78f));
        HitArea(Rect(0,0,1600,52),"");
        Bevel(3,3,212,85,Gun,Brass);
        Box(5,86,208,2,Black);
        Flag(Player==null?"":p.Tag,17,20,74,47);
        LabelAt(103,13,Player==null?"观察员":p.Name,23,Paper,104,_bold);
        LabelAt(104,49,Player==null?Name(_pickedTag):p.Bloc==""?"未结盟":p.Bloc,15,Brass,100);
        HitArea(Rect(3,3,212,85),"国家",()=>TogglePanel("nation"),"查看国家与内阁   F2\n右键回到首都   Home",()=>CenterOn(p.Capital));
        Stat(222,94,"policy",p.Power.ToString("0"),"政治点","政治资源用于法律、国家任务与外交",action:()=>TogglePanel("nation"));
        Stat(316,100,"shield",$"{p.Stability:0}%","稳定度","工业效率、社会秩序和抵抗意志",p.Stability>=50?Green:Red,()=>TogglePanel("nation"));
        Stat(416,109,"flag",$"{p.Support:0}%","战争支持","高动员法案需要足够支持",p.Support>=50?Green:Gold,()=>TogglePanel("nation"));
        Stat(525,130,"person",K(p.Reserves),"后备人力",$"现役 {p.Fielded:N0} 人，{p.Divisions} 师\n训练中 {p.Recruits.Sum(t=>t.Count)} 师",null,()=>TogglePanel("military"));
        Stat(655,137,"factory",$"{p.Factories} / {p.Mills}","民用 / 军工",$"船坞 {p.Yards:0} · 可用民用产能 {Game.CivilCapacity(p):0.0}",null,()=>TogglePanel("industry"));
        Stat(792,109,"fuel",K(p.Fuel),"燃料",$"境内产量减消耗 {p.OilFlow:+0.0;-0.0;0} / 日\n另计贸易与援助",p.Fuel<Math.Max(200,p.Consumption*18)?Red:Paper,()=>{Panel("industry");_tab=1;});
        Stat(901,111,"trade",$"{p.Supply:P0}".Replace(" ",""),"补给率","陆军平均补给率 · 点击显示铁路",p.Supply>.7?Green:Red,()=>SetMode(3));
        Stat(1012,103,"army",$"{p.Experience:0}","陆军经验","战争与参谋训练可获得经验",null,()=>TogglePanel("military"));
        Stat(1115,119,"globe",$"{S.Tension:0}%","世界紧张度","紧张度会改变军备投入、制裁与联盟政策",S.Tension>50?Red:Gold,()=>Modal("world"));
        Bevel(218,54,1014,45,Op(Ink,.96f),Black);
        HitArea(Rect(218,52,1014,48),"");
        for(int j=0;j<Screens.Length;j++)
        {
            int i=j;
            Button(220+i*111,55,109,41,MenuTitles[i],()=>TogglePanel(Screens[i]),MenuTitles[i]+"   "+MenuKeys[i],_panel==Screens[i],MenuIcons[i],17);
        }
        Button(1110,55,57,41,"",()=>Modal("search"),"查找城市或政权   F",glyph:"search");
        Button(1169,55,59,41,"",()=>Modal("console"),"指挥控制台   ` 或 /",glyph:"console");
        Bevel(1234,0,366,101,Ink,Op(Brass,.9f));
        HitArea(Rect(1234,0,366,101),"");
        string day=$"{Game.Date.Year} 年 {Game.Date.Month:00} 月 {Game.Date.Day:00} 日";
        LabelAt(1253,7,day,23,White,250,_bold);
        Button(1512,6,35,35,"",()=>Modal("help"),"玩法指南   F1",glyph:"news");
        Button(1554,6,36,35,"",()=>Modal("pause"),"系统菜单   Esc",glyph:"gear");
        Button(1245,51,51,41,"",TogglePause,_paused?"继续推演   空格":"暂停   空格",_paused,_paused?"play":"pause");
        Button(1301,51,34,41,"",()=>Speed(_clockSpeed-1),"降速   −",glyph:"minus");
        for(int i=0;i<Rates.Length;i++)
        {
            int t=i;
            float x=1341+i*31;
            bool over=HitArea(Rect(x,51,29,41),"速度 "+(i+1),()=>Speed(t),$"速度 {i+1} · 每秒约 {Rates[i]} 天");
            Bevel(x,51,28,41,over?Steel:Dark,i==_clockSpeed?Brass:Steel);
            var tint=over?White:i<=_clockSpeed?(_paused?Brass:Green):Line;
            Tri(new(x+9,61),new(x+21,71),new(x+9,81),tint);
        }
        Button(1499,51,34,41,"",()=>Speed(_clockSpeed+1),"加速   +",glyph:"plus");
        Button(1538,51,52,41,"单日",()=>{_paused=true;Jump(1);},"暂停并推进一天   .",size:15);
        bool stopped=_paused||_modal!="";
        var status=stopped?"已暂停":(Recording?_captureRate:Rates[_clockSpeed])+" 天/秒";
        Bevel(1434,102,163,27,stopped?new Color("693930"):new Color("395447"),Black);
        CenterText(1438,104,155,status,15,Paper,_bold);
        HitArea(Rect(1434,102,163,27),status,TogglePause);
        if(Player!=null)Advisories(p);
        Reports();
        CommandStrip();
        MapTools();
        if(_order!="")
        {
            Bevel(554,729,488,42,Op(Ink,.97f),Gold);
            Icon("target",578,750,21,Gold);
            CenterText(600,737,428,"点击地图选择目标   ·   Esc 取消",17,Paper);
        }
    }
    private void Advisories(Country p)
    {
        float x=_panel==""?223:475;
        void Tag(string icon,string title,string hint,Action click,bool urgent=false)
        {
            float w=36+Measure(_zh,15,title)+13;
            var hover=HitArea(Rect(x,106,w,31),title,click,hint);
            var tint=urgent?Red:Gold;
            Bevel(x,106,w,31,hover?Steel:Op(Ink,.91f),urgent?Rust:Op(Brass,.66f));
            Icon(icon,x+16,121,16,tint);
            LabelAt(x+30,110,title,15,tint,w-32);
            x+=w+6;
        }
        if(p.Focus=="" && p.Policies.Count<Simulation.Focuses.Count)Tag("policy","制定国家任务","开始国家建设或国防计划",()=>{Panel("nation");_tab=1;});
        if(p.Studies.Count<p.ResearchSlots && p.Technologies.Count<Simulation.Techs.Count)
            Tag("science",$"{p.ResearchSlots-p.Studies.Count} 个空闲科研席","安排研究以免浪费时间",()=>Panel("research"));
        if(p.Building.Count==0)Tag("build","空闲建设能力","在本国地块安排建设",()=>Panel("build"));
        if(p.AtWar && !p.Decisions.Contains("delegate"))Tag("army","等待作战命令","陆军正自动防守 · 可手动指定目标或委托进攻",()=>Panel("military"),true);
        if(S.Choices.Any(q=>q.Tag==p.Tag))Tag("alert","内阁待议","处理有期限的内阁议题",()=>{_issue=S.Choices.First(q=>q.Tag==p.Tag).Id;Modal("decision");},true);
        if(p.Fuel<Math.Max(100,p.Consumption*10))Tag("fuel","燃料吃紧","安排石油进口",()=>{Panel("industry");_tab=1;},true);
    }
    private void Reports()
    {
        const int x=1280,w=302;
        if(!_reports)
        {
            Button(1512,144,69,41,"电讯",()=>_reports=true,"展开局势简报",glyph:"news",size:15);return;
        }
        var last=S.News.AsEnumerable().Reverse().Where(n=>n.Severity>=2 || Game.Relevant(n,Side.Tag))
            .OrderByDescending(n=>n.Day).Take(4).ToArray();
        int h=53+last.Length*62+38;
        Plate(x,144,w,h);HitArea(Rect(x,144,w,h),"");
        Icon("news",x+25,170,19,Brass);
        LabelAt(x+44,155,"局势简报",18,Paper,126,_bold);
        Cap(x+153,160,"INTEL",Muted,13);
        Button(x+w-42,153,31,29,"",()=>_reports=false,"收起简报",glyph:"minus");
        Rule(x+13,191,w-26);
        for(int i=0;i<last.Length;i++)
        {
            var news=last[i];
            int y=196+i*62;
            bool over=HitArea(Rect(x+8,y,w-16,58),news.Title,()=>OpenArticle(news.Id),news.Title+"\n右键定位",()=>{if(news.At>0)CenterOn(news.At);});
            if(over)Box(x+7,y,w-14,59,Op(White,.06f));
            if(news.Severity>=3)Box(x+11,y+7,3,43,Rust);
            LabelAt(x+22,y+4,news.Category,13,news.Severity>=3?Red:Brass,89,_bold);
            Right(x+w-18,y+5,Format(news.Day),13,Muted,_mono);
            LabelAt(x+22,y+27,news.Title,16,over?Gold:White,w-39,_zh);
            Rule(x+15,y+58,w-30);
        }
        Button(x+12,144+h-37,w-24,28,"查看全部电讯",()=>Panel("wire"),"打开新闻档案   F8",size:14);
        if(Game.Fighting.Any())
        {
            float y=155+h;
            var current=Game.Fighting.FirstOrDefault(f=>f.Involves(Side.Tag))??Game.Fighting.Last();
            Plate(x,y,w,88);HitArea(Rect(x,y,w,88),"战争总览",()=>Modal("world"),"点击查看全部战争、战损与战局");
            Icon("army",x+25,y+25,20,Red);
            LabelAt(x+44,y+13,Name(current.A)+"  —  "+Name(current.B),17,Paper,233,_bold);
            LabelAt(x+18,y+50,$"全球战事 {Game.Fighting.Count()}    ·    交战地区 {S.Battles.Count}",15,Muted,256);
            Icon("next",x+w-24,y+60,15,Brass);
        }
    }

    private void MiniLocator()
    {
        const int mx=1300,my=700,mw=268,mh=151;
        Right(1564,662,$"×{_map.Zoom:0.0}",16,Gold,_mono,62);
        var path=new Vector2[]{Vector2.Zero,new(1600,0),new(1600,900),new(0,900),Vector2.Zero};
        for(int i=0;i<path.Length;i++)
        {
            var p=_map.Unproject(path[i]);
            path[i]=new(mx+Math.Clamp(p.X/Width,0,1)*mw,my+Math.Clamp(p.Y/Height,0,1)*mh);
        }
        _pen.DrawPolyline(path,Black,3.5f,true);_pen.DrawPolyline(path,White,1.45f,true);
    }
    private void MapTools()
    {
        const int mx=1300,my=700,mw=268,mh=151;
        Plate(1284,645,300,225);HitArea(Rect(1284,645,300,225),"");
        Button(1298,656,38,34,"",()=>Dolly(WarTable.ScreenMid,1/1.21f),"缩小",glyph:"minus");
        Button(1342,656,38,34,"",()=>Dolly(WarTable.ScreenMid,1.21f),"放大",glyph:"plus");
        Button(1386,656,61,34,"3D",ToggleGround,"切换近景   G\n俯仰 Q / E · 环视 Z / C · Shift + 中键拖动\n回到首都并重设朝向   R",_map.Perspective,size:16);
        Button(1453,656,43,34,"",()=>_map.Focus(Side.Capital),"定位首都   Home",glyph:"target");
        if(_miniOwner!=S || _mini==null || _miniChange!=S.Revision)
        {
            _miniOwner=S;_miniChange=S.Revision;
            var data=new byte[mw*mh*3];
            var colors=new Color[Map.Length];
            colors[0]=new Color("102956");
            for(int i=1;i<colors.Length;i++)colors[i]=_map.Tint(Game.R(i).Control);
            for(int y=0;y<mh;y++)
            for(int x=0;x<mw;x++)
            {
                int i=_map.Id(x*Width/mw,y*Height/mh);
                var tint=colors[i];
                int at=(y*mw+x)*3;
                data[at]=(byte)tint.R8;data[at+1]=(byte)tint.G8;data[at+2]=(byte)tint.B8;
            }
            using var img=Image.CreateFromData(mw,mh,false,Image.Format.Rgb8,data);
            if(_mini==null)_mini=ImageTexture.CreateFromImage(img);else _mini.Update(img);
        }
        _pen.DrawTextureRect(_mini,Rect(mx,my,mw,mh),false);
        Frame(mx,my,mw,mh,Op(Brass,.84f));
        HitArea(Rect(mx,my,mw,mh),"小地图",()=>{
            _flight=null;_map.Center=new Vector2((_pointer.X-mx)*Width/mw,(_pointer.Y-my)*Height/mh);
            _map.Orient();
        },"点击跳转至世界任意地点");
        float left=555;
        if(_map.Mode>0 && !_toastShown)MapLegend();
        Bevel(left-5,840,714,49,Op(Ink,.96f),Black);
        for(int i=0;i<WarTable.Modes.Length;i++)
        {
            int mode=i;
            Button(left+78*i,845,75,38,WarTable.Modes[i],()=>SetMode(mode),WarTable.Modes[i]+"地图   Tab 切换",_map.Mode==mode,ModesIcon[i],15);
        }
    }
    private void MapLegend()
    {
        (string name,string color)[] key=_map.Mode switch
        {
            1=>[("林地","455a46"),("平原","898c59"),("干旱区","bc965e"),("山地","b5b3aa"),("积雪","ecead7")],
            2=>[("轴心","a6584e"),("同盟","5483ae"),("共产国际","903833"),("统一战线","cca95c"),("未结盟","8a8d7f")],
            3=>[("补给不足","a74437"),("约六成","d9b15e"),("补给充足","43957a"),("干线铁路","eee2c3")],
            4=>[("产能较低","465c61"),("工业集聚","d9a14a")],
            5=>Player==null?[("未参战","777e76"),("参战国保留国色","e3c58a")]:
                [("本国","618e75"),("交战","b75245"),("盟友","628aa1"),("其他","848a7d")],
            6=>[("空军基地 · 颜色越亮容量越高","66bcce")],
            8=>[("航路","91c3d5"),("封闭","ed8873"),("海战","d0a95c"),("点击海面查看舰队","9fbbaa")],
            7=>[("石油","514062"),("钢铁","629cc7"),("橡胶","1a8b58"),("油运线","e3c58a"),("运输中断","ed8873")],
            _=>[]
        };
        float width=key.Sum(k=>Measure(_zh,14,k.name)+44);
        float x=907-width*.5f;
        Bevel(x-6,800,width+12,34,Op(Ink,.91f),Steel);
        HitArea(Rect(x-6,800,width+12,34),"图例");
        foreach(var entry in key)
        {
            Box(x+10,810,14,14,new Color(entry.color));
            Frame(x+10,810,14,14,Muted);
            LabelAt(x+32,806,entry.name,14,Paper);
            x+=Measure(_zh,14,entry.name)+44;
        }
    }
    private void CommandStrip()
    {
        if(_panel!="")return;
        var c=Side;
        if(Player==null)
        {
            Plate(18,793,513,88);
            HitArea(Rect(18,793,513,88),"");
            Icon("eye",49,827,28,Gold);
            LabelAt(81,801,"全球观察",19,Paper,148,_bold);
            Small(80,837,$"当前关注 {c.Name} · 自动决策",Muted,250);
            Button(357,812,151,45,"接管 "+c.Tag,()=>Send("tag "+c.Tag),active:true);
            return;
        }
        Plate(16,782,515,101);
        HitArea(Rect(16,782,515,101),"");
        LabelAt(32,795,"野战部队",18,Paper,125,_bold);
        Cap(147,799,c.Tag+"    /    "+c.Divisions+" DIV",Brass,14);
        Button(400,791,36,28,"",_armyPage>0?()=>_armyPage--:null,"上一组",glyph:"prev");
        Button(441,791,36,28,"",(_armyPage+1)*6<c.Armies.Count?()=>_armyPage++:null,"下一组",glyph:"next");
        Button(485,791,32,28,"",()=>Panel("military"),"陆军总览",glyph:"army");
        _armyPage=Math.Clamp(_armyPage,0,Math.Max(0,(c.Armies.Count-1)/6));
        for(int i=0;i<6 && i+_armyPage*6<c.Armies.Count;i++)
        {
            var army=c.Armies[i+_armyPage*6];float x=31+81*i;
            bool hot=HitArea(Rect(x,825,76,45),army.Name,()=>SelectArmy(army.Id,true),
                $"{army.Name}  ·  {AtName(army.At)}\n{army.Divisions} 师    补给 {army.Supply:P0}    兵力 {army.Strength:P0}");
            Bevel(x,825,76,45,hot?Steel:Gun,hot?Brass:Line);
            Icon(army.Type=="armor"?"tank":"army",x+20,845,19,Paper);
            Right(x+65,832,army.Divisions.ToString(),19,White,_mono,35);
            Meter(x+5,859,66,6,army.Org,army.Supply>.5?Green:Red);
        }
    }
}

