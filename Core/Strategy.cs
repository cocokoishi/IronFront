using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed record Interest(string Actor,string Target,string Kind,double Priority,double Cost,string Motive);
public sealed record Assessment(string Target,double Value,double Confidence,double Preparation,string Reason);

public sealed partial class Simulation
{
    public static readonly Interest[] Interests=Rows("Interests").Select(r=>new Interest(r[0],r[1],r[2],int.Parse(r[3]),int.Parse(r[4]),r[5])).ToArray();
    private static readonly Dictionary<string,Interest[]> Goals=Interests.GroupBy(x=>x.Actor).ToDictionary(g=>g.Key,g=>g.ToArray());

    public double Potential(Country c)
    {
        if(!c.Active)return 0;
        double army=c.Fielded/14000*(.54+c.Readiness*.46)*(.61+c.Training*.56);
        return army+c.Mills*.48+ReadyPlanes(c)/190+c.Ships*.04;
    }

    public Assessment Evaluate(Country a,Interest aim)
    {
        var b=C(aim.Target);
        var kind=aim.Kind;
        string why="";
        bool border=Contact(a,b);
        bool access=border || Active.Any(x=>x.Overlord==a.Tag && Contact(x,b));
        int partners=Active.Count(c=>c!=a && c!=b && c.Guarantees.Contains(b.Tag) && c.Def.GreatPower);
        int fronts=a.Rivals.Count(t=>Lands(a.Tag).Any(i=>Distance(i,a.OriginalCapital)<2250 && Map[i].Adjacent.Any(j=>R(j).Control==t)));
        double ours=Potential(a), theirs=Math.Max(.8,Potential(b));
        double ratio=ours/theirs;
        double strength=Limit(.35+Math.Log(Math.Max(.05,ratio)+1)*.58,.16,1.4);
        // This is the cabinet's expectation, not the battle model. Doctrine,
        // ideology and imperfect knowledge can make expectations very wrong.
        if(!a.Active || !b.Active)why="对方已经失去独立行动能力";
        else if(Allies(a,b))why="同盟或附属关系阻止冲突";
        else if(Agreement(a.Tag,b.Tag,"pact") || Agreement(a.Tag,b.Tag,"truce"))why="有效条约仍在约束行动";
        else if(a.Hostile(b.Tag))why="已进入交战状态";
        else if(a.VictoryLoss>.18 || a.Stability<23)why="本土防卫优先";
        else if(a.Cooldown.GetValueOrDefault(b.Tag)>D)why="上一轮行动后尚在整顿";
        else if(kind is not ("ore" or "oil" or "protector" or "bypass" or "rival") && !access)why="缺乏陆上通道";
        else if(kind is "coerce" or "union" && (fronts>0 || ratio<1.2))why="施压力度不足";
        else if(kind=="corridor" && (a.Readiness<.72 || a.Divisions<48 || fronts>=1 || a.Captures<1))why="尚未完成重整军备";
        else if(kind=="depth" && (a.Divisions<78 || a.Mills<28 || fronts>0 || a.Readiness<.75 || ratio<.45))
            why="缺少主力集中、工业准备或安全侧翼";
        else if(kind=="depth" && a.Hostile("FRA") && C("FRA").Active)why="欧洲大陆西部战事未决";
        else if(kind=="depth" && a.Fuel<300 && a.Trucks<a.Divisions*14)why="油料与车辆不足";
        else if(kind=="bypass" && (!a.Hostile("FRA") || !C("FRA").Active || !Contact(a,C("FRA")) ||
                C("FRA").VictoryLoss>.21 || !border))why="没有需要迂回的筑垒正面";
        else if(kind=="strait" && (!a.Hostile("ENG") || a.Captures<2 || a.Divisions<55))why="海峡尚未成为关键航线";
        else if(kind=="ore" && (!a.Hostile("ENG") || !C("DEN").Defeated || a.Ships<8 || a.Convoys<8 || fronts>0))
            why="没有安全的出航基地或海运需求";
        else if(kind=="flank" && (!C("ITA").Hostile("GRE") || fronts>0 || !Allies(a,C("ITA"))))why="侧翼盟军没有提出支援要求";
        else if(kind=="protector" && (a.AtWar || a.Ships<10 || S.Tension<16))why="海军或外交条件尚未成熟";
        else if(kind=="rival" && (S.WorldWarDay<0 || a.Bloc!="轴心" || ratio<1.25 || fronts>=2 || a.Captures<1))
            why="缺乏优势兵力或盟友支持";
        else if(kind=="expansion" && (a.Ships<20 || ReadyPlanes(a)<450 || a.AtWar))why="海空掩护不足";
        else if(kind=="oil" && (!a.Embargoed || !a.AtWar || a.Ships<22 || a.Convoys<18 || Extraction(a,"oil")>=Burn(a)*.93))
            why="海运畅通或进口缺口不足以冒险";
        else if(kind=="frontier" && (a.AtWar || ratio<1.4 || b.VictoryLoss<.4))why="漫长边境不适合开辟第二战场";
        else if(kind=="buffer" && (a.Decisions.Contains("buffer/"+b.Tag) || S.WorldWarDay<0 || a.AtWar || ratio<2 || a.Hostile("GER") || a.VictoryLoss>.1))why="安全缓冲收益不足";
        else if(kind=="security" && (S.WorldWarDay<0 || a.AtWar || !C("POL").Defeated || ratio<4 || !a.Rivals.All(t=>t!="GER")))why="边境安全尚未改变";
        else if(kind=="revenge" && (!C("GER").Hostile(b.Tag) || (a.Tag=="FIN" && !a.Decisions.Contains("border_lost")) ||
                a.Tag=="ROM" && !Allies(a,C("GER"))))why="没有可行的共同战线";
        else if(kind=="revision" && (a.AtWar || ratio<1.75 || a.Opinion(b.Tag)>-35 || S.Tension>78))why="和平解决成本更低";
        double exposure=(fronts>0 && kind is not ("bypass" or "oil" or "revenge"))?25*fronts:0;
        double commitment=partners*(a.Def.Expansionist?6:22);
        double cost=Math.Max(0,b.Opinion(a.Tag))*.25+exposure+commitment;
        double claim=aim.Priority+18*(strength-1)-cost-a.Fatigue*.26;
        if(kind=="depth")claim+=a.Consumption>Extraction(a,"oil")?13:0;
        if(kind=="oil")claim+=Math.Max(0,24-a.Fuel/1000);
        if(kind=="coerce")claim+=Neighbors(b.Tag).Count(x=>x==a.Tag)*4;
        double conf=Limit(strength*.7+a.Readiness*.19-cost*.004,.05,.98);
        string info=why!="" ? why : $"{aim.Motive} · 实力估计 {ratio:0.00} 倍 · {fronts} 条接触线 · {partners} 个担保国";
        return new Assessment(b.Tag,why==""?claim:0,conf,S.Pressures.GetValueOrDefault(a.Tag+"/"+b.Tag)/aim.Cost,info);
    }

    public Assessment[] Assess(Country c) => Goals.GetValueOrDefault(c.Tag,[]).Select(g=>Evaluate(c,g)).OrderByDescending(a=>a.Value).ToArray();
    private void Consider(Country c)
    {
        if(!Goals.TryGetValue(c.Tag,out var options))return;
        Interest? best=null; Assessment? choice=null;
        foreach(var goal in options)
        {
            var evaluation=Evaluate(c,goal);
            if(evaluation.Value<38)continue;
            double priority=evaluation.Value+(c.Aim==goal.Target?9:0);
            if(best==null || priority>choice!.Value+(c.Aim==best.Target?9:0))
            {
                best=goal; choice=evaluation;
            }
        }
        if(best==null)
        {
            c.Aim=""; c.Pressure=0;
            c.Plan=c.AtWar?"调整战区部署":"维持现状";
            c.PlanReason=c.AtWar?"正面交战与军需优先":"现有目标均未超过战争的风险成本";
            return;
        }
        string key=c.Tag+"/"+best.Target;
        var b=C(best.Target);
        c.Aim=b.Tag;
        c.Plan=best.Motive;
        c.PlanReason=choice!.Reason;
        double daily=(.37+.42*c.Readiness+.18*c.Stability/100+.16*choice.Confidence)*Range(.87,1.11);
        if(c.AtWar && best.Kind is "oil" or "depth")daily*=.96;
        if(c.AtWar && D-c.LastFall<50 && best.Kind=="depth")daily*=.43;
        if(c.Power<15 || c.Supply<.6)daily*=.48;
        double invested=S.Pressures.GetValueOrDefault(key);
        double total=invested+daily*7;
        c.Power=Math.Max(0,c.Power-.5);
        S.Pressures[key]=total;
        c.Pressure=Limit(total/best.Cost);
        if(invested<best.Cost*.81 && c.Pressure>=.81)
        {
            Report(best.Kind is "union" or "coerce" or "security" or "protector"?"claim":"crisis",c.Tag,b.Tag,b.Capital,
                $"争端焦点为{best.Motive}。");
            b.Readiness=Limit(b.Readiness+.025);
            c.Trust[b.Tag]=Math.Min(-30,c.Opinion(b.Tag));
            b.Trust[c.Tag]=Math.Min(-40,b.Opinion(c.Tag));
        }
        if(total<best.Cost)return;
        // Leaders delay very long mechanized advances if the roads are not usable.
        if((best.Kind is "depth" or "bypass") && Map[b.Capital].Latitude>45 && Date.Month is 1 or 2 or 3 or 4 or 10 or 11 or 12)
        {
            c.PlanReason="准备已经完成，等待春季泥泞消退";
            return;
        }
        S.Pressures.Remove(key);
        c.Cooldown[b.Tag]=D+200;
        c.Pressure=0;
        if(best.Kind is "union" or "coerce" or "security" or "protector")
        {
            double support=Active.Where(x=>x.Guarantees.Contains(b.Tag) && x!=c).Sum(x=>Potential(x)*.52);
            double resistance=(Potential(b)+support)*(.56+b.Support/120+b.Stability/202);
            double advantage=Potential(c)/Math.Max(1,resistance);
            double barrier=best.Kind switch {"union"=>1.1,"coerce"=>1.45,_=>2};
            if(AI(b) && advantage>barrier)
            {
                // A government with intact defenses can concede disputed
                // border districts before losing control of the whole state.
                var disputed=Lands(b.Tag).Where(i=>Map[i].Flags.Contains('f') &&
                    Map[i].Adjacent.Any(j=>R(j).Control==c.Tag)).ToArray();
                if(best.Kind=="coerce" && disputed.Length>0 && b.Stability>35 && !b.Decisions.Contains("concession"))
                {
                    foreach(int at in disputed)Transfer(at,c.Tag,true);
                    b.Decisions.Add("concession");
                    b.Stability-=14;
                    b.Support+=9;
                    S.Tension=Limit(S.Tension+5,0,100);
                    c.Cooldown[b.Tag]=D+35;
                    S.Pressures[key]=best.Cost*.63;
                    Report("diplomacy",c.Tag,b.Tag,disputed[0],
                        $"为避免立即开战，{b.Name}让出了{string.Join("、",disputed.Select(At))}等边境设防区。失去工事后，剩余领土更难防守。",severity:3);
                    return;
                }
                Annex(c,b,"union");
                return;
            }
            if(!AI(b) && S.Player==b.Tag)
            {
                AddIncident(b,"ultimatum",b.Capital,c.Tag);return;
            }
            Report("refuse",c.Tag,b.Tag);
            if(advantage<.93)return;
        }
        if(best.Kind=="oil")
        {
            var us=C("USA");
            OpenWar(c,b,best.Motive,true);
            foreach(string t in new[]{"ENG","MAL","INS","USA","PHI"})
                if(MayFight(c,C(t)) && (t!="USA" || us.Decisions.Contains("embargo")))OpenWar(c,C(t),"争夺远洋航道与油料供应",false);
            if(AI(us) && us.Hostile(c.Tag))
            {
                if(C("ENG").Active)Ally(C("ENG"),us,true);
                if(AI(C("GER")) && Allies(c,C("GER")) && C("GER").Hostile("ENG"))
                    OpenWar(C("GER"),us,"盟约承诺与大西洋航路冲突",false);
            }
            return;
        }
        if(best.Kind=="depth" && Allies(c,C("ROM")) && AI(C("ROM")) && MayFight(C("ROM"),b))
            C("ROM").Trust[b.Tag]=-75;
        OpenWar(c,b,best.Motive,true);
        if(best.Kind=="buffer" && Conflict(c.Tag,b.Tag) is {} borderWar)borderWar.Type="limited";
    }

    private void Balance()
    {
        var ger=C("GER"); var sov=C("SOV"); var usa=C("USA");
        var brit=C("ENG"); var france=C("FRA"); var italy=C("ITA");var japan=C("JAP");
        bool hegemon=ger.Active && ger.Captures>=2;
        foreach(var great in new[]{brit,france})
            if(AI(great) && great.Active && hegemon && !great.Hostile("GER") && great.Bloc!=ger.Bloc)
            {
                var border=C("POL");
                if(border.Active && !great.Guarantees.Contains("POL"))Guarantee(great,border,true);
            }
        if(AI(ger) && ger.Active)
        {
            if(AI(italy) && italy.Active && italy.Bloc=="" && ger.Captures>=2 && italy.Captures>0 && italy.Opinion("GER")>=0)
                Ally(ger,italy,true);
            if(AI(japan) && japan.Active && japan.Bloc=="" && japan.Hostile("CHI") && ger.Hostile("ENG") && S.Tension>60)
                Ally(ger,japan,true);
            foreach(string t in new[]{"ROM","HUN","BUL"})
            {
                var c=C(t);
                if(AI(c) && c.Active && c.Bloc=="" && !c.AtWar && ger.Hostile("ENG") && ger.Captures>=4 &&
                    !france.Active && c.Opinion("GER")>=0 && !ger.Hostile(t) && ger.VictoryLoss<.2)Ally(ger,c,true);
            }
        }
        if(italy.Active && AI(italy) && Allies(ger,italy) && ger.Hostile("ENG") &&
            (france.VictoryLoss>.19 || france.Defeated) && italy.VictoryLoss<.15)
        {
            OpenWar(italy,brit,"地中海利益与共同作战",false);
            if(france.Active)OpenWar(italy,france,"支援大陆盟军",false);
            if(italy.Hostile("ENG") && C("EGY").Active && brit.Guarantees.Contains("EGY"))
                OpenWar(italy,C("EGY"),"争夺苏伊士航线",true);
        }
        // Security response is a political cost, not a calendar callback.
        if(japan.Active && japan.Hostile("CHI") && usa.Active && AI(usa) && !usa.Hostile("JAP"))
        {
            int days=D-Conflict("JAP","CHI")!.Start;
            double pressure=days*.047+C("CHI").VictoryLoss*52+Math.Max(0,S.Tension-30)*.28;
            if(pressure>80 && !usa.Decisions.Contains("embargo") && !Allies(usa,japan))
                Embargo(usa,japan);
            if(days>320 && usa.Guns>20000 && !S.Agreements.Any(r=>r.Kind=="aid" && r.B=="CHI"))
                Lend(usa,C("CHI"),"guns",22);
        }
        if(usa.Active && AI(usa) && usa.Support>=37 && usa.Guns>17000)
        {
            foreach(var partner in new[]{brit,sov})
            {
                if(!partner.Active || !partner.Hostile("GER") || !MayAid(usa,partner))continue;
                if(!S.Agreements.Any(r=>r.Kind=="aid" && r.A=="USA" && r.B==partner.Tag && r.Goods=="guns"))
                    Lend(usa,partner,"guns",partner==sov?74:43);
                if(partner==sov && usa.Trucks>1800 && !S.Agreements.Any(r=>r.Kind=="aid" && r.A=="USA" && r.B==partner.Tag && r.Goods=="trucks"))
                    Lend(usa,partner,"trucks",6);
            }
        }
        if(ger.Hostile("USA") && usa.Hostile("JAP") && AI(italy) && Allies(italy,ger) && italy.Active)
            OpenWar(italy,usa,"大西洋和地中海联合作战",false);
        if(japan.Hostile("CHI"))
        {
            var chi=C("CHI");
            if(AI(chi) && chi.Bloc=="")chi.Bloc="统一战线";
            foreach(string tag in new[]{"SHX","GXC","YUN","PRC","XSM","NIN","YUE","SIC"})
            {
                var c=C(tag);
                if(!AI(c) || !c.Active || c.Bloc!="" || !chi.Active || c.Hostile("CHI") || chi.Bloc!="统一战线")continue;
                Ally(chi,c,true);
                if(Contact(c,japan) || c.Tag is "SHX" or "GXC")OpenWar(c,japan,"共同抗战",false);
            }
        }
        if(brit.Active && brit.Hostile("GER") && AI(brit))
        {
            foreach(var c in Active.Where(x=>x.Bloc==brit.Bloc && x!=brit && AI(x) && x.Tag!="FRA"))
                if(c.Def.GreatPower || c.Overlord=="ENG" || c.Opinion("ENG")>=0)
                    OpenWar(c,ger,"支援共同防御",false);
        }
    }

    private bool MayAid(Country source,Country recipient) => !source.Hostile(recipient.Tag) &&
        !Allies(source,C("GER")) && !recipient.Hostile("ENG");

    public Result Embargo(Country source,Country target)
    {
        if(source.Hostile(target.Tag) || source==target || target.Embargoed)return Result.No("目标无效或已受制裁");
        if(Extraction(source,"oil")<30 || source.Power<35)return Result.No("执行禁运需要石油供应能力 30 和政治点 35");
        source.Power-=35;target.Embargoed=true;
        if(!source.Decisions.Contains("embargo"))source.Decisions.Add("embargo");
        target.Trust[source.Tag]=-80;
        Report("embargo",source.Tag,target.Tag,note:$"{target.Name}当前库存约能满足 {target.Fuel/Math.Max(1,target.Consumption):0} 天的总消耗。");
        S.Tension=Limit(S.Tension+5,0,100);
        return Result.Yes("禁运措施生效");
    }
    partial void ForeignAffairs()
    {
        if(D%7!=0)return;
        S.Tension=Limit(S.Tension-(Fighting.Any()?.003:.035),0,100);
        var spain=C("SPR");
        if(spain.Active && !C("SPA").Exists && !spain.Decisions.Contains("civil") && !spain.AtWar)
        {
            S.Polarization=Limit(S.Polarization+(52-spain.Stability)*.214,0,100);
            if(S.Polarization>=99)SpanishSplit(spain);
        }
        if(!S.GlobalAI)return;
        Balance();
        foreach(var tag in Goals.Keys)
        {
            var c=C(tag);
            if(c.Active && AI(c))Consider(c);
        }
        foreach(var c in Active.Where(c=>!Goals.ContainsKey(c.Tag) && AI(c)))
        {
            c.Plan=c.AtWar?"保卫枢纽":c.RubberSupply<.8 || c.SteelSupply<.8?"寻求贸易":"保持国内发展";
            c.PlanReason=c.AtWar?$"前线补给 {c.Supply:P0}，后备人力 {c.Reserves:N0}":
                $"稳定度 {c.Stability:0}，可调民用工厂 {CivilCapacity(c):0.0}，优先保障国内需求";
        }
    }
    private void SpanishSplit(Country c)
    {
        var rebel=C("SPA");
        rebel.Capital=rebel.OriginalCapital=Find("布尔戈斯");
        rebel.Exists=true; rebel.Defeated=false;
        c.Decisions.Add("civil");
        rebel.Population=c.Population*.42; c.Population*=.58;
        rebel.Reserves=c.Reserves*.44; c.Reserves*=.56;
        rebel.Guns=c.Guns*.46; c.Guns*=.54;
        rebel.Ships=c.Ships*.38;c.Ships*=.62;
        rebel.Aircraft=c.Aircraft*.41;c.Aircraft*=.59;
        rebel.Crews=c.Crews*.41;c.Crews*=.59;
        rebel.Tanks=c.Tanks*.42;c.Tanks*=.58;
        rebel.Trucks=c.Trucks*.42;c.Trucks*=.58;
        rebel.Yards=c.Yards*.48;c.Yards*=.52;
        rebel.Stability=58;rebel.Support=75;rebel.Readiness=.69;
        rebel.Fuel+=620;
        foreach(int i in Lands(c.Tag).ToArray())
        {
            var p=Map[i];
            if(p.Name is "布尔戈斯" or "萨拉戈萨" or "拉科鲁尼亚" or "塞维利亚" or "得土安" or "格拉纳达" or "帕尔马" ||
                (p.Longitude< -4 && p.Latitude>40) || p.Latitude<35.5)
                Transfer(i,rebel.Tag,true);
        }
        foreach(var a in c.Armies.Take(Math.Max(1,c.Armies.Count/2)).ToArray())
        {
            c.Armies.Remove(a);
            a.At=rebel.Capital;
            ResetOrder(a);PlaceUnderCommand(rebel,a);rebel.Armies.Add(a);
        }
        foreach(var a in c.Armies)if(R(a.At).Control!=c.Tag)a.At=c.Capital;
        UpdateIndustry(c);UpdateIndustry(rebel);
        Report("civil","SPA","SPR",rebel.Capital);
        OpenWar(rebel,c,"西班牙内战",false,true);
    }
}

