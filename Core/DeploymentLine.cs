using System.Text.Json.Serialization;
using static IronFront.Core.Catalog;

namespace IronFront.Core;

// The division number is local to the corps in this engagement. The
// campaign keeps its strength and cohesion as means, including reserves.
public sealed class BattleDivision
{
    public bool OnLine;
    internal bool Assigned;
    public int ReadyOn,ReadyHour,Days,Hours,Entered=-1,LastOut=-1;
    [JsonIgnore] public int ReadyAt=>ReadyOn*24+ReadyHour;
    public double Org,Strength,Loss,LastLoss,LastShock;
    [JsonIgnore] public bool Broken=>Org<=.067 || Strength<.045;
    public bool CanJoin(int day,int hour=0)=>!Broken && ReadyAt<=day*24+hour;
    public string StateAt(int day,int hour=0)=>OnLine?"前线":Broken?"重整":ReadyAt>day*24+hour?"集结":"预备";
}

public sealed partial class Contingent
{
    public BattleDivision[] Line=[];
    public string Rotation="auto";
    public int Swap,Reliefs,LastRelief=-1,PerDivision;
    public int Fresh(int day,int hour=0)
    {
        int count=0;
        foreach(var part in Line)if(!part.OnLine && part.CanJoin(day,hour))count++;
        return count;
    }
    public int ReliefTarget(int day,int request=0,int hour=0)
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
                if(part.CanJoin(day,hour))ready=true;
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
    public int NextAssembly;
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
        if(code=="lead" && which==0)return AppointAssaultLead(side,unit);
        if(code is not ("priority" or "auto" or "reserve" or "swap") || code!="swap" && which!=0)
            return Result.No("梯队命令可用 auto、priority、reserve、lead、swap [师序号]");
        var e=Encounter(unit);
        var t=e?.Troops.Find(p=>p.Unit==unit && p.Tag==side.Tag && p.Left<0);
        if(t==null || !side.Armies.Any(a=>a.Id==unit && a.At==t.At))
            return Result.No("请选择正在交战的本国部队");
        if(code=="swap")
        {
            if(t.Swap>0)return Result.No("已有轮换命令，等待换防");
            int source=t.ReliefTarget(D+1,which,Hour);
            if(source<=0)return Result.No("需要选中前线师，且本军须有能及时接防的预备师");
            t.Swap=source;
            if(t.ReliefTarget(D,source,Hour)>0)e!.Reassemble=true;
            return Result.Yes($"{t.Name} · 第 {source} 师将在下次交火前由预备师接替");
        }
        t.Rotation=code;e!.Reassemble=true;
        return Result.Yes($"{t.Name} · {DutyName(code)}，下个小时按可用正面展开");
    }

    private static int AssemblyTime(Country side,Army unit)
    {
        bool signal=unit.Design?.Includes(DivisionDesign.Signals)==true;
        bool trained=Commander(side,unit)?.Trait=="reserve";
        return Math.Clamp(2+(unit.Supply<.43?1:0)-(side.Has("radio")?1:0)-
            (signal?1:0)-(trained?1:0),0,3);
    }

    // Hours required to bring a newly arrived column into the firing
    // line. A trained signals section can deploy on the same watch.
    private static int AssemblyHours(int delay,Army unit)
    {
        if(delay==0)return 0;
        int hours=delay switch {1=>10,2=>30,_=>48};
        return Math.Max(2,hours+(int)Math.Round(6*(1-unit.Supply)-3*unit.Prepared));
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
            int formed=TotalHours+AssemblyHours(delay,unit);
            for(int i=0;i<t.Line.Length;i++)
            {
                int start=opening || i==0 && screenNeeded?TotalHours:formed;
                t.Line[i]=new(){Org=unit.Org,Strength=unit.Strength,ReadyOn=start/24,ReadyHour=start%24,
                    Loss=t.Loss/t.Divisions};
            }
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
        int rotate=t.ReliefTarget(D,t.Swap,Hour);
        if(rotate>0)
        {
            var tired=t.Line[rotate-1];
            bool directed=t.Swap>0;
            double turn=delay switch {0=>.50,1=>.42,2=>.35,_=>.28};
            if(directed || tired.Org<turn && t.LastRelief<D)
            {
                BattleDivision? fresh=null;
                foreach(var part in t.Line)
                    if(!part.OnLine && part.CanJoin(D,Hour) && (fresh==null || part.Org>fresh.Org))fresh=part;
                if(fresh!=null && (directed || fresh.Org>tired.Org+.13))
                {
                    Rest(tired,delay);
                    fresh.OnLine=true;fresh.Entered=D;
                    t.Reliefs++;t.LastRelief=D;
                }
            }
        }
        if(rotate>0 || t.Swap>0 && (t.Swap>t.Line.Length || !t.Line[t.Swap-1].OnLine ||
            t.ReliefTarget(D+1,t.Swap,Hour)==0))t.Swap=0;
        foreach(var part in t.Line)if(part.OnLine && part.Broken)Rest(part,delay);
        t.Committed=0;
    }

    private void Rest(BattleDivision part,int delay)
    {
        part.OnLine=false;
        part.LastOut=D;
        part.ReadyOn=D+Math.Max(2,delay+1);part.ReadyHour=Hour;
    }

    private static int SectionPriority(Contingent t)=>t.Rotation switch {"priority"=>0,"reserve"=>2,_=>1};

    // Fill one position per corps on a round. Order and existing positions
    // are stable between days. Vacant width can be used by another formation
    // even when a wider division is waiting to join.
    private void DeployFront(Engagement e,List<FieldUnit> stack,bool attack)
    {
        bool opening=e.Id==0 || e.BeganAt==TotalHours;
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
                        if(part.Assigned || !part.CanJoin(D,Hour))continue;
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
                if(part.OnLine && !part.Assigned)Rest(part,AssemblyTime(stack[j].Side,stack[j].Army));
                if(!part.OnLine)
                {
                    if(!part.Broken && part.ReadyAt>TotalHours && (e.NextAssembly==0 || part.ReadyAt<e.NextAssembly))
                        e.NextAssembly=part.ReadyAt;
                    continue;
                }
                if(Hour==0)part.Days++;
                part.Assigned=false;
            }
        }
    }
    private readonly List<Contingent> _deployed=[];
}
