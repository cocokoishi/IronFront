using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed class WartimeColumn
{
    public int At,Goal,Start,Next,Stranded=-1,Workshop,Transport;
    public double Arms,Civil;
    public List<int> Route=[];
}

public sealed record Refuge(int At,string Name,string Host,int Km,int FrontKm,int Days,int Workshop,double Score);

public sealed partial class Simulation
{
    private int[] Incursion(Country c)=>c.Rivals.SelectMany(tag=>Border(c,C(tag)))
        .Where(e=>!IsOverseas(c,e.From)).Select(e=>e.To).Distinct().ToArray();

    private static double FrontRange(int[] front,int tile)
    {
        double best=3300;
        foreach(int other in front)best=Math.Min(best,Distance(tile,other));
        return best;
    }

    // A wartime administration may be hosted by a consenting ally. Its flag,
    // logistics network, factories and control of the district remain unchanged.
    private bool MayHost(Country c,int tile)
    {
        var host=Controller(tile);
        if(host==c)return IsCore(c.Tag,tile);
        if(c.Tag=="CHI" && host.Tag=="SIC" && c.Hostile("JAP") &&
            (c!=Player || Note("sichuan")!=null))
            return tile==YangtzeOffices.Chongqing && Signed("sichuan") && MayReceiveCabinet(c,host);
        return host.Active && AI(host) && Allies(c,host) && !c.Hostile(host.Tag) &&
            host.Rivals.Any(c.Hostile) && host.Capital!=tile &&
            host.Opinion(c.Tag)>=45 && host.VictoryLoss<.25 && host.Stability>=22 &&
            Map[tile].Tag==host.Tag && !S.Countries.Values.Any(o=>o.WartimeSeat==tile || o!=c && o.Column?.Goal==tile);
    }

    private int LegTime(int from,int to)=>
        Math.Clamp((int)Math.Ceiling(RoadCost(from,to)/(45+9*R(to).Rail)),1,24);

    public Refuge[] RefugeSites(Country c)
    {
        if(!c.Active || !c.AtWar || c.Column!=null || c.WartimeSeat!=0 || S.Exercise!=null ||
            c.Capital!=c.OriginalCapital || Controller(c.Capital)!=c)return [];
        var front=Incursion(c);
        if(front.Length==0)return [];
        int from=c.Capital;
        double pressure=FrontRange(front,from);
        var options=new List<Refuge>();
        foreach(var p in Hubs)
        {
            int tile=p.Id;
            if(tile==from || p.Value<4 || !MayHost(c,tile) || IsOverseas(c,tile) ||
                R(tile).Damage>.55 || Pinned(tile))continue;
            double km=Distance(from,tile);
            if(km<155 || km>2550)continue;
            double safe=FrontRange(front,tile);
            if(safe<Math.Max(235,Math.Min(840,pressure+105)))continue;
            var route=Route(c,from,tile,false,false);
            if(route.Count==0 || route.Any(id=>!Allies(c,Controller(id))))continue;
            int workshop=route.LastOrDefault(i=>Controller(i)==c && IsCore(c.Tag,i) && Map[i].IsHub && Map[i].Value>=3);
            if(workshop==0)
                workshop=route.LastOrDefault(i=>Controller(i)==c && IsCore(c.Tag,i));
            if(workshop==0 || Distance(workshop,from)<90)continue;
            int days=6,here=from;
            foreach(int next in route){days+=LegTime(here,next);here=next;}
            double score=8*p.Value+3*R(tile).Rail+Math.Min(1450,safe)*.057-
                days*.4-35*R(tile).Damage-(p.Port?15:0)+(p.Difficulty-1)*32-
                (Controller(tile)!=c?5:0)+(p.Flags.Contains('i')?12:0);
            options.Add(new Refuge(tile,p.Name,R(tile).Control,(int)km,(int)safe,days,workshop,Math.Round(score,2)));
        }
        return options.OrderByDescending(x=>x.Score).ThenBy(x=>x.At).ToArray();
    }

    private Result EvacuationCheck(Country c,int target,out Refuge? option)
    {
        option=null;
        if(!c.AtWar)return Result.No("仅在战时可以启动撤离");
        if(c.Column!=null || c.WartimeSeat!=0)return Result.No("政府已经迁出或正在转移途中");
        if(c.Power<20)return Result.No("转移行政机关需要 20 政治点");
        option=RefugeSites(c).FirstOrDefault(p=>target==0 || p.At==target);
        if(option==null)return Result.No("请选择有连续陆路、防区更安全、有本国后方厂址的城市");
        return Result.Yes("撤离路线可用");
    }

    public Result Evacuate(Country c,int target=0)
    {
        var valid=EvacuationCheck(c,target,out var option);
        if(option==null)return valid;
        var column=c.Column=new WartimeColumn{At=c.Capital,Goal=option.At,Workshop=option.Workshop,
            Start=D,Next=D+6,Route=Route(c,c.Capital,option.At,false,false)};
        c.Power-=20;c.Stability=Limit(c.Stability-2,1,100);
        // Only dismantle pre-war plant in the actual departure city. Placed
        // buildings keep their original slots and cannot be counted twice.
        var site=Map[c.Capital];var r=R(c.Capital);
        if(site.Tag==c.Tag && r.MovedArms>=0 && r.MovedCivil>=0)
        {
            double part=Weight(site)/Math.Max(1,IndustryWeight[site.Tag]);
            double share=Limit(.29+r.Rail*.048-R(site.Id).Damage*.18,.16,.72);
            column.Arms=part*c.Def.Arms*share;
            column.Civil=part*c.Def.Civil*share;
            r.MovedArms-=column.Arms;r.MovedCivil-=column.Civil;
        }
        UpdateIndustry(c);
        S.Choices.RemoveAll(q=>q.Key=="relocate" && q.Tag==c.Tag);
        S.Revision++;
        Report("evacuate",c.Tag,at:option.At,note:$"车队从{At(c.Capital)}出发，约需 {option.Days} 天。计划在{At(column.Workshop)}安置拆出的设备。");
        return Result.Yes($"政府转往{option.Name}，预计 {Format(D+option.Days)} 抵达，途中设备停止生产");
    }

    private void DeliverPlant(Country c,WartimeColumn column)
    {
        if(column.Civil+column.Arms<=0 || Controller(column.At)!=c)return;
        var r=R(column.At);
        r.MovedArms+=column.Arms;r.MovedCivil+=column.Civil;
        Report("workshop",c.Tag,at:column.At,note:$"折合 {column.Arms:0.00} 座军工厂和 {column.Civil:0.00} 座民用厂的设备已重新投产。");
        column.Arms=column.Civil=0;
        UpdateIndustry(c);S.Revision++;
    }

    private void StopColumn(Country c,string reason)
    {
        if(c.Column is not {} column)return;
        if(Controller(column.At)==c && !Pinned(column.At))DeliverPlant(c,column);
        c.Column=null;S.Revision++;
        Report("disperse",c.Tag,at:column.At,note:reason+(column.Arms+column.Civil>0?" 仍在运输中的设备已经损失。":""));
    }

    private void CivilDefence(Country c)
    {
        if(!c.AtWar)
        {
            if(c.Column!=null || c.WartimeSeat>0)DemobilizeGovernment(c);
            return;
        }
        if(c.WartimeSeat>0)
        {
            if(!Allies(c,Controller(c.WartimeSeat)) || !Controller(c.WartimeSeat).Active || OfficeHostChanged(c,c.WartimeSeat))
            {
                Report("disperse",c.Tag,at:c.WartimeSeat,note:"临时驻地丧失，机关转由后方司令部接管。");
                c.WartimeSeat=0;c.Stability=Limit(c.Stability-6,1,100);S.Revision++;
            }
            return;
        }
        if(c.Column is not {} column)
        {
            if(S.Exercise!=null || !Every(c,14) || c.Power<20 || c.Capital!=c.OriginalCapital ||
                !(AI(c) || c.Tag==S.Player) || c.Def.Civil<6 || !Ready("relocate/"+c.Tag,180))return;
            var warning=CapitalAlert(c);
            if(warning.Axis==0 || warning.FrontDays>130+warning.Margin)return;
            var option=FirstOffice(c,RefugeSites(c));
            if(option==null || !CapitalAlert(c,option.Days).Urgent)return;
            if(AI(c))Evacuate(c,option.At);
            else AddIncident(c,"relocate",option.At,option.Host==c.Tag?"":option.Host);
            return;
        }
        if(column.Transport>0){TrackCabinet(c,column);return;}
        if(!Controller(column.At).Active || !Controller(column.Goal).Active || !Allies(c,Controller(column.At)) ||
            !Allies(c,Controller(column.Goal)) || OfficeHostChanged(c,column.Goal))
        {
            StopColumn(c,"车队位置或目的地已失去友方控制。");return;
        }
        if(D<column.Next)return;
        if(column.Stranded>=0 || column.Route.Count==0 || !Allies(c,Controller(column.Route[0])) || Pinned(column.Route[0]))
        {
            var route=Route(c,column.At,column.Goal,false,false);
            if(route.Count==0 || route.Any(i=>!Allies(c,Controller(i))) || Pinned(route[0]))
            {
                if(column.Stranded<0)column.Stranded=D;
                if(D-column.Stranded>=21)StopColumn(c,"道路封锁已持续三周。");
                return;
            }
            column.Route=route;column.Stranded=-1;
            column.Workshop=route.LastOrDefault(i=>Controller(i)==c && IsCore(c.Tag,i),column.At);
            column.Next=D+LegTime(column.At,route[0]);
            return;
        }
        if(column.At==c.OriginalCapital && column.Next==column.Start+6)
        {
            column.Next+=LegTime(column.At,column.Route[0]);
            return;
        }
        column.At=column.Route[0];column.Route.RemoveAt(0);
        if(column.At==column.Workshop || Controller(column.At)==c && column.Route.All(i=>Controller(i)!=c))
            DeliverPlant(c,column);
        if(column.At==column.Goal)
        {
            c.WartimeSeat=column.Goal;c.Column=null;S.Revision++;
            Report("seat",c.Tag,at:c.WartimeSeat,note:$"陆军补给总部仍设在{At(c.Capital)}。");
        }
        else column.Next=D+LegTime(column.At,column.Route[0]);
    }

    private void DemobilizeGovernment(Country c,bool returned=true)
    {
        S.Choices.RemoveAll(q=>q.Tag==c.Tag && q.Key=="relocate");
        if(c.Column!=null)StopColumn(c,"战时转移命令已解除。");
        if(c.WartimeSeat!=0)
        {
            c.WartimeSeat=0;S.Revision++;
            if(returned)Report("returnseat",c.Tag,at:c.Capital,note:"战时安置的厂房保留在当地。");
        }
    }

    private int ReserveHeadquarters(Country c)
    {
        int[] front=Incursion(c);
        int best=0;double score=double.NegativeInfinity;
        foreach(int i in Lands(c.Tag))
        {
            var p=Map[i];
            if(!p.IsHub || p.Tag!=c.Tag || IsOverseas(c,i))continue;
            double gap=FrontRange(front,i);
            double current=p.Value*4+R(i).Rail+Math.Min(725,gap)*.06-(gap<140?20:0)-
                (Pinned(i)?60:0)-(c.WartimeSeat>0?Distance(i,c.WartimeSeat)*.042:0);
            if(current>score){score=current;best=i;}
        }
        return best>0?best:Lands(c.Tag).MaxBy(i=>Map[i].Value+(Map[i].Tag==c.Tag?5:0));
    }
}
