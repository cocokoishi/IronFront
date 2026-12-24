using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    public const int PhotoCount=60;
    private static int CabinetPhoto(string key) => key switch
    {
        "shelter"=>48,"relocate"=>50,"refugee" or "grain"=>51,"ration"=>52,"university"=>53,
        "refit"=>55,"strike" or "election"=>56,"officers"=>57,"airraid"=>58,_=>0
    };
    public static readonly Dictionary<string,string[]> Wire = Rows("Wire").Concat(Rows("EasternPoland")).Concat(Rows("DiplomaticWire")).ToDictionary(p=>p[0]);

    // Editorial variations have their own stable selector. Adding a story
    // must not advance the random stream used by battles or diplomacy.
    private static int Select(string key,int day,int count)
    {
        uint h=(uint)day;
        foreach(char ch in key) h=unchecked(h*16777619 ^ ch);
        return (int)(h%count);
    }
    private string Expand(string input,Country a,string b,int at,string note,string amount,bool print=false)
    {
        string F(double x) => Math.Round(x).ToString("N0",System.Globalization.CultureInfo.InvariantCulture);
        string P(double x) => F(x)+"%";
        string[] variants=input.Split('^');
        var s=variants[Select(a.Tag+b+at,D,variants.Length)];
        int site=at>0?at:a.Capital;
        s=s.Replace("{甲}",a.Name).Replace("{乙}",Name(b)).Replace("{地}",print?DispatchPlace(site):At(site))
            .Replace("{首}",At(a.Capital)).Replace("{数}",amount).Replace("{注}",note);
        if(!s.Contains('{'))return s;
        s=s.Replace("{补}",P(a.Supply*100)).Replace("{燃}",F(a.Fuel)).Replace("{耗油}",F(a.Consumption));
        return s;
    }

    public Notice Report(string key,string actor,string other="",int at=0,string note="",string amount="",int severity=-1,Engagement? battle=null,int zone=-1)
    {
        var row=Wire[key];
        var a=C(actor);
        var message=new Notice { Topic=key,Actor=actor,Other=other,Zone=zone,At=zone>=0?0:at>0?at:a.Capital,
            Category=row[1],Photo=int.Parse(row[2]),Severity=severity<0?int.Parse(row[3]):severity };
        bool print=Headline(message);
        message.Title=Expand(row[4],a,other,at,note,amount,print);
        message.Text=Expand(row[5],a,other,at,note,amount,print);
        AttachEvidence(message,battle);
        return Record(message);
    }

    private Notice Record(Notice notice)
    {
        notice.Id=S.NextNotice++;
        notice.Day=D;
        notice.Hour=Hour;
        FileReport(notice);
        return notice;
    }

    public Result Clip(int id,bool retain)
    {
        if(Article(id)==null)return Result.No("该期电讯不存在");
        if(retain)
        {
            if(!S.Clippings.Contains(id))S.Clippings.Add(id);
            return Result.Yes("已收藏电讯 #"+id);
        }
        S.Clippings.Remove(id);
        return Result.Yes("已移除收藏 #"+id);
    }

    public IEnumerable<Notice> Archive(string query="",int tab=0,string tag="")
    {
        string[] terms=query.Trim().Split(' ',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
        bool Contains(Notice n,string term)
        {
            if(term.StartsWith('#'))return term[1..]==n.Id.ToString();
            if(term.StartsWith('@'))return n.Zone>=0?
                MaritimeName(n.Zone).Contains(term[1..]) || Oceans.Waters[n.Zone].Code.Equals(term[1..],StringComparison.OrdinalIgnoreCase):
                n.At>0 && Map[n.At].Name.Contains(term[1..]);
            bool Matches(string value)=>value.Contains(term,StringComparison.OrdinalIgnoreCase);
            return Matches(n.Title)||Matches(n.Text)||Matches(n.Evidence)||Matches(n.Category)||Matches(n.Topic)||Matches(n.Actor)||Matches(n.Other)||
                Matches(Name(n.Actor))||n.Other!="" && Matches(Name(n.Other))||Matches(n.Timestamp)||
                n.At>0 && Matches(Map[n.At].Name);
        }
        IEnumerable<Notice> items=tab switch
        {
            3=>JournalEntries(),
            4=>S.Clippings.OrderDescending().Select(Article).OfType<Notice>(),
            _ when terms.Any(t=>t.StartsWith('#'))=>S.News.Concat(S.Journal.Where(Readable)).OrderByDescending(n=>n.Id),
            _=>S.News.AsEnumerable().Reverse()
        };
        foreach(var n in items)
        {
            if(tab==1 && n.Actor!=tag && n.Other!=tag || tab==2 && n.Severity<4)continue;
            bool keep=true;
            foreach(string term in terms)if(!Contains(n,term)){keep=false;break;}
            if(keep)yield return n;
        }
    }

    public bool Relevant(Notice n,string tag) => n.Severity>=3 || n.Actor==tag || n.Other==tag ||
        (tag=="" && n.Severity>=1) || (n.Severity>=2 && S.Countries.TryGetValue(tag,out var c) &&
            (c.Hostile(n.Actor)||c.Hostile(n.Other)||C(n.Actor).Bloc!="" && C(n.Actor).Bloc==c.Bloc));

    public void ValidateNewsroom()
    {
        var sample=C("GER");
        foreach(var row in Wire.Values)
        {
            if(row.Length!=6 || row.Any(string.IsNullOrWhiteSpace) ||
                !int.TryParse(row[2],out int photo) || photo is <0 or >=PhotoCount ||
                !int.TryParse(row[3],out int level) || level is <1 or >4)
                throw new InvalidDataException("新闻版面、级别或插图无效 "+string.Join("|",row));
            foreach(var raw in row.Skip(4).SelectMany(t=>t.Split('^')))
            {
                string text=Expand(raw,sample,"SOV",sample.Capital,"示例说明","123");
                if(text.Contains('{') || text.Contains('}') || text.Trim().Length==0)
                    throw new InvalidDataException("新闻变量未解析 "+text);
            }
        }
    }
}
