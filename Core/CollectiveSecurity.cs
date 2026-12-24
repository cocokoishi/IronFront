using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    private bool RegionalStake(Country actor,Country target)
    {
        if(Contact(actor,target) || Distance(actor.Capital,target.Capital)<2300)return true;
        foreach(var protectedState in S.Countries.Values)
        {
            if(!protectedState.Active || protectedState==target)continue;
            if(protectedState.Overlord!=actor.Tag && !actor.Guarantees.Contains(protectedState.Tag))continue;
            if(Distance(protectedState.Capital,target.Capital)<3000)return true;
        }
        return false;
    }

    // Only public territorial claims, annexations, diplomatic ties and
    // ongoing wars can prompt guarantees. Do not read another cabinet's Aim.
    private void ExtendGuarantee(Country power,Country[] challengers)
    {
        if(!power.Def.GreatPower || RulingParty(power)!=0 || power.Power<48 || power.Stability<35 ||
            power.Support<27 || power.VictoryLoss>.05 || power.Fatigue>34 ||
            !Ready("guarantee/"+power.Tag,112))return;
        double best=0;Country? beneficiary=null,threat=null;
        foreach(var rival in challengers)
        {
            if(rival==power || !MayFight(power,rival) || power.Opinion(rival.Tag)>20 ||
                !Goals.TryGetValue(rival.Tag,out var ambitions))continue;
            foreach(var aim in ambitions)
            {
                if(aim.Kind is "union" or "coerce" or "security" or "protector" or "revenge")continue;
                var state=C(aim.Target);
                if(state==power || !MayFight(rival,state) || state.Def.GreatPower || state.AtWar ||
                    Allies(power,state) || power.Hostile(state.Tag) || power.Guarantees.Contains(state.Tag) ||
                    !RegionalStake(power,state))continue;
                bool border=Contact(rival,state);
                if(!border && (aim.Kind!="oil" || !OilPressure(rival) || power.Ships<12 || power.Convoys<12))continue;
                if(aim.Kind=="bypass" && !FlankingRoute(rival,state))continue;
                if(aim.Kind=="strait" && !rival.AtWar)continue;
                double value=aim.Priority*.3+Math.Min(14,rival.Captures*4)-
                    Distance(state.Capital,power.Capital)/1800+power.Opinion(state.Tag)*.08;
                if(value>best){beneficiary=state;threat=rival;best=value;}
            }
        }
        if(beneficiary==null || threat==null || !Guarantee(power,beneficiary).Ok)return;
        S.Timers["guarantee/"+power.Tag]=D;
        // An AI guarantee negotiated against a named expansionist power
        // creates a commitment to that dispute. Other conflicts still
        // prompt consultation, as do broader, directly issued guarantees.
        string basis="guarantee/"+beneficiary.Tag+"/";
        power.Decisions.RemoveAll(key=>key.StartsWith(basis,StringComparison.Ordinal));
        power.Decisions.Add(basis+threat.Tag);
        Report("mandate",power.Tag,beneficiary.Tag,beneficiary.Capital,amount:threat.Name);
    }

    private static bool CoveredThreat(Country guarantor,Country aggressor,Country beneficiary)
    {
        if(!guarantor.Guarantees.Contains(beneficiary.Tag))return true;
        string basis="guarantee/"+beneficiary.Tag+"/";
        string? clause=guarantor.Decisions.Find(key=>key.StartsWith(basis,StringComparison.Ordinal));
        return clause==null || clause==basis+aggressor.Tag;
    }

    private bool HonourGuarantee(Country ally,Country invader,Country defender)
    {
        if(!RegionalWarConsent(ally,invader))return false;
        if(Allies(ally,defender) || CoveredThreat(ally,invader,defender))return true;
        // Consultation on a different attack. A shared frontier or a
        // threatened homeland can make intervention worth another front.
        if(!Contact(ally,invader) || ally.Supply<.55 || ally.VictoryLoss>.12 ||
            ally.Fatigue>38 || ally.Support<38)return false;
        var reserve=StrategicReserve(ally);
        return reserve.free>=Math.Max(4,StaffEstimate(ally,invader).Divisions.Low*.37);

    }

    private void SeekCoalition(Country member,Country[] powers)
    {
        if(member.Bloc!="" || member.Power<24 || member.Stability<31 || member.VictoryLoss>.14 ||
            !Ready("align/"+member.Tag,70))return;
        Country? candidate=null;
        double best=0;
        var aims=Goals.GetValueOrDefault(member.Tag,[]);
        foreach(var leader in powers)
        {
            if(leader==member || !AI(leader) || leader.Bloc is "" or CommonFront || leader.Hostile(member.Tag) ||
                leader.VictoryLoss>.18 || member.Opinion(leader.Tag)<-17 || leader.Opinion(member.Tag)<-17 ||
                aims.Any(i=>i.Target==leader.Tag) || Goals.GetValueOrDefault(leader.Tag,[]).Any(i=>i.Target==member.Tag))continue;
            int enemies=leader.Rivals.Count(member.Hostile);
            bool mutual=aims.Any(i=>i.Kind=="revenge" && leader.Hostile(i.Target) && Contact(member,C(i.Target)));
            bool ideology=RulingParty(member)==RulingParty(leader);
            bool expansion=ideology && RulingParty(member)==2 && member.AtWar &&
                (leader.Captures>=2 && RegionalStake(member,leader) || leader.AtWar && S.Tension>=55);
            if(enemies==0 && !mutual && !expansion)continue;
            if(!ideology && !mutual && member.Opinion(leader.Tag)<16)continue;
            double value=enemies*8+(mutual?6:0)+(ideology?5:0)+leader.Opinion(member.Tag)*.12;
            if(value>best){best=value;candidate=leader;}
        }
        if(candidate==null)return;
        if(ReviewRegionalAlliance(member,candidate))return;
        // A friendly government must first be won over and both types of
        // diplomacy pay the normal political price.
        var attempt=candidate.Opinion(member.Tag)<45?Improve(member,candidate):Ally(member,candidate);
        if(attempt.Ok)S.Timers["align/"+member.Tag]=D;
    }

    private void AssistDefence(Country donor,War conflict)
    {
        var aggressor=C(conflict.A);var recipient=C(conflict.B);
        if(donor==aggressor || donor==recipient || donor.Hostile(recipient.Tag) || Allies(donor,aggressor) ||
            donor.VictoryLoss>.08 || donor.Stability<30 || donor.Fatigue>40)return;
        bool shared=donor.Hostile(aggressor.Tag) || Allies(donor,recipient);
        bool interest=shared || donor.Guarantees.Contains(recipient.Tag) || RegionalStake(donor,recipient);
        if(!interest || !shared && RulingParty(donor)!=0)return;
        int days=D-conflict.Start;
        if(!shared && recipient.Def.GreatPower && !OilPressure(aggressor) && MayFight(donor,aggressor) &&
            aggressor.Def.GreatPower && RulingParty(aggressor)!=RulingParty(donor))
        {
            double pressure=days*.047+recipient.VictoryLoss*52+Math.Max(0,S.Tension-30)*.28;
            bool reviewing=donor.Tag=="USA" && aggressor.Tag=="JAP" &&
                (HarbourCompromise() || OnTable("modus") || JapaneseGarrison(SouthernDistricts) && !PacificWar());
            if(!reviewing && pressure>80 && donor.Support>=23 && Extraction(donor,"oil")>=30)
                Embargo(donor,aggressor);
        }
        if(days<(shared?42:280) || !shared && donor.Support<25 || donor.Supply<.65)return;
        if(!S.Agreements.Any(r=>r.Kind=="aid" && r.A==donor.Tag && r.B==recipient.Tag && r.Goods=="guns"))
        {
            double surplus=donor.Guns-Math.Max(15000,donor.Divisions*200);
            if(surplus>2500)Lend(donor,recipient,"guns",Math.Min(shared?60:24,Math.Floor(surplus/240)));
        }
        if(shared && donor.Trucks>donor.Divisions*24+1800 &&
            !S.Agreements.Any(r=>r.Kind=="aid" && r.A==donor.Tag && r.B==recipient.Tag && r.Goods=="trucks"))
            Lend(donor,recipient,"trucks",4);
    }

    private void ConsiderJointDefence(Country side,Country[] partners)
    {
        if(side.Bloc=="" || side.VictoryLoss>.06 || side.Fatigue>29 || side.Stability<29 ||
            side.Supply<.56 || side.AtWar && side.Support<53 || !Ready("jointwar/"+side.Tag,84))return;
        foreach(var ally in partners)
        {
            if(ally==side || !Allies(ally,side) || !ally.AtWar || ally.VictoryLoss>.35)continue;
            foreach(string tag in ally.Rivals)
            {
                var foe=C(tag);
                if(!MayFight(side,foe) || !RegionalWarConsent(side,foe))continue;
                var war=Conflict(ally.Tag,tag)!;
                bool defending=war.B==ally.Tag && war.Type is "land" or "sea" or "limited";
                bool assisting=war.Type=="response" && war.A==ally.Tag &&
                    Fighting.Any(w=>w.A==tag && w.Type is "land" or "sea");
                if(!defending && !assisting)continue;
                bool border=Contact(side,foe);
                // An expeditionary response needs a transport conference
                // and local consent. A threatened frontier can act sooner.
                double distance=Distance(side.Capital,ally.Capital);
                double wait=border?7:14+distance/230+(100-side.Support)*.45+side.Autonomy*.12;
                if(D-war.Start<wait)continue;
                if(!border && (side.Convoys-MilitaryConvoys(side)<8 || side.SeaAccess<.4 ||
                    !RegionalStake(side,ally) && side.Overlord!=ally.Tag && side.Support<39))continue;
                if(!border && side.AtWar && side.Rivals.Any(t=>Contact(side,C(t))))continue;
                var available=StrategicReserve(side);
                if(available.free<Math.Max(2,side.Divisions*.16))continue;
                if(border && available.free<StaffEstimate(side,foe).Divisions.Low*.2 &&
                    !Contact(ally,foe))continue;
                OpenWar(side,foe,$"支援{ally.Name}的共同防御",false);
                S.Timers["jointwar/"+side.Tag]=D;
                return;
            }
        }
    }

    private void Balance()
    {
        // Regional commands retain their own council and choose whether to
        // join. Revisit it only while a genuine external attack is in progress.
        var national=C("CHI");
        if(national.Active)
            foreach(string tag in national.Rivals.ToArray())
                if(!RegionalCommands.Contains(tag) && Conflict(national.Tag,tag) is {Type:"land" or "sea",A:var attacker} &&
                    attacker==tag)DefenseCouncil(national,C(tag));
        if((D+1)%28!=0)return;
        var states=Active.ToArray();
        var powers=states.Where(c=>c.Def.GreatPower).ToArray();
        var wars=Fighting.Where(w=>w.Type is "land" or "sea" or "limited").ToArray();
        var challengers=powers.Where(c=>c.Captures>=2 || wars.Any(w=>w.A==c.Tag && D-w.Start>=180)).ToArray();
        foreach(var source in powers)
        {
            if(!AI(source) || source.Overlord!="")continue;
            foreach(var war in wars)AssistDefence(source,war);
            ExtendGuarantee(source,challengers);
        }
        foreach(var c in states)
        {
            if(!AI(c) || c.Bloc==CommonFront)continue;
            ConsiderEmbargo(c,states,wars);
            if(c.Overlord=="")SeekCoalition(c,powers);
            ConsiderJointDefence(c,powers);
        }
    }
}
