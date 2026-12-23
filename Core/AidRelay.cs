using static IronFront.Core.Catalog;

namespace IronFront.Core;

// The diplomatic authority approves the transit countries. The goods still
// need a route through their actual stations and the ordinary freight budget.
public sealed record AidRelay(string Code,string Name,int Port,int[] Stops,string[] Permits,double Capacity);

public sealed record AidOption(string Code,string Name,Waybill? Forecast,string Block,double Amount,bool Existing=false);

public sealed partial class Simulation
{
    partial void ChineseRelays(Country source,Country target,List<AidRelay> routes);
    partial void MaritimeRelays(Country source,Country target,List<AidRelay> routes);

    public AidRelay[] RegionalAidRoutes(Country source,Country target)
    {
        if(source==target || !source.Active || !target.Active || source.Hostile(target.Tag))return [];
        var list=new List<AidRelay>();
        ChineseRelays(source,target,list);
        MaritimeRelays(source,target,list);
        return list.ToArray();
    }

    public AidOption[] AidOptions(Country source,Country target,string item,int rate)
    {
        var current=S.Agreements.FirstOrDefault(r=>r.Kind=="aid" && r.A==source.Tag && r.B==target.Tag && r.Goods==item);
        var lines=RegionalAidRoutes(source,target);
        if(current!=null)
        {
            var next=QuoteFreight(current);
            var route=lines.FirstOrDefault(r=>r.Code==current.Relay);
            return [new(current.Relay==""?"direct":current.Relay,
                current.Relay==""?"常规运输":route?.Name??current.Freight?.RelayName??current.Relay,
                next,"已有同种援助计划",current.Amount,true)];
        }
        AidOption Preview(AidRelay? relay)
        {
            string code=relay?.Code??"direct",name=relay?.Name??"常规运输";
            var next=QuoteFreight(new(){A=source.Tag,B=target.Tag,Kind="aid",Goods=item,Amount=rate,Relay=relay?.Code??"",Start=D});
            string block=source==target?"请选择其他受援国":!source.Active || !target.Active || source.Hostile(target.Tag)?"无法援助该国":
                item=="oil" && RestrictsOil(source,target)?"本国正在限制石油出口":
                source.Stock(item)<rate?"库存不足，请减少每日数量":next==null?"无法发运":
                next.Received<=0?next.Status:"";
            return new(code,name,next,block,rate);
        }
        return lines.Select(r=>Preview(r)).Prepend(Preview(null)).ToArray();
    }

    private static bool UsableRelay(AidRelay line)=>line.Code.Length is >0 and <40 && line.Name.Length>0 &&
        line.Stops.Length is >=2 and <=32 && line.Stops.All(i=>i>0 && i<Map.Length) &&
        line.Stops.Distinct().Count()==line.Stops.Length && line.Permits.All(Nations.ContainsKey) &&
        line.Capacity>0 && double.IsFinite(line.Capacity) &&
        (line.Port==0 || line.Port==line.Stops[0] && Map[line.Port].Port);

    public Waybill? QuoteRelay(Country source,Country target,string item,double rate,AidRelay relay)
    {
        if(!UsableRelay(relay) || source==target || !source.Active || !target.Active || source.Hostile(target.Tag) ||
            item is not ("guns" or "tanks" or "trucks" or "planes" or "oil") || rate<=0 || rate>5000 ||
            !double.IsFinite(rate) || item=="oil" && RestrictsOil(source,target))return null;
        var proposed=new Relation{A=source.Tag,B=target.Tag,Goods=item,Kind="aid",Start=D,Amount=rate,Relay=relay.Code};
        return RouteOrders(D+1,proposed,relay).FirstOrDefault(x=>x.Deal==proposed)?.Invoice(D+1);
    }

    public Result RelayAid(Country source,Country target,string item,double rate,AidRelay relay)
    {
        var approved=RegionalAidRoutes(source,target).FirstOrDefault(r=>r.Code==relay.Code);
        if(approved==null)return Result.No("中转各方尚未授权这条援助通路");
        if(S.Agreements.Any(r=>r.Kind=="aid" && r.A==source.Tag && r.B==target.Tag && r.Goods==item))
            return Result.No("已有同种援助计划");
        if(source.Stock(item)<rate || QuoteRelay(source,target,item,rate,approved) is not {Received:>0})
            return Result.No("当前库存、船位或中转地不足以启运");
        AddAid(source,target,item,rate,approved.Code);
        return Result.Yes("经"+approved.Name+"运送援助物资");
    }

    // Survey the same declared corridor on every load. Movement of a
    // frontline must interrupt it rather than silently sending a shipment
    // through a different government without asking for transit rights.
    private readonly Dictionary<(int,int),int[]> _aidSurvey=[];
    private int[] SurveyRelay(int first,int last)
    {
        if(_aidSurvey.TryGetValue((first,last),out var leg))return leg;
        var price=new Dictionary<int,double>{{first,0}};
        var back=new Dictionary<int,int>();
        var queue=new PriorityQueue<int,(double Cost,int Id)>();
        queue.Enqueue(first,(0,first));
        while(queue.TryDequeue(out int at,out var score))
        {
            if(score.Cost>price[at])continue;
            if(at==last)
            {
                var result=new Stack<int>();
                for(int i=last;i!=first;i=back[i])result.Push(i);
                return _aidSurvey[(first,last)]=result.ToArray();
            }
            foreach(int next in Map[at].Adjacent)
            {
                var p=Map[next];
                if(p.Tag!=Map[first].Tag && p.Tag!=Map[last].Tag ||
                    p.Tag!=Map[last].Tag && Map[at].Tag==Map[last].Tag)continue;
                double travel=Math.Max(24,Distance(at,next))*Math.Sqrt(p.Difficulty);
                double trial=score.Cost+travel*(TrunkLines.Joins(at,next)?.73:1);
                if(price.TryGetValue(next,out double old) && trial>=old)continue;
                price[next]=trial;back[next]=at;
                queue.Enqueue(next,(trial,next));
            }
        }
        return _aidSurvey[(first,last)]=[];
    }

    private FreightPath RelayPath(Country source,Country target,AidRelay? line)
    {
        if(line==null || !UsableRelay(line))return FreightPath.Closed;
        var stops=line.Stops;int first=stops[0],last=stops[^1];
        FreightPath Block(int i,string why)=>FreightPath.Closed with{BlockedAt=i,Failure=why,RelayName=line.Name};
        if(!Connected(target.Capital,last))return Block(last,"接收地与后方失联");
        if(line.Port==0 && !Connected(source.Capital,first))return Block(first,"发货站与仓库失联");
        var trail=new List<int>{first};
        foreach(int station in stops.Skip(1))
        {
            var leg=SurveyRelay(trail[^1],station);
            if(leg.Length==0)return Block(station,"中转站之间没有陆路");
            trail.AddRange(leg);
        }
        var roads=new List<FreightStop>();
        double km=0,risk=0;
        int prev=first;
        foreach(int at in trail)
        {
            var tile=R(at);var host=Controller(at);
            if(host!=source && host!=target && (!line.Permits.Contains(host.Tag) ||
                source.Hostile(host.Tag) || target.Hostile(host.Tag)))return Block(at,"中转地不再放行");
            if(Pinned(at) || tile.Damage>=.83)return Block(at,"中转线路受阻");
            if(at==first)continue;
            double distance=Distance(prev,at);
            double damage=Math.Max(tile.Damage,R(prev).Damage);
            double unrest=Math.Max(tile.Resistance,R(prev).Resistance);
            int rail=Math.Min(tile.Rail,R(prev).Rail);
            double terrain=Math.Max(Map[prev].Difficulty,Map[at].Difficulty);
            double cap=(1.6+rail*2.95)*(1-.92*damage)*(1-.007*unrest)/terrain;
            roads.Add(new(prev,at,cap));
            km+=distance;
            risk+=distance*(1+damage*3+unrest*.009)*terrain/(1+rail*.19);
            prev=at;
        }
        FreightPath? sea=null;
        if(line.Port!=0)
        {
            if(R(first).Port<1 || R(first).Damage>.65)return Block(first,"接卸港停用");
            var ports=Harbors(source).Where(i=>Connected(source.Capital,i) && !Pinned(i)).ToList();
            // The ship unloads under the port government's protection.
            // A blockade at the inland recipient's own coast cannot sink it.
            sea=CoastalPath(source,Controller(first),ports,[first]);
            if(sea==null || sea.Efficiency<=0)return Block(first,"航道或装运港关闭");
            roads.InsertRange(0,sea.Stations);
        }
        double efficiency=(sea?.Efficiency??1)*Limit(1-risk/24000,.31,1);
        return new FreightPath(sea?.Name??"陆运",efficiency,km+(sea?.Km??0),roads.ToArray(),sea?.Seas??[])
        {
            RelayName=line.Name,RelayTrack=trail.ToArray(),RelayStops=[..stops],
            RoadKm=km,RelayCapacity=line.Capacity
        };
    }
}
