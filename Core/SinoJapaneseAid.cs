using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    private sealed record AidProgramme(string Source,string Goods,double Rate,AidRelay Path);
    private static class ChinaAid
    {
        internal static readonly AidProgramme North=new("SOV","guns",28,
            new("northwest","西北公路",0,[322,862,859,861,927,926,693],["SIK","XSM"],.41));
        internal static readonly AidProgramme South=new("USA","trucks",1,
            new("burmaroad","滇缅公路",1298,[1298,1299,918,914,913,912,627],["RAJ","YUN"],.50));
        internal static readonly string[] Keys=["xinjiangpass","hexipass","northwestaid",
            "yunnanpass","rangoonpass","burmapass","burmatrucks"];
    }

    private static bool ChinaAidIssue(string key)=>key is "xinjiangpass" or "hexipass" or "northwestaid" or
        "yunnanpass" or "rangoonpass" or "burmapass" or "burmatrucks";

    private static AidProgramme Programme(string key)=>key is "xinjiangpass" or "hexipass" or "northwestaid"?
        ChinaAid.North:ChinaAid.South;

    private bool TransitApproved(AidProgramme loan,War war,string donor)
    {
        bool Approved(string key)=>Note(key) is {State:NoteStatus.Signed} n && n.Closed>=war.Start;
        if(loan==ChinaAid.North)return Approved("xinjiangpass") && Approved("hexipass");
        var india=C("RAJ");
        return Approved("yunnanpass") && Approved("rangoonpass") &&
            (india.Overlord=="" || india.Overlord=="ENG" && Approved("burmapass") && C("ENG").Active &&
            !C("ENG").Hostile("CHI") && !C("ENG").Hostile(donor));
    }

    // This is the political whitelist only. The freight ledger checks the
    // exact occupied fields, ports, damage and shipping quotas on every trip.
    partial void ChineseRelays(Country source,Country target,List<AidRelay> routes)
    {
        if(target.Tag!="CHI" || source.Tag is not ("USA" or "SOV" or "ENG") || Conflict("CHI","JAP") is not {} war)return;
        var programme=source.Tag=="SOV"?ChinaAid.North:ChinaAid.South;
        if(!TransitApproved(programme,war,source.Tag))return;
        string offer=programme==ChinaAid.North?"northwestaid":"burmatrucks";
        if(source.Tag==programme.Source && Note(offer) is {State:NoteStatus.Declined} refusal &&
            refusal.Closed>=war.Start)return;
        var path=programme.Path;
        routes.Add(path with {Stops=[..path.Stops],Permits=[..path.Permits]});
    }

    private NegotiatingPosition ChinaAidTerms(Negotiation t)
    {
        var china=C("CHI");var aid=Programme(t.Key);
        var supplier=C(aid.Source);var host=C(t.To);
        int station=t.Key switch
        {
            "xinjiangpass"=>859,"hexipass"=>927,"yunnanpass"=>912,"rangoonpass" or "burmapass"=>1298,
            _=>aid.Path.Stops[^1]
        };
        NegotiatingPosition Wait(string why)=>new(why,"",station,[]);
        if(Conflict("CHI","JAP") is not {} war || !supplier.Active || supplier.Hostile("CHI"))
            return Wait("当前没有可支持的中国战场");
        if(t.From==china.Tag)
        {
            if(host.Hostile(aid.Source) || host.Hostile("CHI") || !host.Active)return Wait("中转地与运输一方交战");
            if(t.Key=="burmapass")
            {
                if(C("RAJ").Overlord!="ENG" || !Signed("rangoonpass") || !Signed("yunnanpass"))
                    return Wait("先由云南和仰光方面核准接卸与转运");
            }
            else if(!Held(host.Tag,station))return Wait("中转当局已经失去关键站点");
            if(t.Key=="rangoonpass" && (R(station).Port==0 || R(station).Damage>.65 || Pinned(station)))
                return Wait("仰光港未能接卸船货");
            return new("",$"{At(station)}列入{aid.Path.Name}的中转安排，仅限援助货物，不授予驻军或借道进攻的权利。",station,[]);
        }
        if(!TransitApproved(aid,war,aid.Source))return Wait("沿途尚有未批准的中转许可");
        if(S.Agreements.Any(r=>r.Kind=="aid" && r.A==aid.Source && r.B=="CHI" && r.Goods==aid.Goods))
            return Wait("已有同种物资的援助合同，不能重复承诺");
        var shipment=QuoteRelay(supplier,china,aid.Goods,aid.Rate,aid.Path);
        if(supplier.Stock(aid.Goods)<aid.Rate || shipment is not {Received:>0})
            return Wait("目前无法启运。"+(shipment?.Status??"供货方或线路不可用"));
        string itinerary=string.Join(" → ",aid.Path.Stops.Select(At));
        return new("",$"{itinerary}。按现有条件每日可装 {shipment.Loaded:0.##}、送达约 {shipment.Received:0.##} 单位"+
            $"{Goods(aid.Goods)}，占用运输船约 {shipment.Hulls:0.#} 艘。实际到货随沿途状况变化。",station,[]);
    }

    private (bool Yes,string Why) ChinaAidInitiative(Negotiation t)
    {
        var actor=C(t.From);var china=C("CHI");
        if(actor==china)return (true,"争取多条彼此独立的海外及内陆补给线");
        var aid=Programme(t.Key);
        var war=Conflict("CHI","JAP");
        if(war==null || war.A!="JAP" && !actor.Hostile("JAP") && !Allies(actor,china))
            return (false,"当前局势不足以支持一项对外军援承诺");
        double reserve=actor.Divisions*(aid.Goods=="guns"?150:9);
        if(actor.Stock(aid.Goods)<reserve+aid.Rate*60 || actor.Fatigue>47 ||
            actor.VictoryLoss>.08 || actor.Stability<27 || actor.Supply<.56)
            return (false,"现有库存和生产必须先满足本国防务");
        if(!actor.Hostile("JAP") && !Allies(actor,china) && (actor.Opinion("JAP")>actor.Opinion("CHI")+15 ||
            actor.Support<13 || actor.Ships<8 && aid.Path.Port!=0))return (false,"国内授权或外交关系不足");
        return (true,"援助有助于牵制共同威胁，本国仍留有防卫库存");
    }

    private (bool Yes,string Why) ChinaAidChoice(Negotiation t)
    {
        var actor=C(t.To);
        if(actor.Tag=="CHI")return actor.Opinion(t.From)>-50?
            (true,"运输由各方分别核准，接收方保留军队指挥权"):(false,"与供货政府的外交关系已经恶化");
        if(actor.VictoryLoss>.18 || actor.Stability<23 || actor.Besieged!=0 ||
            actor.Opinion("CHI")<-32 || !actor.Hostile("JAP") && actor.Opinion("JAP")>45)
            return (false,"当局担心本地防务和外交风险，拒绝开放运输线");
        return (true,"保留当地行政权，只为已批准的运输车队开放站点");
    }

    private void ChinaAidAction(Negotiation t,DiplomaticNote n,bool accepted)
    {
        if(!accepted || t.From=="CHI")return;
        var aid=Programme(t.Key);
        var result=RelayAid(C(t.From),C(t.To),aid.Goods,aid.Rate,aid.Path);
        if(!result.Ok)
        {
            n.State=NoteStatus.Lapsed;n.Outcome=result.Message;
            Report("lapsed",t.From,t.To,n.At,result.Message,t.Title);
            return;
        }
        // The first bill is issued tomorrow. Exactly 180 delivery days
        // precede expiry. Blocked shipments are never credited in advance.
        var contract=S.Agreements.Last(r=>r.Kind=="aid" && r.Relay==aid.Path.Code && r.A==t.From && r.B==t.To);
        contract.Until=D+181;
    }

    private void ReviewChinaAid()
    {
        var war=Conflict("CHI","JAP");
        foreach(var r in S.Agreements.Where(r=>r.Kind=="aid" && r.Relay is "northwest" or "burmaroad").ToArray())
            if(war==null || r.Start<war.Start)Cancel(r);
        foreach(string key in ChinaAid.Keys)
        {
            if(Note(key) is not {Pending:false} n)continue;
            if(war!=null && n.Closed<war.Start || n.State==NoteStatus.Lapsed && D-n.Closed>=49 ||
                war!=null && n.State==NoteStatus.Signed && key is "northwestaid" or "burmatrucks" && D-n.Closed>180)
                FileAway(n);
        }
    }
}
