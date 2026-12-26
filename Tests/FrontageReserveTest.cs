using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class FrontageReserveTest
{
    private static Simulation Scene(int day)
    {
        var g=new Simulation(431,"POL");
        g.S.InvasionAI=false;g.S.Day=day;g.S.Tension=75;
        foreach(var c in g.Active)c.Auto=false;
        var side=g.C("GER");side.Auto=true;
        side.NextPlan=side.NextInitiative=day+60;
        side.Readiness=side.Training=side.Supply=1;
        side.Aim="";side.Pressure=0;
        g.RemoveUnits(side,0,false);
        g.RemoveUnits(g.C("POL"),0,false);
        return g;
    }

    private static Army Post(Simulation g,string tag,int at,int n)
    {
        var side=g.C(tag);
        if(!g.Spawn(side,"infantry",at,n).Ok)throw new InvalidOperationException("Invalid frontier post");
        var u=side.Armies[^1];
        u.Org=u.Strength=u.Supply=u.Issued=1;
        u.Magazine=u.DailyRounds*4;u.Stocks=4;
        u.Order=tag=="GER"?"auto":"hold";
        return u;
    }

    public static void Run(Action<bool,string> check)
    {
        var g=Scene(27);var side=g.C("GER");var foe=g.C("POL");
        foreach(int i in new[]{2108,2109,2111,2112})Post(g,"GER",i,10);
        var quiet=g.Fork();
        Post(quiet,"POL",foe.Capital,12);
        Post(g,"POL",2116,6);Post(g,"POL",2203,6);
        var hidden=g.Fork();
        var distant=Post(hidden,"POL",foe.Capital,10);
        var player=g.Fork();player.Switch("GER");player.C("GER").Auto=true;
        int[] home=side.Armies.Select(u=>u.At).ToArray();
        double men=side.Armies.Sum(u=>u.Men),ammo=side.Armies.Sum(u=>u.Magazine*u.Divisions);
        foreach(var world in new[]{g,quiet,hidden,player})world.AdvanceHours(12);
        Army[] Ordered(Simulation world)=>world.C("GER").Armies.Where(u=>u.Theatre=="POL" &&
            u.Route.Count>0).OrderBy(u=>u.Id).ToArray();
        var response=Ordered(g);
        check(response.Length>3 && response.All(u=>u.Divisions<=4 && home.Contains(u.At) &&
                u.Route.All(i=>g.Controller(i)==side)) && response.Select(u=>u.Front).Distinct().Count()>=3 &&
            side.Divisions==40 && Math.Abs(men-side.Armies.Sum(u=>u.Men))<.001 &&
            Math.Abs(ammo-side.Armies.Sum(u=>u.Magazine*u.Divisions))<.001 && !side.AtWar,
            "Visible troops across a broad border prompt dispersed road orders with the same men and ammunition");
        check(!hidden.InSight(hidden.C("GER"),hidden.C("POL"),distant.At) &&
            response.Select(u=>(u.At,u.Divisions,u.Front,string.Join(",",u.Route))).SequenceEqual(Ordered(hidden).Select(u=>(u.At,u.Divisions,u.Front,string.Join(",",u.Route)))) &&
            Ordered(quiet).Length==0 && Ordered(player).Length==0,
            "Unobserved reserves do not trigger or retarget mobilisation and a human command is left alone");
        foreach(var world in new[]{g,quiet,hidden,player})world.Validate();

        var attack=Scene(185);var homeArmy=attack.C("GER");
        if(!attack.Declare(attack.C("POL"),homeArmy,true).Ok)throw new InvalidOperationException("No land war");
        var guard=Post(attack,"GER",2115,9);guard.Theatre="POL";guard.Front=guard.At;
        Post(attack,"POL",2116,4);
        var convoy=Post(attack,"GER",2064,6);
        convoy.Theatre="POL";convoy.Front=2068;
        convoy.From=convoy.At;convoy.To=2112;convoy.Depart=attack.D;convoy.Arrive=attack.D+3;
        convoy.Route=[2112,2113,2114,2157,2115,2068];
        var held=attack.Fork();held.Direct(held.C("GER"),guard.Id,"hold");
        var pressed=attack.Fork();
        var contact=pressed.Conflict("GER","POL")!;
        for(int j=0;j<3;j++)
            pressed.S.BattleReports.Add(new Engagement{Id=pressed.S.NextBattle++,War=contact.Id,
                Attacker="POL",Defender="GER",From=2116,To=2115,Begin=pressed.D-1,Last=pressed.D,
                Finish=pressed.D,Outcome="taken"});
        var replay=Simulation.Deserialize(attack.Serialize());
        int sunrise=attack.ToDawn(homeArmy.Capital);
        pressed.AdvanceHours(sunrise);
        check(pressed.C("GER").Armies.Count==2 && pressed.C("GER").Armies.Single(u=>u.Id==guard.Id).Divisions==9 &&
            pressed.C("GER").Armies.Single(u=>u.Id==convoy.Id).Route.Count==6,
            "A front losing multiple positions keeps its formations and reinforcement routes intact");
        pressed.Validate();
        foreach(var world in new[]{attack,held,replay})world.AdvanceHours(sunrise);
        var arriving=homeArmy.Armies.Where(u=>u!=convoy && u.To>0).ToArray();
        check(arriving.Length>0 && arriving.All(u=>u.At==2115 && u.ArrivesAt>attack.TotalHours &&
            attack.Controller(u.To)==homeArmy) && guard.At==2115 && guard.To==0 &&
            guard.Divisions>=3 && guard.Divisions<9 && homeArmy.Divisions==15,
            "A large corps sends a second echelon on real legs and retains the original front screen");
        check(convoy.At==2064 && convoy.To==2112 && convoy.Arrive==attack.D+3 &&
            convoy.Route.SequenceEqual(new[]{2112,2113,2114,2157}) && convoy.Front==2157,
            "A new contact cancels the remaining exposed march and preserves the current march clock");
        check(held.C("GER").Armies.Count==2 && held.C("GER").Armies[0].To==0 &&
            attack.Serialize()==replay.Serialize(),
            "A direct hold prevents splitting and a saved front issues the same orders after reload");
        attack.Validate();held.Validate();
        BorderWarnings(check);
    }

    private static void BorderWarnings(Action<bool,string> check)
    {
        // Freeze the diplomatic inputs. A full weekly session would replace
        // these aims before the mobilisation review gets to see them.
        var review=typeof(Simulation).GetMethod("AlertBorders",
            System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
            ??throw new InvalidOperationException("Missing border review");
        (int East,int South,string Orders) Inspect(int visible,bool pressure=true,
            bool second=false,bool quiet=false,bool ownAim=false)
        {
            var g=Scene(27);g.Switch("");
            g.S.Tension=quiet?4:85;
            var side=g.C("GER");var east=g.C("POL");var south=g.C("CZE");
            side.Aim=ownAim?east.Tag:"";
            east.Auto=true;east.Aim=pressure?side.Tag:"";east.Pressure=pressure?.77:0;
            g.RemoveUnits(south,0,false);
            foreach(int at in new[]{2108,2109,2111,2112,2155,2199})Post(g,side.Tag,at,10);
            foreach(int at in new[]{2116,2203})Post(g,east.Tag,at,visible);
            if(second)
            {
                south.Auto=true;south.Aim=side.Tag;south.Pressure=.76;
                var line=g.Lands(south.Tag).Where(i=>Map[i].Adjacent.Any(j=>g.Controller(j)==side));
                foreach(int at in line.Take(2))Post(g,south.Tag,at,2);
            }
            review.Invoke(g,null);g.Validate();
            var columns=side.Armies.Where(u=>u.Route.Count>0).OrderBy(u=>u.Id).ToArray();
            int Sent(Country to)=>columns.Where(u=>u.Theatre==to.Tag).Sum(u=>u.Divisions);
            return (Sent(east),Sent(south),string.Join("|",columns.Select(u=>
                $"{u.At}/{u.Divisions}/{u.Theatre}/{string.Join(',',u.Route)}")));
        }
        var limited=Inspect(2);
        check(Inspect(2,pressure:false).East==0 && limited.East>0 &&
            Inspect(7,quiet:true).East>0 && Inspect(7,ownAim:true).East>0,
            "A smaller diplomatic warning still mobilises guards when a mass deployment is not justified");
        var both=Inspect(7,second:true);
        check(both.East>0 && both.South>0 && both.East+both.South<=60,
            "A major concentration on one frontier cannot erase a second neighbour's warning");
        var visibleOnly=Inspect(7,pressure:false);
        check(visibleOnly.East>limited.East && visibleOnly==Inspect(7),
            "A second warning about the same visible concentration does not add or reroute troops");
    }
}
