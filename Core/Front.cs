using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    private readonly record struct Edge(int From,int To);
    private sealed record Theatre(War War,List<Edge> AB,List<Edge> BA)
    {
        public List<Edge> Edges(string tag)=>tag==War.A?AB:BA;
        public bool Land=> AB.Count>0 || BA.Count>0;
    }

    private List<Edge> ContactLine(Country a,Country b)
    {
        var result=new List<Edge>(Border(a,b));
        foreach(var t in Subjects.GetValueOrDefault(a.Tag,[]))
            if(C(t).Overlord==a.Tag && C(t).Active)result.AddRange(Border(C(t),b));
        foreach(var side in S.Countries.Values)
            if(side.Overlord==a.Tag && side.Active && !(Subjects.GetValueOrDefault(a.Tag)?.Contains(side.Tag)??false))
                result.AddRange(Border(side,b));
        return result;
    }
    private static readonly Dictionary<string,string[]> Subjects=new(){
        ["ENG"]=["RAJ","MAL"], ["JAP"]=["MAN","EHB"], ["USA"]=["PHI"], ["HOL"]=["INS"] };

    private void Assign(Country c,List<Theatre> all)
    {
        var fronts=all.Where(t=>t.War.Involves(c.Tag)).ToArray();
        if(fronts.Length==0)return;
        var weights=new Dictionary<string,double>();
        var assigned=new Dictionary<string,double>();
        foreach(var theatre in fronts)
        {
            var w=theatre.War;
            var enemy=C(w.Other(c.Tag));
            var edges=theatre.Edges(c.Tag);
            bool home=edges.Any(e=>Map[e.From].Tag==c.Tag && !IsOverseas(c,e.From));
            double exposure=theatre.Land?1:.018;
            if(home && c.VictoryLoss>.02)exposure*=1.6;
            if(edges.Count>0 && edges.All(e=>R(e.To).Fort>=4) && c.VictoryLoss<.04)exposure*=.3;
            if(edges.Count>0 && edges.All(e=>R(e.From).Fort>=4) && c.Doctrine=="筑垒")exposure*=.73;
            if(!theatre.Land && c.Ships>10 && c.Convoys>16 && c.Yards>0 && c.Ships>enemy.Ships*1.1)exposure=.18;
            if(c.Priority>0 && R(c.Priority).Control==enemy.Tag)exposure*=2.8;
            if(c.AirTarget>0 && R(c.AirTarget).Control==enemy.Tag)exposure*=1.22;
            if(w.A==c.Tag && theatre.Land && w.Start+100>D)exposure*=1.45;
            if(!theatre.Land && all.Any(t=>t.Land && t.War.Involves(c.Tag)))exposure*=.17;
            // A new beachhead cannot immediately receive every opposing
            // division. Keep a mobile reserve against further landings.
            double lift=BeachCapacity(enemy,theatre.Edges(enemy.Tag));
            double reachable=Math.Min(enemy.Divisions,4+lift*1.65);
            weights[enemy.Tag]=Math.Max(.001,exposure*Math.Pow(2+Math.Min(400,reachable),.74)*(home?1.06:1));
            assigned[enemy.Tag]=0;
        }
        foreach(var a in c.Armies)
        {
            if(a.Order!="auto" && assigned.ContainsKey(a.Theatre))
            {
                assigned[a.Theatre]+=a.Divisions;
                continue;
            }
            string which=weights.MaxBy(pair=>
            {
                double location=a.Theatre==pair.Key?1.22:1;
                return pair.Value*location/(assigned[pair.Key]+a.Divisions*.52);
            }).Key;
            assigned[which]+=a.Divisions;
            if(a.Theatre!=which && a.Order=="auto")
            {
                a.Route.Clear();a.To=a.Depart=a.Arrive=0;a.Front=0;
            }
            a.Theatre=which;
        }
        foreach(var t in fronts)
        {
            var edges=t.Edges(c.Tag);
            if(edges.Count==0)continue;
            var other=t.War.Other(c.Tag);
            var taken=new HashSet<int>();
            foreach(var army in c.Armies.Where(a=>a.Order=="auto" && a.Theatre==other))
            {
                if(army.Arrive>D || army.Route.Count>0 || army.RestUntil>D)continue;
                if(edges.Any(e=>e.From==army.At)){taken.Add(army.At);continue;}
                int best=edges.Select(e=>e.From).Distinct().MinByOrDefault(i=>
                    Distance(army.At,i)+(taken.Contains(i)?510:0)-Map[i].Value*9);
                if(best==0)continue;
                taken.Add(best);
                army.Front=best;
                var path=Route(c,army.At,best);
                if(path.Count>0)army.Route=path;
            }
        }
    }

    private static double UnitWeight(Army a) => a.Divisions*a.Strength*(.53+.47*a.Org)*
        (.89+.23*a.Experience)*(a.Type switch {"armor"=>1.36,"motor"=>1.13,"militia"=>.64,"marines"=>1.07,_=>1});
    private double Effective(Country c, Country opponent,War w, List<Edge> edges)
    {
        double operational=0;int groups=0;
        foreach(var a in c.Armies)
        {
            if(a.Theatre!=opponent.Tag)continue;
            double distance=edges.Count==0?0:edges.Min(e=>Distance(a.At,e.From));
            double local=edges.Count==0?1:Limit(1-distance/4400,.34,1);
            operational+=UnitWeight(a)*local;
            groups++;
        }
        if(groups==0)operational=.46;
        operational=Math.Min(operational*(1-c.SecurityFraction),BeachCapacity(c,edges));
        double uncommitted=c.Divisions>0?c.Reserves/(c.Divisions*14000):0;
        double kit=.74+.26*Limit(c.Guns/Math.Max(500,c.Divisions*125));
        double armor=Limit(c.Tanks/Math.Max(20,c.Divisions*86));
        double fuel=FuelReadiness(c,20);
        double tech=1+(c.Has("infantry")?.1:0)+(c.Has("artillery")?.11:0)+(c.Has("automatic")?.11:0);
        double skill=(.35+.84*c.Training)*(.55+.55*c.Readiness)*(.79+.0027*c.Support);
        double warWear=1-c.Fatigue*.0045;
        double motor=1+armor*(.11+(c.Has("medium")?.16:0))*fuel;
        int elapsed=D-w.Start;
        bool inHome=edges.Any(e=>Map[e.From].Tag==c.Tag);
        double reorganization=1;
        if(inHome && w.Surprise>0 && c.Tag==w.B)
        {
            var population=c.Population/1e6;
            double delay=55+Math.Sqrt(population)*16+Math.Min(68,Origins[c.Tag].Count(id=>Map[id].IsHub)*.4);
            double spread=Limit(.17+Math.Sqrt(population)*.033,.2,.66);
            reorganization=1-spread*Limit(1-elapsed/delay);
        }
        // Armies committed to an entrenched line need time to turn if
        // a neighboring buffer collapses and exposes an unfortified flank.
        if(c.Doctrine=="筑垒" && inHome && edges.Any(e=>R(e.From).Fort<3 && Map[e.To].Tag!=opponent.Tag &&
            Map[e.To].Tag!=c.Tag && D-R(e.To).LastChange<145))
            reorganization*=.56;
        if(inHome && c.Doctrine=="筑垒" && c.VictoryLoss>.12)reorganization*=.76;
        bool isolated=c.CapitalLostDay>=0;
        if(isolated)reorganization*=c.Doctrine=="纵深"?.93:.81;
        if(c.Doctrine=="纵深" && inHome)reorganization*=1+Limit(elapsed/500.0)*Limit(uncommitted)*.18;
        double attackPlan=c.Tag==w.A?1+w.Surprise*Limit(1-elapsed/135.0):1;
        return Math.Max(.32,operational*tech*kit*skill*motor*warWear*attackPlan*reorganization);
    }
    private double GroundAir(Country c,Country enemy,int target)
    {
        double planes=ReadyPlanes(c)/Math.Max(1,c.Rivals.Count*.46);
        if(c.AirTarget>0)planes*=Distance(c.AirTarget,target)<420?1.42:.7;
        double cover=1,nearest=double.MaxValue;
        foreach(int i in Lands(c.Tag))
        {
            if(R(i).Airfield<=0)continue;
            nearest=Math.Min(nearest,Distance(i,target));
        }
        if(nearest>780)cover=.28;
        else if(nearest>430)cover=.68;
        return planes*cover*(c.Has("fighter")?1.2:1)*(c.Has("interceptor")?1.22:1)*(c.Has("jets")?1.35:1)
            *(c.Has("aviation")?1.12:1)*(c.AirMission=="reserve"?.11:1)*(.31+.69*FuelReadiness(c,6));
    }

    private double AttackFactor(Country a,Country b)
    {
        double fuel=FuelReadiness(a,12);
        double mobility=a.Doctrine switch {"机动"=>1.12+.18*fuel, "筑垒"=>.8, "纵深"=>.96, "游击"=>.87,_=>1.0};
        double stance=a.Posture switch { "rapid"=>1.13, "hold"=>.67, "cautious"=>.92,_=>1 };
        return mobility*stance*(.82+.18*fuel)*(.91+.19*a.Planning)*
            (a.Has("combined")?1.14:1)*(a.Has("radio")?1.07:1)*(b.Has("antitank") && a.Doctrine=="机动"?.85:1);
    }
    private double DefendFactor(Country b,int at)
    {
        double fixedWorks=(b.Doctrine=="筑垒"?1.14:1)*(b.Has("defense")?1.12:1);
        double guerrilla=b.Doctrine=="游击" && Map[at].Tag==b.Tag?1.21:1;
        double posture=b.Posture switch {"hold"=>1.09,"rapid"=>.95,_=>1};
        return fixedWorks*posture*guerrilla*(1+R(at).Entrenchment*.44);
    }

    public double Obstacle(Country a,Country b,int target)
    {
        var place=Map[target];var r=R(target);
        double river=place.River?(a.Has("engineer")?1.035:1.15):1;
        double fort=1+r.Fort*(a.Has("engineer")?.165:.24)*(1-r.Damage*.55);
        double urban=place.Value>=9?1.42:place.Value>=6?1.12:1;
        if(place.Capital && b.Capital==target)urban*=1.13;
        if(b.Doctrine=="纵深" && place.Tag==b.Tag && place.Value>=8)
            urban*=1+Math.Min(.74,1.12*b.VictoryLoss)+Math.Min(.34,b.Population/340000000);
        return Math.Pow(place.Difficulty,.7)*river*fort*urban;
    }

    private bool Ordered(Country c,string other) => c.Armies.Any(a=>a.Theatre==other && a.Executing);
    private bool Attacking(Country c,string other) => Ordered(c,other) || AI(c) && c.Posture!="hold"
        || !c.Auto && c.Armies.Any(a=>a.Theatre==other && a.Order=="auto") && c.Decisions.Contains("delegate");

    private readonly int[] _fortified=new int[Map.Length];
    private void Entrench(Country side,List<Edge> edges)
    {
        foreach(var e in edges)
        {
            if(_fortified[e.From]==D || R(e.From).Control!=side.Tag)continue;
            _fortified[e.From]=D;
            var r=R(e.From);
            bool staying=side.Posture=="hold" || side.Armies.Any(u=>u.At==e.From &&
                u.Order is "hold" or "front" && !u.Executing);
            double work=staying?.024*(.5+.5*SupplyAt(side,e.From))*(side.Has("engineer")?1.18:1):-.003;
            r.Entrenchment=Limit(r.Entrenchment+Pulse*work);
        }
    }

    private void StrikeLand(Theatre front)
    {
        var w=front.War;
        var a=C(w.A);var b=C(w.B);
        var left=front.AB;var right=front.BA;
        double strengthA=Effective(a,b,w,left), strengthB=Effective(b,a,w,right);
        w.EffortA=strengthA;w.EffortB=strengthB;
        if(!front.Land) {NavalFront(w,a,b);return;}
        if(left.Count>0 && right.Count==0) strengthB=Effective(b,a,w,left.Select(e=>new Edge(e.To,e.From)).ToList());
        if(right.Count>0 && left.Count==0) strengthA=Effective(a,b,w,right.Select(e=>new Edge(e.To,e.From)).ToList());
        w.EffortA=strengthA;w.EffortB=strengthB;
        Entrench(a,left);Entrench(b,right);
        double lead=strengthA/strengthB;
        Direction(w,a,b,left,lead);Direction(w,b,a,right,1/lead);
        w.Momentum=w.Momentum*.72+Math.Clamp(Math.Log(lead),-2,2)*.28;
        if(!w.Active)return;
        bool forward=left.Count>0 && Attacking(a,b.Tag);
        bool reverse=right.Count>0 && Attacking(b,a.Tag);
        if(!forward && !reverse)return;
        // A fortified western frontier is unattractive even to a superior army.
        double x=forward ? lead*AttackFactor(a,b)/left.Min(e=>Obstacle(a,b,e.To)):0;
        double y=reverse ? AttackFactor(b,a)/lead/right.Min(e=>Obstacle(b,a,e.To)):0;
        if(forward && left.All(e=>R(e.To).Fort>=4) && x<2.45)x=0;
        if(reverse && right.All(e=>R(e.To).Fort>=4) && y<2.45)y=0;
        if(w.PlanA.Advancing)x*=1.28;
        if(w.PlanB.Advancing)y*=1.28;
        if(Ordered(a,b.Tag))x+=3;
        if(Ordered(b,a.Tag))y+=3;
        if(x>.76 && (x>=y || x>1.05)) Launch(w,a,b,left,x);
        if(y>.76 && (y>x || y>1.05)) Launch(w,b,a,right,y);
        if(D-w.LastAdvance>70 && D%12==0 && (x>.33 || y>.33))
        {
            // Even a quiet front consumes ammunition and causes casualties.
            double grind=Math.Min(strengthA,strengthB)*Math.Min(3,Math.Max(x,y))*13;
            Suffer(w,a,grind,0);Suffer(w,b,grind,0);
        }
    }
    private void Launch(War w,Country a,Country b,List<Edge> edges,double advantage)
    {
        bool manual=Ordered(a,b.Tag);
        int groups=a.Armies.Count(u=>u.Theatre==b.Tag && u.RestUntil<=D);
        if(groups==0)return;
        int limit=Math.Clamp((int)Math.Ceiling(Math.Sqrt(groups)*.91),1,6);
        if(a.Posture=="rapid" && groups>=4)limit++;
        if(a.Posture=="cautious")limit=Math.Max(1,limit-1);
        var plan=w.For(a.Tag);
        if(plan.Advancing && !manual)limit=Math.Min(limit,3);
        var engaged=S.Battles.Where(k=>k.Attacker==a.Tag && k.War==w.Id).ToList();
        if(engaged.Count>=limit)return;
        var orders=a.Armies.Where(u=>u.Theatre==b.Tag && u.Executing && u.Objective>0 && u.RestUntil<=D).ToArray();
        var candidates=new List<(Edge edge,double score,Army lead)>();
        foreach(var e in edges)
        {
            if(S.Battles.Any(s=>s.To==e.To) || (!manual && !Ready("rest/"+a.Tag+"/"+e.To,36)))continue;
            var order=orders.FirstOrDefault(u=>u.Objective==e.To && u.At==e.From);
            var near=orders.FirstOrDefault(u=>u.At==e.From && u.Order is "plan" or "front");
            bool selected=order!=null || near!=null;
            if(!selected && !AI(a) && !a.Decisions.Contains("delegate"))continue;
            var group=order??near??a.Armies.Where(u=>u.Theatre==b.Tag && u.Order=="auto" && u.RestUntil<=D &&
                u.Strength>.14 && u.Org>.17 && !engaged.Any(k=>k.Lead==u.Id)).MaxBy(u=>UnitWeight(u)/(1+Distance(u.At,e.From)*.005));
            if(group==null)continue;
            double far=Distance(group.At,e.From);
            if(!selected && far>750 && !Map[e.From].Port && !a.Armies.Any(u=>Distance(u.At,e.From)<550))continue;
            var p=Map[e.To];
            int goal=selected?group.Objective:plan.Advancing?plan.Goal:a.Priority>0 && R(a.Priority).Control==b.Tag?a.Priority:b.Capital;
            double closer=Distance(e.From,goal)-Distance(e.To,goal);
            int flanks=p.Adjacent.Count(i=>R(i).Control==a.Tag);
            double value=p.Value*1.3+(p.Capital?5:0)+(p.Flags.Contains('o') && a.Consumption>Extraction(a,"oil")?7:0);
            double score=value+Math.Clamp(closer*.031,-6,6)+flanks*1.75-Obstacle(a,b,e.To)*3.9-
                Math.Min(4,far*.004)+SupplyAt(a,e.From)*4+Range(0,2.8);
            if(plan.Advancing && !selected)
            {
                double sector=Sector(plan,e.To);
                if(sector<.17 && p.Tag!=a.Tag)continue;
                score+=sector*22+Math.Clamp(closer*.047,-8,8);
                if(e.To==goal)score+=50;
            }
            if(p.Tag==a.Tag)score+=3;
            if(a.Priority==e.To || selected)score+=100;
            if(p.Tag!=b.Tag && p.Tag!=a.Tag && IsOverseas(b,p.Id))score-=6;
            if(advantage<1.25 && !selected && (R(e.To).Fort>=4 || SupplyAt(a,e.From)<.22))continue;
            candidates.Add((e,score,group));
        }
        while(engaged.Count<limit && candidates.Count>0)
        {
            double Priority((Edge edge,double score,Army lead) item)
            {
                double penalty=engaged.Count==0?0:Math.Max(0,280-engaged.Min(k=>Distance(k.To,item.edge.To)))*.05;
                return item.score-penalty;
            }
            var selected=candidates.MaxBy(Priority);
            var edge=selected.edge;
            var battle=Begin(w,a,b,edge.From,edge.To,selected.lead,false);
            engaged.Add(battle);
            candidates.RemoveAll(x=>x.edge.To==edge.To || x.lead==selected.lead);
        }
    }

    private Engagement Begin(War w,Country a,Country b,int from,int to,Army lead,bool landing)
    {
        var battle=new Engagement { War=w.Id,From=from,To=to,Attacker=a.Tag,Defender=b.Tag,Lead=lead.Id,
            Begin=D,Last=D,Km=Distance(from,to),Landing=landing,Type=landing?"两栖":"陆战",Weather=Weather(to) };
        S.Battles.Add(battle);w.LastBattle=D;
        if(!landing)R(from).Entrenchment*=.52;
        if(landing || (Map[to].Value>=8 && Mark("critical/"+to,125)))
            Report(landing?"landing":"siege",a.Tag,b.Tag,to,$"集结区为{At(from)}，战区天气为{battle.Weather}。");
        else if((a.Tag==S.Player || b.Tag==S.Player) && Mark("contact/"+w.Id,32))
            Report("attack",a.Tag,b.Tag,to,$"战区天气为{battle.Weather}。");
        if(Map[to].Value>=8)w.Milestones.TryAdd("attack/"+At(to),D);
        return battle;
    }
}

