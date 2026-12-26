using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private (Engagement Battle,Country Side,int Stamp,int Revision) _exitStamp;
    private LandExit[] _roadsOut=[];
    private int _exitChoice;
    private PortExit? _emergencyLift;

    private void DepartureOrders(Engagement battle)
    {
        var stamp=(battle,Side,Game.TotalHours,S.Revision);
        if(_exitStamp!=stamp)
        {
            int keep=_exitStamp.Battle==battle?_roadsOut.ElementAtOrDefault(_exitChoice)?.To??0:0;
            _roadsOut=Game.RetreatRoutes(Side,battle.To);
            _emergencyLift=_roadsOut.Length==0 && Map[battle.To].Port?Game.SeaExit(Side,battle.To):null;
            _exitChoice=Math.Max(0,Array.FindIndex(_roadsOut,r=>r.To==keep));_exitStamp=stamp;
        }
        if(_roadsOut.Length==0)
        {
            Section(Left,721,Pane,"陆路已断");
            var sea=_emergencyLift;
            if(sea is {Available:true})
            {
                Small(Left,765,$"撤至{AtName(sea.To)}   {sea.Ships} 艘运输船   约 {sea.Days} 天",Gold,Pane);
                Button(Left,813,Pane,48,"从港口撤离",Player==null?null:()=>RunFor($"breakoff {battle.To} {sea.To}"),
                    sea.Summary,active:true,glyph:"prev");
            }
            else
            {
                Para(Left,759,Pane,sea?.Issue??"周边没有共同参战的友军阵地。守军耗尽组织度后，阵地失守将使他们被俘。",15,Muted,2);
                Button(Left,813,Pane,48,"查看解围方向",()=>InspectPocket(battle.To),glyph:"target");
            }
            return;
        }
        var route=_roadsOut[_exitChoice];
        int count=_roadsOut.Length;
        void Cycle(int step)
        {
            _exitChoice=(_exitChoice+count+step)%count;
            CenterOn(_roadsOut[_exitChoice].To);
        }
        Button(Left,717,41,38,"",count>1?()=>Cycle(-1):null,"上一条退路",glyph:"prev");
        Button(Left+47,717,316,38,(_exitChoice==0?"建议退路    ":"备选退路    ")+AtName(route.To),
            ()=>CenterOn(route.To),route.Summary,size:16);
        Button(Left+369,717,41,38,"",count>1?()=>Cycle(1):null,"下一条退路",glyph:"next");
        LabelAt(Left+1,762,$"行军 {route.Hours} 时    整编 {route.Gather} 天    掩护 {route.Cover:P0}",16,Paper,324);
        Right(End,763,$"{_exitChoice+1} / {count}",15,Muted,_mono);
        string risk=route.Late?$"按当前进度，敌军或将在约 {route.BreachHours} 小时后先到":
            route.Outlets==0?"原阵地失守后，接收地将无后续陆路可走":
            route.Pinned?"接收地交火中，退路有被截断的危险":
            route.Stocks<route.Days?"部分部队的随军储备可能在抵达前耗尽":
            route.Outlook+(route.Edges>0?$"   邻近 {route.Edges} 处敌区":"");
        Small(Left+1,787,risk,route.Pinned || route.Outlets==0?Red:Gold,Pane-2);
        Button(Left,818,Pane,43,$"撤出当地全部守军    {route.Divisions} 师",
            Player==null?null:()=>RunFor($"breakoff {battle.To} {route.To}"),
            route.Summary+"\n只撤出本国部队，盟军仍由其本国指挥。",true,"prev",16);
    }

    private Engagement? WithdrawalBattle(Army u)
    {
        if(u.Retreat is {} r)
            return S.Battles.Find(b=>b.Id==r.Battle)??S.BattleReports.FindLast(b=>b.Id==r.Battle);
        bool Arrived(Engagement b)=>b.Retreats.Any(x=>x.Unit==u.Id && x.Arrival+x.Gather==u.RegroupUntil);
        return S.Battles.Find(Arrived)??S.BattleReports.FindLast(Arrived);
    }

    private void WithdrawalSheet(Army u)
    {
        var r=u.Retreat;
        var log=r??WithdrawalBattle(u)?.Retreats.LastOrDefault(x=>x.Unit==u.Id);
        Section(Left,361,Pane,UnitTask(u),"#"+u.Id);
        LabelAt(Left+1,397,r!=null?AtName(u.From)+"   →   "+AtName(u.To):AtName(u.At)+"   ·   就地整编",18,Paper,Pane-4,_bold);
        int start=r!=null?u.DepartedAt:log?.ArrivesAt??u.LastMoved*24;
        int end=r!=null?u.ArrivesAt:u.RegroupUntil*24;
        double done=Math.Clamp((double)(Game.TotalHours-start)/Math.Max(1,end-start),0,1);
        LabelAt(Left+1,428,$"预计 {Simulation.AtHour(end)} "+(r!=null?"抵达":"恢复指挥"),15,Muted,278);
        Right(End,428,$"剩余 {end-Game.TotalHours} 小时",15,Gold,_bold,127);
        Meter(Left+1,458,Pane-2,10,done,r!=null?Gold:Green);
        string status=r==null?"接收地正在收拢部队":r.Caught>0?"遭到敌军追击":r.Pursuer>0?$"追兵接近   {Simulation.AtHour(r.PursuitAt)[5..]}":
            !Game.Friendly(Side,r.To)?"接收地已失守":r.Diverted>0?"原撤退路线被截断":"途中依靠随军储备";
        bool danger=r!=null && (r.Pursuer>0 || !Game.Friendly(Side,r.To));
        LabelAt(Left+1,485,status,16,danger?Red:Paper,284,_bold);
        Right(End,485,log!=null?$"掩护 {log.Cover:P0}":"",15,Muted,_zh,118);
        if(log!=null)
        {
            Small(Left+1,516,$"撤退途中损失约 {log.Losses:N0} 人",Muted,Pane-2);
            Small(Left+1,541,log.Materiel.Text,Muted,Pane-2);
        }
        Rule(Left,573,Pane);
        LabelAt(Left+1,587,$"随军储备 {u.Stocks:0.0} 天",16,u.Stocks<1?Red:Bone,190);
        Right(End,587,$"组织度 {u.Org:P0}",16,Bone,_zh,171);
        Small(Left+1,617,$"预计 {Format(u.RegroupUntil)} 整编完毕，可重新接令。",Gold,Pane-2);
    }

    private void WithdrawalActions(Army[] units)
    {
        var busy=units.Where(u=>u.Withdrawing(S.Day)).ToArray();
        var u=busy[0];int goal=u.Retreat==null?u.At:u.To;
        var battle=WithdrawalBattle(u);
        Button(Left,664,201,42,"定位接收地",()=>CenterOn(goal),AtName(goal),glyph:"target",size:16);
        Button(Left+209,664,201,42,"查看原战场",battle==null?null:()=>BattleView(battle.Id),
            "查看撤退前的战斗与伤亡",glyph:"army",size:16);
        string detail=busy.Length==1?"撤退和整编期间无法下达调令。抵达次日起，有余力的队伍可阻滞敌军，整编完毕才投入战斗。":
            $"选中部队中有 {busy.Length} 军正在撤退整编，预计 {Format(busy.Max(a=>a.RegroupUntil))} 全部恢复。";
        Para(Left+2,726,Pane-4,detail,16,Muted,3);
        if(units.Any(CanRetask))
            Button(Left,812,Pane,49,"仅选择可调动部队",()=>SelectForces(units.Where(CanRetask).Select(a=>a.Id)),glyph:"army");
        else Button(Left,812,Pane,49,"查看接收地补给",()=>OpenSupplies(goal,true),"检查撤退方向的运输能力",glyph:"truck");
    }
}
