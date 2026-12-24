using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private int _borderStart;
    private string _borderTarget="";
    private bool _addingDistrict;

    private void ClearArmyTool()
    {
        _borderStart=_lineStart=0;_lastQuery=null;
        _addingDistrict=_drawingLine=false;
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
        string command=$"borderplan {Ids} {opponent} {start}"+(end>0?" "+end:"");
        Mark(command);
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

    private bool ArmyMapTool(InputEventMouseButton mouse,int tile)
    {
        if(!ArmyTools || mouse.ButtonIndex is not (MouseButton.Left or MouseButton.Right))return false;
        if(mouse.ButtonIndex==MouseButton.Right)
        {
            if(_order=="border")
            {
                // Dragging follows the terrain under the pointer. Wide
                // neighboring town captions can span several small cells.
                int ground=_map.Pick(mouse.Position);
                if(ground>0)tile=ground;
                _borderStart=0;_borderTarget=Game.FrontOpponent(Side,tile)?.Tag??"";
                if(_borderTarget=="")Notify("请从与邻国接壤的地块开始拖动",true);
                else {_borderStart=tile;_flight=null;RequestRedraw();}
                return true;
            }
            if(_order is "line" or "plan" or "thrust" or "guard")
            {
                ClearArmyTool();RequestRedraw();return true;
            }
            // Right clicking an existing counter, flag or city is the
            // same field command as a right click on its underlying cell.
            MapPulse(mouse.Position);Alternate(tile);return true;
        }
        if(_order is "border" or "guard" or "move" or "attack" or "support" or "land")
        {
            Select(tile);return true;
        }
        return false;
    }
    private bool ReleaseFront(InputEventMouseButton mouse)
    {
        if(_borderStart==0 || mouse.ButtonIndex!=MouseButton.Right)return false;
        int start=_borderStart;_borderStart=0;
        if(!ArmyTools || _order!="border")return true;
        int at=HitAt(mouse.Position);
        int tile=at>=0 && _hits[at].Tile==0?0:_map.Pick(mouse.Position);
        if(tile>0)AssignFront(start,tile,_borderTarget);
        else Notify("请在同一条陆地边界上松开右键",true);
        RequestRedraw();return true;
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
    private bool SendFieldOrder(string line,string kind,int target=0)
    {
        var reply=Send(line,false);
        if(!reply.Ok)
        {
            Notify(reply.Message,true);
            return false;
        }
        var group=Chosen;
        if(target>0 && group.Length>0 && group.All(u=>u.Order=="land"))kind="land";
        if(kind=="move" && group.All(u=>u.At==target)){kind="hold";target=0;}
        string what=kind switch
        {
            "hold" or "stop"=>"停止行动，就地驻守","auto"=>"交还参谋部调度","support"=>"支援进攻",
            "attack"=>"发起进攻","waypoint"=>"追加途经点","land"=>"准备登陆",
            _=>target>0 && Side.Hostile(Game.R(target).Control)?"发起进攻":"行军"
        };
        string details=target>0?"   "+AtName(target):"";
        if(target>0 && kind is "move" or "attack" or "waypoint")details+="   "+MarchReceipt(group,target);
        else if(kind=="support")details+="   只提供火力，不跟进占领";
        else if(kind=="land" && group.Length>0)details+="   "+Format(group.Max(u=>u.ReadyDay))+" 准备完毕";
        Notify($"{group.Length} 军 {group.Sum(u=>u.Divisions)} 师   {what}"+details);
        ClearArmyTool();
        if(target>0){_area=target;_map.Selected=target;_map.Dirty=true;}
        if(_tab==1 && ActivePlan()==null)_tab=0;
        return true;
    }
}
