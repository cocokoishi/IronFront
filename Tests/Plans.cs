using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class Plans
{
    internal static void Run(Action<bool,string> check)
    {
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
}
