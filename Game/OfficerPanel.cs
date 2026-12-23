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
}
