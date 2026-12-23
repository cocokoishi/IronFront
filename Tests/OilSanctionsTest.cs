using IronFront.Core;

internal static class OilSanctionsTest
{
    private static Simulation Market(int seed)
    {
        var world=new Simulation(seed);
        world.S.FreeDiplomacy=true;
        foreach(var side in world.S.Countries.Values)side.Auto=false;
        foreach(string tag in new[]{"SOV","USA","JAP"})
        {
            var side=world.C(tag);
            side.Power=260;side.Fuel=27000;side.Convoys=500;side.Support=60;
        }
        return world;
    }

    public static void Run(Action<bool,string> check)
    {
        var world=Market(617);var buyer=world.C("JAP");var seller=world.C("SOV");var other=world.C("USA");
        check(world.Buy(buyer,seller,"oil",1).Ok && world.Buy(buyer,seller,"steel",1).Ok &&
            world.Lend(seller,buyer,"oil",1).Ok,"The same exporter initially sends both oil and steel on commercial and relief orders");
        double before=seller.Power;
        check(world.Embargo(seller,buyer).Ok && seller.Power==before-35 && world.RestrictsOil(seller,buyer) &&
            !world.RestrictsOil(other,buyer) && !world.RestrictsOil(seller,world.C("FRA")) &&
            !world.Embargo(seller,buyer).Ok && seller.Power==before-35,
            "Sanctions identify one issuer and one target, with no second political charge for a duplicate");
        world.Advance(1);
        var deals=world.S.Agreements.Where(r=>r.Matches(buyer.Tag,seller.Tag)).ToArray();
        check(deals.Any(r=>r.Kind=="trade" && r.Goods=="steel") && !deals.Any(r=>r.Goods=="oil") &&
            !world.Buy(buyer,seller,"oil",1).Ok && !world.Lend(seller,buyer,"oil",1).Ok &&
            world.Buy(buyer,other,"oil",1).Ok,
            "Oil contracts and aid stop while non-oil cargo and neutral suppliers remain available");
        var legacy=Simulation.Deserialize(world.Serialize());
        var old=legacy.C(seller.Tag);
        old.Decisions.Remove("embargo/"+buyer.Tag);old.Decisions.Add("embargo");
        legacy.S.News.RemoveAll(n=>n.Topic=="embargo");
        check(legacy.RestrictsOil(old,legacy.C(buyer.Tag)) &&
            !legacy.RestrictsOil(legacy.C(other.Tag),legacy.C(buyer.Tag)),
            "A legacy diplomatic reaction identifies the original issuer without obliging unrelated suppliers");
        check(world.Embargo(other,buyer).Ok && world.RestrictsOil(other,buyer),
            "Another exporter can independently adopt a restriction against the same buyer");
        world.Validate();

        var joint=Market(618);var leader=joint.C("USA");var partner=joint.C("SOV");var target=joint.C("JAP");
        joint.Ally(leader,partner,true);partner.Trust[target.Tag]=-40;
        joint.Declare(target,joint.C("CHI"),true);
        joint.Switch(partner.Tag);
        check(joint.Embargo(leader,target).Ok && !joint.RestrictsOil(partner,target),
            "An alliance by itself never extends an embargo to a player");
        var willing=Simulation.Deserialize(joint.Serialize());willing.Switch("");
        var dependent=Simulation.Deserialize(willing.Serialize());
        check(dependent.Buy(dependent.C(partner.Tag),dependent.C(target.Tag),"steel",1).Ok,
            "A second allied cabinet depends on imports from the target");
        joint.Advance(28);willing.Advance(28);dependent.Advance(28);
        check(!joint.RestrictsOil(partner,target) &&
            willing.RestrictsOil(willing.C(partner.Tag),willing.C(target.Tag)) &&
            !dependent.RestrictsOil(dependent.C(partner.Tag),dependent.C(target.Tag)),
            "A willing cabinet weighs trade dependence and public aggression while a human partner keeps the decision");
    }
}
