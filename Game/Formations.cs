using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private readonly HashSet<int> _team=[];
    private readonly Dictionary<int,int[]> _savedTeams=[];
    private int _lineStart,_leader=1;
    private bool _selecting,_drawingLine,_extend;
    private Vector2 _box;
    private Hit? _pressedMapHit;
    private bool _singleClick;
    private void SelectStack(int[] units)
    {
        if(Player==null || units.Length==0)return;
        if(_singleClick)
        {
            int which=Array.IndexOf(units,_army);
            SelectArmy(units[(which+1)%units.Length]);return;
        }
        if(_extend && units.All(_team.Contains)){SelectForces(_team.Except(units));return;}
        SelectForces(units,false,_extend);
    }

    private HashSet<int> BoxUnits(Rect2 r)
    {
        var result=Side.Armies.Where(a=>!a.Afloat && r.HasPoint(VisibleMarch(Side,a)?MarchPoint(a):_map.Project(a.At)))
            .Select(a=>a.Id).ToHashSet();
        foreach(var hit in _hits)
            if(hit.Units is {Length:>0} && r.Intersects(hit.Rect))result.UnionWith(hit.Units);
        return result;
    }
    private string Ids=>string.Join(',',_team.Order());
    private Army[] Chosen=>Side.Armies.Where(a=>_team.Contains(a.Id)).ToArray();

    private void OpenStaff(int leader=0)
    {
        _leader=Math.Clamp(leader>0?leader:Unit is {Leader:>0} a?a.Leader:_leader,1,Side.Officers.Count);
        Panel("command");_page=(_leader-1)/6;
    }
    private void FocusFormation(Army a)
    {
        if(Player==null){CenterOn(a.At);return;}
        SelectArmy(a.Id,true);
    }
    private void SelectForces(IEnumerable<int> source,bool center=false,bool extend=false)
    {
        if(Player==null)return;
        _rosterPool=[];
        var requested=source.Where(id=>Side.Armies.Any(a=>a.Id==id)).Distinct().ToArray();
        if(!extend)_team.Clear();
        foreach(int id in requested)_team.Add(id);
        if(_team.Count==0){Panel("");return;}
        ClearArmyTool();
        _army=requested.FirstOrDefault(_team.First());
        Panel("army");
        if(Unit is not {} lead){Panel("military");return;}
        _area=lead.At;
        if(lead.Leader>0)_leader=lead.Leader;
        int position=Side.Armies.Select(a=>a.Leader).Distinct().OrderBy(id=>id==0?int.MaxValue:id)
            .ToList().IndexOf(lead.Leader);
        _armyPage=Math.Max(0,position/7);
        if(center)LocateSelection(Chosen);
    }
    private void SelectCommand(int id)
    {
        var group=Side.Armies.Where(a=>a.Leader==id).ToArray();
        if(group.Length==0 || Player==null){OpenStaff(id);return;}
        _leader=id;
        SelectForces(group.Select(a=>a.Id),!_extend,_extend);
    }
    private void SelectBox()
    {
        var r=new Rect2(_box,_pointer-_box).Abs();
        _selecting=false;
        var start=_pressedMapHit;_pressedMapHit=null;
        if(r.Size.Length()<7)
        {
            if(start==null && PickPlan(PlanUnder(_pointer)))Sound("click");
            else if(start!=null && start.Left!=null){Sound("click");start.Left();}
            else {MapPulse(_pointer);Select(_map.Pick(_pointer));Sound("tick");}
            _extend=false;_singleClick=false;RequestRedraw();return;
        }
        var ids=BoxUnits(r);
        if(ids.Count>0)SelectForces(ids,false,_extend || Input.IsKeyPressed(Key.Ctrl));
        else Notify("选区中没有本国部队");
        _extend=false;
        RequestRedraw();
    }
    private bool TeamKey(InputEventKey key)
    {
        if(key.Keycode<Key.Key0 || key.Keycode>Key.Key9 || !key.CtrlPressed && !key.AltPressed)return false;
        int n=(int)key.Keycode-(int)Key.Key0;
        if(key.CtrlPressed)
        {
            if(_team.Count==0)Notify("请左键拖框，或点选地图上的部队",true);
            else {_savedTeams[n]=_team.ToArray();Notify($"已记住第 {n} 组 · {Binding(n.ToString(),"Alt + "+n)} 选中");}
        }
        else if(_savedTeams.TryGetValue(n,out var saved))
            SelectForces(saved,true);
        else Notify($"第 {n} 组尚未编入部队");
        return true;
    }
    private void GroupOrder(string instruction,int goal=0)
    {
        if(Player==null || Unit==null)return;
        string ids=_team.Count>0?Ids:_army.ToString();
        bool partial=instruction=="support" || _team.Count>1 && instruction is "move" or "attack" or "hold" or "stop" or "auto";
        string line=(partial?"dispatch ":"order ")+ids+" "+instruction+(goal>0?" "+goal:"");
        SendFieldOrder(line,instruction,goal);
    }
    private bool DrawsFront=>_order is "line" or "plan" or "thrust" or "border" or "guard" or "phase";
    private bool AttackLine=>_order is "plan" or "thrust" or "phase";
    private FieldPlan? ActivePlan()
    {
        var unit=Unit;
        if(unit==null || unit.FieldPlan==0 || Chosen.Any(a=>a.FieldPlan!=unit.FieldPlan))return null;
        return Game.FormationPlan(unit);
    }
    // A whole advance can keep its number and objectives when the army
    // changes its frontage. A partial selection always draws its own line.
    private FieldPlan? SelectedAdvance()
    {
        if(Unit is not {FieldPlan:>0} u || Game.FormationPlan(u) is not {Kind:"advance",Finished:<0} p)return null;
        foreach(var a in Side.Armies)
            if((a.FieldPlan==p.Id)!=_team.Contains(a.Id))return null;
        return p;
    }

    private FieldPlan[] OrderedPlans(Army[] troops)
    {
        if(S.FieldPlans.Count==0)return [];
        return S.FieldPlans.Where(p=>p.Tag==S.Player && p.Offensive && p.Finished<0 &&
            troops.Any(u=>u.FieldPlan==p.Id && u.Order=="plan")).ToArray();
    }
    private void SignalPlans(FieldPlan[] plans,string action)
    {
        if(plans.Length==0){Notify("请先选择部队并标绘进攻目标",true);return;}
        var result=Send($"operation {string.Join(',',plans.Select(p=>p.Id))} {action}");
        if(result.Ok && ArmyTools)
        {
            ClearArmyTool();
            _tab=action=="erase" || ActivePlan()==null?0:1;
            _page=0;
        }
    }
    private void PlanAction(string action)
    {
        var plan=ActivePlan();
        if(plan!=null){SignalPlans([plan],action);return;}
        if(action=="erase"){Notify("请点击要删除的战线，再按 Delete",true);return;}
        SignalPlans(OrderedPlans(Chosen),action);
    }
    private void TrackColumns(Dictionary<int,int> origins)
    {
        if(origins.Count==0)return;
        foreach(var (key,group) in _savedTeams.ToArray())
        {
            var newIds=origins.Where(pair=>group.Contains(pair.Value)).Select(pair=>pair.Key);
            _savedTeams[key]=group.Concat(newIds).Distinct().ToArray();
        }
    }
    private void ReinforceLine(FieldPlan plan)
    {
        var result=Send($"fillline {plan.Id}");
        if(!result.Ok || result.Data is not PlanStatus {SplitFrom:{} parents} report)return;
        TrackColumns(parents);
        SelectForces(report.Units);
        _tab=1;_page=0;
        _map.Invalidate();
    }
    private void TakeDivision()
    {
        if(Unit==null)return;
        int parent=Unit.Id;
        var result=Send($"detach {parent}");
        if(!result.Ok || result.Data is not Army child)return;
        TrackColumns(new(){[child.Id]=parent});
        SelectForces([child.Id]);
        _tab=_page=0;
    }
    private void Mark(string command)
    {
        var result=Send(command);
        if(!result.Ok)return;
        if(result.Data is PlanStatus {SplitFrom:{ } origins} report)
        {
            TrackColumns(origins);
            _team.Clear();_team.UnionWith(report.Units);_rosterPool=[];
        }
        ClearArmyTool();_tab=1;_page=0;
    }
    private void LinePoint(int i)
    {
        if(i<=0 || Player==null){Notify("请在陆地上标绘",true);return;}
        if(AttackLine)
        {
            if(Game.Allies(Player,Game.Controller(i))){Notify("请将目标标在非盟国的地块上",true);return;}
            if(_lineStart>0 && Game.Controller(_lineStart)!=Game.Controller(i))
            {Notify("请在同一个政权内标绘目标线",true);return;}
        }
        else if(!Game.Friendly(Player,i)){Notify("请在己方可通行的陆地上标绘",true);return;}
        if(_lineStart==0){_lineStart=i;_area=i;RequestRedraw();return;}
        if(!AttackLine && i==_lineStart)return;
        if(_order=="phase" || _order=="plan" && _extend && ActivePlan() is {Offensive:true,Finished:<0})
        {
            if(ActivePlan() is not {} p){Notify("请选择一份进攻计划，再追加目标",true);return;}
            Mark($"phase {p.Id} {_lineStart} {i}");return;
        }
        string command=_order=="plan"?"offensive":_order;
        Mark(_order=="line" && !_singleClick?$"deploy {Ids} line {_lineStart} {i}":$"{command} {Ids} {_lineStart} {i}");
        RequestRedraw();
    }

}
