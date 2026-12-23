using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class CoastOperationsTest
{
    private static void HiddenColumns(Action<bool,string> check)
    {
        var game=new Simulation(873,"ENG");
        var side=game.Player!;var target=game.C("GER");
        foreach(var country in game.S.Countries.Values)country.Auto=false;
        game.Declare(side,target,true);
        game.RemoveUnits(side,0,false);game.RemoveUnits(target,0,false);
        game.Spawn(side,"infantry",Find("伦敦"),18);
        var group=side.Armies.Single();
        group.Order="auto";group.Theatre=target.Tag;
        game.Spawn(target,"infantry",target.Capital,18);
        side.Auto=true;side.Ships=400;side.Convoys=480;side.Fuel=45000;
        side.Technologies.Add("landing");side.SeaMission="supremacy";
        var hidden=Simulation.Deserialize(game.Serialize());
        game.Advance(4);
        int selected=game.Conflict(side.Tag,target.Tag)!.Crossing(side.Tag).To;
        var def=hidden.C(target.Tag);var staff=hidden.C(side.Tag);
        check(selected>0 && hidden.MoveNow(def,def.Armies.Single(),selected).Ok &&
            !hidden.ObserveBeach(staff,selected).Known,
            "A remote enemy column is moved to the intended beach outside the attacker's sight");
        hidden.EditSite("fort",selected,10);
        hidden.EditSite("damage",selected,82);
        hidden.Advance(4);
        check(hidden.Conflict(side.Tag,target.Tag)!.Crossing(side.Tag).To==selected,
            "An unobserved deployment, fortification and port repairs cannot redirect an otherwise identical invasion");
    }

    public static void Run(Action<bool,string> check)
    {
        HiddenColumns(check);
        var game=new Simulation(871,"ENG");
        var navy=game.Player!;var enemy=game.C("GER");
        foreach(var side in game.S.Countries.Values)side.Auto=false;
        game.Declare(navy,enemy,true);
        int home=Find("伦敦"),target=Find("汉堡");
        game.RemoveUnits(navy,0,false);game.RemoveUnits(enemy,0,false);
        game.Spawn(navy,"infantry",home,3);
        var plan=game.Conflict(navy.Tag,enemy.Tag)!.Crossing(navy.Tag);
        plan.From=home;plan.To=target;plan.Required=750;plan.Preparation=300;plan.Review=90;
        var unknown=game.ObserveBeach(navy,target);
        game.Spawn(enemy,"infantry",target,6);
        string snapshot=game.Serialize();
        check(!unknown.Known && game.Crossings(navy).Single().Coast==unknown &&
            game.Serialize()==snapshot,"An unseen garrison cannot change a landing estimate or reveal its size");
        navy.Auto=true;navy.Aircraft=navy.Crews=1600;navy.Fuel=12000;
        navy.AirMission="support";navy.Technologies.Add("bomber");
        game.EditSite("airfield",home,4);
        game.Advance(12);
        var photo=game.ObserveBeach(navy,target);
        check(photo.Known && photo.Divisions==6 && photo.Day<=game.D && photo.Confidence>0 &&
            navy.Wings.Any(w=>w.StaffRecon && w.Sorties>0) &&
            navy.Reports.Any(r=>r.At==target && r.Aircraft>0),
            "A real reconnaissance wing can photograph an invasion objective without a land frontier");
        game.Spawn(enemy,"infantry",target,4);
        check(game.ObserveBeach(navy,target)==photo,
            "New arrivals do not retroactively alter yesterday's coastal photograph");
        navy.Auto=false;
        foreach(var wing in navy.Wings)game.TaskWing(navy,wing.Id,"reserve");
        game.Advance(16);
        check(!game.ObserveBeach(navy,target).Known,
            "A stale photograph cannot reveal current defenders after flights stop");
        int post=Map[target].Adjacent.First(n=>game.Controller(n)==enemy);
        game.Reassign(navy,[post],false);
        var direct=game.ObserveBeach(navy,target);
        check(direct.Known && direct.Confidence==1 && direct.Divisions==10 && direct.Day==game.D,
            "Contact on a neighbouring field provides a fresh visual count");
        game.Validate();

        var coast=new Simulation(872,"GER");
        foreach(var side in coast.S.Countries.Values)side.Auto=false;
        var defender=coast.Player!;var attacker=coast.C("ENG");
        coast.Declare(attacker,defender,true);
        coast.RemoveUnits(defender,0,false);
        int depot=Find("汉诺威");
        for(int n=0;n<7;n++)
        {
            coast.Spawn(defender,"infantry",depot,3);
            defender.Armies[^1].Order="auto";
        }
        coast.Spawn(defender,"infantry",depot,2);
        var manual=defender.Armies[^1];
        defender.Auto=true;defender.Ships=0;attacker.Ships=270;
        var peaceful=Simulation.Deserialize(coast.Serialize());
        peaceful.C(attacker.Tag).Ships=0;
        coast.Advance(24);peaceful.Advance(24);
        var guards=defender.Armies.Where(u=>u.Duty=="guard" && u.Post>0 && Map[u.Post].Port).ToArray();
        check(guards.Length>0 && guards.Sum(u=>u.Divisions)<=2 && guards.All(u=>u.At==u.Post ||
            u.Route.Count>0 && u.Route[^1]==u.Post) && manual.At==depot && manual.To==0 && manual.Order=="hold",
            "A nearby hostile fleet draws a limited coast watch from automatic infantry on actual routes");
        check(peaceful.C(defender.Tag).Armies.All(u=>u.Duty!="guard"),
            "Without an opposing fleet the same infantry remains available");
        coast.Validate();peaceful.Validate();
    }
}
