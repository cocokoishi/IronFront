using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class FieldMaintenanceTest
{
    internal static void Run(Action<bool,string> check)
    {
        static bool Close(double a,double b)=>Math.Abs(a-b)<1e-6;
        var sim=new Simulation(92,"GER");sim.S.GlobalAI=false;
        var c=sim.Player!;var desk=new Desk(sim);
        var u=c.Armies.First(x=>x.Type=="armor");
        int from=c.Capital;
        sim.MoveNow(c,u,from);
        int dest=Map[from].Adjacent.Where(i=>sim.Controller(i)==c).MinBy(i=>sim.RoadCost(from,i));
        u.Replacement="hold";
        double ratio=u.ArmorFleet;
        c.Technologies.Remove("repair");
        var idle=sim.Serialize();
        var plain=sim.MarchAttrition(c,u,from,dest);
        check(plain.Guns>0 && plain.Trucks>0 && plain.Tanks>0 &&
            sim.MarchAttrition(c,u,from,from)==default && sim.MarchAttrition(c,u,from,dest,"transport")==default &&
            desk.Run($"forecast {u.Id} {dest}").Message.Contains("折损") && sim.Serialize()==idle,
            "Road wear estimates have no side effects and never charge parked or embarked vehicles");
        var terrain=sim.R(dest);double damage=terrain.Damage;
        terrain.Damage=.95;double issued=u.Issued;u.Issued=.27;
        var mud=sim.MarchAttrition(c,u,from,dest);
        check(mud.Guns>plain.Guns && mud.Tanks>plain.Tanks && mud.Trucks>plain.Trucks,
            "A damaged road and poor spare-parts supply increase the march loss");
        terrain.Damage=damage;u.Issued=issued;
        sim.Unlock(c,"repair");
        var repaired=sim.MarchAttrition(c,u,from,dest);
        check(Close(repaired.Guns,plain.Guns) && repaired.Tanks<plain.Tanks*.68 && repaired.Trucks<plain.Trucks*.68,
            "Recovery vehicles save armor and trucks in the field without magically replacing weapons");
        check(sim.Direct(c,u.Id,"move",dest).Ok && sim.Direct(c,u.Id,"hold").Ok,"Orders can be recalled before departure");
        sim.Advance(3);
        check(u.ArmorFleet==ratio && c.Ledger.Wear==default,
            "A cancelled march spends no equipment simply because the day advances");
        sim.Direct(c,u.Id,"move",dest);
        sim.Advance(30,_=>u.At==dest);
        var row=Simulation.Statements(c)[1];
        check(u.At==dest && u.ArmorFleet<ratio && row.Combat==0 && row.Wear>0 &&
            Close((ratio-u.ArmorFleet)*u.Needs.Tanks*u.Divisions,row.Wear) && Close(row.Missing,row.Wear) &&
            Close(row.Opening+row.Made,row.Closing) && row.Replacements==0,
            "A real movement wears only the assigned fleet, leaves depot stock alone and opens a field shortfall");
        u.Replacement="first";
        sim.Advance(1);
        var later=Simulation.Statements(c)[1];
        check(later.Wear==0 && later.Replacements>0 && Close(later.Missing+later.Replacements,row.Missing) &&
            Close(later.Opening+later.Made-later.Replacements,later.Closing),
            "The following shift issues exactly the vehicles delivered to the formation");
        sim.Validate();
    }
}
