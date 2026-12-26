using static IronFront.Core.Catalog;

namespace IronFront.Core;

// A live, read-only view of one formation. Next is an issued leg, never a
// guessed path through enemy territory. Hours refers to that leg, or to the
// current wait, and is -1 when the next change is not on a timer.
public sealed record ArmyOrderInfo(string Phase,string Reason,int Next,int Goal,int Hours,
    bool Moving,bool Fighting,bool Waiting);

public sealed partial class Simulation
{
    public ArmyOrderInfo DescribeOrder(Country side,Army u)
    {
        var plan=FormationPlan(u);
        int next=u.To!=0?u.To:u.Route.FirstOrDefault();
        int goal=u.Order switch
        {
            "attack" or "move"=>u.Route.LastOrDefault(u.Objective),
            "auto"=>u.Route.LastOrDefault(Posted(u,D)?u.Post:u.Front),
            "front" when plan!=null=>u.Front,
            _=>u.Objective
        };
        if(goal==0)goal=u.Route.LastOrDefault(u.To);
        ArmyOrderInfo Wait(string phase,string why,int hours=-1)=>new(phase,why,next,goal,hours,false,false,true);
        ArmyOrderInfo Post(string phase,string why)=>new(phase,why,0,goal,-1,false,false,false);
        int Until(int day)=>Math.Max(0,24*day-TotalHours);
        if(u.Retreat is {} r)
            return new(r.Diverted>0?"改道撤退":r.Forced?"溃退":"撤离中",
                $"抵达后整编至 {Format(u.RegroupUntil)}",r.To,r.To,r.ArrivesAt-TotalHours,true,false,false);
        if(u.Regrouping(D))return Wait("撤后整编","整编完成后才能调动",Until(u.RegroupUntil));
        if(u.Convoy is {Stranded:>0})return Wait("海运受阻","原定港口不可用，等待改道");
        if(u.Convoy is {} convoy)
            return new(convoy.Homebound?"返航":convoy.Beach!=""?"登陆航渡":"海运",
                "靠港后才能更改调令",u.To,goal,Math.Max(0,u.ArrivesAt-TotalHours),true,false,false);
        if(Encounter(u.Id) is {} e)
        {
            var member=e.Troops.Find(t=>t.Unit==u.Id && t.Left<0);
            bool support=member?.Role=="support",defend=member?.Role=="defend" || e.Defender==side.Tag;
            if(!defend && (u.Order=="auto" || goal==0))goal=e.To;
            if(e.Unopposed)
            {
                if(support)return new("支援待命","主攻部队尚未接敌，支援军留在原地",0,goal,-1,false,false,true);
                return new("推进中","尚未遇到守军",e.To,goal,ApproachHours(e)??-1,true,false,false);
            }
            string phase=defend?"阵地防御":support?"火力支援":e.Lead==u.Id?"主攻":"协同进攻";
            return new(phase,$"#{e.Id} {At(e.To)}"+(member is {Committed:0}?" · 战斗预备队":""),
                defend || support?0:e.To,goal,-1,false,true,false);
        }
        if(u.ExecuteAt>TotalHours)return Wait("定时待命","按约定时刻行动",u.ExecuteAt-TotalHours);
        if(u.Order=="land" && goal!=0)
        {
            if(u.ReadyDay>D)return Wait("登陆准备","等待部队完成装载",Until(u.ReadyDay));
            var reason=LandingCheck(side,u,u.At,goal,SeaControl(side,u.At,goal).control);
            return reason!=""?Wait("登陆受阻",reason):Wait("准备登船","午夜复查航线后出发",24-Hour);
        }
        if(Pinned(u.At) && (next!=0 || u.Executing))return Wait("受牵制","出发地遭到攻击");
        if(u.RestUntil>D && (next!=0 || u.Executing))return Wait("战后休整","休整后重新检查调令",Until(u.RestUntil));
        if(u.To!=0)
        {
            if(!Friendly(side,u.To))return Wait("道路中断","下一站已失去通行权");
            string motion=u.Duty switch
            {
                "relief"=>"驰援","recover"=>"前往休整地","returning"=>"归航集结","expedition"=>"增援盟军",
                _ when plan!=null=>u.Station!=u.Front?"沿线补位":"前往阵地",_=>"行军"
            };
            return new(motion,"前往"+At(u.To),u.To,goal,Math.Max(0,u.ArrivesAt-TotalHours),true,false,false);
        }
        if(next>0 && Friendly(side,next))
        {
            if(!Map[u.At].Adjacent.Contains(next))
                return Wait("等待登船","午夜检查运输船、航线与燃料",24-Hour);
            bool daily=u.Order is "auto" or "assist";
            return Wait("准备出发",daily?"午夜调动":"下个整点检查道路",daily?24-Hour:1);
        }
        if(u.Order=="support")
        {
            if(goal<=0 || Controller(goal).Tag!=u.Theatre)return Wait("支援中止","目标已易手，请重新下令");
            return Wait("支援待命",Pinned(goal)?"等待投入战斗":"等待主攻部队接敌");
        }
        if(u.Order=="attack")
        {
            if(next==0 || next!=u.Objective || Controller(next).Tag!=u.Theatre || !side.Hostile(u.Theatre))
                return Wait("道路中断","进攻路线或目标控制权已变化");
            if(!CanPush(u,D))return Wait("整顿兵力","组织度或兵力不足");
            if(!MayLead(side,u,Controller(next),next))return Wait("进攻受阻","检查出发地与进攻方向");
            return Pinned(next)?Wait("等待协同","目标已有战斗，等待加入"):Wait("准备进攻","下个整点复核目标",1);
        }
        if(plan!=null)
        {
            if(plan.Finished>=0)return Post("计划结束",plan.Note);
            if(plan.ContactLost)return Wait("战线中断","检查通行权与前线位置");
            if(u.Order=="front" || !plan.Offensive)
            {
                if(u.Front>0 && u.Front!=u.At)return Wait("等待部署","检查到阵地的道路与运力");
                if(plan.Kind=="thrust")return Post("侧翼警戒","掩护突破口");
                return Post(plan.Mode,"驻守指定阵地");
            }
            if(!plan.Running)return plan.Started>=0?Wait("暂停推进","恢复执行后继续推进"):
                Wait("计划待命","执行计划后发起进攻");
            if(plan.ExecuteAt>TotalHours)return Wait("定时待命","按计划时刻行动",plan.ExecuteAt-TotalHours);
            if(!side.Hostile(plan.Enemy))return Wait("等待开战","仍未与目标国交战");
            switch(CheckAdvance(side,u))
            {
                case Delay.CutOff:return Wait("退路已断","先打通补给线");
                case Delay.Supply:return Wait("等待补给","检查运力与随军储备");
                case Delay.Shells:return Wait("等待弹药","检查弹药生产和前线运力");
                case Delay.Rest:return Wait("整顿兵力","等待组织度、兵员或装备恢复");
                case Delay.Screen:return Post("掩护侧翼","保卫相邻部队的唯一退路");
                case Delay.Guard:return Wait("等待接应","派部队守住"+At(ExposedRoad(side,u.At)));
            }
            if(goal==0 || Controller(goal).Tag!=plan.Enemy)return Wait("调整目标","原目标已易手，等待重新分配");
            if(!plan.Line.Contains(u.At))
            {
                if(u.Front==u.At && ScreenRequired(side,u,plan.Id))return Post("掩护侧翼","留守推进路线");
                return Wait("等待部署","检查到前线的道路与运力");
            }
            if(!HostileBase(side,C(plan.Enemy),u.At) || !FacesObjective(u.At,goal))
                return Wait("道路中断","当前阵地无法通向目标");
            if(plan.Kind=="thrust")
            {
                if(u.At!=plan.Pivot && plan.Corridor.Contains(u.At))return Post("掩护侧翼","驻守突破走廊");
                if(plan.Breach>0 && Pinned(plan.Breach))return Wait("等待协同","突破部队正在行动");
                if(plan.Pivot==u.At && AwaitHandover(side,plan,u,0))
                    return Wait("等待接防","等后续部队守住"+At(u.At));
            }
            return Wait("等待协同","参照战线与相邻部队选择进攻方向");
        }
        if(u.Order is "plan" or "front")
        {
            if(!u.Executing)return Wait("计划待命","执行后按部署展开");
            if(u.Theatre=="")return Post("驻守前线","已抵达指定阵地");
            return side.Hostile(u.Theatre)?Wait("等待协同","等待参谋部复核战线"):Wait("等待开战","仍未与目标国交战");
        }
        if(u.Order=="auto")
        {
            if(InspectRecovery(side,u) is {} rest)return Wait(rest.Title,rest.Forecast,Until(rest.Review));
            if(u.Theatre!="" && Conflict(side.Tag,u.Theatre)?.For(side.Tag) is {NextSignal:>=0} op)
                foreach(var line in op.Fronts)
                foreach(var axis in line.Orders)
                    if(axis.State=="queued" && (axis.Lead==u.Id || axis.Support.Contains(u.Id)))
                        return new("等待信号",axis.Lead==u.Id?"按调令发起进攻":"支援主攻部队",axis.Lead==u.Id?axis.To:0,
                            axis.To,Math.Max(0,axis.Start-TotalHours),false,false,true);
            return Post(u.Duty switch
            {
                "guard"=>"守卫要地","reserve"=>"二线待命","bunker"=>"防线驻守","screen"=>"掩护侧翼",
                "mission"=>"协定驻军","relief"=>"接防","expedition"=>"增援盟军",_=>"自动调度"
            },"由参谋部调度");
        }
        return Post(u.Order=="assist"?"援外驻守":"坚守阵地","保持当前位置");
    }
}
