using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class Aviation
{
    public static void Run(Action<bool,string> check)
    {
        var s=new Simulation(87,"GER");
        var c=s.Player!;var pol=s.C("POL");var desk=new Desk(s);
        s.S.GlobalAI=false;
        int home=c.Capital,near=Find("波兹南"),far=Find("重庆"),backup=Find("汉堡");
        c.AirMission="reserve";
        check(s.AirCover(c,near).Aircraft==0 && s.AirCover(c,far).Aircraft==0,
            "Grounded planes cannot supply air cover, even over a nearby enemy");
        string before=s.Serialize();
        check(!s.DeployWing(c,home,100,"support",far).Ok && !s.DeployWing(c,pol.Capital,20,"support").Ok &&
            !s.DeployWing(c,home,990,"superiority").Ok && before==s.Serialize(),
            "Unreachable targets, foreign airfields and excess runway requirements are atomic failures");
        check(desk.Run("wing create 柏林 200 support 波兹南").Ok && s.AirCover(c,near).Power==0 &&
            c.Wings.Count==1 && s.AvailableRoom(c,home)==s.RunwayCapacity(c,home)-200,
            "A newly raised wing reserves both airframes and base slots during preparation");
        s.Advance(2);
        double available=s.AirCover(c,near).Support;
        check(available>0 && available<=200 && s.AirCover(c,far).Aircraft==0 &&
            s.AirCover(c,Find("科隆")).Aircraft==0,"Independent support is confined to the assigned operating sector");
        s.S.Battles.Add(new Engagement{Id=1,To=Find("罗兹"),Attacker="GER",Defender="POL",Lead=c.Armies[0].Id});
        double divided=s.AirCover(c,near).Support;
        s.S.Battles.Clear();
        check(Math.Abs(divided*2-available)<1e-5,
            "One wing divides its sorties over simultaneous nearby attacks instead of multiplying them");
        check(desk.Run("wing task 1 superiority 波兹南").Ok &&
            s.AirCover(c,near).Support==0 && s.AirCover(c,near).Power>available,
            "Air superiority reallocates the wing from ground support to local control");
        double fuel=c.Fuel;
        check(s.RebaseWing(c,1,backup).Ok && c.Fuel<fuel && c.Wings[0].Target==0 &&
            s.AirCover(c,near).Power==0 && s.AvailableRoom(c,home)==s.RunwayCapacity(c,home),
            "Rebasing costs fuel, releases the old runway and takes the wing off station");
        s.Advance(5);
        check(s.AirCover(c,near).Power>0 && !s.RebaseWing(c,1,far).Ok,"Rebased aircraft return to duty after transit");
        s.Declare(c,pol,true);
        s.TaskWing(c,1,"bomb",near);
        double old=s.R(near).Damage;
        var resume=Simulation.Deserialize(s.Serialize());
        s.Advance(6);resume.Advance(6);
        check(s.S.Strikes.Any(r=>r.Wing==1 && r.From==backup && r.At==near && r.Side==c.Tag && r.Lost>0) &&
            s.R(near).Damage>old && c.Wings[0].Losses>0 && resume.Serialize()==s.Serialize(),
            "A loaded bombing order reproduces the same intercepted flight, damage and losses");
        s.Reassign(pol,[backup],false);
        check(s.AirCover(c,near).Aircraft==0,"Losing a runway immediately removes its planes from combat");
        s.Advance(1);
        check(c.Wings.Count==1 && c.Wings[0].Home!=backup && c.Wings[0].Ready>s.D &&
            s.Controller(c.Wings[0].Home)==c,"A displaced wing recovers at a controlled alternative base");
        double stock=c.Aircraft,crews=c.Crews;
        check(desk.Run("wing disband 1").Ok && c.Wings.Count==0 && c.Aircraft==stock && c.Crews==crews,
            "Returning an independent mission to national command creates no new equipment");
        c.AirMission="support";
        s.AirGroups(c);
        check(s.AirGroups(c).Sum(g=>g.Planes)<=Simulation.ReadyPlanes(c)+1e-7 &&
            s.AirGroups(c).All(g=>g.Planes<=s.RunwayCapacity(c,g.Home)+1e-7),
            "Automatic allocation is bounded by available crews and runway capacity");
        s.Validate();
    }
}
