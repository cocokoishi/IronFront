using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed record PocketRisk(int At,string Name,int[] Units,int Divisions,int Exits,
    int HostileEdges,int Depth,int[] Route,int Breach,bool Pinned,double Org,double Supply,string Advice,
    double Stocks,double Delivery,int Fastest,int Slowest)
{
    public bool Isolated=>Depth<0;
    public int Exit=>Route.Length>0?Route[0]:0;
}

public sealed partial class Simulation
{
    // Find the secure interior first. Occupied depots may be usable today
    // while still relying on a single exposed crossing several cells back.
    // Only the national rear, functioning port links and allied lines are
    // anchors. Then propagate outwards one threatened field at a time.
    private readonly int[] _rearDepth=new int[Map.Length],_frontEdges=new int[Map.Length],
        _escapeVia=new int[Map.Length],_escapeWave=new int[Map.Length];

    private void Interior(Country c,double[] km)
    {
        const int unseen=int.MaxValue;
        int n=0,head=0;
        var land=Lands(c.Tag);
        var tree=_routesByNation[c.Index]!;
        foreach(int at in land)
        {
            _escapeVia[at]=0;
            int pressure=0;
            bool anchor=at==c.Capital || tree.Parent[at]==BySea && c.SeaAccess>.15;
            foreach(int next in Map[at].Adjacent)
            {
                var neighbor=_holder[next];
                if(neighbor==c)continue;
                if(c.Hostile(neighbor.Tag))pressure++;
                else if(double.IsFinite(km[next]) && Allies(c,neighbor) && tree.Parent[at]==next)anchor=true;
            }
            _frontEdges[at]=pressure;
            if(!double.IsFinite(km[at]))_rearDepth[at]=-1;
            else if(anchor){_rearDepth[at]=0;_escapeWave[n++]=at;}
            else _rearDepth[at]=unseen;
        }
        while(head<n)
        {
            int at=_escapeWave[head++];
            foreach(int next in Map[at].Adjacent)
            {
                if(_holder[next]!=c || _rearDepth[next]!=unseen || _frontEdges[next]>0)continue;
                _rearDepth[next]=0;
                _escapeWave[n++]=next;
            }
        }
        head=0;
        while(head<n)
        {
            int at=_escapeWave[head++];
            int depth=_rearDepth[at]+1;
            foreach(int next in Map[at].Adjacent)
            {
                if(_holder[next]!=c || _rearDepth[next]<depth)continue;
                if(_rearDepth[next]==unseen)
                {
                    _escapeVia[next]=at;_rearDepth[next]=depth;_escapeWave[n++]=next;
                    continue;
                }
                // Both alternatives get out in the same number of steps.
                // Favor a wider, unpinned route over marching into a battle.
                int other=_escapeVia[next];
                double Cost(int i)=>_frontEdges[i]*151+(Pinned(i)?540:0)+km[i]*.29+
                    R(i).Damage*96-R(i).Rail*17+Distance(next,i);
                if(Cost(at)<Cost(other))_escapeVia[next]=at;
            }
        }
        // A surviving supply connection through a friendly enclave can lie
        // outside this country's own road graph. Never call it a pocket.
        foreach(int at in land)if(_rearDepth[at]==unseen)_rearDepth[at]=0;
    }

    private int OpenRoad(Country c,int at,double[] network)
    {
        int gate=0;
        double least=double.PositiveInfinity;
        foreach(int i in Map[at].Adjacent)
        {
            if(!c.Hostile(_holder[i].Tag))continue;
            foreach(int j in Map[i].Adjacent)
            {
                if(_holder[j]!=c || !double.IsFinite(network[j]) || Pinned(j))continue;
                double cost=ApproachObstacle(c,_holder[i],at,i)*180+Distance(at,i)+network[j]*.32-R(i).Rail*7;
                if(cost>=least)continue;
                least=cost;gate=i;
            }
        }
        return gate;
    }

    public PocketRisk[] Pockets(Country c)
    {
        if(!c.Active || !c.AtWar || c.Armies.Count==0)return [];
        var net=Network(c);
        Interior(c,net);
        var threatened=c.Armies.Where(u=>!u.Afloat && !u.Withdrawing(D) && _holder[u.At]==c && u.At!=c.Capital &&
            (_rearDepth[u.At]<0 || _rearDepth[u.At]>1 || _rearDepth[u.At]==1 && _frontEdges[u.At]>=3));
        var list=new List<PocketRisk>();
        foreach(var stack in threatened.GroupBy(u=>u.At))
        {
            int at=stack.Key,depth=_rearDepth[at];
            int exits=0;
            foreach(int i in Map[at].Adjacent)
                if(_holder[i]==c && _rearDepth[i]>=0 && _rearDepth[i]<depth)exits++;
            if(depth==1 && exits>=2)continue;
            int divisions=stack.Sum(u=>u.Divisions);
            double org=stack.Sum(u=>u.Divisions*u.Org)/divisions;
            double supply=stack.Sum(u=>u.Divisions*u.Supply)/divisions;
            int breach=depth<0?OpenRoad(c,at,net):0;
            int[] route=depth<=0?[]:new int[depth];
            int p=at;
            for(int i=0;i<route.Length;i++)route[i]=p=_escapeVia[p];
            string advice=depth<0?breach>0?$"争夺{At(breach)}可接通后方":"寻求外线解围":
                Pinned(at)?"正在交火，评估脱离":$"经{At(route[0])}向后方转移";
            double stocks=0;
            int slow=0,fast=int.MaxValue;
            foreach(var unit in stack)
            {
                stocks+=unit.Divisions*unit.Stocks;
                int step=at,days=Math.Max(0,unit.RestUntil-D);
                foreach(int next in route)
                {
                    days+=LegDays(c,unit,step,next);
                    step=next;
                }
                slow=Math.Max(slow,days);fast=Math.Min(fast,days);
            }
            list.Add(new(at,At(at),stack.Select(u=>u.Id).ToArray(),divisions,exits,_frontEdges[at],
                depth,route,breach,Pinned(at),org,supply,advice,stocks/divisions,depth<0?0:SupplyAt(c,at),fast,slow));
        }
        return list.OrderByDescending(p=>p.Isolated).ThenByDescending(p=>p.Depth).ThenByDescending(p=>p.Divisions).ToArray();
    }

    public Result FallBack(Country c,int at)
    {
        var risk=Pockets(c).FirstOrDefault(x=>x.At==at);
        if(risk==null)return Result.No("该处没有需要转移的危险编组");
        if(risk.Isolated)return Result.No(risk.Breach>0?$"退路已断，请先打通{At(risk.Breach)}":"退路已断，需要外线解围");
        if(risk.Pinned)return BreakOff(c,at,risk.Exit);
        var army=c.Armies.Where(u=>!u.Afloat && !u.Withdrawing(D) && u.At==at).ToArray();
        if(army.Any(u=>InAction(u.Id)))return Result.No("请先停止正在进行的进攻或支援");
        foreach(var u in army)
        {
            ResetOrder(u);u.Order="move";
            u.Objective=risk.Route[^1];u.Route=[..risk.Route];
        }
        RetireOrders();
        return Result.Yes($"{risk.Divisions} 师经 {At(risk.Exit)} 向后方转移");
    }

    private void ProtectWithdrawal(Country c)
    {
        if(!AI(c) || !c.AtWar)return;
        var pockets=Pockets(c);
        if(pockets.Length==0)return;
        var stacks=c.Armies.Where(u=>!u.Afloat && !u.Withdrawing(D)).ToLookup(u=>u.At);
        var expected=new Dictionary<int,int>();
        foreach(var unit in c.Armies)
        {
            int end=unit.Route.Count>0?unit.Route[^1]:unit.At;
            expected[end]=expected.GetValueOrDefault(end)+unit.Divisions;
        }
        foreach(var risk in pockets)
        {
            int at=risk.At;
            if(risk.Isolated)
            {
                if(risk.Pinned && Map[at].Port && risk.Org<.49 && stacks[at].All(u=>u.Order=="auto") &&
                    S.Battles.Any(e=>e.To==at && e.Defender==c.Tag && e.Progress>.46 && e.Forecast>.52) &&
                    BreakOff(c,at).Ok)continue;
                if(risk.Breach!=0)OpenCorridor(c,risk);
                continue;
            }
            if(risk.Exit==0)continue;
            bool gateUnderFire=Pinned(risk.Exit);
            bool critical=gateUnderFire || risk.Depth>=3 || risk.Exits==1 && risk.HostileEdges>=4;
            bool drained=risk.Supply<.48 || risk.Org<.50;
            bool home=Map[at].Tag==c.Tag && (Map[at].Value>=6 || R(at).Fort>=3);
            if(!critical && !drained && (risk.Exits>=2 || risk.Depth==1))continue;
            // A ready mobile column can exploit a fleeting opening when
            // its supply and organization let it turn around under pressure.
            if(!gateUnderFire && risk.Depth<=2 && risk.Supply>.67 && risk.Org>.63 && c.Posture=="rapid")continue;
            // A pinned formation can only leave by a fighting withdrawal.
            // Do not relinquish a city on the strength of a warning alone.
            if(risk.Pinned)
            {
                var battle=S.Battles.Find(b=>b.To==at && b.Defender==c.Tag);
                if(battle==null || gateUnderFire || battle.Progress<(home?.75:.52) ||
                    risk.Org>.42 && risk.Supply>.4 || battle.Forecast<.55)continue;
                if(stacks[at].All(u=>u.Order=="auto"))BreakOff(c,at,risk.Exit);
                continue;
            }
            var force=stacks[at].Where(u=>u.Order=="auto" && u.To==0 && !InAction(u.Id) &&
                u.RestUntil<=D && u.Duty!="fallback").OrderByDescending(u=>u.Org*u.Strength*u.Usable).ToArray();
            if(force.Length==0)continue;
            bool screen=home || CoverJunction(c,risk) || !critical && !drained ||
                force.Length>1 && risk.Depth<=2 && !gateUnderFire;
            bool guarded=stacks[at].Any(u=>u.Order=="hold" || Posted(u,D) && u.Duty=="guard");
            foreach(var unit in force)
            {
                if(Posted(unit,D) && unit.Duty=="guard")continue;
                string foe=unit.Theatre;
                if(!c.Hostile(foe))continue;
                if(screen && !guarded)
                {
                    PostUnit(c,unit,foe,at,"screen",7);
                    guarded=true;continue;
                }
                // Cover the narrow escape at its vulnerable end. The rest
                // move to the first inland position on actual marching legs.
                bool reinforce=risk.Depth>1 && !HasScreen(c,risk.Exit);
                int length=reinforce?1:risk.Route.Length;
                int goal=risk.Route[length-1];
                int old=unit.Route.LastOrDefault(unit.At);
                expected[old]=expected.GetValueOrDefault(old)-unit.Divisions;
                unit.Route=[..risk.Route.Take(length)];
                // A threatened corridor may have only one throat. Once
                // through, disperse the retreat into separate supply areas.
                if(!reinforce && expected.GetValueOrDefault(goal)+unit.Divisions>8)
                {
                    double Cost(int pos)=>expected.GetValueOrDefault(pos)*17+
                        (1-SupplyAt(c,pos))*215+Distance(goal,pos)*.58;
                    int next=goal;
                    double best=Cost(goal);
                    foreach(int n in Map[goal].Adjacent)
                    {
                        if(_holder[n]!=c || _rearDepth[n]!=0 || _frontEdges[n]>0 || Pinned(n))continue;
                        double price=Cost(n);
                        if(price>=best)continue;
                        best=price;next=n;
                    }
                    if(next!=goal){unit.Route.Add(next);goal=next;}
                }
                expected[goal]=expected.GetValueOrDefault(goal)+unit.Divisions;
                unit.Front=unit.Post=goal;
                unit.Duty=reinforce?"screen":"fallback";unit.Until=D+12+unit.Route.Count*3;
            }
        }
    }

    private bool HasScreen(Country c,int at)=>c.Armies.Any(u=>!u.Withdrawing(D) &&
        (u.At==at && u.To==0 || u.Route.LastOrDefault()==at) && u.Org>.32 && u.Strength>.32);

    private void OpenCorridor(Country c,PocketRisk risk)
    {
        int at=risk.Breach;
        if(Pinned(at) || !Ready("rest/"+c.Tag+"/"+at,9))return;
        var foe=Controller(at);
        var w=Conflict(c.Tag,foe.Tag);
        if(w==null)return;
        Army? rescue=null;
        double best=0;
        foreach(var u in c.Armies)
        {
            if(u.Theatre!=foe.Tag || u.Order!="auto" || !CanPush(u,D) || InAction(u.Id) ||
                u.Route.Count>0 || !Map[at].Adjacent.Contains(u.At) || !MayLead(c,u,foe,at))continue;
            if(Posted(u,D) && u.Duty=="guard" || u.Org<.28 || u.Strength<.36 || u.Usable<.41)continue;
            double value=UnitWeight(u)*u.Supply*u.Org*(double.IsFinite(TransitKm(c,u.At))?1.7:1);
            if(value>best){rescue=u;best=value;}
        }
        if(rescue==null)return;
        if(!FieldAssessment(w,c,foe,new(rescue.At,at),rescue,false))return;
        CancelPost(rescue);
        Begin(w,c,foe,rescue.At,at,rescue,false);
    }
}
