using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private Desk? _former;
    private bool _collapseLesson;
    private int _shownReport=-1;
    private void PracticeStart(string key)
    {
        if(!Simulation.Exercises.ContainsKey(key)){Notify("未知演练，可用 assault / defense / advance / channel",true);return;}
        if(_resume && S.Exercise==null)_former=_desk;
        _desk=new Desk(Simulation.Practice(key,_seed),_desk.DirectoryPath);
        StartGame(S.Player,true);
    }
    private void ClosePractice()
    {
        Close();
        if(_former!=null)
        {
            _desk=_former;_former=null;StartGame(S.Player,true);return;
        }
        _screen=Screen.Title;_resume=false;_paused=true;
        _desk=new Desk(new Simulation(_seed),_desk.DirectoryPath);_pickedTag="GER";
        _slot=_desk.Saves().FirstOrDefault()??"";
        RequestRedraw();
    }
    private void PracticeMap(FieldExercise mission)
    {
        _shownReport=mission.Finished?mission.End:-1;_collapseLesson=false;
        _paused=true;_clockSpeed=0;
        _map.Tilt=62;_map.Flat=false;_map.Yaw=0;
        float zoom=mission.Key switch {"advance"=>8.1f,"channel"=>6.1f,_=>13.1f};
        _map.Focus(mission.Goal,zoom,new Vector2(mission.Key=="advance"?985:835,432));
        _map.Selected=mission.Goal;_area=mission.Goal;
        if(mission.Side!=S.Player)return;
        if(mission.Key=="advance")SelectForces([mission.Lead,mission.Support,mission.Reserve]);
        else SelectForces([mission.Key=="defense"?mission.Support:mission.Lead]);
        _map.Selected=mission.Goal;_map.Dirty=true;
    }
    private void School()
    {
        Window(106,110,1388,680,"战术演练","FIELD SCHOOL");
        LabelAt(141,191,"四场独立的假想演习，使用正常作战规则。进入时暂停，退出后可返回原战局。",18,Paper,1310);
        string[] themes=["入门","防守","战役指挥","海运"];
        string[] names=["协同进攻","守城增援","标绘突破","港口撤离"];
        int i=0;
        foreach(var course in Simulation.Exercises.Values)
        {
            float x=139+i*334;
            Casting(x,242,321,468,Iron,true);
            Picture(course.Photo,Rect(x+8,250,305,155),new Color("e1d3b6"));
            _pen.DrawTextureRect(_bottom,Rect(x+8,299,305,106),false,Op(White,.93f));
            Flag(course.Player,x+22,265,49,30);
            LabelAt(x+22,359,course.Title,22,White,283,_bold,outline:3);
            LabelAt(x+21,420,$"0{i+1}    /    {course.Duration} 天",16,Brass,161,_bold);
            Right(x+300,420,themes[i],16,Green,_bold);
            Rule(x+20,455,281);
            Para(x+20,466,281,course.Task,17,Paper,3,3);
            Para(x+20,547,281,course.Hint,16,Muted,3,3);
            Button(x+20,640,281,49,"开始"+names[i],()=>PracticeStart(course.Key),
                "开启独立演练，不消耗原战局的资源",active:i==0,glyph:"play",size:17);
            i++;
        }
        CenterText(169,732,1261,"按空格启停时间    ·    句点推进一天    ·    K 查看战斗    ·    Esc 返回",16,Muted);
    }

    private void Lesson(FieldExercise m)
    {
        float x=1225,y=93,w=366;
        var own=Game.C(m.Side);
        var corps=own.Armies.Find(u=>u.Id==m.Lead);
        var support=own.Armies.Find(u=>u.Id==m.Support);
        var active=S.Battles.FirstOrDefault(e=>e.Involves(m.Side));
        var sealedOrder=S.FieldPlans.Find(p=>p.Tag==m.Side && p.Offensive);
        bool attack=m.Key=="assault",guard=m.Key=="defense";
        bool ordered=corps?.Order=="attack" || active!=null;
        bool sent=support?.Objective==m.Goal || support?.At==m.Goal;
        var b=m.Brief;
        int available=Math.Max(0,m.Until-(m.Finished?m.End:S.Day));
        float h=_collapseLesson?48:366;
        Casting(x,y,w,h,Iron,true);HitArea(Rect(x,y,w,h),"");
        Badge(21,x+28,y+24,29);
        LabelAt(x+50,y+9,b.Title,19,Gold,w-106,_bold);
        Button(x+w-42,y+10,30,28,"",()=>_collapseLesson=!_collapseLesson,
            _collapseLesson?"展开演练提示":"收起演练提示",glyph:_collapseLesson?"plus":"minus");
        if(_collapseLesson)return;
        Bevel(x+13,y+50,w-26,35,Inset,Black,true);
        LabelAt(x+24,y+56,m.Finished?m.Passed?"达成目标":"演练结束":"剩余 "+available+" 天",16,m.Finished && !m.Passed?Red:Green,132,_bold);
        Right(x+w-24,y+56,Name(Game.Controller(m.Goal).Tag)+"控制"+AtName(m.Goal),15,Paper,_bold,196);
        Meter(x+14,y+87,w-28,6,available/(double)m.Until,Brass);
        Para(x+20,y+103,w-40,b.Task,16,Bone,2,3);
        void LineAt(int row,string text,bool done,bool next,Action? select,string tip)
        {
            float line=y+159+row*43;
            bool hot=HitArea(Rect(x+14,line,w-28,40),text,select,tip);
            Bevel(x+14,line,w-28,40,hot?Worn:next?Bronze:Inset,next?Copper:Black,next);
            if(done)Icon("check",x+34,line+20,19,Green);
            else CenterText(x+19,line+7,30,(row+1).ToString(),17,next?White:Brass,_mono);
            LabelAt(x+57,line+7,text,16,done?Green:next?Paper:Muted,259,_bold);
            if(select!=null)Icon("next",x+w-34,line+19,16,Brass);
        }
        void Choose(int id,string verb)
        {
            if(Player!=own || !own.Armies.Any(a=>a.Id==id)){Notify("该部队不在指挥中",true);return;}
            SelectForces([id]);_order=verb;
            _map.Focus(m.Goal,Math.Max(_map.Zoom,10.3f),new(833,426));
            RequestRedraw();
        }
        void Play()
        {
            if(m.Finished){Modal("score");return;}
            if(active!=null)BattleView(active.Id);
            else TogglePause();
        }
        if(m.Key=="channel")
        {
            bool afloat=corps?.Afloat==true;
            bool clear=afloat || m.Rescued==2;
            bool escort=m.Escorted || own.SeaMission=="escort" && Game.TargetSea(own)?.Id==Oceans.Harbor[m.Goal];
            LineAt(0,"派舰队护航",escort,!escort,()=>RunFor("navy escort "+Oceans.Waters[Oceans.Harbor[m.Goal]].Code),
                "派舰艇前往出发港海区，降低撤离船队遇袭风险");
            LineAt(1,afloat?"跟随撤离船队":clear?"两支部队均已靠港":"接敌后查看调集增援",clear,!clear,()=>
            {
                if(afloat){ShippingDesk(m.Lead,true);return;}
                if(active==null && !m.Finished && S.Day==0){_paused=true;Jump(1);}
                var battle=S.Battles.FirstOrDefault(e=>e.To==m.Goal && e.Involves(m.Side));
                if(battle==null)return;
                BattleView(battle.Id);_tab=2;
            },"如尚未接敌，推进一天。选择「登船撤离」前核对运力和接收港。");
        }
        else if(attack)
        {
            LineAt(0,"北平支队进攻 · 右键通县",ordered,!ordered,()=>Choose(m.Lead,"attack"),"点击选择北平支队，再点通县");
            LineAt(1,"南苑支队 · 支援进攻",sent || m.Flanked,ordered && !sent,()=>Choose(m.Support,"support"),
                "点击选择南苑支队，再点通县提供火力。也可用 Ctrl 加右键");
        }
        else if(guard)
        {
            LineAt(0,"南苑预备队增援北平",sent || m.Reinforced,!sent,()=>Choose(m.Support,"move"),"选中预备队后，点北平行军");
            var officer=corps!=null?Simulation.Commander(own,corps):null;
            LineAt(1,"城防支队 · 固守待援",officer?.Using("stand",S.Day)==true,sent && officer?.Cooldown<=S.Day,
                ()=>Choose(m.Lead,""),"选择守军，在左侧面板点击固守待援，花费 25 指挥点");
        }
        else
        {
            LineAt(0,"标绘突破 · 点选波兹南",sealedOrder!=null,sealedOrder==null,()=>
            {
                SelectForces([m.Lead,m.Support,m.Reserve]);Order("thrust");
            },"选择三支部队，再点击波兹南标绘突破");
            LineAt(1,"按 Enter 执行计划",sealedOrder?.Running==true || m.Planned,sealedOrder is {Running:false},
                ()=>{if(sealedOrder!=null)ChoosePlan(Game.Inspect(sealedOrder));else Notify("先标绘进攻目标");},
                "选择已标绘的计划后，在下方点执行，或按 Enter 键");
        }
        if(m.Key=="channel" && !m.Finished && corps?.Afloat==true)
            LineAt(2,"推进一天 · 等待靠港",false,true,()=>{_paused=true;Jump(1);},"逐日查看运输进度");
        else LineAt(2,m.Finished?"查看演练结果":active!=null?"交战中 · 查看战斗":_paused?"空格继续 · 句点推进一天":"推演中 · 空格暂停",
            m.Passed,!_paused || ordered && sent || m.Planned || m.Reinforced,Play,"点击切换时间，接敌后点击打开战斗详情");
        Button(x+14,y+305,104,42,"目标",()=>CenterOn(m.Goal),"回到演练目标",glyph:"target",size:15);
        Button(x+126,y+305,104,42,"重试",()=>PracticeStart(b.Key),"重新开始当前练习",size:15);
        Button(x+238,y+305,114,42,"退出演练",ClosePractice,"结束练习，不改动先前的战局",size:15);
    }
    private void LessonResult()
    {
        if(S.Exercise is not {} m)return;
        Window(447,165,706,578,m.Passed?"演练完成":"演练结束","AFTER ACTION");
        Picture(m.Brief.Photo,Rect(470,249,660,170),new Color("dbcfb8"));
        _pen.DrawTextureRect(_bottom,Rect(470,290,660,129),false,Op(White,.98f));
        LabelAt(494,361,m.Brief.Title,27,White,606,_bold,outline:3);
        Section(474,444,652,m.Passed?"已达成作战目标":"未能完成任务",m.End+" DAYS");
        LabelAt(475,489,$"本方损失 {m.Losses:N0} 人     敌方损失 {Game.C(m.Enemy).Losses:N0} 人",18,Paper,631);
        string extra=m.Key switch {"assault"=>"多方向支援","defense"=>"调动增援","advance"=>"按计划推进","channel"=>"派舰队护航并撤回两支部队",_=>""};
        LabelAt(475,532,"协同目标    "+extra+"   "+(m.Bonus?"已完成":"未完成"),17,m.Bonus?Green:Muted,634);
        Para(475,573,641,m.Brief.Hint,17,Paper,2,4);
        Button(474,657,204,50,"再试一次",()=>PracticeStart(m.Key),glyph:"play",active:!m.Passed);
        Button(697,657,205,50,"查看战报",()=>{Close();BattleView();_tab=3;},glyph:"news");
        Button(921,657,204,50,"退出演练",ClosePractice,active:m.Passed);
    }
}
