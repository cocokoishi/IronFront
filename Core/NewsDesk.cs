using static IronFront.Core.Catalog;
namespace IronFront.Core;

public sealed partial class Simulation
{
    // Selection is based on a completed change in the world. A staff order,
    // a cancelled assault and a change of ownership are distinct events.
    private bool Headline(Notice story)
    {
        return story.Topic switch
        {
            "opening" or "world" or "east" or "china" or "pacific" or "civil" or
            "union" or "defeat" or "occupation" or "annex" or "release" or "victory" or
            "armistice" or "levies" or "anton" or "regency" or "zagreb" or "returnoffice" or
            "sudeten" or "zaolzie" or "vienna" or "bratislava" or "carpathia" or "prague" or
            "memel" or "danzig" or "bessarabia" or "transylvania" or "dobruja" or
            "easttalks" or "eastentry" or "eastline" or "karelia" or "continuation" or
            "steel" or "budapest" or "bucharest" or "sofia" or "belgrade" or "tirana" or
            "athens" or "hellas" or "cretecommand" or "athensreturn" or "denmark" or "norway" or
            "songhubattle" or "sueztreaty" or "canalwatch" or "northarrival" or "southarrival" or
            "modusclear" or "modusfailed" or "embargo" or "peace" or "council" or "seat" or
            "capital" or "turn" => true,
            "war"=>story.Severity>=3,
            "beach"=>story.At>0 && Map[story.At].Port && (Map[story.At].Value>=4 || ChartedPort(story.At)>=4),
            "city" or "liberate" or "restoreally"=>story.At>0 && Map[story.At].IsHub &&
                (Map[story.At].Capital || Map[story.At].Value>=7),
            "loss"=>story.Severity>=3,
            _=>false
        };
    }

    // Joins in a single defensive call are recorded in the war ledger.
    // Do not print dozens of declarations or duplicate a signed settlement.
    private static bool SameEdition(Notice a,Notice b)
    {
        if(a.Day!=b.Day)return false;
        if(a.Topic==b.Topic && a.Actor==b.Actor && a.Other==b.Other && a.At==b.At)return true;
        if(b.Topic=="eastentry" && a is {Topic:"war",Actor:"SOV",Other:"POL"})return true;
        if(b.Topic=="prague" && a is {Topic:"occupation",Other:"CZE"})return true;
        return b.Topic=="denmark" && a is {Topic:"occupation",Other:"DEN"};
    }

    private static void TrimLedger(GameState s,List<Notice> ledger,int maximum,int batch)
    {
        if(ledger.Count<=maximum+s.Clippings.Count+s.Choices.Count)return;
        var keep=s.Clippings.ToHashSet();
        foreach(var q in s.Choices)keep.Add(q.Id);
        ledger.RemoveAll(n=>!keep.Contains(n.Id) && batch-->0);
    }

    private void FileReport(Notice story)
    {
        if(Headline(story))
        {
            for(int i=S.News.Count-1;i>=0 && S.News[i].Day==story.Day;i--)
            {
                var former=S.News[i];
                if(!SameEdition(former,story))continue;
                if(former.Topic==story.Topic)
                {
                    S.Journal.Add(story);
                    TrimLedger(S,S.Journal,600,100);
                    return;
                }
                S.News.RemoveAt(i);
                int position=S.Journal.FindLastIndex(x=>x.Id<former.Id)+1;
                S.Journal.Insert(position,former);
            }
            S.News.Add(story);
            if(story.Severity>=3)S.LastMajor=story.Day;
            TrimLedger(S,S.News,1800,160);
            return;
        }
        S.Journal.Add(story);
        TrimLedger(S,S.Journal,600,100);
    }

    // Preserve existing IDs, references from decisions and personal clippings
    // when importing a pre-hourly save. No invented retrospective times.
    private void RestoreNewsIndex()
    {
        if(S.HasJournal)return;
        var old=S.News.Concat(S.Journal).OrderBy(n=>n.Id).ToArray();
        S.News.Clear();S.Journal.Clear();S.LastMajor=-1;
        foreach(var item in old)
        {
            if(item.Topic=="press" && !S.Clippings.Contains(item.Id))continue;
            FileReport(item);
        }
        if(S.News.Count==0)
        {
            var start=Beginning();
            start.Id=S.NextNotice++;
            S.News.Add(start);
        }
        S.HasJournal=true;
    }

    private bool Readable(Notice n)=>Player==null || !S.Fog || n.Actor==S.Player || n.Other==S.Player ||
        S.Clippings.Contains(n.Id);

    public Notice? Article(int id)=>S.News.Find(n=>n.Id==id)??S.Journal.Find(n=>n.Id==id && Readable(n));
    public IEnumerable<Notice> JournalEntries()
    {
        for(int i=S.Journal.Count-1;i>=0;i--)
            if(Readable(S.Journal[i]) && S.Journal[i].Topic!="press")yield return S.Journal[i];
    }
}

