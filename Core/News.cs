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
    public static readonly string[][] Press = Rows("Press").Concat(Rows("Correspondents")).Concat(Rows("Homefront")).ToArray();

    // Editorial variations have their own stable selector. Adding a story
    // must not advance the random stream used by battles or diplomacy.
    private static int Select(string key,int day,int count)
    {
        uint h=(uint)day;
        foreach(char ch in key) h=unchecked(h*16777619 ^ ch);
        return (int)(h%count);
    }
    private string Expand(string input,Country a,string b,int at,string note,string amount)
    {
        string F(double x) => Math.Round(x).ToString("N0",System.Globalization.CultureInfo.InvariantCulture);
        string P(double x) => F(x)+"%";
        string[] variants=input.Split('^');
        var s=variants[Select(a.Tag+b+at,D,variants.Length)];
        s=s.Replace("{甲}",a.Name).Replace("{乙}",Name(b)).Replace("{地}",At(at>0?at:a.Capital))
            .Replace("{首}",At(a.Capital)).Replace("{数}",amount).Replace("{注}",note);
        if(!s.Contains('{'))return s;
        s=s.Replace("{稳}",P(a.Stability)).Replace("{势}",P(S.Tension)).Replace("{燃}",F(a.Fuel))
            .Replace("{损}",F(a.Losses)).Replace("{师}",F(a.Divisions)).Replace("{机}",F(a.Aircraft))
            .Replace("{舰}",F(a.Ships)).Replace("{车数}",F(a.Trucks)).Replace("{运}",F(a.Convoys))
            .Replace("{民}",F(a.Factories)).Replace("{军}",F(a.Mills)).Replace("{建}",F(a.Building.Count))
            .Replace("{厂}",F(a.Factories+a.Mills)).Replace("{效}",P(a.Efficiency*100))
            .Replace("{车}",P(a.Production[1]+a.Production[2])).Replace("{备}",F(a.Reserves))
            .Replace("{日}",F(a.WarDays)).Replace("{盟}",a.Bloc).Replace("{进}",F(a.Imports))
            .Replace("{槽}",F(a.ResearchSlots)).Replace("{敌}",string.Join("、",a.Rivals.Select(Name)))
            .Replace("{补}",P(a.Supply*100));
        s=s.Replace("{坦}",F(a.Tanks)).Replace("{产}",F(a.FactoryFlow)).Replace("{可机}",F(ReadyPlanes(a))).Replace("{机组}",F(a.Crews))
            .Replace("{产油}",F(Extraction(a,"oil"))).Replace("{耗油}",F(a.Consumption))
            .Replace("{船运}",P(a.SeaAccess*100)).Replace("{后方}",P(a.SecurityFraction*100))
            .Replace("{民安}",F(a.Displaced)).Replace("{伤疲}",P(a.Fatigue)).Replace("{支}",P(a.Support))
            .Replace("{预}",P(a.Readiness*100)).Replace("{征}",DraftNames[a.Conscription]).Replace("{经}",EconomyNames[a.Economy])
            .Replace("{在训}",F(a.Recruits.Sum(r=>r.Count))).Replace("{人口}",F(a.Population/10000))
            .Replace("{战数}",F(Fighting.Count())).Replace("{年度}",Date.Year.ToString());
        if(at>0 && s.Contains('{'))
        {
            var r=R(at);
            s=s.Replace("{地貌}",Map[at].Terrain).Replace("{天气}",Weather(at))
                .Replace("{铁路}",r.Rail.ToString()).Replace("{修损}",P(r.Damage*100))
                .Replace("{港级}",r.Port.ToString()).Replace("{空场}",r.Airfield.ToString())
                .Replace("{地方油}",F(Accessible(at).Oil)).Replace("{地方钢}",F(Accessible(at).Steel))
                .Replace("{地方胶}",F(Accessible(at).Rubber)).Replace("{抵抗}",P(r.Resistance));
        }
        if(s.Contains("{研}")) s=s.Replace("{研}",a.Studies.Count>0?Techs[a.Studies[0].Id].Name:"基础工程");
        if(s.Contains("{占}")) s=s.Replace("{占}",F(Lands(a.Tag).Count(i=>R(i).Owner!=a.Tag)));
        if(s.Contains("{港}")) s=s.Replace("{港}",F(Lands(a.Tag).Count(i=>R(i).Port>0)));
        return s;
    }

    public Notice Report(string key,string actor,string other="",int at=0,string note="",string amount="",int severity=-1)
    {
        var row=Wire[key];
        var a=C(actor);
        return Record(new Notice { Topic=key,Actor=actor,Other=other,At=at>0?at:a.Capital,
            Category=row[1],Photo=int.Parse(row[2]),Severity=severity<0?int.Parse(row[3]):severity,
            Title=Expand(row[4],a,other,at,note,amount),Text=Expand(row[5],a,other,at,note,amount) });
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
            if(term.StartsWith('@'))return n.At>0 && Map[n.At].Name.Contains(term[1..]);
            bool Matches(string value)=>value.Contains(term,StringComparison.OrdinalIgnoreCase);
            return Matches(n.Title)||Matches(n.Text)||Matches(n.Category)||Matches(n.Topic)||Matches(n.Actor)||Matches(n.Other)||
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

    private bool Fits(Country c,string rule) => rule switch
    {
        "peace"=>!c.AtWar, "factory"=>c.Mills>=6, "industry"=>c.Building.Count>0, "study"=>c.Studies.Count>0,
        "army"=>c.Divisions>=6, "air"=>c.Aircraft>=100, "navy"=>c.Ships>=10 && c.Convoys>20,
        "fuel"=>c.BaseOil>5 || c.Consumption>10, "rich"=>c.Factories>=15, "poor"=>c.Factories<=5,
        "war"=>c.AtWar && c.WarDays>20, "danger"=>c.Stability<42, "stress"=>S.Tension>=55,
        "occupied"=>Lands(c.Tag).Count(i=>R(i).Owner!=c.Tag)>2, "trade"=>c.Imports>1,
        "allied"=>c.Bloc!="", "island"=>Lands(c.Tag).Count(i=>R(i).Port>0)>4,
        "staff"=>c.Recruits.Count>0, "alert"=>c.Readiness>.7, "mobilized"=>c.Conscription>=2,
        "opinion"=>c.Support>68, "short"=>c.Supply<.7, "exhausted"=>c.Fatigue>23,
        "refugee"=>c.Displaced>5000,"shortoil"=>c.Consumption>5 && c.Fuel<c.Consumption*40,
        "blockade"=>c.SeaAccess<.72 && c.AtWar && c.Convoys>0,"recovery"=>c.PeaceDays>5 && c.FirstWar>=0,
        "relief"=>c.Has("medic"),"electronics"=>c.Has("radio"),
        "curfew"=>c.AtWar && c.Rivals.Any(t=>C(t).Aircraft>100),
        "reserve"=>c.Aircraft>=100 && ReadyPlanes(c)<c.Aircraft*.8,
        "highway"=>c.Trucks>800,"tanks"=>c.Tanks>600,"science"=>c.Technologies.Count>=4,
        "wartime"=>c.Economy>=3, "labor"=>c.Efficiency>.78 && c.Mills>=5,
        "supplyline"=>c.SecurityNeed>8000, "border"=>c.AtWar && c.VictoryLoss>.05,
        "hemisphere"=>Map[c.Capital].Longitude< -30, "eastasia"=>Map[c.Capital].Longitude>97 && Map[c.Capital].Latitude>10,
        "monsoon" or "winter" or "heat" or "rain" or "mud" or "port" or "damaged" or "steel" or "oil" or "rubber" or
        "tropical" or "river" or "airfield" or "mountain" or "forest" or "railway" or "resistance" or "islet"=>true,
        _=>throw new InvalidDataException("未定义的编辑部条件 "+rule)
    };

    internal int Dateline(Country c,string rule)
    {
        Func<int,bool>? location=rule switch {
            "monsoon"=>i=>Weather(i)=="季风", "winter"=>i=>Weather(i)=="严寒",
            "heat"=>i=>Weather(i)=="酷热", "rain"=>i=>Weather(i)=="阴雨", "mud"=>i=>Weather(i)=="泥泞",
            "damaged"=>i=>R(i).Damage>.13, "resistance"=>i=>R(i).Resistance>20,
            "tropical"=>i=>Math.Abs(Map[i].Latitude)<20,"river"=>i=>Map[i].River,
            "airfield"=>i=>R(i).Airfield>0,"port"=>i=>R(i).Port>0,"railway"=>i=>R(i).Rail>=4,
            "steel"=>i=>Accessible(i).Steel>=3, "oil"=>i=>Accessible(i).Oil>=3, "rubber"=>i=>Accessible(i).Rubber>=2,
            "mountain"=>i=>Map[i].Terrain=="山地", "forest"=>i=>Map[i].Terrain=="森林",
            "islet"=>i=>Map[i].Port && Map[i].Adjacent.Length==0,
            _=>null };
        if(location==null)return c.Capital;
        var positions=Lands(c.Tag).Where(location).ToArray();
        return positions.Length==0?0:positions[Select(c.Tag+rule,D,positions.Length)];
    }

    public void ValidateNewsroom()
    {
        var sample=C("GER");
        var country="SOV";
        var checkedTitles=new HashSet<string>();
        foreach(var (source,library) in new[]{("wire",Wire.Values.ToArray()),("press",Press)})
        foreach(var row in library)
        {
            bool wire=source=="wire";
            int title=wire?4:3;
            if(row.Length!=title+2 || row.Any(string.IsNullOrWhiteSpace) ||
                !int.TryParse(row[2],out int photo) || photo is <0 or >=PhotoCount)
                throw new InvalidDataException("新闻列数或插图索引无效 "+string.Join("|",row));
            if(!wire)
            {
                Fits(sample,row[0]);Dateline(sample,row[0]);
                if(!checkedTitles.Add(row[title]))throw new InvalidDataException("重复的通讯标题 "+row[title]);
            }
            foreach(var raw in row.Skip(title).SelectMany(t=>t.Split('^')))
            {
                string text=Expand(raw,sample,country,sample.Capital,"示例说明","123");
                if(text.Contains('{') || text.Contains('}') || text.Trim().Length==0)
                    throw new InvalidDataException("新闻变量未解析 "+text);
            }
        }
    }
}
