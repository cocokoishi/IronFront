using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class BalkanTest
{
    private static void Require(Result r){if(!r.Ok)throw new Exception(r.Message);}
    private static Simulation Quiet(string side="GER")
    {
        var g=new Simulation(1936,side);
        g.S.GlobalAI=false;g.S.Tension=73;
        foreach(var c in g.Active){c.Power=500;c.Stability=64;c.Support=60;c.Supply=1;c.Readiness=.86;}
        return g;
    }

    private static Simulation Europe()
    {
        var g=Quiet();
        var ger=g.C("GER");
        Require(g.Annex(ger,g.C("AUS"),"union"));
        Require(g.Annex(ger,g.C("CZE"),"union"));
        Require(g.Declare(ger,g.C("FRA"),true));
        Require(g.Reassign(ger,[Find("巴黎")],false));
        Require(g.Pact(ger,g.C("SOV"),true));
        return g;
    }
    private static Incident Send(Simulation g,string key)
    {
        var t=Simulation.Negotiations[key];
        g.Switch(t.From);
        var cmd=new Desk(g);
        var open=cmd.Run("negotiate "+key);
        if(!open.Ok)throw new Exception(key+" "+open.Message);
        if(!t.Internal){g.Switch(t.To);g.Advance(1);}
        return g.S.Choices.Single(q=>q.Brief==key);
    }
    private static void Answer(Simulation g,string key,bool yes=true)
    {
        int id=Send(g,key).Id;
        Require(g.Decide(id,yes?"a":"b"));
        g.Validate();
    }

    private static void CheckPublicRecord(Action<bool,string> check)
    {
        var g=Quiet("ENG");var navy=g.C("ENG");
        navy.Fuel=1964;navy.SeaAccess=1;
        Require(g.Declare(g.C("GER"),navy,true));
        var open=g.ReadConference("northpatrol");
        check(open.Available && open.Evidence.Contains("1964"),"The proposing government can review its own fleet estimate");
        var question=Send(g,"northpatrol");
        var review=g.Examine(question);
        check(review.FirstDetail.Contains("16") && review.FirstDetail!=review.Decision.First &&
            review.SecondDetail!=review.Decision.Second,"The cabinet sees political costs and effects without a repeated button label");
        var foreign=Simulation.Deserialize(g.Serialize());foreign.Switch("BRA");
        var before=foreign.Serialize();var cli=new Desk(foreign);
        var one=cli.Run("talks northpatrol");var all=cli.Run("talks all");
        check(one.Data is ConferenceView {PublicOnly:true,Note:null,Available:false,At:0} &&
            all.Data is ConferenceView[] set && set.Single(f=>f.Terms.Key=="northpatrol").Note==null &&
            !one.Message.Contains("1964") && !one.Message.Contains("等待授权") && foreign.Serialize()==before,
            "The public registry cannot distinguish a private mobilisation draft from an unissued proposal");
        Require(g.Decide(question.Id,"a"));
        g.Switch("BRA");
        var closed=g.ReadConferences("ENG",true).Single(v=>v.Terms.Key=="northpatrol");
        check(closed.Note is {Context:"",State:NoteStatus.Signed,Notice:0} && closed.Evidence=="" &&
            closed.At==1072 && !new Desk(g).Run("talks northpatrol").Message.Contains("1964"),
            "An announced deployment is public without the originating staff's private budget");
        g.Switch("");
        check(g.ReadConference("northpatrol").Note!.Context.Contains("1964"),
            "Observer mode retains the full decision record");
    }

    private static void CheckForwardBase(Simulation g,Action<bool,string> check)
    {
        var ger=g.C("GER");var ita=g.C("ITA");var gre=g.C("GRE");
        foreach(var r in g.S.Agreements.Where(r=>r.Kind=="base" && r.A=="GER" && r.B=="BUL").ToArray())g.Cancel(r);
        check(!g.Conference("thessaly").Available,"An Italian request needs a forward position on the Greek front");
        Require(g.Reassign(ita,[999],false));
        check(!g.Conference("thessaly").Available,"An isolated port is insufficient without a reachable line to the battlefield");
        Require(g.Reassign(ita,Origins["GRE"].Where(i=>Map[i].Hub==999).ToArray(),false));
        var veto=Simulation.Deserialize(g.Serialize());
        Answer(veto,"thessaly",false);
        check(!veto.LaunchRight(veto.C("GER"),veto.C("ITA"),veto.C("GRE")) &&
            !veto.Conference("marita").Available,"Italy can withhold its forward line without cancelling the alliance");
        Answer(g,"thessaly");
        check(g.LaunchRight(ger,ita,gre) && !ger.Hostile("GRE") && !g.Conference("marita").Available &&
            !g.LaunchRight(ger,ita,g.C("TUR")),"The joint front is neither a declaration of war nor general authority to attack a third country");
        foreach(var group in ger.Armies.Take(4))Require(g.MoveNow(ger,group,999));
        Answer(g,"marita");
        check(ger.Hostile("GRE") && g.Controller(999)==ita && !g.C("BUL").Hostile("GRE"),
            "An Italian salient can sustain the separate German intervention after it bypasses the Bulgarian border");
    }

    private static void CheckCrete(Action<bool,string> check)
    {
        var g=Quiet("GRE");var greek=g.C("GRE");var enemy=g.C("GER");
        Require(g.Declare(enemy,greek,true));greek.SeaAccess=1;greek.Fuel=1200;greek.Convoys=40;
        Require(g.Spawn(greek,"infantry",998,3));var regiment=greek.Armies[^1];
        Require(g.Direct(greek,regiment.Id,"auto"));
        check(!g.Conference("crete").Available,"A distant German declaration alone cannot move the Greek government");
        Require(g.Reassign(enemy,[7352],false));
        var dry=Simulation.Deserialize(g.Serialize());
        dry.C("GRE").Convoys=0;
        check(!dry.Conference("crete").Available && !dry.Propose("crete").Ok,"The Greek cabinet cannot sail without transports");
        var closed=Simulation.Deserialize(g.Serialize());closed.R(1000).Port=0;
        check(!closed.Conference("crete").Available,"A demolished reception quay prevents the evacuation");
        int divisions=greek.Divisions;double fuel=greek.Fuel,convoys=greek.Convoys;
        Answer(g,"crete");
        var leader=greek.Armies.Single(u=>u.Id==greek.Column!.Transport);
        check(leader.Afloat && leader.At==998 && leader.To==1000 && leader.Divisions==1 &&
            greek.WartimeSeat==0 && greek.Divisions==divisions && greek.Fuel<fuel && greek.Convoys<convoys &&
            new Desk(g).Run("refuges").Message.Contains("船队"),"A real detachment takes the cabinet to sea using fuel and convoy space");
        var interrupted=Simulation.Deserialize(g.Serialize());
        Require(interrupted.Reassign(interrupted.C("GER"),[1000],false));interrupted.Advance(15);
        check(interrupted.C("GRE").WartimeSeat!=1000 && interrupted.Controller(1000).Tag=="GER",
            "A transport diverted from an occupied destination cannot establish island headquarters");
        var replay=Simulation.Deserialize(g.Serialize());g.Advance(12);replay.Advance(12);
        check(g.Serialize()==replay.Serialize() && leader.At==1000 && !leader.Afloat &&
            greek.WartimeSeat==1000 && greek.Column==null && greek.OriginalCapital==998,
            "The cabinet resumes work only on disembarkation and crosses a save boundary exactly");
        int[] mainland=Origins["GRE"].Where(i=>Map[i].Hub is not (1000 or 1005) && i!=10550).ToArray();
        Require(g.Reassign(enemy,mainland,false));g.Advance(4);
        check(greek.Active && greek.Hostile("GER") && greek.OriginalCapital==1000 && greek.Capital==1000 &&
            g.Controller(998)==enemy && g.R(998).Owner=="GRE" && g.Controller(1000)==greek,
            "A defended Crete can keep fighting without reversing the mainland defeat");
        var reland=Simulation.Deserialize(g.Serialize());
        Require(reland.Reassign(reland.C("GRE"),mainland,false));reland.Advance(40);
        check(reland.C("GRE").OriginalCapital==998 && reland.C("GRE").Jurisdiction.Length==0,
            "After Athens and its port are secured the temporary island command ends");
        Require(g.Reassign(enemy,[1000],false));g.Advance(4);
        check(!greek.Active,"The island redoubt is vulnerable to actual capture");
        g.Validate();reland.Validate();g.ValidateNewsroom();
    }

    private static void CheckAdriatic(Simulation g,Action<bool,string> check)
    {
        var ger=g.C("GER");var it=g.C("ITA");var hu=g.C("HUN");
        var yug=g.C("YUG");var gre=g.C("GRE");
        Answer(g,"friendship");
        check(!g.LaunchRight(ger,hu,yug) && !g.MayFight(hu,yug) && !g.Conference("backa").Available,
            "The Hungarian pledge closes a German launch corridor without cancelling access for ordinary traffic");
        Require(g.Declare(ger,yug,true));
        foreach(var u in it.Armies.Take(3))Require(g.MoveNow(it,u,462));
        foreach(var u in hu.Armies)Require(g.MoveNow(hu,u,973));
        check(!g.Conference("backa").Available && g.Conference("ljubljana").Available && !it.Hostile("YUG"),
            "Italy may consider the Adriatic front before any breach of the bilateral Hungarian pledge");
        Require(g.Reassign(ger,[992],false));
        var stay=Simulation.Deserialize(g.Serialize());
        Answer(stay,"backa",false);Answer(stay,"ljubljana",false);
        Require(stay.Annex(stay.C("GER"),stay.C("YUG"),"defeat"));Answer(stay,"zagreb");
        check(stay.Controller(997).Tag=="GER" && stay.Controller(996).Tag!="ITA",
            "A refusal to intervene does not award the disputed occupied territory afterwards");
        var outside=Simulation.Deserialize(g.Serialize());
        outside.S.Agreements.Add(new Relation{A="HUN",B="YUG",Kind="truce",Start=g.D,Until=g.D+84});
        check(!outside.Conference("backa").Available,"The regional vote cannot break a separate ceasefire");
        double stability=hu.Stability;
        Answer(g,"backa");Answer(g,"ljubljana");
        check(hu.Hostile(yug.Tag) && it.Hostile(yug.Tag) && !g.Agreement("HUN","YUG","pact") &&
            hu.Stability<=stability-14 && g.Controller(997)==yug && g.Controller(994)==yug,
            "The cabinet pays a domestic cost for breaking the pledge and still has to fight for the land");
        Require(g.Annex(ger,yug,"defeat"));Answer(g,"zagreb");
        check(g.Controller(997)==hu && g.Controller(994)==it && g.Controller(996)==it &&
            g.R(994).Owner=="YUG" && g.R(996).Resistance>=19 && g.Controller(991).Tag=="CRO",
            "A participating Italy administers the Adriatic coast separately from the Zagreb hinterland");
        Require(g.Declare(it,gre,true));Require(g.Declare(ger,gre,true));
        Require(g.Reassign(it,[998],false));Require(g.Reassign(g.C("ENG"),[1000],false));
        Require(g.Annex(ger,gre,"defeat"));
        var refuse=Simulation.Deserialize(g.Serialize());Answer(refuse,"hellas",false);
        check(refuse.Controller(998).Tag=="ITA" && refuse.Controller(1001).Tag=="GER",
            "Rome can retain the actual line of control after mainland Greece falls");
        Answer(g,"hellas");
        check(g.Controller(998)==ger && g.Controller(999)==ger && g.Controller(1001)==it &&
            g.R(1001).Owner=="GRE" && g.R(998).Owner=="GRE" && g.Controller(1000).Tag=="ENG",
            "The accepted occupation agreement exchanges rear districts but leaves British Crete untouched");
        g.ValidateNewsroom();g.Validate();
    }

    private static void CheckExpedition(Simulation g,Action<bool,string> check)
    {
        var local=g.C("GRE");var ally=g.C("ENG");var invader=g.C("ITA");
        if(!ally.Hostile(invader.Tag))Require(g.Declare(invader,ally,true));
        Answer(g,"aegean");
        const int front=7353,approach=998;
        check(!g.Allies(ally,local) && g.LaunchRight(ally,local,invader) && !g.HasStation(local,ally),
            "The Aegean agreement covers the specified invader without merging Greek and British command");
        Require(g.Reassign(invader,[front],false));
        foreach(var u in local.Armies)Require(g.MoveNow(local,u,999));
        var visitor=ally.Armies[0];var attacker=invader.Armies[0];
        Require(g.MoveNow(ally,visitor,approach));Require(g.MoveNow(invader,attacker,front));
        visitor.Org=attacker.Org=.98;
        Require(g.Estimate(invader,[attacker.Id],approach,out var prediction));
        check(prediction!=null && prediction.Garrison.Divisions+prediction.Garrison.Reserve==visitor.Divisions,
            "The troops that disembarked at Athens defend it under their own flag");
        var pass=Simulation.Deserialize(g.Serialize());
        foreach(var r in pass.S.Agreements.Where(r=>r.Kind=="base" && r.A=="ENG" && r.B=="GRE"))r.Goods="";
        Require(pass.Estimate(pass.C("ITA"),[attacker.Id],approach,out var plain));
        check(plain?.Garrison.Divisions==0 && !pass.Direct(pass.C("ENG"),visitor.Id,"attack",front).Ok,
            "Plain transit does not authorize combat for either side of the agreement");
        Require(g.MoveNow(invader,attacker,invader.Capital));
        Require(g.Direct(ally,visitor.Id,"attack",front));g.Advance(6);
        check(g.R(front).Owner=="GRE" && g.Controller(front)==local && visitor.At==front &&
            g.Friendly(local,front) && g.Friendly(ally,front),
            "A visiting column that retakes a field restores it to the fighting host, keeping the road open");
        g.Validate();
    }

    public static void Run(Action<bool,string> check)
    {
        CheckPublicRecord(check);CheckCrete(check);
        var early=Quiet();
        var desk=new Desk(early);
        check(Simulation.Negotiations.Values.All(t=>Nations.ContainsKey(t.From) && Nations.ContainsKey(t.To) &&
            t.Cost>=0 && t.Reply>0 && t.Delay>=0 && early.Conference(t.Key).Terms==t),
            "All diplomatic dossiers reference valid participants, costs and response windows");
        check(desk.Run("talks belgrade").Ok && desk.Run("talks ROM").Ok && desk.Run("talks history").Ok &&
            !desk.Run("negotiate sofia").Ok && !desk.Run("negotiate tirana").Ok && early.S.Notes.Count==0,
            "Tension alone grants neither a Balkan ultimatum nor foreign decisions");
        check(early.Lands("ALB").Count(i=>early.R(i).Port>0 && Oceans.Harbor[i]>=0)==3 &&
            Find("都拉斯")==Find("地拉那") && Find("弗洛勒")>0 && early.R(Find("萨兰达")).Port>0,
            "Albania has usable approaches at Durres, Vlore and Sarande without changing old tile IDs");
        check(early.R(1006).Port==3 && early.R(1006).Rail==1 && early.R(7064).Port==2 &&
            early.R(1007).Port==1 && early.R(998).Port>early.R(1006).Port &&
            Map.Where(p=>p.Port).All(p=>early.R(p.Id).Port==Simulation.ChartedPort(p.Id)) &&
            !Map.Where(p=>!p.Port).Any(p=>Simulation.ChartedPort(p.Id)!=0),
            "Port facilities and rail access in Albania follow the shipping survey, independently of the capital's victory score");
        var changed=Simulation.Deserialize(early.Serialize());
        changed.R(1006).Port=7;changed.R(7064).Port=0;
        var portsReloaded=Simulation.Deserialize(changed.Serialize());
        check(portsReloaded.R(1006).Port==7 && portsReloaded.R(7064).Port==0 && Simulation.ChartedPort(1006)==3,
            "Port improvements and closures survive reload without leaking into the public baseline");
        check(early.ControlOf("罗得")=="ITA" && early.ControlOf("阿斯蒂帕莱阿")=="ITA" &&
            early.ControlOf("阿莫尔戈斯")=="GRE" && Simulation.IsOverseas(early.C("ITA"),1003) &&
            early.R(1003).Port>0 && Oceans.Harbor[1003]>=0 && early.R(1000).Owner=="GRE",
            "Rhodes has a usable Italian harbour in 1936 and remains distinct from Greek Amorgos and Crete");
        early.ValidateNewsroom();
        var g=Europe();var before=g.C("ITA").Power;
        var q=Send(g,"tirana");int id=q.Id;
        check(g.C("ITA").Power<before && g.C("ALB").Overlord=="" && !g.C("ITA").Hostile("ALB") &&
            g.Examine(q).Decision.First.Contains("保护") && new Desk(g).Run("agenda").Message.Contains("亚得里亚"),
            "An ultimatum charges the sender and leaves the Albanian cabinet uncommitted");
        var accepted=Simulation.Deserialize(g.Serialize());
        Require(accepted.Decide(id,"a"));
        check(accepted.C("ALB").Overlord=="ITA" && accepted.C("ALB").Active && !accepted.C("ALB").Hostile("GRE") &&
            accepted.LaunchRight(accepted.C("ITA"),accepted.C("ALB"),accepted.C("GRE")) &&
            !accepted.LaunchRight(accepted.C("ITA"),accepted.C("ALB"),accepted.C("YUG")),
            "A cabinet can accept a protectorate without an annexation or a general war");
        Require(g.Decide(id,"b"));
        check(g.C("ALB").Overlord=="" && !g.C("ITA").Hostile("ALB") && !g.Decide(id,"a").Ok,
            "Refusal alone cannot land an army, trigger a war or be voted on twice");
        Answer(g,"adriatic");
        check(g.C("ITA").Hostile("ALB") && Origins["ALB"].All(i=>g.Controller(i).Tag=="ALB"),
            "A second Italian vote opens a war with zero free territory");
        g=accepted;
        Answer(g,"steel");
        check(g.Allies(g.C("ITA"),g.C("GER")) && !g.C("ITA").Hostile("FRA"),
            "A signature does not drag Italy into Germany's existing war");
        q=Send(g,"bessarabia");id=q.Id;
        var rival=Simulation.Deserialize(g.Serialize());
        int lost=rival.Conference("bessarabia").Parcels.First();
        Require(rival.Reassign(rival.C("HUN"),[lost],false));
        check(!rival.Decide(id,"a").Ok && rival.S.Choices.Any(x=>x.Id==id) && rival.R(lost).Control=="HUN",
            "A changed occupation invalidates assent without overwriting a third party");
        rival.Advance(1);
        check(rival.S.Choices.All(x=>x.Id!=id) && rival.Conference("bessarabia").Note?.State==NoteStatus.Lapsed,
            "The abandoned proposal is archived on review");
        bool untouched=g.R(977).Owner=="ROM";
        Require(g.Decide(id,"a"));
        check(untouched && g.R(977).Owner=="SOV" && g.R(979).Owner=="SOV" && g.R(980).Owner=="ROM" &&
            g.R(982).Owner=="ROM" && g.R(975).Owner=="ROM" && g.C("ROM").Active,
            "The eastern settlement distinguishes Bessarabia and Northern Bukovina from Romanian Moldavia and the oilfields");
        Answer(g,"transylvania");Answer(g,"dobruja");
        check(g.R(976).Owner=="HUN" && g.R(984).Owner=="HUN" && g.R(981).Owner=="ROM" &&
            g.R(978).Owner=="ROM" && Origins["ROM"].Count(i=>g.R(i).Owner=="BUL")>=3,
            "Separate votes transfer northern Transylvania and southern Dobruja, retaining Timisoara and Constanta");
        var rom=g.C("ROM");var ger=g.C("GER");
        Answer(g,"mission");
        check(g.Friendly(ger,975) && !g.Friendly(rom,ger.Capital) && !g.Allies(rom,ger) &&
            ger.Guarantees.Contains("ROM") && !g.LaunchRight(ger,rom,g.C("SOV")),
            "The oilfield mission grants directional movement, no alliance and no launch right into the USSR");
        var cancel=Simulation.Deserialize(g.Serialize());
        var station=cancel.S.Agreements.Single(r=>r.Kind=="base" && r.B=="ROM");
        cancel.Cancel(station);
        check(!cancel.Friendly(cancel.C("GER"),975) && !cancel.Conference("bucharest").Available,
            "Revoking a mission closes the corridor and removes its follow-up terms");
        Answer(g,"budapest");Answer(g,"bucharest");
        check(g.Allies(ger,rom) && g.Allies(ger,g.C("HUN")) && !rom.Hostile("FRA") && !g.C("HUN").Hostile("FRA"),
            "Romania and Hungary can join separately and retain war powers");
        CheckAdriatic(Simulation.Deserialize(g.Serialize()),check);
        Answer(g,"athens",false);
        var ita=g.C("ITA");var gre=g.C("GRE");
        Require(g.MoveNow(ita,ita.Armies[0],1006));
        Require(g.MoveNow(ita,ita.Armies[1],1007));
        Answer(g,"epirus");
        check(ita.Hostile("GRE") && !ger.Hostile("GRE") && !rom.Hostile("GRE"),
            "Rejected Italian terms plus a real assembly start the Greek campaign, leaving the other governments neutral");
        CheckExpedition(Simulation.Deserialize(g.Serialize()),check);
        Answer(g,"sofia");
        var bul=g.C("BUL");var yug=g.C("YUG");
        check(!bul.AtWar && g.LaunchRight(ger,bul,gre) && g.LaunchRight(ger,bul,yug) &&
            !g.LaunchRight(ger,bul,g.C("TUR")) && g.Route(ger,ger.Capital,985).Count>0,
            "A land corridor reaches Sofia with named targets and no Bulgarian declaration of war");
        Answer(g,"belgrade");
        check(g.Agreement("GER","YUG","pact") && !g.Allies(ger,yug) && !g.Friendly(ger,989) &&
            !g.MayFight(ger,yug) && !yug.AtWar,"Yugoslavia's reservation excludes both transit and joint command");
        var loyal=Simulation.Deserialize(g.Serialize());
        Answer(loyal,"regency",false);
        check(loyal.Agreement("GER","YUG","pact") && !loyal.Conference("danube").Available,
            "Retaining the cabinet prevents the anti-Yugoslav offensive");
        Answer(g,"regency");
        check(!g.Agreement("GER","YUG","pact") && !ger.Hostile("YUG") && yug.Government=="军政",
            "A coup suspends the political undertaking but cannot itself start the invasion");
        foreach(var u in ger.Armies.Take(3))Require(g.MoveNow(ger,u,985));
        var go=Send(g,"danube");
        var waiting=Simulation.Deserialize(g.Serialize());var stalled=waiting.C("GER");
        foreach(var u in stalled.Armies)u.Org=.1;
        waiting.Advance(1);
        check(waiting.S.Choices.Any(x=>x.Id==go.Id) && !waiting.Decide(go.Id,"a").Ok &&
            !stalled.Hostile("YUG"),"Falling below the required muster blocks an attack without silently erasing the player's pending vote");
        foreach(var u in stalled.Armies)u.Org=.97;
        Require(waiting.Decide(go.Id,"a"));
        check(stalled.Hostile("YUG"),"Reinforcement can restore the same cabinet option before its deadline");
        Require(g.Decide(go.Id,"a"));
        check(ger.Hostile("YUG") && !bul.Hostile("YUG") && !rom.Hostile("YUG"),
            "After staging, Germany can invade from allied territory without a general Balkan call-up");
        Require(g.Annex(ger,yug,"defeat"));
        Answer(g,"zagreb");
        check(g.C("CRO").Active && g.C("CRO").Overlord=="GER" && g.R(990).Owner=="YUG" &&
            g.R(990).Control=="CRO" && g.R(990).Resistance>=20 && g.R(989).Control=="GER" &&
            g.R(997).Control=="HUN" && g.R(993).Control=="BUL","The occupation creates a dependent administration, distinct sectors and local resistance");
        CheckForwardBase(Simulation.Deserialize(g.Serialize()),check);
        var saved=g.Serialize();var replay=Simulation.Deserialize(saved);
        check(replay.Serialize()==saved && replay.C("CRO").Jurisdiction.Length!=0 &&
            new Desk(replay).Run("talks history").Message.Contains("贝尔格莱德"),"The archive and new government round trip without changing any forces or decisions");
        var a1=Simulation.Deserialize(saved);var a2=Simulation.Deserialize(saved);
        a1.Advance(20);a2.Advance(20);
        check(a1.Serialize()==a2.Serialize() && a1.S.Notes.Count==g.S.Notes.Count,
            "AI-off replay of a partition is deterministic and schedules no further treaties");
    }
}
