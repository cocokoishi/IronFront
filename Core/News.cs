using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed partial class Simulation
{
    public static readonly Dictionary<string,string[]> Wire = Rows("Wire").ToDictionary(p=>p[0]);
    public static readonly string[][] Press = Rows("Press").ToArray();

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
        if(notice.Severity>=3) S.LastMajor=D;
        S.News.Add(notice);
        if(S.News.Count>3200)
        {
            int trim=400;
            S.News.RemoveAll(p=>p.Severity<=1 && trim-->0);
            if(S.News.Count>3600) S.News.RemoveRange(0,250);
        }
        return notice;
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
        _=>false
    };

    private void Gazette()
    {
        if(D%8!=0)return;
        var candidates=Active.Where(c=>Lands(c.Tag).Count>0).ToArray();
        if(candidates.Length==0)return;
        var target=(D%32==0 && Player?.Active==true) ? Player : candidates[Select("desk",D*73,candidates.Length)];
        int first=Select(target.Tag,D,Press.Length);
        for(int k=0;k<Press.Length;k++)
        {
            int index=(first+k)%Press.Length;
            var row=Press[index];
            if(!Ready("press/"+index,240) || !Fits(target,row[0]))continue;
            Mark("press/"+index,240);
            int at=target.Capital;
            Record(new Notice { Topic="press",Actor=target.Tag,Category=row[1],At=at,Photo=int.Parse(row[2]),
                Title=Expand(row[3],target,"",at,"",""), Text=Expand(row[4],target,"",at,"",""),Severity=0 });
            break;
        }
    }
}

