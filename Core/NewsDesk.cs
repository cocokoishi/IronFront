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
            "capital" or "turn" or "rallyfrance" or "returnseat" or "maritimecollapse" or
            "belts" or "northhelp" or "northatlantic" or "balticbase" or "vilna" or "helsinki" or
            "aegean" or "pledgebroken" or "oilmission" or "standfirm" or "talksbreak" or
            "wanpeace" or "wanrefusal" or "chungkingoffice" or "tonkin" or "saigon" or
            "offensive" or "riposte" or "barbarossa" or
            "stronghold" or "stand" or "bridgehead" or "pocketlost" or "isolated" or "breakout" or
            "navalbattle" or "airbattle" or "convoyloss" or "seagate" => true,
            "alliance" or "pact"=>story.Actor!="" && story.Other!="" &&
                C(story.Actor).Def.GreatPower && C(story.Other).Def.GreatPower,
            "war"=>story.Severity>=3,
            "beach"=>story.At>0 && Map[story.At].Port && (Map[story.At].Value>=4 || ChartedPort(story.At)>=4),
            "city" or "liberate" or "restoreally"=>story.At>0 && Map[story.At].IsHub &&
                (Map[story.At].Capital || Map[story.At].Value>=7),
            "loss"=>story.Severity>=3,
            _=>false
        };
    }

    // Several columns can lose the same exit, sometimes from different
    // allied commands. Keep the signed unit returns but issue at most one
    // public report for a local operation. Never revise a printed number.
    private readonly List<Notice> _returns=[];
    private void PrisonerReturn(Country victor,Country defeated,int site,int count,string unit,Engagement? action)
    {
        if(count<=0)return;
        var item=Report("encircle",victor.Tag,defeated.Tag,site,
            $"{unit}在{At(site)}失去退路，约 {count:N0} 人被俘。",battle:action);
        item.Captured=count;
        _returns.Add(item);
    }

    private void CloseReturns()
    {
        // Wait for the entire hour, including all formations withdrawing
        // from the same city. A completed battle story already reports its
        // prisoners and takes precedence over an isolated earlier return.
        foreach(var item in _returns)
        {
            if(item.Battle>0 && S.News.Any(n=>n.Battle==item.Battle && n.Day==D && n.Hour==Hour && n.Captured>0))continue;
            WriteReturn(item);
        }
        _returns.Clear();
    }

    private void WriteReturn(Notice item)
    {
        var victor=C(item.Actor);
        int site=item.At;
        const int radius=130,threshold=50000;
        int prisoners=0,starting=TotalHours,groups=0,sharedBattle=item.Battle;
        var commands=new HashSet<string>();
        int first=TotalHours-48;
        for(int i=S.Journal.Count-1;i>=0;i--)
        {
            var entry=S.Journal[i];
            int stamp=entry.Day*24+entry.Hour;
            if(stamp<first)break;
            if(entry.Topic!="encircle" || entry.Actor!=victor.Tag || entry.Captured<=0 || Distance(entry.At,site)>radius)continue;
            if(entry.Battle>0 && entry.Battle!=item.Battle && S.News.Any(n=>n.Battle==entry.Battle && n.Captured>0))continue;
            if(entry.Battle!=sharedBattle)sharedBattle=0;
            starting=stamp;prisoners+=entry.Captured;groups++;commands.Add(entry.Other);
        }
        if(prisoners<threshold)return;
        for(int i=S.News.Count-1;i>=0 && S.News[i].Day>=D-30;i--)
            if(S.News[i] is {Topic:"pocketlost"} other && other.Actor==victor.Tag && Distance(other.At,site)<=radius*2)return;
        var center=Map[site].Hub;
        string place=center>0 && Distance(site,center)<=radius?At(center):Map[site].DistrictName;
        if(string.IsNullOrWhiteSpace(place))place=DispatchPlace(site);
        if(place.EndsWith("地区") && place.Length>2)place=place[..^2];
        string when=starting==TotalHours?"本小时":$"自 {Format(starting/24,starting%24)} 以来";
        var paper=Report("pocketlost",victor.Tag,item.Other,site,
            $"{when}，{string.Join("、",commands.Select(Name))}在这一带共有约 {prisoners:N0} 人被俘。",place);
        paper.Captured=prisoners;
        paper.Title=$"{place}一带约 {prisoners/10000d:0.#} 万人被俘";
        if(sharedBattle>0 && (S.BattleReports.Find(t=>t.Id==sharedBattle) ??
            S.Battles.Find(t=>t.Id==sharedBattle)) is {} source)
        {
            paper.Battle=source.Id;paper.Conflict=source.War;
        }
        paper.Evidence=$"汇总 {groups} 份部队记录    {Format(starting/24,starting%24)} 至 {Timestamp}";
    }

    private string FieldDispatch(Engagement battle,bool namedRiver=false)
    {
        int span=TotalHours-battle.BeganAt;
        string route=!namedRiver && !battle.Landing && Rivers.Crossing(battle.From,battle.To) is {} barrier?
            $"主攻方向经过{barrier.Name}。":"";
        string prisoners=battle.Prisoners>0?$"另有约 {battle.Prisoners:N0} 人被俘。":"";
        double casualties=battle.LossA+battle.LossB;
        string cost=casualties<1?"":$"双方战斗损失合计约 {casualties:N0} 人。";
        string time=span>0?$"自接敌至发稿已有 {Elapsed(span)}。":"";
        return time+route+cost+prisoners;
    }

    private void AttachEvidence(Notice n,Engagement? battle)
    {
        if(battle!=null)
        {
            n.Battle=battle.Id;n.Conflict=battle.War;
            if(n.Topic is "capital" or "city" or "turn" or "seagate" or "bridgehead" or "liberate" or "restoreally" or "beach")
                n.Captured=battle.Prisoners;
            string where=DispatchPlace(battle.From);
            if(where.Length>11)where=where[..10]+"…";
            n.Evidence=$"战报 #{battle.Id}    {where}方向    {Format(battle.Begin,battle.BeginHour)} 接敌";
            return;
        }
        if(n.Topic is "east" or "china" or "war" or "pacific" or "peace" or "defeat" or "civil")
        {
            var w=S.Wars.FindLast(x=>x.Involves(n.Actor) && x.Involves(n.Other));
            if(w!=null)
            {
                n.Conflict=w.Id;
                n.Evidence=$"交战记录 #{w.Id}    {Name(w.A)} / {Name(w.B)}    {Format(w.Start,w.StartHour)} 开战";
            }
            return;
        }
        if(Headline(n) && n.At>0 && n.Actor!="" && n.Topic is not ("convoyloss" or "navalbattle" or "loss" or "world"))
        {
            var p=Map[n.At];
            n.Evidence=$"{p.DistrictName}   ·   {DispatchPlace(n.At)}   #{n.At}    当时控制方  {Name(R(n.At).Control)}";
        }
    }

    // Joins in a single defensive call are recorded in the war ledger.
    // Do not print dozens of declarations or duplicate a signed settlement.
    private static bool SameEdition(Notice a,Notice b)
    {
        if(a.Day!=b.Day)return false;
        if(b.Topic=="defeat" && a.Topic=="capital" && a.Other==b.Other && a.Actor==b.Actor && a.Hour==b.Hour)return true;
        if(b.Topic=="armistice" && a.Topic=="rallyfrance" && a.Hour==b.Hour && a.Actor==b.Actor)return true;
        if(b.Topic=="easttalks" && a.Topic=="pact" && a.Actor==b.Actor && a.Other==b.Other)return true;
        if(b.Topic=="steel" && a.Topic=="alliance" && a.Actor is "GER" or "ITA" && a.Other is "GER" or "ITA")return true;
        if(b.Topic=="defeat" && a.Topic=="maritimecollapse" && a.Hour==b.Hour &&
            a.Actor==b.Other && a.Other==b.Actor)return true;
        if(a.Topic==b.Topic && a.Actor==b.Actor && a.Other==b.Other && a.At==b.At && a.Zone==b.Zone)return true;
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
                if(S.HasJournal && former.Topic=="maritimecollapse" && story.Topic=="defeat")
                {
                    story.Text=former.Text+story.Text;
                    story.Photo=former.Photo;
                }
                if(S.HasJournal && former.Topic=="capital" && story.Topic=="defeat")
                {
                    story.Text=former.Title+"。"+story.Text;
                    story.Battle=former.Battle;
                    story.Captured=former.Captured;
                    if(story.Captured>0)story.Text+=$"攻占指挥中心的战斗中约有 {story.Captured:N0} 人被俘。";
                    if(former.Evidence!="")story.Evidence=former.Evidence;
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

