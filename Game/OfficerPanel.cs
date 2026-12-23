using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;
public partial class IronFront
{
    private static readonly string[] Stances=["cautious","balanced","rapid"];
    private static readonly string[] StanceNames=["谨慎","均衡","突进"];
    private void OfficerPanel()
    {
        var c=Side;
        var list=c.Officers;
        if(list.Count==0)return;
        _leader=Math.Clamp(_leader,1,list.Count);
        var o=list[_leader-1];
        var group=c.Armies.Where(a=>a.Leader==o.Id).ToArray();
        int load=group.Sum(u=>u.Divisions);
        var trait=Simulation.Specialties[o.Trait];
        Casting(Left,180,Pane,145);
        Portrait(o,Rect(Left+7,187,112,131));
        RankPips(Left+63,306,o.Rank);
        Box(Left+7,187,112,4,Ribbon(o.Id));
        LabelAt(Left+130,188,o.Name,21,Bone,224,_bold);
        Right(End-12,192,"#"+o.Id,15,Muted,_mono);
        LabelAt(Left+130,222,trait.Name+"   ·   "+o.Rank+" 级",16,Gold,246,_bold);
        LabelAt(Left+130,253,$"下辖 {load}/{o.Capacity} 师    交战 {o.Engagements} 次",15,Paper,257);
        LabelAt(Left+130,279,o.Rank>=5?"战功已达上限":$"战功 {o.Merit:0.0} / {o.Required}",14,Muted,257);
        Meter(Left+130,305,Pane-143,7,o.Rank>=5?1:o.Merit/o.Required,Gold);
        Para(Left+2,335,Pane-5,trait.Text,15,Paper,2,2);
        bool ours=Player!=null;
        Button(Left,382,130,38,"选择部队",ours && load>0?()=>SelectCommand(o.Id):null,"选中指挥官麾下的所有部队",glyph:"army",size:15);
        Button(Left+138,382,145,38,_team.Count==0?"待选部队":"编入 "+_team.Count+" 支",
            ours && _team.Count>0?()=>RunFor("assign "+Ids+" "+o.Id):null,
            _team.Count==0?"请先在地图选择本国部队，再按 J":"将当前选择的全部部队编入该将领麾下",active:_team.Count>0,size:15);
        Button(Left+291,382,119,38,"晋升",ours && o.Rank<5 && c.CommandPower>=20 && o.Merit>=o.Required?
            ()=>RunFor("promote "+o.Id):null,"花费 20 指挥点与所需战功，晋升后可多带 4 个师",glyph:"flag",size:15);
        Section(Left,443,Pane,"限时指令",$"{c.CommandPower:0.0} / 100 CP");
        int j=0;
        foreach(var pair in Simulation.Directives)
        {
            string action=pair.Key;var d=pair.Value;
            bool current=o.Using(action,S.Day);
            bool ready=ours && load>0 && o.Cooldown<=S.Day && c.CommandPower>=d.Cost;
            Button(Left+j%2*208,481+j/2*44,202,39,$"{d.Name}   {d.Cost} 点",ready?()=>RunFor($"ability {o.Id} {action}"):null,
                $"{d.Days} 天 · 冷却 {d.Cooldown} 天\n{d.Effect}",current,size:16);
            j++;
        }
        string pending=o.Until>S.Day?Simulation.Directives[o.Ability].Name+" · 还剩 "+(o.Until-S.Day)+" 天":
            o.Cooldown>S.Day?"下次可用 "+Format(o.Cooldown):load>0?"命令就绪，悬停查看收益与代价":"先编入至少一支部队";
        Small(Left,572,pending,o.Until>S.Day?Green:Muted,Pane);
        Section(Left,617,Pane,"军官名册","FIELD STAFF");
        int first=LimitPage(list.Count,6);
        for(int i=0;i<6 && first+i<list.Count;i++)
        {
            var officer=list[first+i];int number=Simulation.Assigned(c,officer.Id);
            float x=Left+i%2*209,y=656+i/2*51;
            var selected=officer.Id==o.Id;
            bool hot=HitArea(Rect(x,y,202,47),"档案 "+officer.Name,()=>_leader=officer.Id,
                Simulation.Specialties[officer.Trait].Text+"\n右键选中下辖部队",()=>SelectCommand(officer.Id));
            Bevel(x,y,202,47,selected?Bronze:hot?Worn:Iron,selected?Brass:Black);
            Portrait(officer,Rect(x+4,y+3,39,41),hot);
            Box(x+2,y+2,3,43,Ribbon(officer.Id));
            LabelAt(x+50,y+1,officer.Name,15,Bone,108,_bold);
            LabelAt(x+50,y+23,Simulation.Specialties[officer.Trait].Name,13,Muted,98);
            Right(x+192,y+13,number==0?"待命":number+" 师",14,number==0?Muted:Gold,_bold,56);
        }
        PageControls(list.Count,6);
    }
    private void CommandStrip()
    {
        var c=Side;
        if(Player==null)
        {
            float start=FactoryOpen?856:616;
            Casting(start,839,369,57);
            HitArea(Rect(start,839,369,57),"");
            Badge(18,start+29,866,37);
            LabelAt(start+56,853,"观察中   "+c.Name,17,Paper,171,_bold);
            Button(start+230,849,129,37,"接管 "+c.Tag,()=>Send("tag "+c.Tag),active:true,size:16);return;
        }
        var roster=c.Officers.Where(o=>c.Armies.Any(a=>a.Leader==o.Id)).ToArray();
        int limit=FactoryOpen?5:8;
        _armyPage=Math.Clamp(_armyPage,0,Math.Max(0,(roster.Length-1)/limit));
        int n=Math.Min(limit,roster.Length-_armyPage*limit);
        float width=n*67+98;
        float center=FactoryOpen?1046:_panel==""?800:_panel is "battle" or "forecast"?895:860;
        float left=center-width*.5f;
        Casting(left,846,width,57);
        HitArea(Rect(left,846,width,54),"");
        if(roster.Length>limit)
        {
            Button(left+5,816,36,28,"",_armyPage>0?()=>_armyPage--:null,"上一组",glyph:"prev");
            Button(left+width-42,816,36,28,"",(_armyPage+1)*limit<roster.Length?()=>_armyPage++:null,"下一组",glyph:"next");
        }
        Medallion(left+6,852,36,40,5,"陆军总览",()=>ToggleDesk("military"),"编制、训练与守备   F6");
        Medallion(left+width-43,852,36,40,12,"军官名册",()=>OpenStaff(),"编组与限时命令   J");
        for(int i=0;i<n;i++)
        {
            var o=roster[i+_armyPage*limit];
            var corps=c.Armies.Where(a=>a.Leader==o.Id).ToArray();
            bool selected=corps.Any(a=>_team.Contains(a.Id));
            float x=left+49+67*i,y=selected?791:801;
            string names=string.Join("、",corps.Take(4).Select(a=>AtName(a.At)));
            int count=corps.Sum(a=>a.Divisions);
            bool hot=HitArea(Rect(x,y,64,900-y),"选中 "+o.Name,()=>SelectCommand(o.Id),
                $"{o.Name}   {o.Rank} 级 · {Simulation.Specialties[o.Trait].Name}\n{count} / {o.Capacity} 师   {names}\n左键选中，右键调整编组和命令",()=>OpenStaff(o.Id));
            Casting(x,y,64,900-y,selected?Bronze:hot?Worn:Iron);
            Portrait(o,Rect(x+5,y+6,54,64),hot || selected);
            Box(x+4,y+3,56,4,Ribbon(o.Id));
            RankPips(x+32,y+62,o.Rank);
            if(selected)Frame(x+2,y+2,60,897-y,Gold,1.7f);
            if(selected)CenterText(x+3,y+69,58,o.Name,11,Bone,_bold);
            Bevel(x+4,872,56,19,Inset,Black);
            CenterText(x+4,872,56,$"{count}/{o.Capacity}",13,White,_mono);
            Meter(x+4,892,56,5,corps.Average(a=>a.Org),corps.Min(a=>a.Supply)<.52?Red:Green);
            if(o.Until>S.Day){Dot(x+53,y+14,8,Olive);Star(x+53,y+14,6,Gold);}
        }
        if(_team.Count>0 && Unit!=null && _panel=="army")OperationBar(center);
    }
    private void OperationBar(float center)
    {
        var plan=ActivePlan();
        string[] labels=["边界","防线","进攻线","突破","登陆","驻守","编组",plan?.Running==true?"暂停":"执行"];
        string[] keys=["border","line","plan","thrust","land","hold","command","execute"];
        string[] hints=["点击邻国，自动沿共同边界分配位置","在友方陆地拖出集结线   X",
            "点选目标或拖出一条进攻线   P","将兵力集中到一个狭窄的突破口   I","从己方港口发起登陆",
            "解除当前任务，就地驻守   H","查看将领和指挥关系   J",
            plan==null?"先在地图上标绘进攻线":plan.Running?"暂停当前攻势   Enter":"执行当前战役计划   Enter"];
        int[] stamps=[2,13,14,9,6,5,12,19];
        float left=center-308;
        Casting(left,728,616,57,Iron);
        HitArea(Rect(left,728,616,57),"");
        for(int i=0;i<keys.Length;i++)
        {
            string key=keys[i];
            void Click()
            {
                if(key=="command")OpenStaff();
                else if(key=="hold")GroupOrder(key);
                else if(key=="execute")PlanAction("toggle");
                else Order(key);
            }
            bool enabled=key!="execute" || plan is {Offensive:true,Finished:<0};
            float x=left+5+i*76;
            bool over=HitArea(Rect(x,732,74,48),labels[i]+"指令",enabled?Click:null,hints[i]);
            bool active=_order==key || key=="execute" && plan?.Running==true;
            Bevel(x,732,74,48,!enabled?Inset:active?Bronze:over?Worn:key=="execute"?Olive:Iron,active?Gold:Black);
            if(key=="execute")Icon(plan?.Running==true?"pause":"play",x+37,745,18,enabled?Gold:Dim);
            else Badge(stamps[i],x+37,745,22,over);
            CenterText(x+1,757,72,labels[i],15,!enabled?Dim:active?Gold:Bone,_bold);
        }
    }
}
