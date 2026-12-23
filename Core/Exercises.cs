using System.Text.Json.Serialization;
using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed record ExerciseBrief(string Key,string Title,string Task,string Player,string Rival,
    string Objective,int Duration,int Photo,string Hint);
public sealed class FieldExercise
{
    public string Key="",Side="",Enemy="",Result="";
    public int Goal,Until,End=-1,Lead,Support,Reserve;
    public double Losses;
    public int Rescued;
    public bool Flanked,Reinforced,Planned,Escorted;
    [JsonIgnore] public ExerciseBrief Brief=>Simulation.Exercises[Key];
    [JsonIgnore] public bool Passed=>Result=="success";
    [JsonIgnore] public bool Finished=>End>=0;
    [JsonIgnore] public bool Bonus=>Key switch {"assault"=>Flanked,"defense"=>Reinforced,"channel"=>Rescued==2 && Escorted,_=>Planned};
}

public sealed partial class Simulation
{
    // Short, openly hypothetical teaching positions. The main campaign has
    // no reference to these starting armies or deadlines. After setup all
    // movement, attrition, AI and victories go through the usual day tick.
    public static readonly IReadOnlyDictionary<string,ExerciseBrief> Exercises=new[]{
        new ExerciseBrief("assault","通县 · 协同进攻","从北平攻击通县，南苑部队可从侧翼提供火力。","CHI","EHB",
            "通县",18,28,"学会选择、进攻和支援。支援部队原地提供火力，胜利后仍会驻守南苑。"),
        new ExerciseBrief("defense","北平 · 守城增援","守住北平，及时从侧后方调来预备队。","CHI","EHB",
            "北平",21,8,"查看守军组织度和进度，利用固守指令拖延进攻。先派预备队，再考虑反击。"),
        new ExerciseBrief("advance","波兹南 · 标绘突破","集中装甲与步兵，突破前沿，控制波兹南。","GER","POL",
            "波兹南",36,2,"将多支部队编入计划，积蓄准备度。按 Enter 执行或暂停，观察前线的实际推进。"),
        new ExerciseBrief("channel","敦刻尔克 · 撤离","五天内让两支守军在英国本土靠泊。为船队派出护航可获得额外评价。","ENG","GER",
            "敦刻尔克",5,4,"先派舰队护航。推进一天，在「调集增援」中下令登船，跟随船队靠港。")
    }.ToDictionary(d=>d.Key);

    public static Simulation Practice(string code,int seed=1936)
    {
        var brief=Exercises[code];
        var sim=new Simulation(seed,brief.Player);
        var state=sim.S;
        var own=sim.C(brief.Player);var rival=sim.C(brief.Rival);
        int goal=Find(brief.Objective);
        var drill=state.Exercise=new FieldExercise{Key=code,Side=own.Tag,Enemy=rival.Tag,
            Goal=goal,Until=brief.Duration};
        foreach(var country in state.Countries.Values)
        {
            country.Auto=country==rival;
            country.NextInitiative=Math.Max(country.NextInitiative,brief.Duration+5);
        }
        foreach(var country in new[]{own,rival})
        {
            country.Armies.Clear();country.Training=.74;country.Readiness=.92;
            country.Mobilized=0;country.Reserves=120000;country.Guns=32000;
            country.Aircraft=country.Crews=0;country.AirMission="reserve";country.SeaMission="reserve";
            country.Power=105;country.CommandPower=50;country.Planning=.66;
            country.Recruits.Clear();country.NextPlan=brief.Duration+1;
        }
        Army Deploy(Country side,string type,int divisions,int tile,string name,double dig=0)
        {
            var u=sim.Raise(side,type,divisions,tile);
            u.Name=name;u.Strength=.94;u.Org=.92;u.Dig=dig;u.Order=side==own?"hold":"auto";
            u.Supply=sim.SupplyAt(side,tile);
            side.Mobilized+=u.Men;
            return u;
        }
        if(code=="assault")
        {
            drill.Lead=Deploy(own,"infantry",3,Find("北平"),"北平支队").Id;
            drill.Support=Deploy(own,"infantry",2,Find("南苑"),"南苑支队").Id;
            drill.Reserve=Deploy(own,"motor",2,Find("丰台"),"机动预备队").Id;
            own.Technologies.Add("engineer");
            own.Technologies.Add("infantry");
            Deploy(rival,"infantry",2,goal,"通县守备队",.20);
            sim.OpenWar(own,rival,"战术演练 · 协同进攻",false);
        }
        else if(code=="defense")
        {
            drill.Lead=Deploy(own,"infantry",2,goal,"城防支队",.57).Id;
            drill.Support=Deploy(own,"infantry",3,Find("南苑"),"南苑预备队").Id;
            drill.Reserve=Deploy(own,"motor",2,Find("卢沟桥"),"西郊机动队").Id;
            var east=Deploy(rival,"infantry",5,Find("通县"),"东路纵队");
            var north=Deploy(rival,"infantry",4,Find("顺义"),"北路纵队");
            sim.OpenWar(rival,own,"战术演练 · 守城增援",false);
            sim.Direct(rival,east.Id,"attack",goal);sim.Direct(rival,north.Id,"attack",goal);
        }
        else if(code=="channel")
        {
            int home=Find("多佛");
            sim.Transfer(goal,own.Tag);
            var cordon=Map[goal].Adjacent.ToArray();
            foreach(int id in cordon)sim.Transfer(id,rival.Tag);
            foreach(var side in sim.Active)sim.ReturnForces(side);
            sim.R(goal).Port=sim.R(home).Port=4;
            own.Convoys=18;own.Fuel=3200;own.SeaMission="reserve";own.SeaAccess=1;
            own.Ships=78;rival.Ships=18;
            drill.Lead=Deploy(own,"infantry",3,goal,"港区守备队",.31).Id;
            drill.Support=Deploy(own,"motor",2,goal,"运输支队",.14).Id;
            drill.Reserve=Deploy(own,"infantry",1,home,"多佛接应队",.29).Id;
            var armor=Deploy(rival,"armor",3,cordon[0],"装甲先遣队");
            var foot=Deploy(rival,"infantry",5,cordon[^1],"沿岸突击群");
            sim.OpenWar(rival,own,"战术演练 · 港口撤离",false);
            sim.SetNavalTask(rival,"raid",0,Oceans.Harbor[goal]);
            sim.Direct(rival,armor.Id,"attack",goal);
            sim.Direct(rival,foot.Id,"support",goal);
        }
        else
        {
            var edge=sim.Border(own,rival).Where(l=>sim.Connected(l.From,own.Capital)).MinBy(l=>Distance(l.To,goal));
            var lines=sim.Border(own,rival).Select(e=>e.From).Distinct().Where(i=>sim.Connected(own.Capital,i))
                .OrderBy(i=>Distance(i,edge.From)).ToArray();
            drill.Lead=Deploy(own,"armor",3,lines[0],"第一装甲纵队").Id;
            drill.Support=Deploy(own,"motor",3,lines[1],"先遣摩托团").Id;
            drill.Reserve=Deploy(own,"infantry",4,lines[2],"后续步兵群").Id;
            Deploy(rival,"infantry",2,goal,"铁路警备队",.16);
            Deploy(rival,"militia",1,edge.To,"边境警戒队");
            sim.OpenWar(own,rival,"战术演练 · 标绘突破",false);
        }
        InitialMagazines(own);InitialMagazines(rival);
        sim.UpdateIndustry(own);sim.UpdateIndustry(rival);
        var dispatch=sim.Report("local",own.Tag,rival.Tag,goal,"本局为独立的参谋部假想演习。"+brief.Task+" "+brief.Hint,severity:2);
        dispatch.Title="战术演练 · "+brief.Title;
        state.History.Clear();sim.MonthlyRecord();
        sim.Validate();
        return sim;
    }

    private void JudgeExercise()
    {
        if(S.Exercise is not {Finished:false} drill)return;
        var side=C(drill.Side);
        drill.Losses=side.Losses;
        drill.Planned|=S.FieldPlans.Any(p=>p.Tag==side.Tag && p.Started>=0 && p.Goals.Contains(drill.Goal));
        drill.Reinforced|=side.Armies.Any(u=>u.Id!=drill.Lead && u.At==drill.Goal);
        drill.Flanked|=S.Battles.Concat(S.BattleReports).Any(b=>b.Attacker==side.Tag && b.To==drill.Goal &&
            b.Directions>=2 && b.Troops.Any(t=>t.Role=="support" && t.Committed>0));
        bool held=Controller(drill.Goal)==side;
        bool defend=drill.Key=="defense";
        if(drill.Key=="channel")
        {
            drill.Escorted|=side.SeaMission=="escort" && TargetSea(side)?.Id==Oceans.Harbor[drill.Goal] &&
                side.Armies.Any(u=>u.Convoy is {Evacuating:true} && side.FleetShare[u.Convoy.Zone]>0);
            drill.Rescued=side.Armies.Count(u=>(u.Id==drill.Lead || u.Id==drill.Support) && !u.Afloat &&
                Map[u.At].Tag==side.Tag && Connected(side.Capital,u.At) && Controller(u.At)==side);
            if(drill.Rescued<2 && D<drill.Until && side.Active)return;
            drill.Result=drill.Rescued==2 && side.Active?"success":"failure";
        }
        else
        {
            if(D<drill.Until && side.Active && held==defend)return;
            drill.Result=held && side.Active?"success":"failure";
        }
        drill.End=D;
        var notice=Report("local",side.Tag,drill.Enemy,drill.Goal,
            $"演练用时 {D} 天，损失 {drill.Losses:N0} 人。"+(drill.Bonus?"完成了协同任务。":"尚有协同任务未完成。"),severity:2);
        notice.Title=(drill.Passed?"目标达成 · ":"演练结束 · ")+drill.Brief.Title;
    }
}

public sealed partial class Desk
{
    private Reply ExerciseDesk()
    {
        string request=Key(1);
        if(request is "list" or "")
            return Reply.Yes(string.Join("\n",Simulation.Exercises.Values.Select(k=>
                $"{k.Key}   {k.Title}   {k.Duration} 天   {k.Task}")),Simulation.Exercises.Values);
        if(request!="status")
        {
            if(!Simulation.Exercises.ContainsKey(request))return Reply.No("可选 assault / defense / advance / channel");
            Game=Simulation.Practice(request,Number(2,int.MinValue,int.MaxValue,1936));
        }
        if(S.Exercise is not {} current)return Reply.No("这不是战术演练局");
        return Reply.Yes($"{current.Brief.Title} · {current.Brief.Task}   目标 {current.Goal}\n"+
            $"主力 #{current.Lead}   支援 #{current.Support}   预备 #{current.Reserve}   剩余 {Math.Max(0,current.Until-Game.D)} 天"+
            (current.Finished?current.Passed?" · 已达成":" · 演练未通过":""),
            new{current,brief=current.Brief,remaining=Math.Max(0,current.Until-Game.D),current.Passed,current.Bonus});
    }
}

