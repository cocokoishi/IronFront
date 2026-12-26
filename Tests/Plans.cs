using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class Plans
{
    internal static void Run(Action<bool,string> check)
    {
        DivisionalOrdersTest.Run(check);
        BreakthroughTest.Run(check);
        StageTest.Run(check);
        PlanCommandTest.Run(check);
        BorderAndGuard(check);
        LineManeuvers(check);
        var s=new Simulation(614,"CHI");
        var desk=new Desk(s);
        s.S.GlobalAI=false;
        var c=s.Player!;var other=s.C("EHB");
        var first=c.Armies[1];var second=c.Armies[4];
        int north=Find("北平"),south=Find("南苑"),goal=Find("通县");
        string ids=first.Id+","+second.Id;
        check(desk.Run($"line {ids} {north} {south}").Ok,"Create a two-post assembly line");
        var staged=s.S.FieldPlans.Single();
        var sequence=staged.Line.ToArray();
        s.Advance(25);
        check(first.At==first.Station && second.At==second.Station && first.At!=second.At &&
            c.Armies.Where(a=>a.FieldPlan==staged.Id).All(u=>u.Order=="front" && !u.Executing),
            "Arrival does not erase a standing defensive line");
        var unchanged=s.Serialize();
        check(!desk.Run($"offensive {ids} 通县 南京").Ok && s.Serialize()==unchanged,
            "An invalid attack axis leaves the existing assembly line intact");
        check(desk.Run($"offensive {ids} 通县").Ok && s.S.FieldPlans.Count==1 &&
            s.S.FieldPlans[0].Line.SequenceEqual(sequence),"Adding an objective preserves the line of departure");
        int serial=s.S.FieldPlans.Single().Id;
        check(desk.Run($"operation {serial} run").Ok && s.Inspect(s.S.FieldPlans.Single()).Phase=="等待开战",
            "Execution against a neutral country waits for authorization");
        s.Advance(24);
        check(!c.AtWar && s.Controller(goal)==other && first.Prepared>.45 && second.Prepared>.40,
            "Idle formations accumulate preparation without crossing the border");
        var clone=Simulation.Deserialize(s.Serialize());
        check(clone.Serialize()==s.Serialize() && clone.S.FieldPlans.Single().Running,"Plan orders survive the save boundary");
        s.Declare(c,other,true);
        foreach(var defenders in other.Armies)defenders.Order="hold";
        s.Advance(8,g=>g.S.Battles.Any(b=>b.To==goal));
        check(s.S.Battles.Any(b=>b.To==goal && b.Attacker==c.Tag),"Execution opens a local battle after actual war begins");
        check(desk.Run($"operation {serial} pause").Ok && c.Armies.Where(a=>a.FieldPlan==serial).All(a=>!a.Executing) &&
            s.S.Battles.All(b=>b.To!=goal),"Pausing a running offensive disengages all of its orders");
        s.RemoveUnits(other,0,false);
        desk.Run($"operation {serial} run");
        s.Advance(18);
        check(s.Controller(goal)==c && s.S.FieldPlans.Any(p=>p.Id==serial && !p.Running && p.Finished>=0),
            "An undefended objective is occupied by scheduled formations, completing their plan");
        check(desk.Run($"operation {serial} erase").Ok && s.S.FieldPlans.Count==0 && first.Order=="hold",
            "Deleting an operation leaves its formations on the ground");

        var back=new Simulation(246,"GER");
        var staff=new Desk(back);
        int destination=Find("马格德堡"),next=Find("汉诺威");
        check(staff.Run("move 1 马格德堡").Ok,"Create an initial march order");
        back.Advance(1);
        var army=back.Player!.Armies[0];int arrival=army.Arrive;
        check(staff.Run("waypoint 1 汉诺威").Ok && army.Route.Contains(destination) &&
            army.Route[^1]==next && arrival==army.Arrive,"Appending a route preserves the active leg and intermediate stop");
        string initial=back.Serialize();
        check(!staff.Run("waypoint 1 巴黎").Ok && back.Serialize()==initial,"Blocked route extension is atomic");
        back.Advance(70);
        check(army.At==next && army.Order=="hold","The column reaches its final waypoint");
    }

    private static void LineManeuvers(Action<bool,string> check)
    {
        // Stage a narrow corridor and a second exposed road. Derive all
        // cells from the live topology, including the side approach.
        var board=new Simulation(262,"GER");
        board.S.GlobalAI=false;
        var country=board.Player!;var enemy=board.C("POL");
        int rear=country.Capital;
        int from=Map[rear].Adjacent.First(i=>Map[i].Adjacent.Length>=5 && !Map[i].Port);
        int pass=Map[from].Adjacent.First(i=>i!=rear && !Map[rear].Adjacent.Contains(i) &&
            !Map[i].Port && Map[i].Adjacent.Length>=4);
        int goal=Map[pass].Adjacent.First(i=>i!=from && !Map[from].Adjacent.Contains(i));
        int flank=Map[from].Adjacent.Where(i=>i!=rear && i!=pass && !Map[pass].Adjacent.Contains(i))
            .MaxBy(i=>Distance(i,goal));
        int gap=Map[from].Adjacent.First(i=>i!=flank && i!=rear && Map[pass].Adjacent.Contains(i));
        board.RemoveUnits(country,0,false);board.RemoveUnits(enemy,0,false);
        check(board.Reassign(enemy,[pass,flank,goal],true).Ok && board.Declare(country,enemy,true).Ok,
            "Set up two roads exposed to the same opponent");
        string initial=board.Serialize();
        FieldPlan Order(Simulation s,Army[] troops,int target,int origin=0)
        {
            var side=s.Player!;
            int[] ids=troops.Select(u=>u.Id).ToArray();
            if(origin==0)origin=from;
            if(!s.MarkPlan(side,ids,"border",origin,origin,enemy.Tag).Ok ||
               !s.MarkPlan(side,ids,"thrust",target).Ok || !s.Operate(side,troops[0].FieldPlan,"run").Ok)
                throw new Exception("Cannot allocate a local thrust");
            return s.FormationPlan(troops[0])!;
        }
        Army Add(Simulation s,string kind="infantry",int size=3)
        {
            if(!s.Spawn(s.Player!,kind,from,size).Ok)throw new Exception("Cannot post the test column");
            return s.Player!.Armies[^1];
        }

        var point=Add(board,"armor",2);var guard=Add(board);
        var op=Order(board,[point,guard],goal);
        board.Advance(6,s=>s.S.Battles.Any(b=>b.To==pass));
        var fight=board.S.Battles.Find(b=>b.To==pass);
        check(fight!=null && fight.Lead==point.Id &&
            fight.Troops.Any(t=>t.Unit==guard.Id && t.Role=="support") && board.Inspect(op).Ready==0,
            "A shared assault keeps a fire-support column on its exposed approach");
        var replay=Simulation.Deserialize(board.Serialize());
        board.Advance(12,s=>s.Controller(pass)==s.Player);
        check(point.At==pass && guard.At==from && guard.FieldPlan==op.Id && guard.Order=="plan",
            "Taking the first road leaves a screen on the threatened flank without erasing its orders");
        board.Advance(1);
        check(op.Running && op.Line.SequenceEqual([pass]) && guard.To==0 && guard.Route.Count==0,
            "The operational arrow follows the leading formation instead of pulling the screen off its post");
        board.Advance(22,s=>!op.Running);
        replay.Advance(board.S.Day-replay.S.Day);
        check(board.Controller(goal)==country && point.At==goal && guard.At==from &&
            board.Controller(flank)==enemy && op.Finished>=0 && board.Serialize()==replay.Serialize(),
            "A second actual advance finishes the plan at the objective and replays from within combat");
        board.Advance(8);
        check(point.At==goal && guard.At==from && board.Controller(flank)==enemy &&
            !point.Executing && !guard.Executing,"Completing a plan cannot order an extra attack on the flank");

        // The intermediate post has just one friendly road. A column in
        // transit towards its mouth is not a covering force until arrival.
        var single=Simulation.Deserialize(initial);
        var home=single.Player!;
        int[] sides=Map[pass].Adjacent.Where(i=>i!=from && single.Controller(i)==home).ToArray();
        single.Reassign(single.C(enemy.Tag),sides,true);
        var advance=Add(single,"armor",2);
        single.Spawn(home,"infantry",rear,2);
        var relief=home.Armies[^1];
        single.Direct(home,advance.Id,"attack",pass);
        single.Advance(6,s=>s.Controller(pass)==home);
        var thrust=Order(single,[advance],goal,pass);
        single.Direct(home,relief.Id,"move",from);
        relief.RestUntil=14;
        single.Advance(8);
        check(advance.At==pass && single.Controller(goal)!=home && relief.At==rear &&
            relief.Route.LastOrDefault()==from && single.AdvanceRestraint(home,advance)=="等待接应" &&
            single.RequiredGuard(home,advance)==from && thrust.Note.Contains(Map[from].Name) &&
            !single.S.Battles.Any(b=>b.To==goal),
            "A single exposed road pauses a delegated attack until the supporting guard actually arrives");
        check(single.DescribeOrder(home,advance) is {Waiting:true,Phase:"等待接应"} order &&
            order.Reason.Contains(Map[from].Name) && order.Goal==goal &&
            new Desk(single).Run($"orders @{thrust.Id} waiting").Message.Contains(Map[from].Name),
            "The selected operation names the actual road that needs a relief column");
        var risk=Simulation.Deserialize(single.Serialize());
        var hasty=risk.Player!.Armies.Single(u=>u.Id==advance.Id);
        hasty.Stance="rapid";hasty.Org=.8;hasty.Magazine=2*hasty.DailyRounds;hasty.Stocks=3;
        check(risk.AdvanceRestraint(risk.Player,hasty)=="",
            "Fresh rapid troops with supplies can accept an uncovered road");
        hasty.Magazine=0;
        check(risk.AdvanceRestraint(risk.Player,hasty)=="等待弹药" &&
            risk.DescribeOrder(risk.Player,hasty) is {Waiting:true,Phase:"等待弹药"},
            "An empty magazine prevents an automatic assault even on a rapid order");
        hasty.Magazine=hasty.DailyRounds;hasty.Supply=.13;hasty.Stocks=0;
        check(risk.AdvanceRestraint(risk.Player,hasty)=="等待补给",
            "A formation which has exhausted its train waits for provisions before the next attack");
        hasty.Stance="balanced";hasty.Supply=.26;
        check(risk.AdvanceRestraint(risk.Player,hasty)=="等待补给",
            "A routine push cannot live on one quarter of its fighting ration with no train left");
        var separated=Simulation.Deserialize(single.Serialize());
        var isolated=separated.Player!.Armies.Single(u=>u.Id==advance.Id);
        separated.Reassign(separated.C(enemy.Tag),[from],true);
        isolated.Stance="rapid";
        check(separated.AdvanceRestraint(separated.Player!,isolated)=="退路已断",
            "Even a rapid operation recognizes a completely severed supply route");
        var manual=Simulation.Deserialize(single.Serialize());
        check(manual.Direct(manual.Player!,advance.Id,"attack",goal).Ok,
            "The player can explicitly override the wait for a guard");
        manual.Advance(1);
        check(manual.S.Battles.Any(b=>b.Lead==advance.Id && b.To==goal),
            "A direct attack proceeds from the exposed road without rewriting the relief order");
        single.Advance(23,s=>!thrust.Running);
        check(thrust.Finished>0 && advance.At==goal && relief.At==from && relief.FieldPlan==0 && relief.Order=="hold",
            "When the guard reaches the threatened road the original plan resumes and stops at its goal");

        var parallel=Simulation.Deserialize(initial);
        var first=Add(parallel);var second=Add(parallel);var separate=Add(parallel);
        Order(parallel,[first],pass);Order(parallel,[second],flank);Order(parallel,[separate],pass);
        // Inspect at contact. Undefended ground can now fall before day four.
        parallel.AdvanceHours(96,s=>s.S.Battles.Count(e=>e.Attacker==country.Tag)>=2);
        check(parallel.S.Battles.Any(b=>b.To==pass && b.Lead==first.Id) &&
            parallel.S.Battles.Any(b=>b.To==flank && b.Lead==second.Id) &&
            parallel.S.Battles.All(b=>!b.TakingPart(separate.Id)),
            "Different plans at one road can attack independent goals and cannot conscript a third plan");

        var cover=Simulation.Deserialize(initial);
        var own=cover.Player!;
        var left=Add(cover,"infantry",8);var right=Add(cover,"infantry",8);var spare=Add(cover);
        int[] force=[left.Id,right.Id,spare.Id];
        check(cover.MarkPlan(own,force,"border",from,gap,enemy.Tag).Ok &&
            spare.Station==gap && cover.Direct(own,spare.Id,"move",rear).Ok,
            "A manual move can detach the column originally posted to the second road");
        var garrison=Simulation.Deserialize(cover.Serialize());
        garrison.Direct(garrison.Player!,right.Id,"hold");
        garrison.Advance(1);
        check(garrison.Player!.Armies.Single(u=>u.Id==left.Id).To==gap &&
            garrison.Player.Armies.Single(u=>u.Id==right.Id) is {Order:"hold",FieldPlan:0,To:0},
            "An independent stationary garrison can cover a gap fill but never acquires the operation");
        var damaged=Simulation.Deserialize(cover.Serialize());
        cover.Advance(1);
        var assigned=new[]{left,right};
        check(assigned.Count(u=>u.To==gap && u.At==from && u.Arrive>cover.S.Day)==1 &&
            assigned.Count(u=>u.Route.Count==0 && u.At==from)==1 &&
            spare.To==rear && spare.FieldPlan==0 && spare.Order=="move",
            "Only one spare column marches to an open post and the detached column obeys the manual order");
        var cut=Simulation.Deserialize(cover.Serialize());
        var moving=cut.Player!.Armies.Single(u=>u.To==gap);
        var active=cut.FormationPlan(moving)!;
        cut.Reassign(cut.C(enemy.Tag),[gap],true);
        cut.Advance(1);
        check(moving.At==from && moving.To==0 && moving.Route.Count==0 && moving.FieldPlan==active.Id &&
            active.NextReview==cut.S.Day+1 && active.Note.Contains("道路"),
            "Losing the road during a march holds the column on friendly ground and schedules a new post");
        cut.Advance(1);
        check(active.Line.All(i=>cut.Friendly(cut.Player!,i)) && moving.FieldPlan==active.Id,
            "An interrupted deployment follows the new frontier without deleting its plan");
        var resume=Simulation.Deserialize(cover.Serialize());
        cover.Advance(8);resume.Advance(8);
        check(assigned.Select(u=>u.At).ToHashSet().SetEquals([from,gap]) &&
            assigned.All(u=>u.To==0) && spare.At==rear && cover.Serialize()==resume.Serialize(),
            "Gap assignments leave both roads covered across travel and reload");
        damaged.EditSite("rail",gap,0);damaged.EditSite("damage",gap,100);damaged.EditSite("resistance",gap,100);
        damaged.Advance(1);
        check(damaged.Player!.Armies.Where(u=>u.FieldPlan>0).All(u=>u.At==from && u.To==0 && u.Route.Count==0) &&
            damaged.S.FieldPlans.Single().Note.Contains("运力"),
            "A damaged delivery bottleneck prevents dispatch of a column too heavy for the road");
        damaged.EditSite("rail",gap,5);damaged.EditSite("damage",gap,0);damaged.EditSite("resistance",gap,0);
        damaged.Advance(3);
        check(damaged.Player.Armies.Count(u=>u.To==gap)==1,
            "Restored throughput permits a single replacement on the next review");
    }

    private static void BorderAndGuard(Action<bool,string> check)
    {
        var game=new Simulation(321,"GER");
        var side=game.Player!;var next=game.C("POL");
        var desk=new Desk(game);
        game.S.GlobalAI=false;
        int home=side.Capital,port=Find("汉堡");
        int[] border=game.Lands(side.Tag).Where(i=>Map[i].Adjacent.Any(n=>game.Controller(n)==next)).ToArray();
        int[] whole=border.Select(tile=>game.FrontSector(side,next,tile)).MaxBy(a=>a.Length)!;
        int[] mainland=game.FrontSector(side,next,2115);
        check(mainland.Contains(6511) && mainland.Contains(2579) && !mainland.Contains(1997) &&
            mainland.ToHashSet().SetEquals(game.FrontSector(side,next,2158)),
            "A front follows both sides of the Poznan bend but does not jump across the Polish corridor");
        check(game.FrontSector(side,next,2115,2158).SequenceEqual([2115,2158]) &&
            !Map[2115].Adjacent.Contains(2158) && game.Route(side,2115,2158).SequenceEqual([2157,2158]),
            "Troops still march through the actual rear junction when the drawing connects diagonal posts");
        var severed=game.Fork();
        severed.Reassign(severed.C("CZE"),[2157],true);
        check(severed.FrontSector(severed.Player!,severed.C("POL"),2115,2158).Length==0,
            "A corner has no connecting front when its rear road is neutral");
        int local=whole[0],other=whole[^1];
        int picked=Map[local].Adjacent.First(i=>game.Controller(i)==next);
        int remote=border.Except(whole).First();
        check(whole.Length>=4 && whole.All(border.Contains) && game.FrontOpponent(side,picked)==next &&
            game.FrontSector(side,next,picked).ToHashSet().SetEquals(whole) &&
            game.FrontSector(side,next,next.Capital).Length>0,
            "Clicking an opposing border selects only the connected frontier touching it");
        game.Spawn(side,"infantry",local,3);game.Spawn(side,"infantry",local,2);
        var troops=side.Armies.TakeLast(2).ToArray();string ids=string.Join(',',troops.Select(u=>u.Id));
        check(desk.Run($"borderplan {ids} POL {picked}").Ok && game.S.FieldPlans.Single().Line.ToHashSet().SetEquals(whole),
            "The selected connected border can be occupied without an invasion");
        string old=game.Serialize();
        check(!desk.Run($"borderplan {ids} POL {local} {remote}").Ok && old==game.Serialize(),
            "Dragging across disconnected frontiers preserves all existing assignments");
        int stop=whole[whole.Length/2];
        check(desk.Run($"borderplan {ids} POL {local} {stop}").Ok,"A bounded border segment accepts two endpoints");
        var span=game.S.FieldPlans.Single();
        check(span.Line[0]==local && span.Line[^1]==stop && span.Line.Length<whole.Length &&
            span.Line.Zip(span.Line.Skip(1)).All(pair=>Map[pair.First].Adjacent.Contains(pair.Second) ||
                Map[pair.First].Adjacent.Any(t=>game.Controller(t)==side && Map[t].Adjacent.Contains(pair.Second)) &&
                Map[pair.First].Adjacent.Any(t=>game.Controller(t)==next && Map[t].Adjacent.Contains(pair.Second))) &&
            troops.Select(u=>u.Station).ToHashSet().SetEquals([local,stop]),
            "A drawn sector keeps both flank posts and never crosses a neutral shortcut");
        check(desk.Run($"guardarea {ids} {home} {port} {home}").Ok &&
            game.S.FieldPlans.Single() is {Kind:"guard",Anchors.Length:2} &&
            troops.Select(u=>Map[u.Station].District).ToHashSet().SetEquals([Map[home].District,Map[port].District]) &&
            troops.All(u=>u.Order=="front" && !u.Executing && u.At==local),
            "Area defense covers distinct districts with real marching orders instead of distant teleports");
        var saved=game.Serialize();
        check(!desk.Run($"guardarea {ids} {home} {next.Capital}").Ok && saved==game.Serialize(),
            "An inaccessible district cannot cancel a legal guard order");
        var restored=Simulation.Deserialize(saved);
        game.Advance(3);restored.Advance(3);
        check(game.Serialize()==restored.Serialize() && troops.All(u=>u.To!=0) && !side.AtWar,
            "Guard district priorities, stations and road progress survive reloading");
        var plan=game.S.FieldPlans.Single();
        check(!game.Operate(side,plan.Id,"run").Ok && game.Operate(side,plan.Id,"erase").Ok &&
            troops.All(u=>u.FieldPlan==0 && u.Order=="hold"),
            "Area defense is active immediately and can be retired without launching an offensive");
    }
}
