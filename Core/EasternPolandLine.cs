using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    // A coarse trace of the Narew, Western Bug and San on the scenario
    // grid. It is a negotiating proposal, never a list of free captures.
    private static readonly (double Latitude,double Longitude)[] ProposedLine=
        [(54.4,23.1),(53.6,22.25),(53,22.05),(52.1,23.48),(51,23.85),(50.4,24),
         (50,23.15),(49.78,22.69),(49.3,22.60),(48.9,22.8)];

    private static bool EasternBank(int at)
    {
        var p=Map[at];
        var north=ProposedLine[0];
        foreach(var south in ProposedLine.AsSpan(1))
        {
            if(p.Latitude>=south.Latitude)
            {
                double along=Limit((north.Latitude-p.Latitude)/(north.Latitude-south.Latitude));
                return p.Longitude>=north.Longitude+(south.Longitude-north.Longitude)*along;
            }
            north=south;
        }
        return p.Longitude>=north.Longitude;
    }

    private bool PolishOccupation(int at)=>Map[at].Tag=="POL" && R(at).Owner=="POL" &&
        R(at).Control is "GER" or "SOV";

    private bool MeetingFront()=>Border(C("GER"),C("SOV")).Any(e=>
        PolishOccupation(e.To) && PolishOccupation(e.From) &&
        Connected(e.From,C("GER").Capital) && Connected(e.To,C("SOV").Capital));

    private (int Receive,int Give,int HubsIn,int HubsOut,double ValueIn,double ValueOut) LineBalance(Country side)
    {
        int receive=0,give=0,hubsIn=0,hubsOut=0;
        double valueIn=0,valueOut=0;
        foreach(int at in Origins["POL"])
        {
            if(!PolishOccupation(at))continue;
            bool ours=Controller(at)==side;
            if(ours==((side.Tag=="SOV")==EasternBank(at)))continue;
            double value=Map[at].Value+.036;
            if(ours){give++;valueOut+=value;if(Map[at].IsHub)hubsOut++;}
            else {receive++;valueIn+=value;if(Map[at].IsHub)hubsIn++;}
        }
        return (receive,give,hubsIn,hubsOut,valueIn,valueOut);
    }

    private bool CalmFront(Country side,int at)=>!Pinned(at) &&
        !Map[at].Adjacent.Any(i=>side.Hostile(R(i).Control));

    private bool AvailableForHandover(Country side,Army unit)=>unit.Order=="auto" && unit.FieldPlan==0 &&
        unit.Host=="" && !unit.Withdrawing(D) && !InTransit(unit) && unit.RestUntil<=D &&
        !Posted(unit,D) && !InAction(unit.Id) && unit.Org>=.31 && unit.Strength>.32 && unit.Supply>=.38 &&
        Controller(unit.At)==side && !side.Hostile(unit.Theatre) && CalmFront(side,unit.At);

    // The controller can veto a transfer through an occupying garrison.
    // Checking the movement conflict here is adjudication, not a report
    // of another staff's unit count or planned routes to the receiving AI.
    private bool ClearForHandover(Country receiver,Country donor,int at)
    {
        if(!PolishOccupation(at) || Controller(at)!=donor ||
            EasternBank(at)!=(receiver.Tag=="SOV") || !CalmFront(receiver,at) || !CalmFront(donor,at))return false;
        foreach(var side in Active)
        {
            if(side==receiver)continue;
            if(side.Armies.Any(u=>u.At==at || u.To==at))return false;
        }
        return true;
    }

    private void Changeover(EasternNegotiations state,bool live)
    {
        var east=C("SOV");var west=C("GER");
        foreach(var side in new[]{east,west})
        {
            var donor=side==east?west:east;
            foreach(var u in side.Armies)
            {
                if(u.Duty!="demarcation" || u.To==0 || u.Afloat || u.Withdrawing(D))continue;
                int target=u.To;
                if(!live || u.Order!="auto" || u.FieldPlan!=0 || !Connected(u.At,side.Capital) ||
                    !Map[u.At].Adjacent.Contains(target) || InAction(u.Id) || !CalmFront(side,u.At) ||
                    !ClearForHandover(side,donor,target))
                {
                    ResetOrder(u);continue;
                }
                if(u.Arrive>D)continue;
                Transfer(target,side.Tag);
                Rebase(side,u,target);
                CancelPost(u);
                state.Handovers++;
                if(Map[target].IsHub || state.Handovers==1)
                    Report("changeguard",side.Tag,donor.Tag,target,amount:state.Handovers.ToString());
            }
        }
        if(!live || !S.GlobalAI || (D-state.Agreed)%3!=0)return;
        foreach(var side in new[]{east,west})
        {
            var donor=side==east?west:east;
            if(!AI(side) && side!=Player)continue;
            WithdrawFromLine(side);
            OccupyLine(side,donor);
        }
        if(!C("POL").Active && LineBalance(east) is {Give:0,Receive:0})
        {
            Report("frontierdone",west.Tag,east.Tag,Find("布列斯特"),amount:state.Handovers.ToString());
            CloseEastern(state,"双方已完成各自占领区的交接");
        }
    }

    private void WithdrawFromLine(Country side)
    {
        foreach(var u in side.Armies)
        {
            if(!PolishOccupation(u.At) || EasternBank(u.At)==(side.Tag=="SOV") ||
                !AvailableForHandover(side,u))continue;
            int exit=Lands(side.Tag).Where(i=>(Map[i].Tag==side.Tag || PolishOccupation(i) &&
                EasternBank(i)==(side.Tag=="SOV")) && CalmFront(side,i) && Connected(i,u.At))
                .MinByOrDefault(i=>Distance(i,u.At));
            if(exit==0)continue;
            var road=Route(side,u.At,exit,false,false);
            if(road.Count==0)continue;
            ResetOrder(u);
            u.Route=road;
        }
    }

    private void OccupyLine(Country receiver,Country donor)
    {
        int columns=Math.Clamp(receiver.Divisions/14,1,10);
        var pending=receiver.Armies.Where(u=>u.Duty=="demarcation" && u.To!=0)
            .Select(u=>u.To).ToHashSet();
        columns-=pending.Count;
        if(columns<=0)return;
        // A column cannot cross a disputed post into an isolated enclave.
        var openings=Border(receiver,donor).Where(e=>!pending.Contains(e.To) &&
            Connected(e.From,receiver.Capital) && CalmFront(receiver,e.From) &&
            ClearForHandover(receiver,donor,e.To)).ToList();
        if(openings.Count==0)return;
        var crews=receiver.Armies.Where(u=>AvailableForHandover(receiver,u) &&
            Connected(u.At,receiver.Capital) && u.At!=receiver.Capital &&
            (!PolishOccupation(u.At) || EasternBank(u.At)==(receiver.Tag=="SOV")))
            .OrderBy(u=>openings.Min(e=>Distance(e.From,u.At))).ThenBy(u=>u.Id).Take(columns);
        foreach(var u in crews)
        {
            if(openings.Count==0)return;
            var next=openings.MinBy(e=>Distance(u.At,e.From)-Map[e.To].Value*1.3);
            if(u.At!=next.From)
            {
                if(Distance(u.At,next.From)>380)continue;
                var route=Route(receiver,u.At,next.From,false,false);
                if(route.Count==0)continue;
                ResetOrder(u);
                u.Route=route;
            }
            else
            {
                ResetOrder(u);
                StartMarch(receiver,u,next.To);
                u.Duty="demarcation";
                u.RestUntil=u.Arrive;
            }
            openings.RemoveAll(e=>e.To==next.To);
        }
    }
}
