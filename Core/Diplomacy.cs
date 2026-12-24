using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    public Result Improve(Country a,Country b)
    {
        var proposal=Consider(a,b,"improve");
        if(!proposal.Available)return Result.No(proposal.Constraint);
        a.Power-=proposal.Cost;
        b.Trust[a.Tag]=Limit(b.Opinion(a.Tag)+18,-100,100);
        a.Trust[b.Tag]=Limit(a.Opinion(b.Tag)+12,-100,100);
        return Result.Yes($"{b.Name}对我方的关系为 {b.Opinion(a.Tag):+0;-0;0}");
    }
    public Result Pact(Country a, Country b,bool forced=false)
    {
        var proposal=Consider(a,b,"pact",forced);
        if(!proposal.Available)return Result.No(proposal.Constraint);
        a.Power-=proposal.Cost;
        S.Agreements.Add(new Relation{ A=a.Tag,B=b.Tag,Kind="pact",Start=D,Until=D+540 });
        S.Pressures.Remove(a.Tag+"/"+b.Tag);
        S.Pressures.Remove(b.Tag+"/"+a.Tag);
        Report("pact",a.Tag,b.Tag,note:$"条约预计于 {Format(D+540)} 到期。");
        return Result.Yes("签署互不侵犯条约");
    }
    public Result Guarantee(Country a,Country b,bool forced=false)
    {
        var proposal=Consider(a,b,"guarantee",forced);
        if(!proposal.Available)return Result.No(proposal.Constraint);
        a.Power-=proposal.Cost;
        a.Guarantees.Add(b.Tag);
        b.Trust[a.Tag]=Limit(b.Opinion(a.Tag)+28,-100,100);
        Report("protect",a.Tag,b.Tag);
        return Result.Yes("独立保障生效");
    }
    public Result Ally(Country a,Country b,bool forced=false)
    {
        var proposal=Consider(a,b,"ally",forced);
        if(!proposal.Available)return Result.No(proposal.Constraint);
        a.Power-=proposal.Cost;
        var bloc=a.Bloc!=""?a.Bloc:b.Bloc!=""?b.Bloc:a.Name+"协定";
        var joined=a.Bloc==""?a:b;
        a.Bloc=b.Bloc=bloc;
        a.Trust[b.Tag]=b.Trust[a.Tag]=72;
        Report("alliance",joined.Tag,joined==a?b.Tag:a.Tag,amount:bloc);
        return Result.Yes("共同防御生效 · "+bloc);
    }

    public Result Justify(Country a,Country b)
    {
        var proposal=Consider(a,b,"justify");
        if(!proposal.Available)return Result.No(proposal.Constraint);
        a.Power-=proposal.Cost;
        int wait=proposal.Days;
        S.Orders.Add(new Order { Side=a.Tag,Target=b.Tag,Start=D,Due=D+wait,Kind="justify",Reason="准备战争理由" });
        S.Tension=Limit(S.Tension+2,0,100);
        Report("crisis",a.Tag,b.Tag,note:$"预计需要 {wait} 天完成准备，届时仍需决定是否宣战。");
        return Result.Yes("战争理由预计就绪 · "+Format(D+wait));
    }
    public bool MayFight(Country a,Country b) => a!=b && a.Active && b.Active && !a.Hostile(b.Tag)
        && !Allies(a,b) && !Agreement(a.Tag,b.Tag,"pact") && !Agreement(a.Tag,b.Tag,"truce");

    public Result Declare(Country a,Country b,bool force=false,string reason="政府宣战")
    {
        if(!MayFight(a,b))return Result.No("两国受同盟、停战、互不侵犯条约或交战状态限制");
        var order=S.Orders.Find(o=>o.Side==a.Tag && o.Target==b.Tag && o.Kind=="justify");
        if(!force && !S.FreeDiplomacy && (order==null || order.Due>D))
            return Result.No(order==null?"需先准备战争理由":"战争理由尚未就绪 · "+Format(order.Due));
        OpenWar(a,b,reason,true);
        return Result.Yes($"战争开始 · {a.Name} — {b.Name}");
    }

    public IEnumerable<Country> DefensePartners(Country a,Country b)=>Active.Where(c=>c!=a && c!=b && MayFight(c,a) &&
        (c.Guarantees.Contains(b.Tag) || Allies(c,b) && (c.Def.GreatPower || c.Overlord==b.Tag || c.Divisions>=4)));

    private int _callDepth;
    private void OpenWar(Country a,Country b,string reason,bool call,bool civil=false)
    {
        if(!MayFight(a,b))return;
        _callDepth++;
        try{MobilizeBelligerents(a,b,reason,call,civil);}
        finally{_callDepth--;}
        if(_callDepth==0)ReportEscalation(a,b);
    }

    private void MobilizeBelligerents(Country a,Country b,string reason,bool call,bool civil)
    {
        bool eastern=a.Tag=="GER" && b.Tag=="SOV";
        bool naval=!Contact(a,b) && !StagingFront(a,b);
        int initial=R(b.Capital).Control==b.Tag?b.Capital:Lands(b.Tag).FirstOrDefault();
        var war=new War { Id=S.NextWar++,A=a.Tag,B=b.Tag,Start=D,StartHour=Hour,LastAdvance=D,LastBattle=D,
            Reason=reason,Type=civil?"civil":!call?"response":naval?"sea":"land",Naval=naval,Eastern=eastern,
            Trigger=initial,Surprise=call && !civil?Limit(.18+(a.Readiness-b.Readiness)*.48+(a.Has("radio")?.06:0)-
                (b.Has("radar")?.04:0),.04,.42):0 };
        S.Wars.Add(war);
        a.Rivals.Add(b.Tag); b.Rivals.Add(a.Tag);
        if(a.FirstWar<0)a.FirstWar=D;
        if(b.FirstWar<0)b.FirstWar=D;
        S.Orders.RemoveAll(o=>(o.Side==a.Tag && o.Target==b.Tag) || (o.Side==b.Tag && o.Target==a.Tag));
        foreach(var r in S.Agreements.Where(r=>r.Matches(a.Tag,b.Tag)).ToArray())Cancel(r);
        a.Trust[b.Tag]=b.Trust[a.Tag]=-100;
        a.Guarantees.Remove(b.Tag); b.Guarantees.Remove(a.Tag);
        a.Stability=Limit(a.Stability-(call?4:1),5,100);
        b.Support=Limit(b.Support+16,0,100);
        S.Tension=Limit(S.Tension+(call?9:2)+(b.Def.GreatPower?4:0),0,100);
        a.Aim=""; a.Pressure=0;
        Notice? declaration=null;
        if(!civil)
        {
            string topic=eastern?"east":a.Tag=="JAP" && b.Tag=="CHI"?"china":a.Tag=="JAP" && b.Tag=="USA"?"pacific":"war";
            declaration=Report(topic,a.Tag,b.Tag,initial,WarContext(a,reason),severity:topic!="war"?4:call?3:2);
        }
        if(!civil && a.Overlord=="")RallySubjects(a,b);
        if(!civil && call && b.Tag=="CHI" && a.Tag=="JAP")DefenseCouncil(b,a);
        if(call)
        {
            // A defense commitment never forces the human into an offensive war.
            foreach(var ally in DefensePartners(a,b).ToArray())
            {
                if(!AI(ally))
                {
                    if(ally.Tag==S.Player)InviteToWar(ally,b,a);
                    continue;
                }
                if(ally.AtWar && ally.VictoryLoss>.47 || ally.Stability<17 || !HonourGuarantee(ally,a,b))continue;
                OpenWar(ally,a,"履行对"+b.Name+"的防御承诺",false);
            }
        }
        if(call && declaration!=null)
        {
            var entrants=S.Wars.Where(w=>w.Id>war.Id && w.Active && w.B==a.Tag && w.Type=="response")
                .Select(w=>Name(w.A)).Distinct().ToArray();
            if(entrants.Length!=0)declaration.Text+=string.Join("、",entrants)+"也已对"+a.Name+"参战。";
        }
    }

    private static string WarContext(Country actor,string cause)
    {
        string reason=cause.Trim().TrimEnd('。');
        if(reason is "" or "政府宣战")return "";
        string prefix=reason switch
        {
            "特兰西瓦尼亚归属争议" or "地区边界争端" or "亚马孙上游未决边界" or "远东边界争议与北方资源" =>
                "双方争执的焦点是",
            _ when reason.StartsWith("以") || reason.StartsWith("试图")=>actor.Name,
            _ when reason.StartsWith("争夺") || reason.StartsWith("夺取") || reason.StartsWith("扩大") ||
                reason.StartsWith("控制") || reason.StartsWith("保护") || reason.StartsWith("绕开") ||
                reason.StartsWith("收复") || reason.StartsWith("应对") || reason.StartsWith("解除")=>actor.Name+"试图",
            _=>""
        };
        return prefix+reason+"。";
    }

    public Result Peace(Country a,Country b,bool force=false)
    {
        var war=Conflict(a.Tag,b.Tag);
        if(war==null)return Result.No("双方未处于战争状态");
        if(!force && !S.FreeDiplomacy && b.Fatigue+b.VictoryLoss*65<35)
            return Result.No("对方仍有能力作战，拒绝停火");
        EndWar(war,"");
        foreach(var i in Lands(a.Tag).Concat(Lands(b.Tag)).ToArray())
        {
            if(R(i).Owner==b.Tag && R(i).Control==a.Tag)Transfer(i,b.Tag);
            else if(R(i).Owner==a.Tag && R(i).Control==b.Tag)Transfer(i,a.Tag);
        }
        S.Agreements.Add(new Relation {Kind="truce",A=a.Tag,B=b.Tag,Start=D,Until=D+365});
        S.Tension=Limit(S.Tension-5,0,100);
        Report("peace",a.Tag,b.Tag);
        ReturnForces(a); ReturnForces(b);
        foreach(var party in new[]{a,b})
            if(!party.AtWar)
            {
                if(Controller(party.OriginalCapital)==party){party.Capital=party.OriginalCapital;party.CapitalLostDay=-1;}
                party.VictoryLoss=0;
                DemobilizeGovernment(party);
            }
        return Result.Yes("双方停火，恢复原有边界");
    }

    private void EndWar(War war,string winner)
    {
        war.End=D;war.EndHour=Hour; war.Winner=winner;
        ClearFronts(war);
        C(war.A).Rivals.Remove(war.B); C(war.B).Rivals.Remove(war.A);
        foreach(var e in S.Battles.Where(b=>b.War==war.Id).ToArray())Record(e,"cancel","交战方停战");
        S.Choices.RemoveAll(q=>q.Key is "joint" or "joinfront" && war.Involves("CHI") && q.Other==war.Other("CHI"));
        foreach(var source in Active)
            foreach(var unit in source.Armies)
                if(unit.Host!="" && war.Involves(unit.Theatre) &&
                    (war.Other(unit.Theatre)==unit.Host || war.Other(unit.Theatre)==source.Tag))
                    StandDownAid(source,unit);
        foreach(var c in new[]{C(war.A),C(war.B)})
        {
            foreach(var army in c.Armies.Where(a=>a.Theatre==war.Other(c.Tag)))
            {
                army.Theatre="";
                if(army.FieldPlan==0 && army.Order is "attack" or "front" or "plan" or "land" or "support")ResetOrder(army);
                else if(army.FieldPlan>0)army.Theatre=war.Other(c.Tag);
            }
        }
    }

    public Result Annex(Country victor,Country loser,string mode="annex")
    {
        if(victor==loser || !victor.Active || !loser.Exists || !loser.Active && !S.Regions.Any(r=>r.Owner==loser.Tag))
            return Result.No("无法执行这次合并");
        bool surrender=mode is "defeat" or "occupation", political=mode=="union";
        bool civil=Conflict(victor.Tag,loser.Tag)?.Type=="civil";
        var defeatedAt=loser.Capital;
        int lost=loser.Divisions;
        var surrenderedArea=Lands(loser.Tag).ToArray();
        var guards=new Dictionary<int,(Country army,double force)>();
        if(surrender && !civil)
        {
            // Only the capitulating nation's forces lay down their arms.
            // A co-belligerent actually holding the site retains that ground;
            // no surrounding land or corridor to a port is granted with it.
            foreach(var side in Active)
            {
                if(side==loser || side==victor || !side.Hostile(victor.Tag))continue;
                foreach(var u in side.Armies)
                {
                    if(u.Afloat || u.Retreat!=null || u.Strength<=.00001 || _holder[u.At]!=loser)continue;
                    double strength=FieldWeight(side,u);
                    if(!guards.TryGetValue(u.At,out var incumbent) || strength>incumbent.force)
                        guards[u.At]=(side,strength);
                }
            }
        }
        foreach(var war in Fighting.Where(w=>w.Involves(loser.Tag)).ToArray())
            EndWar(war,war.Other(loser.Tag));
        foreach(var r in S.Agreements.Where(r=>r.A==loser.Tag||r.B==loser.Tag).ToArray())
        {
            // A garrison already occupying the site keeps its own position.
            if(mode=="occupation" && r.A==victor.Tag && r.Kind=="base")S.Agreements.Remove(r);
            else Cancel(r);
        }
        S.Orders.RemoveAll(o=>o.Side==loser.Tag || o.Target==loser.Tag);
        foreach(var note in S.Notes.Where(n=>n.Pending && Negotiations[n.Key].Includes(loser.Tag)).ToArray())
            Lapse(note,loser.Name+"已停止独立运作");
        S.Choices.RemoveAll(o=>o.Tag==loser.Tag);
        foreach(int i in surrenderedArea)
        {
            var r=R(i);
            if(guards.TryGetValue(i,out var remaining))
            {
                Transfer(i,remaining.army.Tag);
                continue;
            }
            // The capitulation of an occupier restores still viable local governments.
            if(r.Owner!=loser.Tag && C(r.Owner).Active && surrender)
            {
                Transfer(i,r.Owner);
                continue;
            }
            if(surrender && !civil && Map[i].Tag==loser.Tag && IsOverseas(loser,i))
            {
                var custodian=Active.Where(c=>c!=loser && c!=victor && c.Blockade<.9 && (Allies(c,loser) || c.Guarantees.Contains(loser.Tag) && c.Hostile(victor.Tag)))
                    .MaxBy(c=>c.Ships);
                if(custodian!=null){Transfer(i,custodian.Tag);continue;}
            }
            Transfer(i,victor.Tag,!surrender || civil);
        }
        if(!surrender || civil)
        {
            foreach(var p in Map.Skip(1).Where(p=>R(p.Id).Owner==loser.Tag))
                Transfer(p.Id,victor.Tag,true);
        }
        if(surrender && !civil)Disperse(loser,victor);
        else S.Resistance.Remove(loser.Tag);
        victor.Guns+=loser.Guns*(political?.7:.26);
        victor.Tanks+=loser.Tanks*(political?.64:.15);
        victor.Trucks+=loser.Trucks*(political?.57:.15);
        victor.Fuel+=loser.Fuel*.18;
        if(political || civil)
        {
            victor.Reserves+=loser.Reserves*.42;
            foreach(var unit in loser.Armies.Where(u=>u.Retreat==null).Take(Math.Max(1,loser.Armies.Count/2)))
            {
                ResetOrder(unit);unit.Org=.4;
                unit.Name=loser.Name+" · "+unit.Name;
                PlaceUnderCommand(victor,unit);victor.Armies.Add(unit);
            }
            victor.Population+=loser.Population;
        }
        loser.WartimeSeat=0;loser.Column=null;
        loser.Wings.Clear();loser.Drop=null;
        foreach(var unit in loser.Armies)CloseColumn(unit);
        loser.Armies.Clear();loser.Recruits.Clear();loser.Building.Clear();
        loser.Exists=surrender && !civil;
        loser.Defeated=true; loser.DefeatedDay=D;loser.Occupied=surrender;loser.VictoryLoss=1;
        // A defeated administration cannot keep returning hospital cohorts
        // to a reserve pool it no longer controls.
        var wards=loser.Home;
        wards.Unfit+=wards.Waiting+wards.Wards.Sum(w=>w.People);
        wards.Wards.Clear();wards.Incoming=wards.Waiting=wards.TrainShare=wards.Admitted=wards.Returned=0;wards.TrainDays=0;
        loser.Reporting=loser.DraftBalance=loser.DraftBatch=0;
        loser.Guns=loser.Tanks=loser.Trucks=loser.Fuel=loser.Reserves=0;
        victor.Captures++;
        victor.LastFall=D;
        victor.Planning*=political?.72:.45;
        victor.Pressure=0;
        victor.Aim="";
        foreach(var c in S.Countries.Values)
        {
            if(c.Overlord==loser.Tag)c.Overlord="";
            c.Guarantees.Remove(loser.Tag);
        }
        string pockets=guards.Count==0?"":$"仍在抵抗的外国驻军继续控制 {guards.Count} 处阵地。";
        string formations=lost>0?$"{loser.Name}原辖的 {lost} 个师已脱离原指挥体系。":"";
        if(mode=="defeat" && S.Wars.FindLast(w=>w.End==D && w.EndHour==Hour &&
            w.Involves(victor.Tag) && w.Involves(loser.Tag)) is {} settled && D-settled.Start>0)
            formations=$"双方自 {Format(settled.Start)} 起交战。"+formations;
        Report(mode,victor.Tag,loser.Tag,defeatedAt,formations+pockets);
        S.Tension=Limit(S.Tension+(political?7:3),0,100);
        UpdateIndustry(victor);
        return Result.Yes($"{victor.Name}接管了{loser.Name}");
    }

    public Result Release(Country a,Country b)
    {
        if(b.Active || b.Tag=="SPA")return Result.No("该国家无法释放");
        var cores=Origins[b.Tag].Where(i=>R(i).Control==a.Tag).ToArray();
        if(cores.Length==0)return Result.No("未控制该国本土");
        foreach(int i in cores)Transfer(i,b.Tag,true);
        S.Resistance.Remove(b.Tag);
        if(b.Tag==S.Player)b.Auto=false;
        b.Defeated=false;b.DefeatedDay=-1;b.Occupied=false;b.Exists=true;
        b.Capital=cores.MaxBy(i=>Map[i].Value);
        b.OriginalCapital=Capitals[b.Tag]; b.VictoryLoss=0;b.Stability=50;b.Population=b.Def.Population*1e6;
        b.Reserves=b.Population*.008;b.Guns=3500;b.Fuel=500;b.CapitalLostDay=-1;
        b.Bloc=a.Bloc;
        Raise(b,"infantry",Math.Max(1,Math.Min(b.Def.Divisions/3,8)),b.Capital);
        UpdateIndustry(b);UpdateIndustry(a);
        Report("release",a.Tag,b.Tag,b.Capital);
        return Result.Yes(b.Name+"恢复独立");
    }
    public static bool IsOverseas(Country c,int i) => c.Tag switch
    {
        "FRA" or "VIC" when c.Jurisdiction.Length!=0 && !MetropolitanFrance(c.OriginalCapital)=>
            Distance(i,c.OriginalCapital)>2100,
        "FRA" or "VIC"=>!MetropolitanFrance(i),
        "ITA"=>Map[i].Latitude<35 || Map[i].Hub==1003,
        "ENG" or "BEL" or "HOL" or "POR" or "SPR"=>Distance(i,c.OriginalCapital)>1300,
        "JAP"=>Map[Map[i].Hub].Name is "京城" or "釜山" or "平壤" or "大连" or "台北" or "高雄" or
            "丰原" or "塞班" or "特鲁克" or "帕劳" or "夸贾林" or "硫磺岛" || Distance(i,c.OriginalCapital)>1900,
        "USA"=>Map[i].Latitude<24 || Map[i].Longitude< -130 || Map[i].Longitude>0,
        "DEN" when c.OriginalCapital==1057 && Map[i].Tag=="DEN"=>Map[i].Hub is not (1057 or 1058 or 1061),
        "AST" or "DEN"=>Distance(i,c.OriginalCapital)>2400,
        _=>false
    };
}

