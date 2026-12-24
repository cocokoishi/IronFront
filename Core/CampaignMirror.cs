using System.Linq.Expressions;
using System.Reflection;
using static IronFront.Core.Catalog;

namespace IronFront.Core;

// Only the live campaign and the private simulation thread are mirrored.
// This is deliberately independent of the disk format. Never serialize a
// world into a multi-megabyte JSON string on every display refresh.
internal static class CampaignMirror
{
    // Build a typed field copier just once for each reachable state class.
    // Subsequent publications write directly into existing lists, arrays,
    // region cells and armies. Immutable value objects need no new storage.
    private static class Plan<T>
    {
        internal static readonly Func<T,T,T> Copy=Compile<T>();
    }
    private static T Copy<T>(T source,T previous)=>Plan<T>.Copy(source,previous);
    internal static GameState Publish(GameState source,GameState? previous=null)=>Copy(source,previous!);

    // Discover only state types. This can run during loading without
    // reading the live campaign or calling any engine APIs.
    internal static void Prepare()
    {
        var types=new HashSet<Type>();
        void Visit(Type type)
        {
            if(type.IsValueType || type==typeof(string) || !types.Add(type))return;
            var plan=typeof(Plan<>).MakeGenericType(type);
            System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(plan.TypeHandle);
            if(type.IsArray)Visit(type.GetElementType()!);
            else if(type.IsGenericType)Visit(type.GetGenericArguments()[^1]);
            else foreach(var field in type.GetFields(BindingFlags.Instance|BindingFlags.Public))Visit(field.FieldType);
        }
        Visit(typeof(GameState));
    }

    private static Func<T,T,T> Compile<T>()
    {
        Type type=typeof(T);
        if(type.IsValueType || type==typeof(string))return (value,_)=>value;
        if(type.IsArray)return Bind(nameof(Vector),[type.GetElementType()!]);
        if(type==typeof(List<Engagement>))return Bind(nameof(Engagements));
        if(type==typeof(List<Army>))return Bind(nameof(Armies));
        if(type==typeof(List<Notice>))return Bind(nameof(Messages));
        if(type.IsGenericType)
        {
            var definition=type.GetGenericTypeDefinition();
            if(definition==typeof(List<>))return Bind(nameof(Sequence),type.GetGenericArguments());
            if(definition==typeof(Dictionary<,>))return Bind(nameof(MapEntries),type.GetGenericArguments());
        }
        if(type==typeof(AbortedLanding))return Bind(nameof(Recall));
        if(type==typeof(PhotoReport))return Bind(nameof(Patrol));
        if(type==typeof(Waybill))return Bind(nameof(Bill));
        if(type.GetMethod("<Clone>$")!=null)
        {
            // Records in a ledger never change. Fail on future mutable
            // records so an explicit copy rule is required before sharing.
            foreach(var f in type.GetFields(BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance))
                if(!f.IsInitOnly || f.FieldType.IsArray || f.FieldType.IsGenericType)
                    throw new InvalidOperationException("Missing campaign copy rule for "+type.Name+"."+f.Name);
            return (value,_)=>value;
        }
        var source=Expression.Parameter(type,"source");
        var previous=Expression.Parameter(type,"previous");
        var nil=Expression.Constant(null,type);
        var steps=new List<Expression>();
        // A click callback can still refer to the formation that occupied
        // a removed slot last frame. Never recycle it under a different ID.
        if(type==typeof(Army) || type==typeof(Engagement) || type==typeof(War) || type==typeof(Notice))
            steps.Add(Expression.IfThen(Expression.AndAlso(Expression.NotEqual(previous,nil),
                Expression.NotEqual(Expression.Field(previous,"Id"),Expression.Field(source,"Id"))),
                Expression.Assign(previous,nil)));
        steps.Add(Expression.IfThen(Expression.Equal(previous,nil),Expression.Assign(previous,Expression.New(type))));
        foreach(var f in type.GetFields(BindingFlags.Public|BindingFlags.Instance))
        {
            var from=Expression.Field(source,f);
            var to=Expression.Field(previous,f);
            Expression value=f.FieldType.IsValueType || f.FieldType==typeof(string)?from:
                Expression.Call(typeof(CampaignMirror),nameof(Copy),[f.FieldType],from,to);
            steps.Add(Expression.Assign(to,value));
        }
        if(type==typeof(TroopConvoy))steps.Add(Expression.Call(previous,"ResetCourse",null));
        steps.Add(previous);
        var body=Expression.Condition(Expression.Equal(source,nil),nil,Expression.Block(steps));
        return Expression.Lambda<Func<T,T,T>>(body,source,previous).Compile();

        static Func<T,T,T> Bind(string name,Type[]? types=null)
        {
            var method=typeof(CampaignMirror).GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic)!;
            if(types!=null)method=method.MakeGenericMethod(types);
            return method.CreateDelegate<Func<T,T,T>>();
        }
    }

    private static AbortedLanding? Recall(AbortedLanding? x,AbortedLanding? old)=>x==null?null:
        old!=null && x.Destination==old.Destination && x.Turn==old.Turn && x.Course.AsSpan().SequenceEqual(old.Course)?
            old:x with {Course=[..x.Course]};
    private static PhotoReport? Patrol(PhotoReport? x,PhotoReport? old)=>x==null?null:
        old!=null && x.Day==old.Day && x.Wing==old.Wing && x.At==old.At && x.Home==old.Home &&
        x.Target==old.Target && x.Radius==old.Radius && x.Weather==old.Weather && x.Aircraft==old.Aircraft &&
        x.Quality==old.Quality && x.Lost==old.Lost && x.Positions.AsSpan().SequenceEqual(old.Positions)?
            old:x with {Positions=[..x.Positions]};
    private static Waybill? Bill(Waybill? x,Waybill? old)=>x==null?null:x with {
        Stations=Vector(x.Stations,old?.Stations)!,Waters=Vector(x.Waters,old?.Waters)!,
        RelayTrack=Vector(x.RelayTrack,old?.RelayTrack)!,RelayStops=Vector(x.RelayStops,old?.RelayStops)!};

    private static T[]? Vector<T>(T[]? src,T[]? dst)
    {
        if(src==null)return null;
        if(src.Length==0)return [];
        if(typeof(T).IsValueType || typeof(T)==typeof(string))
        {
            // A previous array can be a shared design or map constant.
            // Never write through such references.
            return dst!=null && src.AsSpan().SequenceEqual(dst)?dst:[..src];
        }
        if(dst==null || dst.Length!=src.Length)dst=new T[src.Length];
        var copy=Plan<T>.Copy;
        for(int i=0;i<src.Length;i++)dst[i]=copy(src[i],dst[i]);
        return dst;
    }

    private static List<Engagement> Engagements(List<Engagement> src,List<Engagement>? dst)=>
        ByNumber(src,dst,static x=>x.Id);
    private static List<Army> Armies(List<Army> src,List<Army>? dst)=>ByNumber(src,dst,static x=>x.Id);
    private static List<Notice> Messages(List<Notice> src,List<Notice>? dst)=>ByNumber(src,dst,static x=>x.Id);

    // A rolling archive drops the oldest eligible report, not necessarily
    // the first. Reuse the remaining reports by ID. Rebuilding every nested
    // division and fire log when a list shifts causes periodic frame stalls.
    // Still copy every field, including withdrawals amended after the battle.
    private static List<T> ByNumber<T>(List<T> src,List<T>? dst,Func<T,int> number) where T:class
    {
        dst??=new(src.Count);
        var copy=Plan<T>.Copy;
        int i=0;
        while(i<dst.Count && i<src.Count && number(src[i])==number(dst[i]))
        {
            dst[i]=copy(src[i],dst[i]);i++;
        }
        if(i==src.Count)
        {
            if(dst.Count>i)dst.RemoveRange(i,dst.Count-i);
            return dst;
        }
        Dictionary<int,T>? tail=null;
        if(i<dst.Count)
        {
            tail=new(dst.Count-i);
            for(int j=i;j<dst.Count;j++)tail[number(dst[j])]=dst[j];
            dst.RemoveRange(i,dst.Count-i);
        }
        for(;i<src.Count;i++)
        {
            var item=src[i];
            dst.Add(copy(item,tail?.GetValueOrDefault(number(item))!));
        }
        return dst;
    }

    private static List<T>? Sequence<T>(List<T>? src,List<T>? dst)
    {
        if(src==null)return null;
        dst??=new(src.Count);
        if(typeof(T).IsValueType || typeof(T)==typeof(string))
        {
            dst.Clear();dst.AddRange(src);
            return dst;
        }
        int n=src.Count;
        if(dst.Count>n)dst.RemoveRange(n,dst.Count-n);
        if(n==0)return dst;
        var copy=Plan<T>.Copy;
        int i=0;
        for(;i<dst.Count;i++)
        {
            // Monthly balance sheets are immutable after closing.
            if(typeof(T)==typeof(Month) && src[i] is Month a && dst[i] is Month b && a.Day==b.Day)continue;
            dst[i]=copy(src[i],dst[i]);
        }
        for(;i<n;i++)dst.Add(copy(src[i],default!));
        return dst;
    }

    private static Dictionary<K,V>? MapEntries<K,V>(Dictionary<K,V>? src,Dictionary<K,V>? dst) where K:notnull
    {
        if(src==null)return null;
        dst??=new(src.Count,src.Comparer);
        // Preserve insertion order, including after a government or convoy
        // disappears. The country objects also back the territorial index.
        bool reuse=typeof(V)==typeof(Country);
        if(!reuse || dst.Count!=src.Count)dst.Clear();
        if(src.Count==0)return dst;
        if(!reuse || dst.Count==0)
        {
            foreach(var pair in src)dst.Add(pair.Key,Copy(pair.Value,default!));
        }
        else
        {
            foreach(var pair in src)dst[pair.Key]=Copy(pair.Value,dst[pair.Key]);
        }
        return dst;
    }
}

public sealed partial class Simulation
{
    // Two campaigns started with the same public seed remain independent.
    private readonly object _lineage=new();
    private Simulation(Simulation source)
    {
        _lineage=source._lineage;
        S=CampaignMirror.Publish(source.S);
        Reindex();
    }

    /// <summary>Detach the mutable state, including the unfinished day's ledger.</summary>
    public Simulation Fork()=>new(this);

    /// <summary>Publish a completed batch from a fork while both worlds are idle.</summary>
    public void PublishFrom(Simulation source)
    {
        if(ReferenceEquals(this,source))return;
        if(!ReferenceEquals(_lineage,source._lineage) || S.Countries.Count!=source.S.Countries.Count)
            throw new InvalidOperationException("不能跨战局合并进度");
        CampaignMirror.Publish(source.S,S);
        for(int id=1;id<Map.Length;id++)
        {
            string owner=R(id).Control;
            var old=_holder[id];
            if(old.Tag==owner)continue;
            _areas[old.Tag].Remove(id);
            var next=_areas[owner];
            next.Insert(~next.BinarySearch(id),id);
            ChangeHolder(id,C(owner));
        }
        _networks.Clear();_allocations.Clear();_trunkLines.Clear();
        // Cancelled work can have crossed a future maintenance boundary.
        // No abandoned garrison stamp may count in a replay of that week.
        Array.Clear(_guarded);_mapChangedToday=false;
        _nextWithdrawalCheck=0;
        _berthDay=_estimateDay=-1;
        Array.Clear(_expedition);Array.Fill(_expeditionDay,-1);
        Array.Clear(_heartlands);_freight=null;
    }
}
