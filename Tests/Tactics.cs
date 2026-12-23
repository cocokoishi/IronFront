using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class Tactics
{
    public static void Run(Action<bool,string> check)
    {
        RetreatTest.Run(check);
        int tile=Find("通县"),left=Find("北平"),right=Find("南苑");
        var s=new Simulation(47,"CHI");
        var c=s.Player!;var b=s.C("EHB");
        s.S.GlobalAI=false;
        s.Declare(c,b,true);
        var aa=c.Armies[0];var ab=c.Armies[1];var away=c.Armies[2];
        var g=b.Armies[0];
        s.MoveNow(c,aa,left);s.MoveNow(c,ab,right);s.MoveNow(b,g,tile);
        s.MoveNow(c,away,c.Capital);
        aa.Type=ab.Type="infantry";aa.Divisions=3;ab.Divisions=4;
        foreach(var u in c.Armies.Concat(b.Armies)){u.Strength=1;u.Org=.97;u.Order="hold";}
        var before=s.Serialize();
        check(s.Estimate(c,[aa.Id],tile,out var first).Ok && first is {Directions:1} &&
            first.Assault.Divisions>0 && first.Garrison.Divisions==g.Divisions && s.Serialize()==before,
            "Battle forecast uses local units without changing the state or RNG");
        check(!s.Estimate(c,[away.Id],tile,out _).Ok && !s.Direct(c,away.Id,"support",tile).Ok,
            "Distant infantry cannot contribute to adjacent supporting fire");
        away.Divisions+=10;
        s.Estimate(c,[aa.Id],tile,out var second);
        check(second!.Attack==first!.Attack && second.Defense==first.Defense,
            "Increasing rear-echelon manpower leaves the battle unchanged");
        s.Estimate(c,[aa.Id,ab.Id],tile,out var flank);
        check(flank!.Directions==2 && flank.Width>first.Width && flank.Assault.Width<=flank.Width &&
            flank.Assault.Divisions+flank.Assault.Reserve==7 && flank.Assault.Reserve>0,
            "Flanking opens more frontage, with excess divisions queued in reserve");
        int oldFort=s.R(tile).Fort;
        s.R(tile).Fort=6;
        s.Estimate(c,[aa.Id,ab.Id],tile,out var fortified);
        check(fortified!.Defense>flank.Defense && fortified.Forecast<flank.Forecast,
            "Field fortifications change the fire balance presented to the player");
        s.R(tile).Fort=oldFort;
        var desk=new Desk(s);
        check(desk.Run($"support {ab.Id} {tile}").Ok && desk.Run($"attack {aa.Id} {tile}").Ok,
            "Manual attack and stationary supporting attack accepted");
        s.Advance(1);
        var battle=s.S.Battles.Single(e=>e.To==tile);
        check(new[]{aa,ab,g}.All(u=>battle.Troops.Single(t=>t.Unit==u.Id).Supply==u.Supply),
            "Both sides and stationary support fight on the day’s issued train and carried rations");
        check(battle.Lead==aa.Id && battle.Assault.Divisions>aa.Divisions &&
            battle.Troops.Any(t=>t.Role=="support" && t.Unit==ab.Id && t.Loss>0) &&
            battle.Troops.All(t=>t.Unit!=away.Id) && away.Strength==1 &&
            battle.LossA>0 && battle.LossB>0 && g.Org<.97 && g.Strength<1,
            "Daily fire harms present combatants, including committed supporting divisions, never the rear");
        var checkpoint=s.Serialize();
        var resume=Simulation.Deserialize(checkpoint);
        check(!s.Split(c,aa.Id).Ok,"A unit in contact cannot be split into a fresh formation");
        var cancel=Simulation.Deserialize(checkpoint);
        check(cancel.BreakOff(cancel.Player!,tile).Ok && cancel.S.Battles.All(e=>e.To!=tile) &&
            cancel.S.BattleReports.Last().Outcome=="cancel" && cancel.Controller(tile).Tag=="EHB",
            "Breaking off leaves attackers on their bank and records the cancellation");
        var exit=Map[tile].Adjacent.First(i=>s.Controller(i)==b);
        check(!s.BreakOff(b,tile,left).Ok && s.BreakOff(b,tile,exit).Ok && g.At==tile &&
            g.To==exit && g.Retreat is {Forced:false} && g.Arrive>s.D && g.RestUntil>g.Arrive,
            "Organized withdrawal requires a friendly exit and costs recovery time");
        resume.BreakOff(resume.C(b.Tag),tile,exit);
        s.Advance(8);resume.Advance(8);
        check(aa.At==tile && ab.At==right && ab.Order=="hold" && s.Controller(tile)==c &&
            s.S.BattleReports.Any(e=>e.To==tile && e.Outcome=="taken" && e.Withdrawal==g.Divisions),
            "Capturing a tile advances the assault column only and preserves the battle report");
        check(s.Serialize()==resume.Serialize() && desk.Run("combatlog CHI").Message.Contains("通县"),
            "A mid-contact save replays the same movement, losses, withdrawal and field history");
        var siege=new Simulation(19,"GER");
        siege.S.GlobalAI=false;
        var state=siege.Player!;var invader=siege.C("POL");
        var gate=state.Capital;
        var circle=Map[gate].Adjacent.ToArray();
        siege.Declare(invader,state,true);
        foreach(var u in state.Armies.Concat(invader.Armies))u.Order="hold";
        siege.Reassign(invader,circle,false);
        siege.Advance(2);
        double fresh=siege.SupplyAt(state,gate);
        siege.Advance(48);
        check(siege.Besieged(state,gate) && fresh>.70 && siege.SupplyAt(state,gate)<.25,
            "A sealed inland seat has finite local stocks even if it is still the national capital");
        siege.Reassign(state,circle,false);siege.Advance(1);
        check(!siege.Besieged(state,gate) && siege.SupplyAt(state,gate)>.73,
            "Opening the encirclement restores the capital's supply network");
        var isolated=Simulation.Deserialize(checkpoint);
        var captor=isolated.Player!;
        isolated.S.Battles.Clear();
        int[] openings=Map[tile].Adjacent.Where(i=>isolated.Controller(i).Tag=="EHB").ToArray();
        isolated.Reassign(captor,openings,false);
        var trapped=isolated.C("EHB").Armies[0];
        trapped.Org=.02;trapped.At=tile;
        isolated.Advance(14);
        check(isolated.S.BattleReports.Any(e=>e.To==tile && e.Prisoners>0) &&
            !isolated.C("EHB").Armies.Contains(trapped),"An exhausted, completely encircled garrison cannot retreat through enemies");
    }
}
