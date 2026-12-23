using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    private int LandingPhoto(Country side,string tag)
    {
        if(!S.InvasionAI || Conflict(side.Tag,tag)?.Crossing(side.Tag) is not {To:>0,Required:>0} op ||
            op.Preparation<op.Required*.12 || Controller(op.To).Tag!=tag || InSight(side,C(tag),op.To))return 0;
        var previous=LastSighting(side,op.To);
        return previous!=null && previous.Day>=R(op.To).LastChange && D-previous.Day<8?0:op.To;
    }

    private int ReconObjective(Country side,int home)
    {
        int radius=Reach(side,"recon");
        int chosen=0;
        double best=double.NegativeInfinity;
        foreach(var tag in side.Rivals)
        {
            var enemy=C(tag);
            var plan=Conflict(side.Tag,tag)?.For(side.Tag);
            if(plan is {Goal:>0} && _holder[plan.Goal]==enemy && Distance(home,plan.Goal)<radius)
                return plan.Goal;
            int beach=LandingPhoto(side,tag);
            if(beach>0 && Distance(home,beach)<radius && best<16){best=16;chosen=beach;}
            foreach(var edge in Border(side,enemy))
            {
                int tile=edge.To;
                double km=Distance(home,tile);
                if(km>=radius)continue;
                double score=Map[tile].Value*2+R(tile).Rail-km*.007+
                    (Pinned(tile)?14:0)+(tile==side.Priority?25:0);
                if(score>best){best=score;chosen=tile;}
            }
        }
        return chosen;
    }

    // One small group from the real air order of battle, with a real airfield.
    // Never requisition a player-selected squadron or invent airframes.
    private void PrepareRecon(Country side)
    {
        if(!AI(side) || !Ready("recce/"+side.Tag,28) || ReadyPlanes(side)<450 ||
            side.AirMission=="reserve" || side.VictoryLoss>.6)return;
        S.Timers["recce/"+side.Tag]=D;
        var staff=side.Wings.Find(w=>w.StaffRecon);
        if(staff!=null && ReconObjective(side,staff.Home)>0)return;
        if(side.Wings.Any(w=>w.Mission=="recon" && !w.StaffRecon))return;
        int nearest=0,number=staff?.Size??Math.Clamp((int)ReadyPlanes(side)/40,16,54);
        double best=Reach(side,"recon");
        foreach(string other in side.Rivals)
        {
            var enemy=C(other);
            var front=Border(side,enemy);
            int beach=LandingPhoto(side,other);
            if(!front.Any() && beach==0)continue;
            foreach(int id in Lands(side.Tag))
            {
                if(R(id).Airfield<1 || AvailableRoom(side,id)<number || Pinned(id))continue;
                double km=beach==0?double.PositiveInfinity:Distance(id,beach);
                foreach(var edge in front)km=Math.Min(km,Distance(id,edge.To));
                if(km>=best)continue;
                best=km;nearest=id;
            }
        }
        if(nearest==0)return;
        if(staff!=null)
        {
            if(RebaseWing(side,staff.Id,nearest).Ok)staff.StaffRecon=true;
        }
        else if(DeployWing(side,nearest,number,"recon").Ok)side.Wings[^1].StaffRecon=true;
    }

    private void SurveyFlights()
    {
        foreach(var c in Active)
        {
            if(!c.AtWar || ReadyPlanes(c)<10 || FuelReadiness(c,3)<.12)continue;
            PrepareRecon(c);
            foreach(var wing in c.Wings)
            {
                if(wing.Ready>D || wing.Mission!="recon")continue;
                var group=SortiePlan(c).Groups.Find(g=>g.Wing==wing.Id);
                Reconnoitre(c,wing,group);
            }
        }
    }

    private void Reconnoitre(Country c,AirWing wing,FlightGroup group)
    {
        if(group.Planes<1 || group.Ready>D || group.Home<=0)return;
        int tile=wing.Target>0?wing.Target:ReconObjective(c,wing.Home);
        if(tile<=0 || !c.Hostile(R(tile).Control))return;
        var enemy=Controller(tile);
        double flying=group.Planes*ReachFactor(group,tile)*FuelReadiness(c,4);
        if(flying<1)return;
        double opposition=AirCover(enemy,tile).Power;
        double interception=opposition/(opposition+50+flying*1.4);
        string conditions=Weather(tile);
        double cloud=conditions switch {"泥泞"=>.62,"季风"=>.45,"阴雨"=>.68,"严寒"=>.80,_=>1};
        double loss=Math.Min(flying,flying*(.003+.037*interception+.002*R(tile).Flak)*Range(.62,1.34));
        double effective=flying-loss;
        double quality=Limit((.39+Math.Sqrt(effective)*.075)*cloud*
            (1-interception*.53)*(c.Has("radar")?1.12:1),.08,.98);
        int radius=35+(int)(127*quality);
        AirLoss(c,loss,false);
        LogFlightHours(c,effective,group.Home,tile);
        wing.Sorties+=flying;wing.Losses+=loss;

        // A picture is an imperfect, dated observation of a patch of ground.
        // Unobserved locations remain unknown. A later march never updates
        // the reported position behind the player's back.
        var fields=new HashSet<int>{tile};
        var pending=new Queue<int>();pending.Enqueue(tile);
        while(pending.TryDequeue(out int here) && fields.Count<96)
        {
            foreach(int j in Map[here].Adjacent)
            {
                if(fields.Contains(j) || Distance(tile,j)>radius || Distance(group.Home,j)>group.Range ||
                    Controller(j)!=enemy)continue;
                fields.Add(j);
                pending.Enqueue(j);
            }
        }
        var units=enemy.Armies.Where(u=>!u.Afloat && u.Retreat==null && fields.Contains(u.At)).ToLookup(u=>u.At);
        var positions=new List<PatrolSighting>();
        foreach(int at in fields.Order())
        {
            if(at!=tile && (Select(c.Tag,at+D*19,100)>=quality*100 ||
                !units.Contains(at) && R(at).Fort==0 && !Map[at].IsHub))continue;
            int total=0,mobile=0;
            foreach(var u in units[at])
            {
                total+=u.Divisions;
                if(u.Type is "armor" or "motor")mobile+=u.Divisions;
            }
            positions.Add(new(at,D,total,mobile,R(at).Rail,R(at).Fort));
        }
        c.Reports.Add(new(D,wing.Id,wing.Home,tile,enemy.Tag,radius,conditions,flying,loss,quality,positions.ToArray()));
        S.Strikes.Add(new Strike{At=tile,Day=D,Side=c.Tag,Target=enemy.Tag,Kind="recon",From=wing.Home,Wing=wing.Id,
            Attack=flying,Defense=opposition,Lost=loss});
        if(c.Tag==S.Player && Mark("recce_note/"+c.Tag,12))
            Report("photo",c.Tag,enemy.Tag,tile,
                $"第 {wing.Id} 联队从{At(wing.Home)}起飞，在半径 {radius} 千米内识别出 {positions.Sum(p=>p.Divisions)} 个师。当地天气为{conditions}。");
    }

    // Known strongpoints make a direct approach less inviting. A recent
    // sighting only influences the corresponding road and decays with age.
    private double ReportedDefense(Country viewer,int at)
    {
        if(LastSighting(viewer,at) is not {} info || R(at).LastChange>info.Day)return 0;
        return Limit(1-(D-info.Day)/14.0)*Math.Min(12,info.Divisions*1.4+info.Mobile*.63);
    }
}
