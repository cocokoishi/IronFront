using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // A is the visiting country, B the host. Goods is either empty for the
    // movement of troops and supplies only, or the named opposing government.
    public static string BaseClause(Relation r)=>Name(r.A)+"驻"+Name(r.B)+
        (r.Stations.Length==0?"":" · "+Map[r.Stations[0]].Name+(r.Stations.Length>1?$"等{r.Stations.Length}区":""))+
        (r.Goods==""?" · 仅通行与补给":" · 限对"+Name(r.Goods)+"作战");
    private static bool InGrant(Relation grant,int tile)=>tile==0 || grant.Stations.Length==0 || grant.Stations.Contains(Map[tile].Hub);
    public bool HasStation(Country guest,Country host,int at=0)
    {
        if(!host.Active || guest.Hostile(host.Tag) || at<0 || at>=Map.Length || at!=0 && Controller(at)!=host)return false;
        foreach(var r in S.Agreements)
            if(r.Kind=="base" && r.A==guest.Tag && r.B==host.Tag && (r.Until<0 || r.Until>D) && InGrant(r,at))return true;
        return false;
    }
    // Compile unrestricted access by country. Mark scoped grants separately,
    // so adjacent districts of the same administration do not inherit entry.
    private void CompileAccess(Country side,bool[] open,bool[] partial,bool passage)
    {
        Array.Clear(partial);
        foreach(var other in S.Countries.Values)open[other.Index]=Allies(side,other);
        foreach(var r in S.Agreements)
        {
            if(r.Until>=0 && r.Until<=D)continue;
            if(r.Kind=="base" && r.A==side.Tag && !side.Hostile(r.B))
            {
                if(r.Stations.Length==0)open[C(r.B).Index]=true;
                else partial[C(r.B).Index]=true;
            }
            if(!passage || r.Kind!="access")continue;
            if(r.A==side.Tag)open[C(r.B).Index]=true;
            else if(r.B==side.Tag)open[C(r.A).Index]=true;
        }
    }
    private bool MayPass(Country side,int at,bool[] open,bool[] partial)
    {
        var host=_holder[at];
        return open[host.Index] || partial[host.Index] && HasStation(side,host,at);
    }

    // Omitting the origin asks whether a commitment exists. A concrete
    // operation additionally requires the host to control its departure.
    public bool LaunchRight(Country guest,Country host,Country target,int at=0)=>
        (at==0 || at>0 && at<Map.Length && Controller(at)==host) && CombatGrant(guest,host,target,at);

    private bool CombatGrant(Country guest,Country host,Country target,int at)
    {
        if(!host.Active || guest==target || host==target || guest.Hostile(host.Tag) || Allies(host,target))return false;
        foreach(var r in S.Agreements)
            if(r.Kind=="base" && r.A==guest.Tag && r.B==host.Tag && r.Goods==target.Tag &&
                (r.Until<0 || r.Until>D) && InGrant(r,at))
                return !Agreement(host.Tag,target.Tag,"pact") && !Agreement(host.Tag,target.Tag,"truce");
        return false;
    }
    private bool StagingFront(Country actor,Country target)
    {
        foreach(var r in S.Agreements)
            if(r.Kind=="base" && r.A==actor.Tag && r.Goods==target.Tag && (r.Until<0 || r.Until>D) &&
                Contact(C(r.B),target) && LaunchRight(actor,C(r.B),target) &&
                (r.Stations.Length==0 || Border(C(r.B),target).Any(e=>InGrant(r,e.From))))return true;
        return false;
    }
    private void BaseRight(string guest,string host,string foe="",params int[] districts)
    {
        if(!C(host).Active || !C(guest).Active || C(guest).Hostile(host) ||
            foe!="" && (!C(foe).Active || Allies(C(host),C(foe))))return;
        if(S.Agreements.Any(r=>r.Kind=="base" && r.A==guest && r.B==host && r.Goods==foe && r.Stations.SequenceEqual(districts)))return;
        S.Agreements.Add(new Relation{A=guest,B=host,Kind="base",Goods=foe,Start=D,Stations=[..districts]});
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
        if(SinoJapaneseDemand(c,b,best,choice))return true;
        if(c.Tag=="GER" && best.Kind=="coerce" && b.Tag=="CZE")
        {
            c.PlanReason=OnTable("sudeten")?"等待布拉格答复":"等待边界会议和军事保障磋商";
            return true;
        }
        if(c.Tag=="GER" && b.Tag=="POL" && best.Kind=="corridor" && R(935).Owner=="POL" &&
           (OnTable("danzig") || Note("danzig")==null && ThreatensDanube() && Held("POL",935) &&
               (!C("CZE").Active || !FormerCession())))
        {
            c.PlanReason="先等待但泽港交涉结果";
            return true;
        }
        if(RegionalConstraint(c,b,best)!="")
        {
            DisputePaid(c,b,28);return true;
        }
        return false;
    }

    private string RegionalConstraint(Country a,Country b,Interest aim)
    {
        if(a.Tag=="JAP" && aim.Kind=="oil" && (HarbourCompromise() || OnTable("modus")))
            return "正在谈判或履行撤军条件，暂缓开辟新的南方战线";
        if(a.Tag=="GER" && aim.Kind is "strait" or "ore" && b.Tag is "DEN" or "NOR" && RulingParty(a)==2)
            return "北方港口由海峡交涉及明示的远征许可决定";
        if(a.Tag=="SOV" && aim.Kind=="security" && b.Tag is "LAT" or "LIT" or "EST")
            return "先取得基地协定并派遣驻军，再评估进一步控制的风险";
        if(a.Tag=="SOV" && b.Tag=="FIN" && aim.Kind=="buffer" && !Declined("karelia") && BalticPressure())
            return "先交涉卡累利阿地峡的边境交换";
        if(a.Tag=="FIN" && b.Tag=="SOV" && (Signed("helsinki") || Signed("karelia") || LostDistrict(a,"SOV")))
            return "有实际失地时由独立内阁决定是否再度动员";
        if(a.Tag=="GER" && b.Tag=="CZE" && aim.Kind=="coerce" &&
            (RulingParty(a)!=2 || FormerCession() || Declined("sudeten")))
            return "中欧边界已转入独立谈判";
        if(a.Tag=="GER" && b.Tag=="POL" && aim.Kind=="corridor")
        {
            if(Signed("danzig") && Held("GER",935))return "港口争端已经解决";
            if(FormerCession() && C("CZE").Active && !Settled("prague") && !Settled("green") &&
                !Settled("bratislava") && !a.AtWar && (Note("sudeten")?.Closed??-1000)>D-200)
                return "捷方仍在重组，须评估南侧防务";
        }
        if(aim.Kind=="recovery" && (a.Tag=="CZE" && FormerCession() ||
            a.Tag=="LIT" && b.Tag=="GER" && Signed("memel") ||
            a.Tag=="FRA" && b.Tag=="VIC" && Signed("armistice")))return "现有划界条款限制军事追索";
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
