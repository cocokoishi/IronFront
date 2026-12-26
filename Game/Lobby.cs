using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private static readonly string[] KeyPowers=["GER","SOV","ENG","FRA","USA","ITA","JAP","CHI"];
    private static readonly string[] EraText=["军备竞赛","欧洲危机","东线前夜","全球战争"];
    private static readonly Dictionary<string,string> Briefs=new()
    {
        ["GER"]="军工基础强，石油与橡胶依赖进口。纵深进攻前，先算清铁路改造和维持车队所需的工时。",
        ["SOV"]="人口和国土纵深是防御的基础。保持西部主干线畅通，把新生产线分散到内陆铁路枢纽。",
        ["ENG"]="海军可以保护进口航线。把舰队、空军和远征军分配到各个战区，同时留出本土防卫力量。",
        ["FRA"]="东部筑垒线强大，北翼却缺少掩护。派机动部队守住低地通道，别把所有后备力量留在国境东段。",
        ["CHI"]="沿海港口和华北铁路面临压力。在争取外援的同时扩建内陆军工厂，给持久防御留下空间。",
        ["USA"]="庞大的民用工业尚未转入战时生产。决定何时扩大军备，权衡援外、远洋运输和国内民意。",
        ["ITA"]="东非战事尚未结束。维护跨海补给并保有燃料储备，再评估地中海的风险。",
        ["JAP"]="岛屿工业依赖海运进口。每一次向内陆延伸战线，都会增加油料消耗和船队护航压力。",
        ["POL"]="两面受压的交通枢纽。集中保护工业区与首都，争取外部保障，并留出通往东部的后撤路线。"
    };
    private void DrawTitle()
    {
        _pen.DrawTextureRect(_cover,Full,false);
        _pen.DrawTextureRect(_wash,Rect(0,0,1070,900),false,Op(White,.77f));
        _pen.DrawTextureRect(_edge,Rect(0,0,1600,180),false,Op(White,.67f));
        _pen.DrawTextureRect(_bottom,Rect(0,609,1600,291),false,Op(White,.84f));
        if(_screen==Screen.Preparing)
        {
            Box(0,0,1600,900,Op(Black,.38f));
            LabelAt(119,339,"推演世界局势",36,Paper,620,_bold);
            Cap(120,305,"WORLD SIMULATION   /   1936",Brass);
            LabelAt(120,405,Simulation.AtHour(_progress),35,Gold,570,_display);
            Meter(120,471,527,5,(double)_progress/Math.Max(1,_goal),Brass);
            Small(120,500,"正在依据各国的决策和资源结算开局，战线可能与史实不同。",Paper,575);
            return;
        }
        _pen.DrawTextureRect(_insignia,Rect(94,66,53,53),false);
        Cap(163,69,"STRATEGIC COMMAND",Gold,15);
        Small(163,92,"世 界 战 略 推 演",Paper);
        Rule(94,138,532);
        LabelAt(1352,74,"IF   /   1936 — 1948",15,Paper,215,_mono,HorizontalAlignment.Left,3);
        Box(1352,103,172,2,Op(Gold,.76f));
        LabelAt(89,175,"IRONFRONT",142,Op(Black,.64f),810,_display);
        LabelAt(86,170,"IRONFRONT",142,Paper,810,_display);
        Box(96,349,51,2,Brass);
        LabelAt(166,326,"铁   锋",27,Gold,145,_bold);
        LabelAt(284,332,"一 九 三 六",20,Op(Paper,.88f),240);
        bool cont=_slot!="";
        MenuEntry(371,"新建战局","NEW CAMPAIGN","flag",Setup,true);
        MenuEntry(432,"立即参战","WAR OPENINGS","army",()=>Modal("openings"));
        MenuEntry(493,"继续推演",cont?_slot.ToUpperInvariant():"CONTINUE","play",cont?()=>LoadSlot(_slot):null);
        MenuEntry(554,"载入存档","LOAD GAME","news",cont?()=>Modal("load"):null);
        MenuEntry(615,"观察世界","OBSERVER","eye",()=>{_desk=new Desk(new Simulation(_seed));StartGame("");});
        MenuEntry(676,"战术演练","FIELD SCHOOL","target",()=>Modal("school"));
        Button(96,752,136,44,"玩法指南",()=>Modal("help"),"快捷键 F1",glyph:"search",size:16);
        Button(242,752,136,44,"设置",()=>Modal("options"),glyph:"gear",size:16);
        Button(388,752,116,44,"退出",()=>Modal("exit"),size:16);
        var version=ProjectSettings.GetSetting("application/config/version").AsString();
        Cap(98,830,$"IRONFRONT    /    v{version}    •    GPL-3.0",Op(Paper,.78f),14);
        if(_resume)Button(1175,806,310,52,"返回当前战局    "+Game.Today,()=>{_screen=Screen.Campaign;RequestRedraw();},active:true);
    }
    private void MenuEntry(float y,string label,string caption,string icon,Action? onClick,bool primary=false)
    {
        const float x=96,w=408,h=56;
        bool over=HitArea(Rect(x,y,w,h),label,onClick);
        Color bg=primary?new Color("a78a57"):new Color("19262b");
        bool live=onClick!=null;
        Box(x+3,y+4,w,h,Op(Black,.37f));
        Bevel(x,y,w,h,live?(over?bg.Lightened(.11f):Op(bg,.92f)):Op(Dark,.62f),primary?Gold:over && live?Brass:Op(Line,.78f));
        if(primary || over && live)Box(x,y,4,h,Gold);
        Color ink=primary?new Color("1a211f"):live?Paper:Dim;
        Icon(icon,x+32,y+28,25,ink);
        Box(x+57,y+11,1,34,Op(ink,.22f));
        LabelAt(x+80,y+11,label,22,ink,140,_bold);
        Right(x+w-42,y+19,caption,13,Op(ink,.84f),_mono,153);
        if(live)Icon("next",x+w-19,y+28,13,ink);
    }

    private void DrawSetup()
    {
        HitArea(Rect(0,0,1600,78),"");
        Bevel(0,0,1600,76,Ink);
        Box(0,73,1600,2,Brass);
        _pen.DrawTextureRect(_insignia,Rect(23,12,50,50),false);
        LabelAt(88,10,"选择政权",29,Paper,205,_bold);
        Cap(253,28,"CAMPAIGN",Dim,14);
        for(int i=0;i<Eras.Length;i++)
        {
            int n=i;
            Button(390+i*235,14,224,46,Eras[i][..4]+"   "+EraText[i],()=>_era=n,
                "从 1936 年推演至 "+Eras[i],_era==i,size:18);
        }
        Button(1457,17,120,41,"返回",Back,"Esc",glyph:"prev");
        Plate(19,93,354,774);HitArea(Rect(19,93,354,774),"");
        Section(39,115,313,"主要政权","01 / 02");
        for(int i=0;i<KeyPowers.Length;i++)
        {
            var tag=KeyPowers[i];
            var c=Game.C(tag);
            float x=38+i%2*161,y=158+i/2*58;
            bool chosen=tag==_pickedTag, hover=HitArea(Rect(x,y,151,50),c.Name,()=>Pick(tag),Briefs[tag]);
            Bevel(x,y,151,50,chosen?Olive:hover?Steel:Gun,chosen?Gold:Line);
            Flag(tag,x+11,y+11,45,28);
            LabelAt(x+68,y+10,c.Name,19,chosen?Gold:White,78,_bold);
        }
        Section(39,411,313,"更多政权");
        Button(209,401,143,40,"全部政权",()=>Modal("countries"),"按地区、名称、首都或代号查找    F",glyph:"search",size:16);
        var countries=Game.Active.Where(c=>!c.Def.GreatPower).ToArray();
        _countryPage=Math.Clamp(_countryPage,0,(countries.Length-1)/12);
        for(int i=0;i<12 && i+12*_countryPage<countries.Length;i++)
        {
            var c=countries[_countryPage*12+i];
            float x=38+i%2*161,y=451+i/2*51;
            bool isPick=c.Tag==_pickedTag;
            bool hover=HitArea(Rect(x,y,151,45),c.Name,()=>Pick(c.Tag),c.Name+"  /  "+c.Tag);
            Bevel(x,y,151,45,isPick?Olive:hover?Steel:Ink,isPick?Gold:Steel);
            Flag(c.Tag,x+9,y+12,33,21);
            LabelAt(x+51,y+10,c.Name,16,isPick?Gold:White,94);
        }
        Pager(39,778,313,_countryPage,countries.Length,12,v=>_countryPage=v);
        Small(39,827,"也可以直接点击地图上的领土。",Muted,310);
        var nation=Game.C(_pickedTag);
        const int ox=1187;
        Plate(ox,107,389,552);HitArea(Rect(ox,107,389,552),"");
        Flag(_pickedTag,ox+23,135,83,54);
        LabelAt(ox+124,124,nation.Name,28,Paper,234,_bold);
        Cap(ox+127,169,nation.Tag+"    /    "+(nation.Def.GreatPower?"MAJOR":"NATION"),Brass,14);
        Rule(ox+21,209,346);
        var rows=new(string,string)[]{ ("首都",nation.Def.Capital),("政体",nation.Government),
            ("阵营",nation.Bloc==""?"未结盟":nation.Bloc),("军事学说",nation.Doctrine),
            ("人口",K(nation.Population)),("民用 / 军工 / 船坞",$"{nation.Factories}  /  {nation.Mills}  /  {nation.Yards}"),
            ("陆军 / 空军 / 海军",$"{nation.Divisions} 师  /  {nation.Aircraft} 架  /  {nation.Ships} 艘") };
        for(int i=0;i<rows.Length;i++)
        {
            float py=227+i*35;
            Small(ox+24,py,rows[i].Item1);
            Right(ox+361,py-2,rows[i].Item2,17,White,_bold,211);
        }
        Section(ox+24,492,340,"开局研判","1936");
        Para(ox+24,532,342,Briefs.GetValueOrDefault(nation.Tag,"优先保障民用生产和边境安全。利用外贸弥补原料短缺，权衡独立外交、共同防御与地区危机。"),17,Paper,4,7);
        Cap(ox+24,622,"SEED   /   "+_seed,Muted);
        Plate(ox,680,389,187);HitArea(Rect(ox,680,389,187),"");
        Small(ox+21,698,_era==0?"从 1936 年 1 月 1 日开始":"由开局自动推演至 "+Eras[_era],Paper,352);
        Button(ox+20,736,347,59,"开始战役",()=>Prepare(_pickedTag,Eras[_era]),"确认政权并进入暂停的世界地图   Enter",true,"play",21);
        Button(ox+20,805,225,40,"以观察员进入",()=>Prepare("",Eras[_era]),glyph:"eye");
        Button(ox+254,805,113,40,"换种子",()=>_seed=Random.Shared.Next(1,999999),"依据不同种子重新开始推演",size:16);
        if(_era>0)
        {
            Bevel(395,812,760,49,Op(Ink,.96f),Brass);
            CenterText(405,823,740,"面板为 1936 年初值。推演后，若所选政权已战败，将以观察员进入。",16,Paper);
        }
    }

    private void Pager(float x,float y,float w,int current,int total,int perPage,Action<int> set)
    {
        int count=Math.Max(1,(total+perPage-1)/perPage);
        Button(x,y,47,33,"",current>0?()=>set(current-1):null,"上一页",glyph:"prev");
        CenterText(x+49,y+6,w-98,$"{current+1:00}   /   {count:00}",15,Paper,_mono);
        Button(x+w-47,y,47,33,"",current+1<count?()=>set(current+1):null,"下一页",glyph:"next");
    }
}

