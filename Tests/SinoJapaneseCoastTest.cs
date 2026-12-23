using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class SinoJapaneseCoastTest
{
    private static void Require(Result r)
    {
        if(!r.Ok)throw new InvalidOperationException(r.Message);
    }

    private static void Vote(Simulation game,string key,bool yes=true)
    {
        Require(game.Propose(key));
        var item=game.S.Choices.Single(i=>i.Brief==key);
        Require(game.Decide(item.Id,yes?"a":"b"));
    }

    private static Simulation Front()
    {
        var game=new Simulation(2147,"JAP");
        game.S.GlobalAI=false;
        var jp=game.C("JAP");var cn=game.C("CHI");
        Require(game.RemoveUnits(jp,0,false));Require(game.RemoveUnits(cn,0,false));
        Require(game.Declare(jp,cn,true));
        int coast=Find("塘沽");
        Require(game.Reassign(jp,[coast],false));
        jp.Ships=120;jp.Convoys=340;jp.SeaAccess=1;jp.Fuel=4200;
        jp.Technologies.Add("landing");cn.Ships=0;
        void Place(Country c,int at,int count,bool fixedPost)
        {
            var unit=game.Raise(c,"infantry",count,at);
            unit.Theatre=c==jp?"CHI":"JAP";unit.Org=.94;
            unit.Magazine=4;unit.Stocks=4;
            if(fixedPost)unit.Order="hold";
        }
        Place(jp,coast,8,true);
        Place(jp,jp.Capital,12,true);
        Place(jp,Find("广岛"),6,false);
        Place(jp,Find("大阪"),5,false);
        Place(cn,cn.Capital,5,true);
        Place(cn,Find("杭州"),7,false);
        Place(cn,Find("上海"),8,false);
        Require(game.SetNavalTask(jp,"supremacy",0));
        return game;
    }

    public static void Run(Action<bool,string> check)
    {
        var game=Front();var jp=game.C("JAP");var cn=game.C("CHI");
        string start=game.Serialize();
        var study=game.Conference("huangpu");
        check(study.Available && game.Serialize()==start && game.Controller(study.At)==cn &&
            Distance(study.At,Find("上海"))<=210 && study.At!=Find("定海"),
            "The proposed flank must reach the Shanghai mainland. "+study.Block);
        var held=Simulation.Deserialize(start);
        var home=held.C("JAP");
        foreach(var unit in home.Armies)Require(held.Direct(home,unit.Id,"hold"));
        var remote=Simulation.Deserialize(start);
        Require(remote.RemoveUnits(remote.C("JAP"),remote.C("JAP").Armies.Single(u=>u.At==Find("塘沽")).Id,false));
        var empty=Simulation.Deserialize(start);empty.C("JAP").Fuel=0;
        check(!held.Conference("huangpu").Available && !remote.Conference("huangpu").Available &&
            !empty.Conference("huangpu").Available,
            "A missing ground front, unavailable fuel or manual orders can stop the plan");
        var decline=Simulation.Deserialize(start);Vote(decline,"huangpu",false);
        check(!decline.Crossings(decline.C("JAP")).Any(),"Declining the coastal proposal leaves every hull in port");
        int divisions=jp.Divisions;
        Vote(game,"huangpu");
        var opponent=Simulation.Deserialize(game.Serialize());opponent.Switch("CHI");
        check(opponent.ReadConference("huangpu") is {Note:null,At:0,PublicOnly:true} &&
            !opponent.ReadConferences("JAP",true).Any(f=>f.Terms.Key=="huangpu") &&
            !new Desk(opponent).Run("talks history JAP").Message.Contains("huangpu"),
            "The defending player cannot reveal a signed invasion plan through a foreign archive");
        var order=game.Crossings(jp).Single(c=>c.Manual);
        var column=jp.Armies.Single(u=>u.Id==order.Unit);
        check(order.ReadyDay>game.D && order.To==study.At && !column.Afloat && column.At==order.From &&
            game.Controller(order.To)==cn && jp.Divisions==divisions && game.S.News.All(n=>n.Topic!="songhubattle"),
            "A player's vote issues an actual landing order with no premature landing or battle report");
        game.Advance(order.ReadyDay-game.D+2);
        check(column.Afloat && column.Arrive>game.D && Simulation.CommittedHulls(jp)>0 &&
            game.Controller(order.To)==cn,"The expedition pays for and occupies transport ships before reaching the coast");
        var resume=Simulation.Deserialize(game.Serialize());
        int days=column.Arrive-game.D+7;
        game.Advance(days);resume.Advance(days);
        check(game.S.News.Any(n=>n.Topic=="songhubattle") && game.Serialize()==resume.Serialize(),
            "The Shanghai report follows a real engagement and a saved voyage replays identically");
        var defend=Simulation.Deserialize(start);defend.Switch("CHI");
        var guard=defend.C("CHI");
        var warning=defend.Conference("songhu");
        int before=guard.Divisions;
        Vote(defend,"songhu");
        var sent=guard.Armies.Single(u=>u.Duty=="guard" && u.Post==warning.At);
        check(sent.Route.LastOrDefault()==warning.At && sent.At!=warning.At && sent.To==0 &&
            guard.Divisions==before && !defend.Crossings(defend.C("JAP")).Any(),
            "The defender can move an actual detachment on a public maritime threat before a secret plan exists");
        var staffed=Simulation.Deserialize(start);staffed.Switch("");staffed.S.GlobalAI=true;
        foreach(var actor in staffed.Active)actor.Auto=actor.Tag=="JAP";
        var planner=staffed.C("JAP");var troops=planner.Divisions;
        var heldAtHome=planner.Armies.Single(u=>u.At==planner.Capital);
        staffed.Advance(8);
        var landing=staffed.Conflict("JAP","CHI")!.Crossing("JAP");
        check(landing is {From:>0,To:>0,Required:>0 and <200,Preparation:>0} &&
            landing.Preparation<landing.Required && planner.Divisions==troops && heldAtHome.Order=="hold" &&
            heldAtHome.At==planner.Capital && !planner.Armies.Any(u=>u.Afloat),
            $"A limited coastal flank receives a real preparation period with guards untouched. {landing.Status} {landing.Preparation:F0}/{landing.Required:F0}");
        game.Validate();defend.Validate();decline.Validate();staffed.Validate();
    }
}
