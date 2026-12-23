namespace IronFront.Core;

public sealed record Proposal(string Action,int Cost,int Relation,string Constraint,string Effect,int Days=0)
{
    public bool Available=>Constraint=="";
    public string Hint=>string.Join("\n",new[]{Cost>0?$"需要 {Cost} 政治点":"",
        Relation>0?$"对方关系需达到 +{Relation}":"",Effect,Constraint}.Where(s=>s!=""));
}

public sealed partial class Simulation
{
    public static readonly string[] ForeignActions=["improve","guarantee","ally","pact","access","embargo","justify"];

    // The dossier, CLI and cabinet all use the same eligibility and prices.
    // Reading a proposal must never roll a die or reserve political power.
    public Proposal Consider(Country side,Country other,string action,bool forced=false)
    {
        bool exempt=forced || S.FreeDiplomacy;
        int price=action switch
        {
            "improve"=>24,"embargo"=>35,_ when exempt=>0,
            "ally"=>70,"guarantee"=>48,"pact"=>38,"justify"=>45,_=>0
        };
        int relation=exempt?0:action switch{"ally"=>45,"pact"=>20,"access"=>32,_=>0};
        int wait=action=="justify"?Math.Clamp((int)(150-S.Tension*.78-side.Support*.42),24,140):0;
        string intent=action switch
        {
            "improve"=>"对方看法 +18，我方 +12，上限为 +100",
            "pact"=>"540 天内双方承诺互不侵犯",
            "ally"=>"加入同一个阵营，共同防御和通行",
            "guarantee"=>"对方遇袭时收到参战请求",
            "access"=>"取得双向军事通行权，不能从中立区发动进攻",
            "embargo"=>"停止石油供应，对方看法降至 -80，紧张度 +5",
            "justify"=>$"预计准备 {wait} 天，完成后手动宣战",
            _=>""
        };
        string reason=side==other || !side.Active || !other.Active?"请选择两个仍然独立指挥的政权":
            side.Hostile(other.Tag)?"双方正在交战":action switch
        {
            "improve" when other.Opinion(side.Tag)>=100 && side.Opinion(other.Tag)>=100=>"互信已达上限",
            "pact" when Agreement(side.Tag,other.Tag,"pact")=>"条约已生效",
            "guarantee" when side.Guarantees.Contains(other.Tag)=>"已提供保障",
            "ally" when Allies(side,other)=>"已是盟友",
            "ally" when side.Bloc!="" && other.Bloc!=""=>"分属不同阵营",
            "ally" when Active.Any(c=>c.Bloc!="" && (c.Bloc==side.Bloc || c.Bloc==other.Bloc) &&
                (side.Hostile(c.Tag) || other.Hostile(c.Tag)))=>"阵营中有交战方",
            "access" when Agreement(side.Tag,other.Tag,"access")=>"已有通行权",
            "access" when Allies(side,other)=>"盟友自动通行",
            "embargo" when RestrictsOil(side,other)=>"本国已停止供油",
            "embargo" when Extraction(side,"oil")<30=>"石油产能需 30",
            "justify" when !MayFight(side,other)=>"同盟或条约限制",
            "justify" when S.Orders.Any(o=>o.Side==side.Tag && o.Target==other.Tag)=>"已有战争准备",
            _ when intent==""=>"未知外交提案",
            _ when price>side.Power=>$"需要 {price} 政治点",
            _ when relation>0 && other.Opinion(side.Tag)<relation=>$"关系需 +{relation}",
            _=>""
        };
        return new(action,price,relation,reason,intent,wait);
    }

    public Result Access(Country a,Country b)
    {
        var proposal=Consider(a,b,"access");
        if(!proposal.Available)return Result.No(proposal.Constraint);
        S.Agreements.Add(new Relation{A=a.Tag,B=b.Tag,Start=D,Kind="access"});
        return Result.Yes("获得双向军事通行权");
    }
}
