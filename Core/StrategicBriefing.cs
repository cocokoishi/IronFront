namespace IronFront.Core;

public sealed record CampaignBurden(int Ready,int Free,int Fronts,int FuelDays,double MilitaryHulls,
    double TransportHulls,double OtherHulls,double Fatigue,double Supply)
{
    public string Summary=>$"可战 {Ready} 师，未被牵制 {Free} 师，交战对象 {Fronts} 个。"+
        $"到货 {Supply:P0}，疲劳 {Fatigue:0.#}，燃料按当前消耗可用{(FuelDays>=365?"一年以上":FuelDays+" 天")}。"+
        $"运输船用于军需 {MilitaryHulls:0.#} 艘、载兵 {TransportHulls:0.#} 艘，余 {OtherHulls:0.#} 艘供其他货运";
}

public sealed partial class Simulation
{
    public CampaignBurden Burden(Country c)
    {
        var (ready,free,_,_)=StrategicReserve(c);
        double ships=MilitaryConvoys(c);
        return new CampaignBurden(ready,free,c.Rivals.Count,(int)Math.Min(365,c.Fuel/Math.Max(1,c.Consumption)),
            ships,CommittedHulls(c),Math.Max(0,c.Convoys-ships),c.Fatigue,c.Supply);
    }
}

public sealed partial class Desk
{
    private Reply ExplainStrategy(Country c)
    {
        if(!Game.SharesGround(c))
        {
            var publicClaims=Simulation.Interests.Where(g=>g.Actor==c.Tag)
                .Select(g=>new {g.Target,Reason=g.Motive}).ToArray();
            var view=Game.Intelligence(Me,c);
            string ties=c.Bloc==""?"未加入阵营":$"属于{c.Bloc}";
            string publicPlan=c.AtWar?"与"+string.Join("、",c.Rivals.Select(t=>Game.C(t).Name))+"交战":"目前未参战";
            string explanation=$"{ties}。根据{view.Evidence}，陆军约 {view.Divisions.Display} 师。"+
                (publicClaims.Length==0?"没有公开领土主张":"公开利益包括"+string.Join("、",publicClaims.Select(i=>i.Reason)));
            return Reply.Yes($"{c.Name} · {publicPlan}。{explanation}",
                new{Plan=publicPlan,Aim="",PlanReason=explanation,Pressure=(double?)null,LastAction="",
                    operations=Array.Empty<object>(),alternatives=publicClaims,publicOnly=true,intelligence=view});
        }
        var options=Game.Assess(c);
        var burden=Game.Burden(c);
        var lines=new List<string>{$"{c.Name} · {(c.Plan==""?"等待内阁评估":c.Plan)}"};
        if(c.PlanReason!="")lines.Add(c.PlanReason);
        lines.Add(burden.Summary);
        if(options.FirstOrDefault(o=>o.Target==c.Aim)?.Forecast is {} planned)
            lines.Add("行动测算 · "+planned.Summary);
        foreach(var choice in options.Where(o=>o.Target!=c.Aim).Take(3))
            lines.Add($"{Game.C(choice.Target).Name} · 净收益 {choice.Value:0.#} · {choice.Reason}");
        return Reply.Yes(string.Join("\n",lines),new{c.Plan,c.Aim,c.PlanReason,c.Pressure,c.LastAction,
            operations=Game.OperationsOf(c),alternatives=options,burden,publicOnly=false});
    }
}
