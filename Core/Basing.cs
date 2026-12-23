using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // A is the visiting country, B the host. Goods is either empty for the
    // movement of troops and supplies only, or the named opposing government.
    public static string BaseClause(Relation r)=>Name(r.A)+"驻"+Name(r.B)+
        (r.Goods==""?" · 仅通行与补给":" · 限对"+Name(r.Goods)+"作战");
    public bool HasStation(Country guest,Country host)
    {
        if(!host.Active || guest.Hostile(host.Tag))return false;
        foreach(var r in S.Agreements)
            if(r.Kind=="base" && r.A==guest.Tag && r.B==host.Tag && (r.Until<0 || r.Until>D))return true;
        return false;
    }
    public bool LaunchRight(Country guest,Country host,Country target)
    {
        if(!host.Active || guest==target || host==target || guest.Hostile(host.Tag) || Allies(host,target))return false;
        foreach(var r in S.Agreements)
            if(r.Kind=="base" && r.A==guest.Tag && r.B==host.Tag && r.Goods==target.Tag && (r.Until<0 || r.Until>D))
                return !Agreement(host.Tag,target.Tag,"pact") && !Agreement(host.Tag,target.Tag,"truce");
        return false;
    }
    private bool StagingFront(Country actor,Country target)
    {
        foreach(var r in S.Agreements)
            if(r.Kind=="base" && r.A==actor.Tag && r.Goods==target.Tag &&
                Contact(C(r.B),target) && LaunchRight(actor,C(r.B),target))return true;
        return false;
    }
    private void BaseRight(string guest,string host,string foe="")
    {
        if(!C(host).Active || !C(guest).Active || C(guest).Hostile(host) ||
            foe!="" && (!C(foe).Active || Allies(C(host),C(foe))))return;
        if(S.Agreements.Any(r=>r.Kind=="base" && r.A==guest && r.B==host && r.Goods==foe))return;
        S.Agreements.Add(new Relation{A=guest,B=host,Kind="base",Goods=foe,Start=D});
        _berthDay=-1;_networks.Clear();S.Revision++;
    }

    private void Cooperation(string leader,string member)
    {
        var a=C(leader);var b=C(member);
        if(a.Bloc=="")a.Bloc=a.Name+"协定";
        b.Bloc=a.Bloc;
        a.Trust[member]=Math.Max(62,a.Opinion(member));
        b.Trust[leader]=Math.Max(52,b.Opinion(leader));
        b.Decisions.Add("limited/"+leader);
        _networks.Clear();
    }

    private void Assure(string guarantor,string member)
    {
        var party=C(guarantor);
        if(!party.Guarantees.Contains(member))party.Guarantees.Add(member);
        C(member).Trust[guarantor]=Math.Max(33,C(member).Opinion(guarantor));
    }

    private bool Compatible(Country a,Country b)
    {
        if(!a.Active || !b.Active || a.Hostile(b.Tag) || a.Overlord!="" || b.Overlord!="" ||
           a.Bloc!="" && b.Bloc!="" && a.Bloc!=b.Bloc)return false;
        return !a.Rivals.Any(x=>Allies(C(x),b)) && !b.Rivals.Any(x=>Allies(C(x),a));
    }
    private bool ReviewRegionalAlliance(Country member,Country leader)
    {
        if(leader.Tag!="GER" || leader.Bloc!="轴心" || RulingParty(leader)!=2)return false;
        return member.Tag is "HUN" or "ROM" or "BUL" or "YUG" or "ITA";
    }
    private bool RegionalWarConsent(Country side,Country foe)
    {
        // A formal pact is not an automatic expeditionary order. Direct
        // attack on one of our own guarantees is a distinct commitment.
        if(side.Decisions.Contains("limited/GER") && Allies(side,C("GER")))
        {
            if(foe.Rivals.Any(tag=>side.Guarantees.Contains(tag) && Conflict(tag,foe.Tag)?.A==foe.Tag))return true;
            if(side.Tag=="ITA")return foe.Tag is "ENG" or "FRA" && Signed("intervention");
            if(side.Tag=="ROM")return foe.Tag=="SOV" && Signed("romrecall");
            if(side.Tag=="HUN")return foe.Tag=="SOV" && Signed("hunentry");
            if(side.Tag=="BUL")return false;
        }
        return true;
    }

    private void DisputePaid(Country a,Country b,int cool=180)
    {
        S.Pressures.Remove(a.Tag+"/"+b.Tag);a.Cooldown[b.Tag]=D+cool;
        if(a.Aim==b.Tag){a.Aim="";a.Pressure=0;}
    }

    private bool ReviewRegionalDemand(Country c,Country b,Interest best,Assessment choice)
    {
        if(RegionalConstraint(c,b,best)!="")
        {
            DisputePaid(c,b,28);return true;
        }
        return false;
    }

    private string RegionalConstraint(Country a,Country b,Interest aim)
    {
        if(a.Tag=="ITA" && RulingParty(a)==2 && b.Tag is "ALB" or "GRE")
            return "内阁正在评估亚得里亚海通牒、运输船和南翼驻军";
        if(a.Tag=="GER" && RulingParty(a)==2 && b.Tag=="YUG")
            return "南翼是否开战取决于贝尔格莱德的交涉和实际集结";
        if(a.Tag=="HUN" && b.Tag=="ROM" && C("GER").Active && !Declined("transylvania"))
            return "先争取边界仲裁";
        if(a.Tag is "HUN" or "ROM" && b.Tag=="SOV" && a.Decisions.Contains("limited/GER"))
            return "由本国内阁另行批准东线行动";
        if(aim.Kind=="recovery" && a.Tag=="ROM" && b.Tag is "HUN" or "BUL" &&
            (Signed("mission") || Allies(a,b)))return "军事保证约束了边界争端";
        return "";
    }
}
