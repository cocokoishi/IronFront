using System.Text.Json.Serialization;
using static IronFront.Core.Catalog;

namespace IronFront.Core;

// The division number is local to the corps in this engagement. The
// campaign keeps its strength and cohesion as means, including reserves.
public sealed class BattleDivision
{
    public bool OnLine;
    internal bool Assigned;
    public int ReadyOn,Days,Entered=-1,LastOut=-1;
    public double Org,Strength,Loss,LastLoss,LastShock;
    [JsonIgnore] public bool Broken=>Org<=.067 || Strength<.045;
    public bool CanJoin(int day)=>!Broken && ReadyOn<=day;
    public string StateAt(int day)=>OnLine?"前线":Broken?"重整":ReadyOn>day?"集结":"预备";
}

public sealed partial class Contingent
{
    public BattleDivision[] Line=[];
    public string Rotation="auto";
    public int Swap,Reliefs,LastRelief=-1,PerDivision;
    public int Fresh(int day)
    {
        int count=0;
        foreach(var part in Line)if(!part.OnLine && part.CanJoin(day))count++;
        return count;
    }
    public int ReliefTarget(int day,int request=0)
    {
        if(Line.Length<2 || Committed==0 || Reserve==0 || request<0 || request>Line.Length)return 0;
        int choice=-1;
        double best=double.PositiveInfinity;
        bool ready=false;
        for(int n=0;n<Line.Length;n++)
        {
            var part=Line[n];
            if(!part.OnLine)
            {
                if(part.CanJoin(day))ready=true;
                continue;
            }
            if(request!=0 && request!=n+1)continue;
            double rank=part.Org+.18*part.Strength;
            if(rank<best){best=rank;choice=n;}
        }
        return ready?choice+1:0;
    }
}

public sealed partial class Engagement
{
    // Wings and the daily log describe the opening of the exchange. Reports
    // and orders after the tick need the actual survivors on that line.
    public (double Org,double Strength) LineState(bool attack)
    {
        int n=0;
        double org=0,total=0;
        foreach(var t in Troops)
        {
            if((t.Role=="defend")==attack || t.Left>=0 && t.Left<Last)continue;
            foreach(var p in t.Line)
            {
                if(!p.OnLine)continue;
                org+=p.Org;total+=p.Strength;n++;
            }
        }
        var wing=attack?Assault:Garrison;
        return n==0?(wing.Org,wing.Strength):(Limit(org/n),Limit(total/n));
    }
}

public sealed partial class Simulation
{
    public static string DutyName(string code)=>code switch
        {"priority"=>"优先展开","reserve"=>"后备梯队","swap"=>"轮换一师",_=>"正常轮换"};

    public Result DeployLine(Country side,int unit,string code,int which=0)
    {
        if(code is not ("priority" or "auto" or "reserve" or "swap") || code!="swap" && which!=0)
            return Result.No("梯队命令可用 auto、priority、reserve、swap [师序号]");
        var e=Encounter(unit);
        var t=e?.Troops.Find(p=>p.Unit==unit && p.Tag==side.Tag && p.Left<0);
        if(t==null || !side.Armies.Any(a=>a.Id==unit && a.At==t.At))
            return Result.No("请选择正在交战的本国部队");
        if(code=="swap")
        {
            if(t.Swap>0)return Result.No("已有轮换命令，等待换防");
            int source=t.ReliefTarget(D+1,which);
            if(source<=0)return Result.No("需要选中前线师，且本军须有能及时接防的预备师");
            t.Swap=source;
            if(t.ReliefTarget(D,source)>0)e!.Reassemble=true;
            return Result.Yes($"{t.Name} · 第 {source} 师将在下次交火前由预备师接替");
        }
        t.Rotation=code;
        return Result.Yes($"{t.Name} · {DutyName(code)}，下个作战日按可用正面展开");
    }

    private static int AssemblyTime(Country side,Army unit)
    {
        bool signal=unit.Design?.Includes(DivisionDesign.Signals)==true;
        bool trained=Commander(side,unit)?.Trait=="reserve";
        return Math.Clamp(2+(unit.Supply<.43?1:0)-(side.Has("radio")?1:0)-
            (signal?1:0)-(trained?1:0),0,3);
    }

    // Replace a proportion of the missing establishment, or remove a
    // proportion of those present. This reconciles outside events (rations,
    // replacements, rallying) without equalizing the cohorts on every tick.
    private static double Adjust(double part,double before,double after)
    {
        if(before==after)return part;
        if(before>after)return Limit(part*after/Math.Max(1e-12,before));
        return Limit(part+(1-part)*(after-before)/Math.Max(1e-12,1-before));
    }

    private void Muster(Contingent t,FieldUnit field,bool opening,bool screenNeeded)
    {
        var unit=field.Army;
        t.PerDivision=unit.Width;
        int delay=AssemblyTime(field.Side,unit);
        if(t.Line.Length!=unit.Divisions)
        {
            t.Divisions=unit.Divisions;
            t.Line=new BattleDivision[t.Divisions];
            for(int i=0;i<t.Line.Length;i++)
                t.Line[i]=new(){Org=unit.Org,Strength=unit.Strength,ReadyOn=opening || i==0 && screenNeeded?D:D+delay,
                    Loss=t.Loss/t.Divisions};
        }
        else
        {
            double total=0;
            foreach(var part in t.Line)
            {
                part.LastLoss=part.LastShock=0;
                part.Strength=Adjust(part.Strength,t.Strength,unit.Strength);
                part.Org=Adjust(part.Org,t.Org,unit.Org);
                if(Hour==0 && !part.OnLine && part.Days>0 && part.Strength>=.045 && unit.Supply>.43)
                    part.Org=Limit(part.Org+(.008+.009*field.Side.Training)*unit.Supply);
                total+=part.Org;
            }
            unit.Org=Limit(total/t.Divisions);
        }
        t.Org=unit.Org;t.Strength=unit.Strength;

        // A coordinated rotation relieves one tired division at a time.
        // Never remove it on the assumption that relief will arrive later.
        int rotate=t.ReliefTarget(D,t.Swap);
        if(rotate>0)
        {
            var tired=t.Line[rotate-1];
            bool directed=t.Swap>0;
            double turn=delay switch {0=>.50,1=>.42,2=>.35,_=>.28};
            if(directed || tired.Org<turn && t.LastRelief<D)
            {
                BattleDivision? fresh=null;
                foreach(var part in t.Line)
                    if(!part.OnLine && part.CanJoin(D) && (fresh==null || part.Org>fresh.Org))fresh=part;
                if(fresh!=null && (directed || fresh.Org>tired.Org+.13))
                {
                    Rest(tired,delay);
                    fresh.OnLine=true;fresh.Entered=D;
                    t.Reliefs++;t.LastRelief=D;
                }
            }
        }
        t.Swap=0;
        foreach(var part in t.Line)if(part.OnLine && part.Broken)Rest(part,delay);
        t.Committed=0;
    }

    private void Rest(BattleDivision part,int delay)
    {
        part.OnLine=false;
        part.LastOut=D;
        part.ReadyOn=D+Math.Max(2,delay+1);
    }

    private static int SectionPriority(Contingent t)=>t.Rotation switch {"priority"=>0,"reserve"=>2,_=>1};

    // Fill one position per corps on a round. Order and existing positions
    // are stable between days. Vacant width can be used by another formation
    // even when a wider division is waiting to join.
    private void DeployFront(Engagement e,List<FieldUnit> stack,bool attack)
    {
        bool opening=e.Begin==D;
        bool empty=(attack?e.Assault:e.Garrison).Divisions==0;
        _deployed.Clear();
        int low=2,high=0;
        foreach(var field in stack)
        {
            var t=Join(e,field);
            Muster(t,field,opening,empty);
            _deployed.Add(t);
            int tier=SectionPriority(t);
            low=Math.Min(low,tier);high=Math.Max(high,tier);
        }
        int room=e.Width;
        for(int tier=low;tier<=high && room>=8;tier++)
        {
            bool changed;
            do
            {
                changed=false;
                foreach(var t in _deployed)
                {
                    if(t.PerDivision>room || SectionPriority(t)!=tier || t.Committed>=t.Divisions)continue;
                    BattleDivision? best=null;
                    foreach(var part in t.Line)
                    {
                        if(part.Assigned || !part.CanJoin(D))continue;
                        if(part.OnLine){best=part;break;}
                        if(best==null || part.Org>best.Org)best=part;
                    }
                    if(best==null)continue;
                    if(!best.OnLine)best.Entered=D;
                    best.OnLine=best.Assigned=true;
                    t.Committed++;room-=t.PerDivision;changed=true;
                }
            } while(changed && room>=8);
        }
        for(int j=0;j<_deployed.Count;j++)
        {
            var t=_deployed[j];
            foreach(var part in t.Line)
            {
                if(!part.OnLine)continue;
                if(!part.Assigned){Rest(part,AssemblyTime(stack[j].Side,stack[j].Army));continue;}
                if(Hour==0)part.Days++;
                part.Assigned=false;
            }
        }
    }
    private readonly List<Contingent> _deployed=[];
}
