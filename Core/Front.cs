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
        bool war=a.Hostile(b.Tag);
        foreach(var subject in S.Countries.Values)
            if(subject.Overlord==a.Tag && subject.Active && (!war || subject.Hostile(b.Tag)))
                result.AddRange(Border(subject,b));
        foreach(var station in S.Agreements)
            if(station.Kind=="base" && station.A==a.Tag && station.Goods==b.Tag && (station.Until<0 || station.Until>D) &&
                LaunchRight(a,C(station.B),b) && (C(station.B).Overlord!=a.Tag || war && !C(station.B).Hostile(b.Tag)))
                foreach(var edge in Border(C(station.B),b))
                    if(InGrant(station,edge.From) && !result.Contains(edge))result.Add(edge);
        // Expeditionary forces can attack from an active coalition partner.
        if(war)foreach(var army in a.Armies)
        {
            if(army.Afloat || army.Retreat!=null)continue;
            int from=army.At;
            if(_holder[from]==a || _holder[from].Overlord==a.Tag || !HostileBase(a,b,from))continue;
            foreach(int to in Map[from].Adjacent)
                if(_holder[to]==b && !result.Contains(new(from,to)))result.Add(new(from,to));
        }
        return result;
    }

    private void Assign(Country c,List<Theatre> all)
    {
        var fronts=all.Where(t=>t.War.Involves(c.Tag)).ToArray();
        if(fronts.Length==0)return;
        CoverFrontage(c,fronts);
        ScreenWorks(c);
        if(S.GlobalAI)SecureHubs(c,fronts);
        var weights=new Dictionary<string,double>();
        var assigned=new Dictionary<string,double>();
        var axes=new Dictionary<string,int>();
        var lodgements=new Dictionary<string,int>();
        bool principal=false;
        // Several expeditionary forces can share the very same host line.
        // They increase the threat along that line. They do not give the
        // defender a path to attack a distant overseas homeland.
        var visiting=new Dictionary<string,int>();
        var hosted=new HashSet<string>();
        foreach(var front in fronts)
        {
            var visitor=C(front.War.Other(c.Tag));
            foreach(var u in visitor.Armies)
            {
                if(u.Afloat || u.Retreat!=null)continue;
                var host=_holder[u.At];
                if(host==visitor || !SharesDefence(visitor,host,c,u.At) || !Contact(c,host))continue;
                if(!Map[u.At].Adjacent.Any(n=>_holder[n]==c) || !InSight(c,visitor,u.At))continue;
                visiting[host.Tag]=visiting.GetValueOrDefault(host.Tag)+u.Divisions;
                hosted.Add(visitor.Tag);
            }
        }
        bool crisis=false;
        foreach(var theatre in fronts)
        {
            var w=theatre.War;
            var enemy=C(w.Other(c.Tag));
            var edges=theatre.Edges(c.Tag);
            bool home=edges.Any(e=>Map[e.From].Tag==c.Tag && !IsOverseas(c,e.From));
            bool delegated=edges.Count==0 && hosted.Contains(enemy.Tag);
            bool ground=theatre.Land && !delegated;
            double exposure=ground?1:.018;
            int center=edges.Count==0?0:edges.MinBy(e=>Distance(c.Capital,e.From)).From;
            axes[enemy.Tag]=center;
            if(center>0)
            {
                double depth=Distance(c.Capital,center);
                if(home && c.VictoryLoss>.02)exposure*=1.6;
                if(home && depth<540 || depth<305)
                {
                    crisis=true;
                    exposure*=1+Limit(1-depth/580)*2;
                }
                if(!home && depth>1650)exposure*=.82;
                if(theatre.Edges(enemy.Tag).Any(e=>Map[e.From].Tag==c.Tag && Map[e.From].Value>=4))
                    exposure*=1.6;
            }
            if(edges.Count>0 && edges.All(e=>FortCover(e.From,e.To)>=4) && c.VictoryLoss<.04)exposure*=.3;
            if(edges.Count>0 && edges.All(e=>FortCover(e.To,e.From)>=4) && c.Doctrine=="筑垒")exposure*=.73;
            if(!theatre.Land && c.Ships>10 && c.Convoys>16 && c.Yards>0 && c.Ships>StaffEstimate(c,enemy).Fleet.Estimate*1.1)exposure=.18;
            if(c.Priority>0 && R(c.Priority).Control==enemy.Tag)exposure*=2.8;
            if(c.AirTarget>0 && R(c.AirTarget).Control==enemy.Tag)exposure*=1.22;
            if(w.A==c.Tag && ground && w.Start+100>D)exposure*=1.45;
            if(!ground && fronts.Any(t=>t.Edges(c.Tag).Count>0))exposure*=.17;
            // A new beachhead cannot immediately receive every opposing
            // division. Keep a mobile reserve against further landings.
            double lift=EstimateLift(enemy,theatre.Edges(enemy.Tag));
            double reachable=Math.Min(StaffEstimate(c,enemy).Divisions.Estimate,4+lift*1.65)+visiting.GetValueOrDefault(enemy.Tag);
            if(edges.Count>0)
            {
                int cap=0;
                if(!(c.Priority>0 && Controller(c.Priority)==enemy))
                {
                    int visitors=visiting.GetValueOrDefault(enemy.Tag);
                    cap=ExpeditionLimit(c,enemy,edges,center,home,lift,visitors);
                    if(double.IsFinite(lift) && Connected(c.Capital,center))
                    {
                        int local=Containment(c,enemy,edges,lift,visitors);
                        cap=cap==0?local:Math.Min(cap,local);
                    }
                }
                if(cap>0)lodgements[enemy.Tag]=cap;
                else principal=true;
            }
            // A small front can tie down enough troops to contain it, but
            // it cannot consume the entire army when a second front opens.
            if(edges.Count>0)reachable=Math.Min(reachable,12+edges.Count*3.0+Math.Min(3*edges.Count,visiting.GetValueOrDefault(enemy.Tag)));
            weights[enemy.Tag]=Math.Max(.001,exposure*Math.Pow(2+Math.Min(400,reachable),.74)*(home?1.06:1));
            assigned[enemy.Tag]=0;
        }
        var free=new List<Army>();
        foreach(var a in c.Armies)
        {
            if(a.Order=="auto" && a.Theatre!="" && a.Front>0 &&
                (a.Theatre==c.Aim && c.Pressure>=.28 || !Ready("reserved/"+c.Tag+"/"+a.Theatre,26)) &&
                !assigned.ContainsKey(a.Theatre) && c.VictoryLoss<.1 && !crisis)continue;
            if(a.Afloat || a.To!=0 || a.Withdrawing(D) || a.FieldPlan>0)
            {
                if(assigned.ContainsKey(a.Theatre))assigned[a.Theatre]+=a.Divisions;
                continue;
            }
            if(a.Order!="auto" || Posted(a,D) || InAction(a.Id) || Pinned(a.At) || a.RestUntil>D)
            {
                if(assigned.ContainsKey(a.Theatre))assigned[a.Theatre]+=a.Divisions;
                continue;
            }
            free.Add(a);
        }
        if(!principal && !crisis && c.VictoryLoss<.08 && lodgements.Count>0)
            KeepReserve(c,free,lodgements,axes);
        double force=free.Sum(u=>u.Divisions)+assigned.Values.Sum();
        if(principal && !crisis && c.VictoryLoss<.08)LimitCommitments(weights,lodgements,axes,force);
        double totalWeight=weights.Values.Sum();
        // Keep enough men already facing the enemy, starting with troops
        // deep in a sector. Release over-strength formations closest to home.
        var relocate=new List<Army>();
        foreach(var a in free.OrderByDescending(u=>Distance(c.Capital,u.At)))
        {
            if(assigned.TryGetValue(a.Theatre,out double committed))
            {
                double target=force*weights[a.Theatre]/totalWeight;
                if(committed+a.Divisions*.45<target*(crisis?1.035:1.14))
                {
                    assigned[a.Theatre]+=a.Divisions;
                    continue;
                }
            }
            relocate.Add(a);
        }
        foreach(var a in relocate)
        {
            string which=weights.MaxBy(pair=>
            {
                int to=axes[pair.Key];
                double distance=to==0?1:Limit(1.22-Distance(a.At,to)/5200,.53,1.22);
                double location=(a.Theatre==pair.Key?1.18:1)*distance;
                double gap=force*pair.Value/totalWeight-assigned[pair.Key];
                return gap>0?gap*location:gap/location;
            }).Key;
            assigned[which]+=a.Divisions;
            if(a.Theatre!=which && a.Order=="auto")
            {
                a.Route.Clear();a.From=a.To=a.Depart=a.Arrive=0;a.Front=0;
            }
            a.Theatre=which;
        }
        foreach(var t in fronts)
        {
            var edges=t.Edges(c.Tag);
            var other=t.War.Other(c.Tag);
            if(SupportCoast(c,C(other),edges))continue;
            edges=JointStations(c,C(other),edges);
            if(edges.Count==0)continue;
            Distribute(c,C(other),edges,c.Armies.Where(a=>a.Order=="auto" && !Posted(a,D) && a.Theatre==other),false);
        }
    }

    private static double UnitWeight(Army a) => a.Divisions*a.Strength*(.27+.73*a.Usable)*(.53+.47*a.Org)*
        (.89+.23*a.Experience)*(a.Type switch {"armor"=>1.36,"motor"=>1.13,"militia"=>.64,"marines"=>1.07,_=>1});
    // An estimate of local combat weight, in fit infantry divisions. A
    // tank waiting at a depot cannot spearhead the assault. Count vehicles
    // actually issued to a crew, and discount mobile formations without fuel.
    public static double FieldWeight(Country c,Army u)
    {
        if(u.Afloat || u.Retreat!=null)return 0;
        double fuel=FuelReadiness(c,14);
        double armor=Limit(u.Needs.Tanks*Math.Min(u.Strength,u.ArmorFleet)/(172*Math.Max(.15,u.Strength)));
        double motor=Limit(u.Needs.Trucks*Math.Min(u.Strength,u.MotorPool)/(335*Math.Max(.15,u.Strength)));
        double mobility=1+(.18+(c.Has("medium")?.18:0))*armor*fuel-
            (1-fuel)*(.37*armor+.21*motor);
        return UnitWeight(u)*mobility*(.62+.38*u.Supply)*(.41+.59*Limit(u.FireDays));
    }
    private double Effective(Country c, Country opponent,War w, List<Edge> edges)
    {
        double operational=0;int groups=0;
        foreach(var a in c.Armies)
        {
            if(a.Afloat || a.Retreat!=null)continue;
            // The other formation can be defending its host's border while
            // officially posted against the host. Count it at the place of
            // contact, without assigning it across the ocean.
            if(a.Theatre!=opponent.Tag && (edges.Count==0 || !edges.Any(e=>e.From==a.At && _holder[e.To]!=opponent)))continue;
            double distance=edges.Count==0?0:edges.Min(e=>Distance(a.At,e.From));
            if(distance>380 && Posted(a,D) && a.Duty=="reserve")continue;
            double local=edges.Count==0?1:Limit(1-distance/4400,.34,1);
            operational+=FieldWeight(c,a)*local;
            groups++;
        }
        if(groups==0)operational=.46;
        operational=Math.Min(operational*(1-c.SecurityFraction),BeachCapacity(c,edges));
        double uncommitted=c.Divisions>0?c.Reserves/(c.Divisions*14000):0;
        double tech=1+(c.Has("infantry")?.1:0)+(c.Has("artillery")?.11:0)+(c.Has("automatic")?.11:0);
        double skill=(.35+.84*c.Training)*(.55+.55*c.Readiness)*(.79+.0027*c.Support);
        double warWear=1-c.Fatigue*.0045;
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
        if(c.Doctrine=="筑垒" && inHome && edges.Any(e=>FortCover(e.To,e.From)<3 && Map[e.To].Tag!=opponent.Tag &&
            Map[e.To].Tag!=c.Tag && D-R(e.To).LastChange<145))
            reorganization*=.56;
        if(inHome && c.Doctrine=="筑垒" && c.VictoryLoss>.12)reorganization*=.76;
        bool isolated=c.CapitalLostDay>=0;
        if(isolated)reorganization*=c.WartimeSeat>0?.97:c.Doctrine=="纵深"?.93:.81;
        if(c.Doctrine=="纵深" && inHome)reorganization*=1+Limit(elapsed/500.0)*Limit(uncommitted)*.18;
        double attackPlan=c.Tag==w.A?1+w.Surprise*Limit(1-elapsed/135.0):1;
        return Math.Max(.32,operational*tech*skill*warWear*attackPlan*reorganization);
    }
    private double AttackFactor(Country a)
    {
        double fuel=FuelReadiness(a,12);
        double mobility=a.Doctrine switch {"机动"=>1.12+.18*fuel, "筑垒"=>.8, "纵深"=>.96, "游击"=>.87,_=>1.0};
        double stance=a.Posture switch { "rapid"=>1.13, "hold"=>.67, "cautious"=>.92,_=>1 };
        return mobility*stance*(.82+.18*fuel)*(.91+.19*a.Planning)*
            (a.Has("combined")?1.14:1)*(a.Has("radio")?1.07:1);
    }
    private double DefendFactor(Country b,int at)
    {
        double fixedWorks=(b.Doctrine=="筑垒"?1.14:1);
        double guerrilla=b.Doctrine=="游击" && Map[at].Tag==b.Tag?1.21:1;
        double posture=b.Posture switch {"hold"=>1.09,"rapid"=>.95,_=>1};
        return fixedWorks*posture*guerrilla*(1+R(at).Entrenchment*.44);
    }

    public double Obstacle(Country a,Country b,int target)=>ApproachObstacle(a,b,0,target);
    private static double Obstacle(Country a,Country b,int target,double cover)
    {
        var place=Map[target];
        double fort=1+cover*(a.Has("engineer")?.165:.24)*(1+Math.Max(0,cover-4)*.17);
        double urban=place.Value>=9?1.42:place.Value>=6?1.12:1;
        if(place.Capital && b.Capital==target)urban*=1.13;
        if(b.Doctrine=="纵深" && place.Tag==b.Tag && place.Value>=8)
            urban*=1+Math.Min(.74,1.12*b.VictoryLoss)+Math.Min(.34,b.Population/340000000);
        return Math.Pow(place.Difficulty,.7)*fort*urban;
    }

    private bool Ordered(Country c,string other) => c.Armies.Any(a=>a.Theatre==other && a.Executing && a.Order is "attack" or "plan" or "front");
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
            bool staying=side.Posture=="hold" || side.Armies.Any(u=>!u.Afloat && u.Retreat==null && u.At==e.From &&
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
        if(!front.Land) {ClearFronts(w);NavalFront(w,a,b);return;}
        if(a.Doctrine=="制海" || b.Doctrine=="制海")NavalFront(w,a,b,true);
        if(left.Count>0 && right.Count==0) strengthB=Effective(b,a,w,left.Select(e=>new Edge(e.To,e.From)).ToList());
        if(right.Count>0 && left.Count==0) strengthA=Effective(a,b,w,right.Select(e=>new Edge(e.To,e.From)).ToList());
        w.EffortA=strengthA;w.EffortB=strengthB;
        Entrench(a,left);Entrench(b,right);
        double estimateA=strengthA/Opposition(a,b,left);
        double estimateB=strengthB/Opposition(b,a,right);
        Direction(w,a,b,left,estimateA);Direction(w,b,a,right,estimateB);
        // Reserve the actual assembly force before answering local calls.
        FollowAdvance(a,b,left,w.PlanA);FollowAdvance(b,a,right,w.PlanB);
        PlotFronts(w,a,b,left);PlotFronts(w,b,a,right);
        w.Momentum=w.Momentum*.72+Math.Clamp(Math.Log(strengthA/strengthB),-2,2)*.28;
        if(!w.Active)return;
        bool forward=left.Count>0 && Attacking(a,b.Tag);
        bool reverse=right.Count>0 && Attacking(b,a.Tag);
        bool answerA=AI(a) && left.Count>0 && left.Any(e=>Map[e.To].Tag==a.Tag || R(e.To).Owner==a.Tag);
        bool answerB=AI(b) && right.Count>0 && right.Any(e=>Map[e.To].Tag==b.Tag || R(e.To).Owner==b.Tag);
        bool probeA=LocalInitiative(a,b,left);
        bool probeB=LocalInitiative(b,a,right);
        if(!forward && !reverse && !answerA && !answerB && !probeA && !probeB)return;
        // Both staffs can attempt a thrust if both think local conditions
        // permit one. Neither gets to see the other's strength return.
        double x=forward ? estimateA*AttackFactor(a)/left.Min(e=>ApproachObstacle(a,b,e.From,e.To)):0;
        double y=reverse ? estimateB*AttackFactor(b)/right.Min(e=>ApproachObstacle(b,a,e.From,e.To)):0;
        if(forward && left.All(e=>FortCover(e.From,e.To)>=4) && x<2.45)x=0;
        if(reverse && right.All(e=>FortCover(e.From,e.To)>=4) && y<2.45)y=0;
        if(w.PlanA.Advancing)x*=1.28;
        if(w.PlanB.Advancing)y*=1.28;
        if(Ordered(a,b.Tag))x+=3;
        if(Ordered(b,a.Tag))y+=3;
        if(x>.90)Launch(w,a,b,left,x);
        else if(answerA || probeA)Launch(w,a,b,left,x,true,probeA);
        if(y>.90)Launch(w,b,a,right,y);
        else if(answerB || probeB)Launch(w,b,a,right,y,true,probeB);
    }
    private void Launch(War w,Country a,Country b,List<Edge> edges,double advantage,bool counter=false,bool limited=false)
    {
        bool manual=Ordered(a,b.Tag);
        bool turning=!manual && AI(a) && a.Aim!="" && a.Pressure>.25 && a.Aim!=b.Tag &&
            !Ready("flankStage/"+a.Tag+"/"+b.Tag,14) && a.VictoryLoss<.1;
        int groups=a.Armies.Count(u=>u.Theatre==b.Tag && !u.Afloat && !u.Withdrawing(D) && u.RestUntil<=D);
        if(groups==0)return;
        int limit=Math.Clamp((int)Math.Ceiling(Math.Sqrt(groups)*1.33),1,11);
        if(a.Posture=="rapid" && groups>=4)limit+=2;
        if(a.Posture=="cautious")limit=Math.Max(1,limit-1);
        var plan=w.For(a.Tag);
        if(plan.Advancing && !manual)limit=Math.Min(limit,7);
        if(counter)limit=Math.Clamp((int)Math.Sqrt(groups)*2/3,1,5);
        var engaged=S.Battles.Where(k=>k.Attacker==a.Tag && k.War==w.Id).ToList();
        if(engaged.Count>=limit)return;
        bool free=AI(a) && (a.Posture!="hold" || counter) || !a.Auto && a.Decisions.Contains("delegate");
        var available=a.Armies.Where(u=>u.Theatre==b.Tag && !u.Afloat && !u.Withdrawing(D) && u.RestUntil<=D && u.To==0 && u.Org>.13 &&
            u.Strength>.09 && (u.Order=="auto" && free && !Posted(u,D) || u.FieldPlan==0 && u.Executing && u.Order is "plan" or "attack" or "front") &&
            !InAction(u.Id) && !Pinned(u.At)).ToLookup(u=>u.At);
        if(!available.Any())return;
        var assigned=new Dictionary<int,ArmyFront>();
        foreach(var line in plan.Fronts)foreach(int id in line.Units)assigned[id]=line;
        var candidates=new List<(Edge edge,double score,Army lead)>();
        var posts=a.Armies.Where(StandingGuard).ToLookup(u=>u.At);
        var contacts=edges.Select(e=>e.To).ToHashSet();
        var reverses=new HashSet<int>();
        for(int n=S.BattleReports.Count-1;n>=0;n--)
        {
            var old=S.BattleReports[n];
            if(D-old.Finish>24)break;
            if(old.Attacker==a.Tag && old.Outcome=="taken" && contacts.Contains(old.To))
                reverses.Add(old.To);
        }
        var guards=new Dictionary<int,double>();
        void Screen(Country defenders)
        {
            foreach(var u in defenders.Armies)
                if(!u.Afloat && u.Retreat==null && u.Org>.06 && u.LastRetreat<D && contacts.Contains(u.At) &&
                    Controller(u.At)==b && (defenders==b || SharesDefence(defenders,b,a,u.At)) && InSight(a,defenders,u.At))
                    guards[u.At]=guards.GetValueOrDefault(u.At)+FieldWeight(defenders,u)*(1+.28*u.Dig);
        }
        Screen(b);
        foreach(string other in a.Rivals)
            if(other!=b.Tag && SharesDefence(C(other),b,a))Screen(C(other));
        var power=new Dictionary<int,double>();
        foreach(var stack in available)
            power[stack.Key]=stack.Where(u=>u.Order=="auto" && u.Route.Count==0 && u.Org>.37)
                .Sum(u=>FieldWeight(a,u));
        foreach(var e in edges)
        {
            if(!available.Contains(e.From) || !HostileBase(a,b,e.From) ||
                Pinned(e.To))continue;
            var stationed=available[e.From];
            var chosen=stationed.FirstOrDefault(u=>u.Order=="attack" && u.Executing && u.Objective==e.To)
                ??stationed.FirstOrDefault(u=>u.Order is "plan" or "front" && MayLead(a,u,b,e.To));
            bool selected=chosen!=null;
            if(!selected && !Ready("rest/"+a.Tag+"/"+e.To,20))continue;
            var group=chosen??stationed.Where(u=>u.Order=="auto" && u.Route.Count==0 && u.Org>=.26 &&
                u.Strength>=.17 && u.Usable>=.23).MaxBy(u=>FieldWeight(a,u)*(.62+.38*u.Supply)*
                    (.36+.64*u.Org)*(FreshColumn(u)?1.42:1));
            if(group==null || !MayLead(a,group,b,e.To))continue;
            var p=Map[e.To];
            bool liberation=p.Tag==a.Tag || R(e.To).Owner==a.Tag;
            bool sortie=counter && !liberation;
            // A local patrol must not turn a prepared defensive posture into
            // a rolling invasion. Retake lost ground or follow a direct order.
            if(sortie && !selected && a.Posture=="hold" && a.Doctrine=="筑垒" &&
                FortCover(e.To,e.From)>=3 && a.Priority!=e.To && !plan.Advancing)continue;
            if(sortie && (!limited || !FitForSortie(a,group,b.Tag) ||
                a.VictoryLoss>.1 && p.Tag!=a.Tag && !Map[e.To].Adjacent.Contains(a.Capital)))continue;
            var sectorOrder=assigned.GetValueOrDefault(group.Id);
            bool staff=!selected && DirectsFronts(a);
            if(staff && (sectorOrder==null || !sectorOrder.Line.Contains(e.From)))continue;
            int goal=selected?group.Objective:plan.Active?plan.Goal:a.Priority>0 && R(a.Priority).Control==b.Tag?a.Priority:b.Capital;
            double closer=Distance(e.From,goal)-Distance(e.To,goal);
            if(selected && group.FieldPlan>0 && goal>0)
            {
                if(e.To!=goal && Map[e.From].Adjacent.Contains(goal))continue;
                if(closer< -12 && FormationPlan(group)?.Kind=="thrust")continue;
            }
            int flanks=p.Adjacent.Count(i=>R(i).Control==a.Tag);
            double value=p.Value*1.3+(p.Capital?5:0)+(p.Flags.Contains('o') && a.Consumption>Extraction(a,"oil")?7:0);
            double approach=goal>0?Math.Exp(-Distance(e.To,goal)/410):0;
            double defense=ApproachObstacle(a,b,e.From,e.To);
            double local=0,hold=guards.GetValueOrDefault(e.To);
            // Keep the reserve for the chosen approach. A local commander
            // may exploit an abandoned position, not spend that reserve on
            // a simultaneous assault against the defended main line.
            if(turning && !selected && !liberation && hold>0 && FortCover(e.From,e.To)>=3.5)continue;
            int directions=0;
            foreach(int near in p.Adjacent)
            {
                double support=power.GetValueOrDefault(near);
                if(near==e.From)support=Math.Max(support,FieldWeight(a,group));
                if(support<=0)continue;
                local+=support*(near==e.From?1:.7);
                directions++;
            }
            double columns=BaseWidth(e.To)*(1+Math.Max(0,directions-1)/3.0)/18;
            double ourPower=Math.Min(columns*1.15,local)*(.5+.5*group.Supply)*(.75+.45*a.Training);
            double theirs=Math.Min(columns,hold)*(.72+.48*b.Training)*Math.Sqrt(defense);
            double odds=ourPower/Math.Max(.12,theirs);
            double position=0;
            Prospect prospect=default;
            if(!selected)
            {
                // Staffs can see the next field. They cannot use the whole
                // theatre's strength to justify an unsupported local assault.
                double willingness=a.Posture=="rapid"?.54:a.Posture=="cautious"?1.03:.73;
                if(counter)willingness=sortie?1.46:1.32;
                if(e.To==goal && !counter)willingness*=.58;
                if(theirs>0 && odds<willingness || group.Org<(counter?.52:.26) ||
                    group.Supply<(liberation?.21:.27) || group.Strength<.17)continue;
                if(counter && flanks<2 && p.Value<3 && (!sortie || hold>0 || stationed.Count()<2))continue;
                if(sortie && (group.Issued<.51 && group.Stocks<2 || FortCover(e.From,e.To)>=4 && hold>0))continue;
                prospect=InspectAdvance(a,b,e,group,plan,posts,guards);
                if(!Supportable(a,e,group,prospect,liberation,counter,goal,
                    reverses.Contains(e.To),plan,out position))continue;
            }
            double score=value+position+Math.Clamp(closer*.091,-8,8)+flanks*1.15-defense*3.1+
                group.Supply*4+Range(0,1.7)+approach*10;
            score+=Math.Min(2.5,odds)*1.6+Math.Min(3,directions)*1.55;
            if(theirs>0 && odds<1)score-=5;
            if(flanks>=3 && liberation)score+=6;
            if(sortie && hold==0)score+=8;
            if(counter && liberation)score+=16;
            if(e.To==goal)score+=22;
            if(!selected)
            {
                // A recently repelled column looks for another flank.
                if(!Ready("rest/"+a.Tag+"/"+e.To,82) && hold>0)score-=21;
                if(goal>0 && goal!=e.To && p.Adjacent.Contains(goal) && Controller(goal)==b)
                {
                    int cut=Map[goal].Adjacent.Count(i=>Controller(i)==a);
                    score+=9+Math.Min(cut,4)*2;
                }
                if(Map[e.From].Adjacent.Count(i=>Controller(i)==a)<2 && stationed.Count()==1 && hold>0)
                    score-=6;
            }
            if(group.Type is "armor" or "motor" && a.Posture=="rapid")score+=1.4;
            if(plan.Advancing && !selected)
            {
                double sector=Sector(plan,e.To);
                double detour=Distance(plan.Staging,e.To)+Distance(e.To,goal)-Distance(plan.Staging,goal);
                if((sector<.17 || detour>460) && !liberation && prospect.Relief==0 && prospect.Sealed==0 &&
                    (hold>0 || flanks<2) && p.Value<5)continue;
                score+=sector*18+Math.Clamp(closer*.094,-9,9)-Math.Min(14,detour*.028);
                if(plan.Path.Length>0)
                {
                    int point=plan.Path[0];
                    if(point==e.To)score+=25;
                    else if(Map[point].Adjacent.Contains(e.To))score+=12;
                }
                if(e.To==goal)score+=50;
            }
            if(p.Tag==a.Tag)score+=3;
            if(a.Priority==e.To || selected)score+=100;
            if(selected && group.FieldPlan>0)score+=Math.Clamp(closer*.20,-16,18);
            if(p.Tag!=b.Tag && p.Tag!=a.Tag && IsOverseas(b,p.Id))score-=6;
            if(!selected && hold>0)
            {
                double cover=FortCover(e.From,e.To);
                if(cover>=4 && odds<1.3 && advantage<1.25)continue;
                if(cover>=5 && !liberation && !plan.Advancing &&
                    (odds<1.2 || group.Prepared<.34 && group.Org<.78 || group.Supply<.57))continue;
            }
            if(staff)
            {
                var order=sectorOrder!;
                // The selected sector defines the immediate attack frontage.
                // Relief and retaking home territory always take precedence.
                double lateral=Distance(order.Anchor,e.From);
                bool emergency=liberation || counter || prospect.Relief>0 || prospect.Sealed>0;
                if(!emergency && hold>0)
                {
                    if(order.Task=="集结" && lateral<156 && e.To!=a.Priority)continue;
                    if(order.Task=="主攻" && lateral>Math.Clamp(order.Ready*25,190,520) && flanks<3)continue;
                }
                double approachGain=Distance(e.From,order.Goal)-Distance(e.To,order.Goal);
                score+=Math.Clamp(approachGain*.055,-5,5)+Math.Max(0,1-lateral/270)*6;
                if(order.Goal==e.To)score+=8;
            }
            candidates.Add((e,score,group));
        }
        var committed=new HashSet<int>();
        var aims=engaged.Select(e=>e.To).ToList();
        while(aims.Count<limit && candidates.Count>0)
        {
            double Priority((Edge edge,double score,Army lead) item)
            {
                double penalty=aims.Count==0?0:Math.Max(0,132-aims.Min(k=>Distance(k,item.edge.To)))*.024;
                if(item.lead.Order=="auto" && aims.Any(k=>Map[k].Adjacent.Contains(item.edge.To)))
                    return item.score+5;
                return item.score-penalty;
            }
            var selected=candidates.MaxBy(Priority);
            var edge=selected.edge;
            if(selected.lead.Order=="auto" && guards.ContainsKey(edge.To) &&
                !FieldAssessment(w,a,b,edge,selected.lead,counter,committed))
            {
                // A strongly held field is not a valid shortcut to a
                // strategic objective. Try another candidate this pulse.
                candidates.Remove(selected);
                continue;
            }
            if(selected.lead.Order=="auto" && DirectsFronts(a))
            {
                assigned[selected.lead.Id].Orders.Add(new AxisOrder
                {
                    From=edge.From,To=edge.To,Lead=selected.lead.Id,Counter=counter
                });
            }
            else Begin(w,a,b,edge.From,edge.To,selected.lead,false);
            aims.Add(edge.To);
            candidates.RemoveAll(x=>x.edge.To==edge.To || x.lead==selected.lead ||
                x.lead.Order=="auto" && (x.edge.From==edge.From || committed.Contains(x.lead.Id)));
        }
        if(aims.Count>engaged.Count && plan.Fronts.Count>0)
        {
            AssembleWave(a,b,plan);
            Signal(w,a,b);
        }
    }

    private bool FieldAssessment(War w,Country a,Country b,Edge edge,Army leader,bool counter,HashSet<int>? committed=null,int[]? support=null)
    {
        // Scouts assess adjacent combatants using the actual frontage and
        // locally available supporting fire. No dice, new order, news,
        // ammunition expenditure or casualty record during the estimate.
        var preview=new Engagement{From=edge.From,To=edge.To,Lead=leader.Id,Attacker=a.Tag,Defender=b.Tag,
            War=w.Id,Begin=D,Last=D,Type="陆战",Km=Distance(edge.From,edge.To),AssignedSupport=support};
        EvaluateBattle(w,preview,leader);
        if(preview.Garrison.Divisions==0)return true;
        // Orders issued together resolve in order. A supporting formation
        // expected to fight in the first battle cannot also cover the next.
        if(committed is {Count:>0} && _assault.Any(t=>committed.Contains(t.Army.Id)))
        {
            var remaining=_assault.Where(t=>!committed.Contains(t.Army.Id)).Select(t=>t.Army.Id).ToArray();
            EvaluateBattle(w,preview,leader,remaining);
        }
        double balance=Math.Round(preview.Forecast*10)/10;
        double minimum=counter?.51:a.Posture=="rapid"?.43:a.Posture=="cautious"?.55:.47;
        if(preview.Assault.Ammo<.8)minimum+=.08;
        if(preview.Garrison.CutOff || edge.To==a.Capital)minimum-=.09;
        if(preview.Assault.Supply<.46)minimum+=.075;
        if(!Ready("rest/"+a.Tag+"/"+edge.To,68))minimum+=.055;
        if(balance<minimum)return false;
        if(committed!=null)foreach(var t in _assault)committed.Add(t.Army.Id);
        return true;
    }

    private Engagement Begin(War w,Country a,Country b,int from,int to,Army lead,bool landing)
    {
        var battle=new Engagement { Id=S.NextBattle++,War=w.Id,From=from,To=to,Attacker=a.Tag,Defender=b.Tag,Lead=lead.Id,
            Begin=D,BeginHour=Hour,Last=D,Km=Distance(from,to),Landing=landing,Type=landing?"两栖":"陆战",Weather=Weather(to) };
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

