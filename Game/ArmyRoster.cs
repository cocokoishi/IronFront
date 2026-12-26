using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    // The list stays in place while the player picks a subset. Right-click
    // orders on the map still apply only to the highlighted rows.
    private int[] _rosterPool=[];
    private bool _doubleClick;
    private const int RosterRows=9;
    private static bool FastFormation(Army a)=>a.Type is "motor" or "armor";

    private void SelectRoster(Army[] source,IEnumerable<int> selection,bool scroll)
    {
        int page=_page;
        var ids=selection.ToArray();
        SelectForces(ids);
        if(_team.Count==0)return;
        _rosterPool=source.Select(u=>u.Id).ToArray();
        _page=scroll?Math.Max(0,Array.IndexOf(_rosterPool,_army))/RosterRows:page;
    }

    private void ArmyRoster(Army[] chosen,FieldPlan? plan)
    {
        var all=_rosterPool.Length==0?chosen:Side.Armies.Where(u=>_rosterPool.Contains(u.Id)).ToArray();
        if(all.Length==0)all=chosen;
        int page=LimitPage(all.Length,RosterRows);
        var main=Unit!;
        void Filter(int index,string label,Func<Army,bool> keep)
        {
            var list=all.Where(keep).ToArray();
            int size=list.Sum(u=>u.Divisions);
            bool active=list.Length>0 && list.Length==chosen.Length && list.All(u=>_team.Contains(u.Id));
            Button(Left+83*index,355,78,33,label+" "+size,
                size==0?null:()=>SelectRoster(all,list.Select(u=>u.Id),true),
                $"选中{label}部队   {list.Length} 支  {size} 师\n只改变选择，保留所有军令。点击「全部」恢复整组。",active,size:14);
        }
        Filter(0,"全部",_=>true);
        Filter(1,"步兵",u=>!FastFormation(u));
        Filter(2,"机动",FastFormation);
        Filter(3,"就绪",ReadyInField);
        Filter(4,"交战",u=>Game.Encounter(u.Id) is {Unopposed:false});
        for(int i=0;i<RosterRows && page+i<all.Length;i++)
        {
            var u=all[page+i];int id=u.Id;
            float y=395+i*35;
            bool picked=_team.Contains(id),current=id==main.Id;
            string objective=u.To!=0?" → "+AtName(u.To):"";
            string action=UnitTask(u);
            string? kept=_now<_reviewUntil?_retainedOrders.GetValueOrDefault(id):null;
            string hint=$"#{u.Id}    {u.Name}    {u.Divisions} 师    {K(u.Men)} 人\n{AtName(u.At)}{objective}    {action}\n"+
                $"组织度 {u.Org:P0}   兵力 {u.Strength:P0}   补给 {u.Supply:P0}   弹药 {u.FireDays:0.0} 天\n"+
                "左键单选，Shift 增减，右键移出选择，双击定位并查看详情";
            if(kept!=null)hint="本次保留原令 · "+kept+"\n"+hint;
            void Pick()
            {
                if(_doubleClick){SelectForces([id],true);return;}
                if(!_extend && !_singleClick)SelectRoster(all,[id],false);
                else SelectRoster(all,picked?_team.Where(t=>t!=id):_team.Append(id),false);
            }
            bool hot=HitArea(Rect(Left,y,Pane,33),u.Name,Pick,hint,
                ()=>SelectRoster(all,_team.Where(t=>t!=id),false));
            Color text=picked?White:Muted;
            Bevel(Left,y,Pane,33,hot?Worn:current?Bronze:picked?Gun:Inset,current?Gold:Black);
            Box(Left+1,y+1,4,31,picked?Ribbon(u.Leader):Line);
            UnitMark(u.Type,Left+21,y+16,18,picked?Paper:Muted);
            LabelAt(Left+37,y+5,u.Name,15,text,135,_bold);
            Right(Left+201,y+5,u.Divisions+"师",14,picked?Gold:Muted,_bold,38);
            var fight=Game.Encounter(u.Id);
            bool firing=fight is {Unopposed:false},advancing=fight is {Unopposed:true};
            string status=fight!=null?action:u.Regrouping(S.Day) || u.Withdrawing(S.Day)?action:
                u.To>0?"→"+AtName(u.To):u.Order=="plan" && u.Executing?action:AtName(u.At);
            LabelAt(Left+212,y+6,kept??status,14,kept!=null?Gold:firing?Red:advancing?Blue:picked?Bone:Muted,106);
            Meter(Left+321,y+6,57,5,u.Org,u.Org<.2?Rust:Green);
            Meter(Left+321,y+14,57,5,u.Strength,Gold);
            Meter(Left+321,y+22,57,5,u.Supply,u.Supply<.36?Rust:Blue);
            string glyph=firing?"army":u.Supply<.36?"truck":advancing || u.To>0?"next":"target";
            var ink=firing || u.Supply<.36?Red:advancing?Blue:picked?Gold:Muted;
            if(HitArea(Rect(Left+381,y,29,33),"定位 "+u.Name,()=>CenterOn(u.To>0?u.To:u.At),
                hint+"\n定位部队，保留当前选择"))ink=White;
            Icon(glyph,Left+396,y+16,17,ink);
        }
        if(all.Length>RosterRows)Pager(Left,713,Pane,_page,all.Length,RosterRows,v=>_page=v);
        else if(all.Length<RosterRows)
        {
            Small(Left+4,401+all.Length*35,"Shift 增减选择    双击定位    右键移出选择",Muted,402);
        }
        for(int i=0;i<Stances.Length;i++)
        {
            string key=Stances[i];
            Button(Left+139*i,758,132,38,StanceNames[i],()=>RunFor($"stance {Ids} {key}"),
                "调整选中部队的进攻和追击姿态",chosen.All(a=>a.Stance==key),size:16);
        }
        Button(Left,811,126,47,"查看详情",()=>SelectForces([main.Id]),$"查看 {main.Name} 的战备和命令",glyph:"target",size:15);
        if(chosen.Length==1 && Game.MayDivide(main))
            Button(Left+132,811,132,47,"抽调 1 师",TakeDivision,"抽调一个师并立即选中   S",glyph:"army",size:15);
        else Button(Left+132,811,132,47,"选择一半",chosen.Length>1?
            ()=>SelectRoster(all,chosen.Take((chosen.Length+1)/2).Select(u=>u.Id),true):null,"保留当前选择中的一半编组   S",size:15);
        var battle=SelectedContact(chosen);
        if(battle!=null)
            Button(Left+270,811,140,47,battle.Unopposed?"查看推进":"查看战斗",()=>BattleView(battle.Id),ContactHint(battle),true,battle.Unopposed?"next":"army",15);
        else if(chosen.All(u=>u.ReturnPlan>0))
            Button(Left+270,811,140,47,"返回战线",()=>Rejoin(),"按原计划重新集结   Ctrl + Enter",true,"flag",15);
        else Button(Left+270,811,140,47,plan==null?"布置前线":"作战计划",()=>
            {
                if(plan==null)Order("border");
                else {_tab=1;_page=0;RequestRedraw();}
            },plan?.Note??"选择一条共同国境   Z",true,"flag",15);
    }
}
