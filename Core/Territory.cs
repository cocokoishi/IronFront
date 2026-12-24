using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // Derived indexes are reconstructed from the saved controllers. Wall-clock
    // time and traversal order never enter the decisions or the random stream.
    private readonly Country[] _holder=new Country[Map.Length];
    // Count controller × original jurisdiction once per handover. This is
    // independent of later transfers of sovereignty or occupation status.
    private readonly int[,] _occupied=new int[Nations.Count,Nations.Count];
    private readonly int[] _originIndex=new int[Map.Length];
    private readonly int[] _component=new int[Map.Length];
    private readonly int[] _flood=new int[Map.Length];
    private readonly bool[] _joined=new bool[Nations.Count];
    private readonly Dictionary<(int,int),SortedSet<Edge>> _seams=[];
    private readonly Dictionary<string,List<int>> _harbors=[];
    private static readonly IComparer<Edge> ByAtlas=Comparer<Edge>.Create((a,b)=>
        a.From==b.From?a.To.CompareTo(b.To):a.From.CompareTo(b.From));
    private static readonly Edge[] EmptyLine=[];
    private int _controlChanges;
    public int ControlChanges=>_controlChanges;

    private IEnumerable<Edge> Border(Country from,Country to)
    {
        if(_seams.TryGetValue((from.Index,to.Index),out var adjacent))return adjacent;
        return EmptyLine;
    }
    private bool Contact(Country a,Country b)=>_seams.ContainsKey((a.Index,b.Index));
    private int HomeFronts(Country c)
    {
        int count=0;
        foreach(var tag in c.Rivals)
        {
            foreach(var edge in Border(c,C(tag)))
            {
                if(Distance(edge.From,c.OriginalCapital)>=2250)continue;
                count++;break;
            }
        }
        return count;
    }

    private void Seam(int a,int b,bool attach)
    {
        var first=_holder[a];var second=_holder[b];
        if(first==second)return;
        var key=(first.Index,second.Index);
        if(attach)
        {
            if(!_seams.TryGetValue(key,out var group))_seams[key]=group=new(ByAtlas);
            group.Add(new(a,b));
        }
        else if(_seams.TryGetValue(key,out var group))
        {
            group.Remove(new(a,b));
            if(group.Count==0)_seams.Remove(key);
        }
    }
    private void ResetTerritory()
    {
        _seams.Clear();Array.Clear(_joined);_harbors.Clear();
        Array.Clear(_occupied);Array.Clear(_heartlands);
        int n=0;
        foreach(var c in S.Countries.Values){c.Index=n++;_harbors[c.Tag]=[];}
        for(int i=1;i<Map.Length;i++)
        {
            _holder[i]=C(R(i).Control);
            _originIndex[i]=C(Map[i].Tag).Index;
            _occupied[_holder[i].Index,_originIndex[i]]++;
            if(Map[i].Port)_harbors[R(i).Control].Add(i);
        }
        for(int i=1;i<Map.Length;i++)
            foreach(int next in Map[i].Adjacent)Seam(i,next,true);
        _controlChanges++;
    }

    private void ChangeHolder(int id,Country side)
    {
        var old=_holder[id];
        if(old==side)return;
        foreach(int n in Map[id].Adjacent){Seam(id,n,false);Seam(n,id,false);}
        _occupied[old.Index,_originIndex[id]]--;
        _occupied[side.Index,_originIndex[id]]++;
        _holder[id]=side;
        foreach(int n in Map[id].Adjacent){Seam(id,n,true);Seam(n,id,true);}
        _joined[old.Index]=_joined[side.Index]=false;
        if(Map[id].Port)
        {
            _harbors[old.Tag].Remove(id);
            var ports=_harbors[side.Tag];
            ports.Insert(~ports.BinarySearch(id),id);
        }
        _controlChanges++;
    }

    // Components are local to a controller. Taking a field in Belgium cannot
    // invalidate a Japanese island or require a new flood fill in South America.
    internal int Landmass(int at)
    {
        if(at<=0)return 0;
        var c=_holder[at];
        if(_joined[c.Index])return _component[at];
        var fields=_areas[c.Tag];
        foreach(int id in fields)_component[id]=0;
        foreach(int first in fields)
        {
            if(_component[first]!=0)continue;
            _flood[0]=first;_component[first]=first;
            int count=1;
            while(count>0)
            {
                int i=_flood[--count];
                foreach(int next in Map[i].Adjacent)
                {
                    if(_holder[next]!=c || _component[next]!=0)continue;
                    _component[next]=first;_flood[count++]=next;
                }
            }
        }
        _joined[c.Index]=true;return _component[at];
    }
    internal bool Connected(int a,int b)=>a>0 && b>0 && _holder[a]==_holder[b] && Landmass(a)==Landmass(b);
    internal IEnumerable<(int First,int Second)> Frontiers()
    {
        foreach(var pair in _seams)
        {
            if(pair.Key.Item1>=pair.Key.Item2)continue;
            foreach(var edge in pair.Value)yield return (edge.From,edge.To);
        }
    }
    internal IReadOnlyList<int> Harbors(Country side)=>_harbors[side.Tag];
}
