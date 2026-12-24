using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    public const string CommonFront="统一战线";
    public static readonly string[] RegionalCommands=["SHX","PRC","SIC","GXC","YUE","YUN","XSM","NIN"];

    private Result CanCoordinate(Country side,Country aggressor)
    {
        var national=C("CHI");
        if(S.Exercise!=null || !national.Active || !aggressor.Active || !national.Hostile(aggressor.Tag) ||
            RegionalCommands.Contains(aggressor.Tag) || Allies(national,aggressor))
            return Result.No("中央与外部进攻方之间尚无需要协同的战争");
        if(national.Bloc!="" && national.Bloc!=CommonFront)return Result.No("中央已加入其他阵营");
        if(side==national)
        {
            if(side.Bloc==CommonFront)return Result.No("已经成立统一战线");
            if(side.Power<25)return Result.No("组织联合防务需要 25 政治点");
            return Result.Yes("可发出邀请");
        }
        if(national.Bloc!=CommonFront || !RegionalCommands.Contains(side.Tag) || side.Bloc!="" || !side.Active ||
            side.Hostile(national.Tag) || !side.Hostile(aggressor.Tag) && !MayFight(side,aggressor))
            return Result.No("当前无法参加共同防御");
        return Result.Yes("可加入共同防御");
    }

    public Result Coordinate(Country side,Country aggressor)
    {
        var allowed=CanCoordinate(side,aggressor);
        if(!allowed.Ok)return allowed;
        var national=C("CHI");
        if(side==national)
        {
            side.Power-=25;side.Bloc=CommonFront;
            S.Choices.RemoveAll(q=>q.Key=="joint" && q.Tag==side.Tag && q.Other==aggressor.Tag);
            Report("council",side.Tag,aggressor.Tag,side.Capital,"各地军队保留建制，地方指挥部决定是否派出援军。");
            CallRegions(national,aggressor);
            return Result.Yes("联合防务会议成立，已向各地发出邀请");
        }
        var joined=Ally(national,side,true);
        if(!joined.Ok)return joined;
        if(!side.Hostile(aggressor.Tag))OpenWar(side,aggressor,"共同防御外部进攻",false);
        S.Choices.RemoveAll(q=>q.Key=="joinfront" && q.Tag==side.Tag && q.Other==aggressor.Tag);
        return Result.Yes($"{side.Name}加入共同防御，可派军前往友方战线");
    }

    private void CallRegions(Country national,Country aggressor)
    {
        var conflict=Conflict(national.Tag,aggressor.Tag);
        if(conflict==null)return;
        string refusal="declined/"+conflict.Id;
        foreach(string tag in RegionalCommands)
        {
            var c=C(tag);
            if(!c.Active || c==aggressor || c.Hostile(national.Tag) || Allies(c,aggressor) || c.Decisions.Contains(refusal))continue;
            if(c.Bloc=="" && (c.Hostile(aggressor.Tag) || MayFight(c,aggressor)))
            {
                if(c.Tag==S.Player && !AI(c))AddIncident(c,"joinfront",national.Capital,aggressor.Tag);
                else if(AI(c) && c.Stability>=19 && c.VictoryLoss<.38 &&
                    (Contact(c,aggressor) || c.Opinion(national.Tag)>-40 || national.VictoryLoss>.05))
                    Coordinate(c,aggressor);
            }
            if(c.Bloc!=CommonFront || !AI(c) || !c.Hostile(aggressor.Tag))continue;
            if(Ready("aidforce/"+c.Tag,84) && !c.Armies.Any(u=>u.Host==national.Tag))
                OfferAid(c,national,aggressor);
        }
    }

    private void DefenseCouncil(Country national,Country hostile)
    {
        if(S.Exercise!=null || !national.Active || !hostile.Active || !national.Hostile(hostile.Tag))return;
        var w=Conflict(national.Tag,hostile.Tag)!;
        if(national.Bloc=="")
        {
            if(national.Decisions.Contains("declined/"+w.Id))return;
            if(AI(national))
            {
                bool exposed=hostile.Divisions>national.Divisions*.24 ||
                    hostile.Def.GreatPower || national.VictoryLoss>.03;
                if(exposed && national.Power>=25)Coordinate(national,hostile);
            }
            else if(national.Tag==S.Player && national.Power>=25)
                AddIncident(national,"joint",national.Capital,hostile.Tag);
        }
        else if(national.Bloc==CommonFront)CallRegions(national,hostile);
    }

    public Result RecallAid(Country source,int[] ids)
    {
        var group=source.Armies.Where(u=>ids.Contains(u.Id) && u.Host!="").ToArray();
        if(group.Length==0 || group.Length!=ids.Distinct().Count())return Result.No("请选择已派出协防的部队");
        if(group.Any(u=>InAction(u.Id) || Pinned(u.At)))return Result.No("部队正在交战，请先撤出战斗");
        return CommandMany(source,ids,"move",source.Capital);
    }

    // Seek a threatened railhead supplied by land or sea. The host
    // supplies access. Military command, casualties and replacements stay
    // on the sending country's roster.
    private List<(int at,double score)> ReliefSites(Country host,Country opponent)
    {
        var contact=ContactLine(host,opponent);
        if(contact.Count==0)
            foreach(var client in Active.Where(c=>c.Overlord==opponent.Tag && c.Hostile(host.Tag)))
                contact.AddRange(Border(host,client));
        var result=new List<(int at,double score)>();
        foreach(int i in Lands(host.Tag))
        {
            var place=Map[i];
            if(place.Value<4 || IsOverseas(host,i) && contact.Count==0)continue;
            double km=contact.Count==0?Distance(i,host.Capital):contact.Min(e=>Distance(e.From,i));
            if(km>720 && i!=host.Capital)continue;
            double score=place.Value*9+R(i).Rail*2-Math.Abs(125-km)*.072+
                (i==host.Capital?28:0)+(Pinned(i)?14:0);
            foreach(var other in Active)
            {
                if(!Allies(other,host))continue;
                foreach(var u in other.Armies)
                    if(!u.Afloat && u.At==i || u.Order=="assist" && u.Front==i)score-=u.Divisions*(other==host?3:6);
            }
            result.Add((i,score));
        }
        return result;
    }

    public Result AidForces(Country source,Country host,Country enemy,int[] ids,int destination=0)
    {
        if(source==host || !source.Active || !host.Active || !Allies(source,host) ||
            !host.Hostile(enemy.Tag) || !source.Hostile(enemy.Tag))return Result.No("双方须为盟友，且与同一对手交战");
        var units=source.Armies.Where(u=>ids.Contains(u.Id)).ToArray();
        if(units.Length==0 || units.Length!=ids.Distinct().Count() || units.Any(u=>InAction(u.Id) || Pinned(u.At) || u.To!=0 || u.RestUntil>D))
            return Result.No("只能调动可用的本国驻军。请先结束交战、行军或休整");
        if(destination<0 || destination>=Map.Length || destination>0 && Controller(destination)!=host)
            return Result.No("援军目的地需由受援方控制");
        var sites=destination>0?new List<(int at,double score)>{(destination,100)}:ReliefSites(host,enemy);
        var drafts=new List<Army>();
        foreach(var a in units)
        {
            var order=a.Draft();
            if(!AidPost(source,order,host,enemy,sites,destination>0))
                return Result.No("缺少可通行的陆路或海运航线，原有部署未改变");
            drafts.Add(order);
        }
        for(int i=0;i<units.Length;i++)units[i].Accept(drafts[i]);
        RetireOrders();S.Timers["aidforce/"+source.Tag]=D;
        string goal=string.Join("、",drafts.Select(u=>At(u.Front)).Distinct());
        Report("reliefcolumn",source.Tag,host.Tag,drafts[0].Front,
            $"本批 {units.Sum(u=>u.Divisions)} 个师分别开往{goal}，按道路、海运和天气计算到达时间。",units.Sum(u=>u.Divisions).ToString());
        return Result.Yes($"{source.Name}向{goal}派出 {units.Length} 支部队");
    }

    private bool AidPost(Country source,Army order,Country host,Country foe,List<(int at,double score)> sites,bool fixedSite)
    {
        foreach(var post in sites.OrderByDescending(s=>s.score-Distance(s.at,order.At)*.032).ThenBy(s=>s.at).Take(12))
        {
            var route=Route(source,order.At,post.at);
            if(!HasLift(source,order,route))continue;
            if(order.At!=post.at && route.Count==0)continue;
            ResetOrder(order);
            order.Order="assist";order.Host=host.Tag;order.Theatre=foe.Tag;
            order.Front=post.at;order.Route=route;order.Objective=fixedSite?post.at:0;
            order.Duty="ally";order.Until=D+42;
            int index=sites.FindIndex(p=>p.at==post.at);
            sites[index]=(post.at,post.score-order.Divisions*9);
            return true;
        }
        return false;
    }

    public Result AskForces(Country host,Country source,Country enemy,int destination=0)
    {
        if(!AI(source) || !host.Active || !source.Active || !Allies(host,source) || host==source ||
            !source.Hostile(enemy.Tag) || !host.Hostile(enemy.Tag))return Result.No("需与受邀盟友共同参战");
        if(host.Power<12 || !Ready("plea/"+host.Tag+"/"+source.Tag,90))
            return Result.No("请求协防需 12 政治点，同一盟友 90 天内只可请求一次");
        var result=OfferAid(source,host,enemy,destination);
        if(!result.Ok && destination>0 && destination<Map.Length && Controller(destination)==host &&
            source.VictoryLoss<=.06 && source.Stability>=22 && source.Opinion(host.Tag)>=15 && source.Fatigue<=60)
        {
            // When the original quota is already in the field, ask an
            // unengaged detachment to change its destination on the road.
            var candidates=source.Armies.Where(u=>u.Host==host.Tag && u.Theatre==enemy.Tag &&
                !u.Afloat && u.Front!=destination && !Pinned(u.At) && !InAction(u.Id) && u.RestUntil<=D &&
                !Map[u.At].Adjacent.Any(i=>source.Hostile(R(i).Control)))
                .OrderBy(u=>Distance(u.At,destination));
            foreach(var unit in candidates)
            {
                var draft=unit.Draft();
                if(!AidPost(source,draft,host,enemy,[(destination,100)],true))continue;
                if(draft.Route.FirstOrDefault()==unit.To)
                {
                    draft.From=unit.From;draft.To=unit.To;draft.Depart=unit.Depart;draft.Arrive=unit.Arrive;
                    draft.DepartHour=unit.DepartHour;draft.ArriveHour=unit.ArriveHour;
                }
                unit.Accept(draft);
                result=Result.Yes($"{source.Name}调转现有援军 #{unit.Id} · {unit.Divisions} 个师前往{At(destination)}");
                Report("reliefcolumn",source.Tag,host.Tag,destination,result.Message,unit.Divisions.ToString());
                break;
            }
        }
        if(!result.Ok)return result;
        host.Power-=12;S.Timers["plea/"+host.Tag+"/"+source.Tag]=D;
        return result;
    }

    private Result OfferAid(Country source,Country host,Country foe,int destination=0)
    {
        if(source.VictoryLoss>.06 || source.Stability<22 || source.Opinion(host.Tag)<15 || source.Fatigue>60)
            return Result.No("盟友优先保卫本土或对我方缺乏信任");
        bool border=Contact(source,foe);
        int amount=Math.Min(source.Divisions-1,(int)Math.Ceiling(source.Divisions*(border?.23:.49)))-
            source.Armies.Where(u=>u.Host!="").Sum(u=>u.Divisions);
        if(amount<=0)return Result.No("当前援军已达到盟友能够承受的规模");
        var free=source.Armies.Where(u=>u.Order=="auto" && !Posted(u,D) && !InAction(u.Id) &&
            u.RestUntil<=D && u.To==0 && u.Org>.37 && !Pinned(u.At) && (!border || u.At!=source.Capital))
            .OrderBy(u=>u.At==source.Capital).ThenBy(u=>Distance(u.At,host.Capital)).ToArray();
        if(free.Length==0)return Result.No("盟友没有待命部队");
        var chosen=new List<int>();
        foreach(var u in free)
        {
            if(amount<=0)break;
            if(u.Divisions>amount)continue;
            chosen.Add(u.Id);amount-=u.Divisions;
        }
        if(chosen.Count==0)
        {
            var parent=free[0];
            if(parent.Divisions<=1)return Result.No("盟友需留守最后一个师");
            int number=Math.Clamp(amount,1,parent.Divisions-1);
            var candidate=parent.Draft();
            candidate.Divisions=number;
            var sites=destination>0 && destination<Map.Length && Controller(destination)==host?
                new List<(int at,double score)>{(destination,100)}:ReliefSites(host,foe);
            if(destination!=0 && (destination<=0 || destination>=Map.Length || Controller(destination)!=host) ||
                !AidPost(source,candidate,host,foe,sites,destination>0))
                return Result.No("当前无法抵达该防区");
            var reserve=Detach(source,parent,number);
            reserve.Accept(candidate);S.Timers["aidforce/"+source.Tag]=D;
            Report("reliefcolumn",source.Tag,host.Tag,reserve.Front,$"{reserve.Name}将开往{At(reserve.Front)}。",number.ToString());
            return Result.Yes($"{source.Name}向{At(reserve.Front)}派出 {number} 个师");
        }
        return AidForces(source,host,foe,chosen.ToArray(),destination);
    }

    private void StandDownAid(Country source,Army u)
    {
        ResetOrder(u);
        if(u.Afloat || Controller(u.At)==source || !source.Active || !Friendly(source,u.At))return;
        if(!AI(source))
        {
            u.Order="hold";
            if(Controller(source.Capital)==source)DirectArmy(source,u,"move",source.Capital);
            return;
        }
        // Keep returning AI formations available to the home defence planner.
        u.Route=Route(source,u.At,source.Capital);
    }

    private void MaintainAid()
    {
        foreach(var c in S.Countries.Values)
        {
            foreach(var u in c.Armies)
            {
                if(u.Afloat || u.Host=="")continue;
                var host=C(u.Host);
                if(!c.Active || !Allies(c,host) || !c.Hostile(u.Theatre) || !host.Hostile(u.Theatre) || !host.Active)
                {
                    StandDownAid(c,u);
                    if(!Friendly(c,u.At) && !c.Hostile(R(u.At).Control))ReturnForces(c);
                    continue;
                }
                if(InAction(u.Id) || Pinned(u.At) || u.RestUntil>D)continue;
                var enemy=C(u.Theatre);
                bool lost=Controller(u.Front)!=host;
                bool stale=u.Until<=D && u.Objective==0 && u.Route.Count==0 &&
                    !Map[u.At].Adjacent.Any(i=>c.Hostile(R(i).Control));
                if(!lost && !stale)
                {
                    if(u.At==u.Front || u.Route.Count>0 && u.Route.All(i=>Friendly(c,i)))continue;
                    var path=Route(c,u.At,u.Front);
                    if(path.Count>0)
                    {
                        if(u.To!=path[0])u.To=u.From=u.Arrive=u.Depart=0;
                        u.Route=path;
                        continue;
                    }
                    if(u.Objective!=0)
                    {
                        // Explicit destinations never silently change to another city.
                        u.Route.Clear();u.To=u.From=u.Arrive=u.Depart=0;
                        continue;
                    }
                }
                if(lost && u.Objective!=0){StandDownAid(c,u);continue;}
                var posts=ReliefSites(host,enemy);
                if(!AidPost(c,u,host,enemy,posts,false))StandDownAid(c,u);
            }
        }
    }
}
