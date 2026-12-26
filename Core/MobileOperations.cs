using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // A headquarters reviews the whole line every four days. An armoured
    // command can exploit a gap between reviews at the theatre's dawn. Use
    // the staff's map and the columns present, never an opponent's orders.
    private void MorningReconnaissance()
    {
        if(!S.GlobalAI || S.Exercise!=null || D%Pulse==0)return;
        foreach(var war in S.Wars)
        {
            if(!war.Active || war.Type is "civil" or "limited")continue;
            var a=C(war.A);var b=C(war.B);
            if(LocalHour(war.Trigger>0?war.Trigger:b.Capital)!=6)continue;
            if(!Contact(a,b))continue;
            if(D-war.Start<10){AlarmFront(b,a);AlarmFront(a,b);}
            ExploitGap(war,a,b);
            ExploitGap(war,b,a);
        }
    }

    private void ExploitGap(War war,Country side,Country enemy)
    {
        if(!AI(side) || side==Player || side.Posture is "hold" or "cautious" ||
            side.Readiness<.66 || side.Supply<.54 || side.Fatigue>70 || FuelReadiness(side,12)<.67)return;
        var op=war.For(side.Tag);
        bool initial=war.A==side.Tag && war.Surprise>.08 && D-war.Start<115;
        if(!op.Advancing && !initial && D-war.LastAdvance>7)return;
        int mobile=0;
        foreach(var u in side.Armies)
            if(u.Theatre==enemy.Tag && u.Order=="auto" && Mobile(u) && !u.Afloat && u.Retreat==null)
                mobile+=u.Divisions;
        if(mobile<6)return;
        int orders=Math.Clamp(mobile/8,1,4);
        int goal=side.Priority>0 && _holder[side.Priority]==enemy?side.Priority:op.Active?op.Goal:enemy.Capital;
        // A long border is not a continuous line of occupied trenches.
        // Only near fields can be cleared by reconnaissance. Unknown ground,
        // including the reverse slope beyond visual range, counts as a risk.
        var survey=new FlankSurvey(this,side,enemy);
        var openings=new List<GapOrder>();
        var screens=new List<ScreenRequest>();
        var waiting=new List<Army>();
        foreach(var u in side.Armies)
        {
            if(!Mobile(u) || u.Stance=="cautious" || u.Order!="auto" || u.Theatre!=enemy.Tag ||
                u.Host!="" || u.FieldPlan!=0 || u.BeachLift>0 || u.ExecuteAt>0 || u.Executing ||
                Posted(u,D) || InTransit(u) || u.RestUntil>D ||
                u.Regrouping(D) || !FreshColumn(u) || u.Supply<.63 || u.Org<.58 ||
                u.FireDays<1.4 || u.Stocks<1.4 || u.Mobility<.55 || u.LastCombat>=D ||
                _holder[u.At]!=side || InAction(u.Id) || Pinned(u.At))continue;
            if(!initial && !op.Advancing && D-Math.Max(u.LastMoved,R(u.At).LastChange)>7)continue;
            if(!Map[u.At].Adjacent.Any(i=>_holder[i]==enemy) || !CanSupply(side,u.At) || SupplyAt(side,u.At)<.4)continue;
            bool covered=CoversRoad(side,u.At,u);
            int threats=Map[u.At].Adjacent.Count(i=>survey.Strength(i)!=0);
            int rear=ExposedRoad(side,u.At);
            bool exposed=rear!=0 && !CoversRoad(side,rear);
            int choices=openings.Count;
            double here=Distance(u.At,goal);
            foreach(int at in Map[u.At].Adjacent)
            {
                if(!survey.Open(u.At,at))continue;
                double gain=here-Distance(at,goal);
                int roads=0,flanks=0,opposition=0;
                foreach(int next in Map[at].Adjacent)
                {
                    if(_holder[next]==side && !Pinned(next) && CanSupply(side,next))roads++;
                    else if(survey.Strength(next) is int n && n!=0){flanks++;opposition+=Math.Max(1,n);}
                }
                if(roads==0 || roads==1 && (flanks>=3 || opposition>2*u.Divisions))continue;
                bool guard=!covered && (threats!=0 || roads==1 && flanks>0);
                int cut=survey.Sealed(at);
                double turn=survey.Beyond(u,at,goal);
                bool independent=gain>=5 || at==goal || cut>0 ||
                    gain>=-30 && turn>=2 && roads>=2 && (covered || threats==0);
                double score=.14*gain+Map[at].Value*1.35+R(at).Rail+roads*1.8-flanks*1.2-
                    LegHours(side,u,u.At,at)*.055+(covered?4:0)+FieldWeight(side,u)+turn+Math.Min(24,cut*5);
                if(op.Path.FirstOrDefault()==at)score+=8;
                if(exposed || !covered && (threats>1 || ValuablePost(u.At)) ||
                    guard && (u.Divisions<3 || side.Armies.Count*1.7>=side.Divisions))
                {
                    if(independent && score>0)screens.Add(new(u,exposed?rear:u.At,score));
                    continue;
                }
                openings.Add(new(u,at,score,guard,independent && score>0));
            }
            if(covered && !exposed && choices==openings.Count && threats>0)waiting.Add(u);
        }
        bool Clear(GapOrder order)=>!Pinned(order.To) && !InAction(order.Lead.Id) && !Pinned(order.Lead.At) &&
            !S.Battles.Any(b=>b.From==order.Lead.At && b.Attacker==side.Tag);
        void Launch(GapOrder order)
        {
            var point=order.Lead;
            int to=order.To;
            bool guard=order.LeaveGuard;
            if(guard)
            {
                // One of the existing divisions stays on the road. It keeps
                // its share of personnel, stores, guns and ammunition.
                var rear=Detach(side,point,1);
                PostUnit(side,rear,enemy.Tag,point.At,"screen",Pulse);
                CargoChanged(side);
            }
            var contact=Begin(war,side,enemy,point.At,to,point,false);
            contact.Type="机动穿插";
            // Unoccupied fields do not need automatic supporting fire.
            // The neighbours retain their own axes and guard assignments.
            contact.AssignedSupport=[];
            orders--;
        }
        if(Pincer(survey,openings) is {} pair && Clear(pair.First) && Clear(pair.Second))
        {
            Launch(pair.First);Launch(pair.Second);
        }
        foreach(var order in openings.Where(o=>o.Independent).OrderByDescending(o=>o.Score))
        {
            if(orders<=0)break;
            if(Clear(order))Launch(order);
        }
        foreach(var request in screens.OrderByDescending(r=>r.Value))
            if(BringUpInfantry(side,enemy,op,request))break;
        foreach(var point in waiting.OrderByDescending(u=>FieldWeight(side,u)))
            if(ChangeAxis(side,enemy,op,goal,survey,point))break;
    }
}
