using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

public partial class IronFront
{
    private readonly record struct FieldQuery(GameState World,int Stamp,int Revision,int Army,int Target,
        int Start,string Tool,bool Extend,bool Support);
    private readonly record struct FieldAnswer(string Text,bool Allowed=true,int[]? Path=null);
    private FieldQuery? _lastQuery;
    private FieldAnswer _lastAnswer;
    private int HoveredOrderTile()
    {
        // The 3D ground plane extends beyond the window. Never project
        // the offscreen pointer sentinel, nor a point over the HUD.
        if(!Full.HasPoint(_pointer) || _pointer.Y<99 || _pointer.X<462 && _pointer.Y<884 ||
            _pointer.Y>=705 && _pointer.X>=OrdersLeft && _pointer.X<OrdersLeft+OrdersWidth)return 0;
        int index=HitAt(_pointer);
        if(index>=0 && (_hits[index].Tile<=0 || !_drawingLine && _lineStart==0))return _hits[index].Tile;
        if(index<0 && !_overMap && !_drawingLine && _borderStart==0)return 0;
        return _map.Pick(_pointer);
    }
    private void OrderFeedback(Army[] troops)
    {
        if(!ArmyTools || Unit is not {} lead || troops.Length==0)return;
        int target=HoveredOrderTile();
        bool extend=Input.IsKeyPressed(Key.Shift);
        bool split=!extend && _order is "" or "move" or "attack" or "support";
        var able=split && troops.Any(u=>!CanRetask(u))?troops.Where(CanRetask).ToArray():troops;
        if(able.Length>0 && !CanRetask(lead))lead=able[0];
        var query=new FieldQuery(S,Game.TotalHours,S.Revision,lead.Id,target,_borderStart>0?_borderStart:_lineStart,
            _order,extend,Input.IsKeyPressed(Key.Ctrl));
        string text=_order switch
        {
            "border" when SelectedAdvance()!=null=>"在原对手边界重画战线    保留目标和出击时间    Ctrl 另设前线",
            "border"=>"左键点邻国展开整段前线    右键拖动划定一段",
            "line"=>_lineStart==0?"在友军陆地拖出防御线":"松开鼠标或点击终点，完成防御线",
            "guard"=>"左键点本国地区守备要地    Shift 加点可追加地区",
            "plan"=>"右键拖出目标线或点选城市    Enter 执行    Shift + Enter 黎明出击",
            "thrust"=>"从前线右键拖向纵深目标，集中突破",
            "phase"=>"点击或拖动添加后续目标    控制前段后转进    Backspace 撤回末段",
            "move"=>"左键指定目的地，向敌方移动将发起进攻",
            "attack"=>"点击交战国控制的地块进攻",
            "support"=>"点击相邻战场提供火力支援，胜利后留在原地",
            "land"=>"点选敌方港口准备登陆",
            _=>"右键移动或进攻    Ctrl + 右键支援    Shift + 右键追加"
        };
        bool allowed=true;
        if(_stageMove is {} edit)(text,allowed)=StageGuide(edit,extend);
        else if(_order!="phase" && (able.Length==0 || !split && troops.Any(u=>!CanRetask(u))))text="整编和海运中的部队不能立即接受新命令";
        else if(_order=="" && !extend && !query.Support && SelectedContact(troops) is {} contact)
            text=contact.Unopposed?"未遇守军   "+ApproachTime(contact)+"   点「查看推进」查看路线":
                "部队正在交火，点「查看战斗」可指挥或撤出";
        else if(target>0 && !_moving && !_selecting &&
            (_order!="" || _hoverSince<0 || _now-_hoverSince>.16))
        {
            if(query!=_lastQuery)
            {
                _lastAnswer=InspectFieldOrder(query,lead,able);
                _lastQuery=query;
            }
            text=_lastAnswer.Text;allowed=_lastAnswer.Allowed;
            var color=allowed?PlanGold:Red;
            if(_lastAnswer.Path is {Length:>0} path)
            {
                if(_order=="border")
                {
                    string enemy=_borderStart>0?_borderTarget:Game.FrontOpponent(Side,target)?.Tag??"";
                    if(!TraceFront(path,enemy,color,true))FrontStroke(path,color,true);
                }
                else if(_order=="guard")GuardMarks(path,color,true);
                else if(!DrawsFront)
                {
                    int start=extend?lead.Route.LastOrDefault(lead.At):lead.At;
                    var left=_map.Project(start);
                    foreach(int next in path)
                    {
                        var end=_map.Project(next);
                        if(left.DistanceTo(end)<1700 && (VisibleMap.HasPoint(left) || VisibleMap.HasPoint(end)))
                        {
                            var leg=Side.Hostile(Game.R(next).Control)?Red:color;
                            _pen.DrawDashedLine(left,end,Op(Black,.68f),4.4f,7,true,true);
                            _pen.DrawDashedLine(left,end,Op(leg,.94f),2.5f,7,true,true);
                        }
                        left=end;
                    }
                    if(VisibleMap.HasPoint(left))Ring(left.X,left.Y,12,color,2.25f);
                }
            }
        }
        if(_stageMove==null && able.Length>0 && able.Length<troops.Length)text=$"可调动 {able.Length} 军   "+text;
        bool active=_order!="" || _stageMove!=null;
        string count=$"{troops.Length} 军  {troops.Sum(a=>a.Divisions)} 师";
        Bevel(OrdersLeft,705,OrdersWidth,31,Op(Ink,.96f),allowed?Line:Rust);
        Box(OrdersLeft+2,707,4,27,allowed?active?Gold:Green:Red);
        LabelAt(OrdersLeft+13,710,count,15,Gold,113,_bold);
        LabelAt(OrdersLeft+123,710,text,15,allowed?Bone:Red,active?544:627);
        if(active)Right(OrdersLeft+OrdersWidth-11,711,"Esc 取消",14,Muted,_zh,76);
    }

    private FieldAnswer InspectFieldOrder(FieldQuery q,Army lead,Army[] group)
    {
        int target=q.Target;
        string name=AtName(target);
        var host=Game.Controller(target);
        bool friendly=Game.Friendly(Side,target),war=Side.Hostile(host.Tag);
        string Deployment(int places)
        {
            int formations=q.Support?group.Length:Game.DeploymentCount(group,places);
            string reserve=places>formations?$"    缺 {places-formations} 队":string.Empty;
            return $"{places} 格    "+(q.Support?"整编部署":formations>group.Length?$"展开为 {formations} 队    Ctrl 保持整编":"按原编组部署")+reserve;
        }
        if(q.Tool=="border")
        {
            var opponent=q.Start>0 && _borderTarget!=""?Game.C(_borderTarget):Game.FrontOpponent(Side,target);
            if(opponent==null)return new("请从共同陆地边界开始，或点选相邻国家",false);
            var cells=Game.FrontSector(Side,opponent,q.Start>0?q.Start:target,q.Start>0?target:0);
            if(cells.Length==0)return new("两端需要位于同一段可通行的国境线上",false);
            if(!q.Support && SelectedAdvance() is {} operation)
                return opponent.Tag==operation.Enemy?
                    new($"调整 #{operation.Id}   {cells.Length} 格    保留目标和出击时间    Ctrl 另设前线",true,cells):
                    new("请选择原对手的边界，或按住 Ctrl 另设前线",false);
            return new($"{opponent.Name}方向    {Deployment(cells.Length)}"+(q.Start==0?"    右拖缩短":""),true,cells);
        }
        if(q.Tool=="guard")
        {
            if(host!=Side)return new("区域防卫只能选本国控制的陆地",false);
            var previous=(_addingDistrict || q.Extend) && ActivePlan() is {Kind:"guard"} p?p.Anchors:[];
            int[] sites=Game.GuardSites(Side,[..previous,target],group.Length);
            return new($"{Map[target].DistrictName}   预计设 {sites.Length} 个哨位   Shift 可追加地区",true,sites);
        }
        if(q.Tool=="line")
        {
            if(!friendly)return new("防御线需要画在可通行的友军陆地上",false);
            if(q.Start<=0 || q.Start==target)return new($"防御线   {name}   拖到另一友军地块");
            var cells=Game.DefensiveLine(Side,q.Start,target);
            return cells.Count<2?new("防御线两端需要友方陆路相连",false):new($"防御线    {Deployment(cells.Count)}");
        }
        if(q.Tool is "plan" or "thrust" or "phase")
        {
            if((q.Tool=="phase" || q.Tool=="plan" && q.Extend) && ActivePlan() is {Offensive:true,Finished:<0} p)
                return host.Tag==p.Enemy?new($"第 {p.Completed+p.Following.Count+2} 段    {name}    控制前段目标后转进"):
                    new("请在当前对手控制的陆地上追加目标",false);
            if(Game.Allies(Side,host))return new("从己方阵地拖向目标，或在对方境内画线");
            if(q.Start>0 && !Game.Allies(Side,Game.Controller(q.Start)) && Game.Controller(q.Start)!=host)
                return new("目标线须位于同一个非盟国境内",false);
            return new($"{host.Name}   {name}   "+(war?"松手后 Enter 执行，Shift + Enter 黎明出击":"未交战，标绘后只集结"));
        }
        if(q.Tool=="land")
        {
            bool open=war && Game.R(target).Port>0 && group.All(a=>Game.R(a.At).Port>0);
            if(!open)return new("登陆须从己方港口出发，以敌方港口为目标",false);
            int hulls=group.Sum(Simulation.AssaultHulls);
            int transit=Game.AssaultDays(Side,lead.At,target);
            return transit>0?new($"{name}   需船 {hulls} 艘   航程约 {transit} 天"+(Side.Convoys<hulls?"   船只不足":""),Side.Convoys>=hulls):
                new("没有可用航路",false);
        }
        if(q.Tool=="support" || q.Tool=="" && q.Support && war && !q.Extend)
        {
            var local=group.Where(a=>Game.SupportRestriction(Side,a,target)==null).ToArray();
            if(local.Length==0)return new(Game.SupportRestriction(Side,lead,target)??"无相邻支援部队",false);
            string rest=local.Length==group.Length?"":$"    其余 {group.Length-local.Length} 军保留原令";
            return new($"{local.Sum(a=>a.Divisions)} 师支援 {name}    胜利后留守"+rest,true,[target]);
        }
        if(q.Tool=="attack" && !war)return new("请选择交战国控制的目标",false);
        if(!friendly && !war)return new($"{name}   缺少通行权，无法进入中立地区",false);
        if(war && group.Any(a=>a.Org<=.14 || a.Strength<=.08))
            return new($"{name}   可登记命令，部分部队须先恢复组织度或兵力",false);
        bool append=q.Extend && q.Tool=="";
        int start=append?lead.Route.LastOrDefault(lead.At):lead.At;
        if(append && lead.Order=="attack" && lead.Route.Count>0)
        {
            var extra=Game.ExtendAttack(Side,lead,target);
            if(!war || extra.Count==0 || group.Any(u=>u!=lead && u.Order=="attack" && Game.ExtendAttack(Side,u,target).Count==0))
                return new("请沿同一交战方的陆路追加进攻，避免折返或跨越他国",false);
            return new($"追加进攻 → {name}    续攻 {extra.Count} 格    原队列和行动时间保留",true,[..extra]);
        }
        if(start==target)return new($"{name}   部队已在此地或正在前往");
        if(war && !append && group.All(a=>Map[a.At].Adjacent.Contains(target)) &&
            Game.Estimate(Side,group.Select(a=>a.Id).ToArray(),target,out var battle).Ok && battle!=null)
            return new($"{name}   预计火力占比 {battle.Forecast:P0}   左键评估   右键进攻",true,[target]);
        var path=Game.CommandRoute(Side,start,target);
        if(path.Count==0)return new($"{name}   主选部队无合法进军路线，请检查陆路、港口和出击权限",false);
        int stamp=Math.Max(Game.TotalHours+1,lead.RestUntil*24);
        if(append)
        {
            stamp=Math.Max(stamp,lead.ExecuteAt);
            int at=lead.At;
            foreach(int step in lead.Route)
            {
                if(!Game.Friendly(Side,step))break;
                stamp=step==lead.To && at==lead.At?Math.Max(stamp,lead.ArrivesAt):
                    stamp+Game.LegHours(Side,lead,at,step);
                at=step;
            }
        }
        bool sea=false;GearLoss wear=default;
        int hostile=0;
        foreach(int next in path)
        {
            if(!Game.Friendly(Side,next)){hostile=next;break;}
            sea|=!Map[start].Adjacent.Contains(next);
            wear+=Game.MarchAttrition(Side,lead,start,next,incurred:wear);
            if(!Map[start].Adjacent.Contains(next))stamp=(stamp+23)/24*24;
            stamp=next==lead.To && start==lead.At?Math.Max(stamp,lead.ArrivesAt):
                stamp+Game.LegHours(Side,lead,start,next);
            start=next;
        }
        string kind=append?"追加":war?"进攻":sea?"海运":"行军";
        var label=$"主选约 {stamp-Game.TotalHours} 时"+(war?"接敌":"抵达");
        string risk=sea?"   需可用运力":wear.Tanks+wear.Trucks>=1?$"   车辆折损约 {wear.Tanks+wear.Trucks:0}":"";
        int depth=hostile>0?path.Count-path.IndexOf(hostile):0;
        string advance=depth>1?$"   首攻{AtName(hostile)}，逐格推进 {depth} 格":"";
        return new($"{kind} → {name}   {label}"+advance+risk,true,[..path]);
    }
}
