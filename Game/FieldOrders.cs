using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private int _borderStart;
    private string _borderTarget="";
    private bool _addingDistrict;
    private MouseButton _strokeButton;
    private Vector2 _strokeOrigin;
    private int _strokeLabel;
    private bool _placingSecond;

    private void ClearArmyTool()
    {
        _borderStart=_lineStart=0;_lastQuery=null;
        _addingDistrict=_drawingLine=_placingSecond=false;
        _stageMove=null;_strokeLabel=0;
        _borderTarget=_order="";
    }
    private void LocateSelection(Army[] group)
    {
        if(group.Length==0)return;
        int At(Army u)=>u.Retreat!=null && 2*(Game.TotalHours-u.DepartedAt)>=u.ArrivesAt-u.DepartedAt?u.To:u.At;
        if(group.Length==1){CenterOn(At(group[0]));return;}
        // Fit the main concentration, keeping remote expeditionary units
        // from pulling the camera into an ocean between two continents.
        int center=At(group.MinBy(u=>group.Sum(a=>a.Divisions*Math.Min(800,Distance(At(u),At(a)))))!);
        var near=group.Select(a=>Distance(center,At(a))).Order().ToArray();
        double span=near[near.Length*3/4];
        float zoom=Math.Clamp((float)(690/Math.Max(80,span)),1.3f,9.1f);
        _flight=null;_map.Focus(center,zoom,new Vector2(870,408));
    }

    private void AssignFront(int start,int end=0,string opponent="")
    {
        opponent=opponent!=""?opponent:Game.FrontOpponent(Side,start)?.Tag??"";
        if(opponent==""){Notify("请选择邻国一侧，或与它接壤的己方地块",true);return;}
        string span=start+(end>0?" "+end:"");
        if(!_singleClick && SelectedAdvance() is {} operation)
        {
            if(opponent!=operation.Enemy)
            {
                Notify("请选择原对手的边界。按 Ctrl 可另设前线",true);return;
            }
            Mark($"reshape {operation.Id} {span}");
        }
        else Mark((_singleClick?"borderplan":"deploy")+$" {Ids} {opponent} {span}");
    }
    private void AssignDistrict(int target)
    {
        if(Game.Controller(target)!=Side){Notify("请在本国控制的陆地上指定守备区",true);return;}
        var plan=ActivePlan();
        var previous=(_addingDistrict || _extend) && plan is {Kind:"guard"}?plan.Anchors:[];
        var chosen=previous.Where(i=>Game.Controller(i)==Side).Append(target)
            .DistinctBy(i=>Map[i].District).ToArray();
        var result=Send($"guardarea {Ids} {string.Join(' ',chosen)}");
        if(!result.Ok)return;
        _addingDistrict=_extend;_order=_addingDistrict?"guard":"";
        _tab=1;_page=0;_lineStart=0;
    }

    // A click may name a city through its caption. Once the pointer is
    // dragging, both endpoints are picked against the 3D ground itself.
    private bool ArmyMapTool(InputEventMouseButton mouse,int tile)
    {
        if(!ArmyTools || mouse.ButtonIndex is not (MouseButton.Left or MouseButton.Right))return false;
        if(_drawingLine)return true;
        if(_order is "border" or "line" or "plan" or "thrust" or "phase")
        {
            int ground=_map.Pick(mouse.Position);
            if(ground<=0 && tile<=0){Notify("从陆地开始画线，Esc 取消",true);return true;}
            int start=ground>0?ground:tile;
            _strokeOrigin=mouse.Position;_strokeLabel=tile;_strokeButton=mouse.ButtonIndex;
            _placingSecond=_order=="line" && _lineStart>0;
            _flight=null;
            if(_order=="border")
            {
                _borderStart=start;
                _borderTarget=Game.FrontOpponent(Side,start)?.Tag??"";
            }
            else if(!_placingSecond)_lineStart=start;
            _drawingLine=true;_lastQuery=null;
            MapChanged();return true;
        }
        if(mouse.ButtonIndex==MouseButton.Right)
        {
            if(_order=="guard"){ClearArmyTool();RequestRedraw();return true;}
            MapPulse(mouse.Position);Alternate(tile);return true;
        }
        if(_order is "guard" or "move" or "attack" or "support" or "land")
        {
            Select(tile);return true;
        }
        return false;
    }

    private bool ReleaseFront(InputEventMouseButton mouse)
    {
        if(!_drawingLine || mouse.ButtonIndex!=_strokeButton)return false;
        bool click=mouse.Position.DistanceTo(_strokeOrigin)<5;
        bool caption=click && _strokeLabel>0 && (_strokeButton==MouseButton.Left || AttackLine);
        int hit=HitAt(mouse.Position);
        int end=hit>=0 && _hits[hit].Tile==0?0:caption?_strokeLabel:_map.Pick(mouse.Position);
        int from=_order=="border"?_borderStart:_lineStart;
        bool second=_placingSecond;
        _borderStart=_lineStart=0;_drawingLine=_placingSecond=false;_lastQuery=null;
        if(!ArmyTools || !DrawsFront)return true;
        if(end<=0)
        {
            Notify("请在陆地上松开鼠标，原命令已保留",true);
            MapChanged();return true;
        }
        if(_order=="border")
        {
            if(click && _strokeButton==MouseButton.Left)AssignFront(end);
            else if(_borderTarget=="")Notify("请从共同陆地边界开始拖动",true);
            else AssignFront(from,end,_borderTarget);
        }
        else if(AttackLine)
        {
            // Drag across the front to aim at a point, or drag inside
            // opposing territory to distribute troops along a goal line.
            if(!click && !Game.Allies(Side,Game.Controller(from)) && Game.Controller(from)!=Game.Controller(end))
                Notify("进攻线不能跨越第三国，原命令已保留",true);
            else
            {
                _lineStart=click || Game.Allies(Side,Game.Controller(from))?end:from;
                if(_order=="thrust" && !click && Game.Friendly(Side,from))
                    Mark($"axis {Ids} {from} {end}");
                else LinePoint(end);
                _lineStart=0;
            }
        }
        else if(_order=="line")
        {
            if(click && !second)LinePoint(end);
            else if(Game.Friendly(Side,from) && end!=from){_lineStart=from;LinePoint(end);}
            else Notify("请在友方陆地选择两个不同的端点",true);
        }
        MapPulse(mouse.Position);MapChanged();return true;
    }

    private void Rejoin(int plan=0)
    {
        if(!ArmyTools)return;
        var reply=Send($"rejoin {Ids}"+(plan>0?" "+plan:""));
        if(reply.Ok){ClearArmyTool();_page=0;_tab=1;RequestRedraw();}
    }

    private string MarchReceipt(Army[] units,int target)
    {
        if(units.Length==0)return "";
        bool contact=Side.Hostile(Game.R(target).Control);
        int slowest=Game.TotalHours;
        foreach(var u in units)
        {
            if(Game.Encounter(u.Id)!=null || S.Battles.Any(b=>b.To==u.At))return "等待脱离接触后出发";
            if(contact && (u.Org<=.14 || u.Strength<=.08))return "部分部队须先恢复组织度或兵力";
            int eta=u.To>0?u.ArrivesAt:Math.Max(Math.Max(Game.TotalHours+1,u.RestUntil*24),u.ExecuteAt);
            int here=u.To>0?u.To:u.At;
            foreach(int next in u.Route)
            {
                if(next==here)continue;
                if(!Game.Friendly(Side,next))break;
                if(!Map[here].Adjacent.Contains(next))eta=(eta+23)/24*24;
                eta+=Game.LegHours(Side,u,here,next);here=next;
            }
            slowest=Math.Max(slowest,eta);
        }
        return "预计 "+Format(slowest/24,slowest%24)+(contact?" 接敌":" 抵达");
    }
    private readonly Dictionary<int,string> _retainedOrders=[];
    private double _reviewUntil;
    private bool SendFieldOrder(string line,string kind,int target=0)
    {
        var reply=Send(line,false);
        var receipt=reply.Data as DispatchReceipt;
        _retainedOrders.Clear();
        if(receipt is {Retained.Length:>0})
        {
            foreach(var item in receipt.Retained)_retainedOrders[item.Unit]=item.Reason;
            _reviewUntil=_now+9;
        }
        if(!reply.Ok)
        {
            Notify(reply.Message,true);
            return false;
        }
        var group=receipt==null?Chosen:Chosen.Where(u=>receipt.Issued.Contains(u.Id)).ToArray();
        if(target>0 && group.Length>0 && group.All(u=>u.Order=="land"))kind="land";
        if(kind=="move" && group.All(u=>u.At==target)){kind="hold";target=0;}
        string what=kind switch
        {
            "hold" or "stop"=>"停止行动，就地驻守","auto"=>"交还参谋部调度","support"=>"支援进攻",
            "attack"=>"发起进攻","waypoint"=>"追加途经点","land"=>"准备登陆",
            _=>target>0 && Side.Hostile(Game.R(target).Control)?"发起进攻":"行军"
        };
        string details=target>0?"   "+AtName(target):"";
        if(target>0 && group.FirstOrDefault(a=>a.Order=="attack" && a.Objective!=target) is {} vanguard)
        {
            int remaining=vanguard.Route.Count(i=>Side.Hostile(Game.R(i).Control));
            details+=$"   首攻{AtName(vanguard.Objective)}    逐格推进 {remaining} 格";
            if(kind!="waypoint")details+="   "+MarchReceipt(group,target);
        }
        else if(target>0 && kind is "move" or "attack" or "waypoint")details+="   "+MarchReceipt(group,target);
        else if(kind=="support")details+="   只提供火力，不跟进占领";
        else if(kind=="land" && group.Length>0)details+="   "+Format(group.Max(u=>u.ReadyDay))+" 准备完毕";
        if(receipt is {Retained.Length:>0})
        {
            string more=receipt.Retained.Select(q=>q.Reason).Distinct().Count()==1?" · "+receipt.Retained[0].Reason:" · 名单标黄";
            Notify($"{group.Length} 军{what}   {receipt.Retained.Length} 军保留原令"+more);
        }
        else Notify($"{group.Length} 军 {group.Sum(u=>u.Divisions)} 师   {what}"+details);
        ClearArmyTool();
        if(target>0){_area=target;_map.Selected=target;_map.Dirty=true;}
        if(_tab==1 && ActivePlan()==null)_tab=0;
        return true;
    }
}
