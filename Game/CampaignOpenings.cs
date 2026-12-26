using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private int _openingChoice=1;
    private bool _defendingStart,_manualStart,_briefExpanded;
    private bool EntryVisible=>Player!=null && S.Entry?.Tag==S.Player;

    private void ChooseOpening()
    {
        var book=Simulation.Openings;
        Window(113,58,1374,782,"立即参战","CAMPAIGNS    /    1936 — 1948");
        LabelAt(147,139,"接手一场已经开战的世界推演。战线、兵力和日期来自观察存档，你可以改变接下来的走向。",18,Paper,1261);
        var active=book[_openingChoice];
        for(int i=0;i<book.Count;i++)
        {
            int pick=i;
            var item=book[i];
            float y=187+i*131;
            bool selected=_openingChoice==i;
            bool hover=HitArea(Rect(145,y,455,122),item.Title,()=>{_openingChoice=pick;},
                $"推演开局   {item.Date}\n{Name(item.Attacker)}与{Name(item.Defender)}已交战");
            Bevel(145,y,455,122,selected?Bronze:hover?Worn:Gun,selected?Gold:Line);
            Picture(item.Photo,Rect(152,y+7,159,108),selected?Paper:new Color("adaca4"));
            Box(145,y+1,5,120,selected?Gold:Line);
            LabelAt(330,y+11,item.Title,22,selected?Gold:White,237,_bold);
            LabelAt(330,y+47,item.Date,16,Muted,185,_mono);
            Flag(item.Attacker,330,y+78,36,23);Flag(item.Defender,374,y+78,36,23);
            LabelAt(428,y+77,$"{Name(item.Attacker)} · {Name(item.Defender)}",15,Bone,150);
            Icon("next",577,y+38,17,selected?Gold:Muted);
        }

        Casting(620,187,833,513,Iron,true);
        Picture(active.Photo,Rect(630,197,813,166),new Color("eee2c9"));
        _pen.DrawTextureRect(_bottom,Rect(630,227,813,136),false);
        LabelAt(654,298,active.Title,34,White,437,_bold,outline:3);
        Right(1419,317,"推演日期  "+active.Date,17,Paper,_bold,390);
        for(int i=0;i<2;i++)
        {
            bool defense=i==1;
            string tag=defense?active.Defender:active.Attacker;
            float x=641+402*i;
            int forces=defense?active.DefendingDivisions:active.AttackingDivisions;
            bool picked=_defendingStart==defense;
            bool hot=HitArea(Rect(x,381,390,100),"接管 "+Name(tag),()=>_defendingStart=defense,
                "选择"+Name(tag)+"。兵力包括本国各战区的全部陆军。");
            Bevel(x,381,390,100,picked?Olive:hot?Worn:Inset,picked?Gold:Line);
            Flag(tag,x+20,399,93,60);
            LabelAt(x+134,391,Name(tag),24,picked?Gold:Paper,157,_bold);
            LabelAt(x+135,433,defense?"防守方":"进攻方",16,Bone,105);
            Right(x+371,436,"全国 "+forces+" 师",16,Paper,_bold,151);
            if(picked)Icon("flag",x+351,409,22,Gold);
        }
        string selectedTag=_defendingStart?active.Defender:active.Attacker;
        Section(645,507,781,"战区要地",string.Join("    ·    ",active.Cities));
        Para(647,544,777,active.Brief(selectedTag),19,White,2,6);
        Button(647,622,224,49,_manualStart?"自主部署":"采用参谋部署",()=>_manualStart=!_manualStart,
            "自主部署保留存档中的原始军令。参谋部署为附近可调动的部队预画战线。",!_manualStart,"army",17);
        Para(889,622,530,_manualStart?"接手原始军令，自行选择部队和绘制战线。":
            _defendingStart?"预置防线并留出预备队，开局暂停，按空格恢复。":
            "部队按实有驻地集结。开局暂停，按 Enter 发起攻势。",16,Bone,2,4);
        Button(145,733,146,59,"返回",Back,glyph:"prev");
        LabelAt(318,738,"完整世界   ·   可存档和切换国家   ·   无额外胜负时限",17,Paper,676);
        Small(318,768,_resume?"开始将替换内存中的当前战局。":"每次从同一局面出发，可以比较不同部署的结果。",Muted,734);
        Button(1090,731,363,65,"以"+Name(selectedTag)+"参战",()=>LaunchOpening(active.Key,selectedTag,!_manualStart),
            "以暂停状态接管全国军政",true,"play",22);
    }

    private void LaunchOpening(string key,string? tag,bool staff)
    {
        InterruptPlayback();
        _desk=new Desk(Simulation.StartOpening(key,tag,staff),_desk.DirectoryPath);
        StartGame(S.Player,true);
    }

    private void OrientOpening(CampaignEntry entry)
    {
        _briefExpanded=true;_reports=false;
        _clockSpeed=1;
        var op=Game.OpeningStatus()!;
        if(!_atlasOnly)
        {
            if(op.Units.Length>0){SelectForces(op.Units);_tab=op.Orders.Length==1?1:0;}
            else if(op.Reserve.Length>0)SelectForces(op.Reserve);
        }
        if(!Has("focus"))
        {
            if(!Has("tilt"))_map.Tilt=60;
            _area=entry.Focus;
            float zoom=entry.Key switch {"north"=>5.6f,"lowlands"=>5.2f,"poland"=>3.4f,_=>2.4f};
            _map.Focus(entry.Focus,Has("zoom")?_map.Zoom:zoom,new Vector2(863,417));
        }
        _map.Selected=_atlasOnly?-1:_area;_map.Dirty=true;
    }

    private void OpeningCard(EntryReport status)
    {
        const float x=1313,y=124,w=280;
        var entry=Simulation.Openings.Single(e=>e.Key==status.Key);
        var side=Side;
        var plans=S.FieldPlans.Where(p=>status.Orders.Contains(p.Id) && p.Offensive && p.Finished<0 &&
            p.Tag==S.Player && side.Armies.Any(a=>a.FieldPlan==p.Id)).ToArray();
        bool operating=plans.Length>0 && plans.All(a=>a.Running);
        Casting(x,y,w,298,Iron,true);HitArea(Rect(x,y,w,298),"战役简报");
        Flag(status.Tag,x+12,y+13,41,26);
        LabelAt(x+63,y+12,entry.Title,18,Paper,162,_bold);
        Button(x+w-37,y+10,26,26,"",()=>{_briefExpanded=false;_map.Invalidate();},"收起任务，查看常规战区列表",glyph:"minus");
        Rule(x+12,y+48,w-24);
        LabelAt(x+14,y+53,"要地控制",15,Muted,131);
        Right(x+w-15,y+53,$"{status.Held.Length} / {status.Cities.Length}",16,Gold,_mono,84);
        for(int i=0;i<status.Cities.Length;i++)
        {
            int at=status.Cities[i];
            float top=y+79+i*31;
            bool held=status.Held.Contains(at);
            bool hot=HitArea(Rect(x+10,top,w-20,29),"查看 "+AtName(at),()=>CenterOn(at),
                $"控制方   {Game.Controller(at).Name}\n定位城市，保留当前选军");
            Bevel(x+10,top,w-20,29,hot?Worn:Inset,Black);
            Flag(Game.R(at).Control,x+17,top+6,27,17);
            LabelAt(x+53,top+3,AtName(at),15,Bone,118,_bold);
            Right(x+w-18,top+3,held?"控制中":side.Hostile(Game.R(at).Control)?"敌军控制":"第三方",14,held?PlanGreen:Gold,_zh,82);
        }
        Button(x+10,y+179,127,38,"主力",status.Units.Length>0?()=>SelectForces(status.Units,true):null,
            "选择仍在开局计划内的部队",glyph:"army",size:16);
        Button(x+143,y+179,127,38,"预备队",status.Reserve.Length>0?()=>SelectForces(status.Reserve,true):null,
            "定位未编入开局计划的部队。右键接防，Ctrl + 右键支援。",glyph:"target",size:16);
        if(plans.Length>0)
            Button(x+10,y+224,w-20,40,operating?"暂停攻势":"发起攻势",()=>SignalPlans(plans,"toggle"),
                "一并启停开局的进攻计划。游戏时钟由空格单独控制。",true,operating?"pause":"play",16);
        else
        {
            var line=S.FieldPlans.FirstOrDefault(p=>p.Tag==side.Tag && !p.Offensive &&
                status.Orders.Contains(p.Id) && Game.Coverage(p).CanFill);
            if(line!=null)
                Button(x+10,y+224,127,40,"补齐防线",()=>ReinforceLine(line),
                    "保留原部队的驻地和军令，从主力分出部队沿陆路填补空缺。预备队仍由你调动。",true,"army",16);
            float shift=line!=null?133:0;
            Button(x+10+shift,y+224,w-20-shift,40,"查看战区",()=>OpenWarBriefing(Game.Conflict(status.Tag,status.Opponent)),
                "查看交战局面和补给",line==null,"flag",16);
        }
        CenterText(x+6,y+269,w-12,_paused?"已暂停   ·   空格继续":"推进中   ·   空格暂停",14,_paused?Gold:Muted);
        float next=430;
        if(!_reports)next=BattleTicker(next);
        Reports(next);
    }
}
