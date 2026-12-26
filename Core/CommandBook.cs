using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed record CommandInfo(string Name,string Topic,string Usage,string Summary,string Example,string[] Aliases)
{
    public bool Matches(string needle)
    {
        if(needle=="")return true;
        return Usage.Contains(needle,StringComparison.OrdinalIgnoreCase) || Summary.Contains(needle,StringComparison.OrdinalIgnoreCase) ||
            Aliases.Any(a=>a.Contains(needle,StringComparison.OrdinalIgnoreCase)) || Topic.Contains(needle);
    }
    public string LongHelp=>Usage+"   ·   "+Topic+"\n"+Summary+"\n示例  "+Example+
        (Aliases.Length>0?"\n别名  "+string.Join(", ",Aliases):"");
}

public sealed partial class Desk
{
    public static readonly CommandInfo[] Book=Rows("Commands").Select(row=>new CommandInfo(
        row[1].Split(' ')[0],row[0],row[1],row[2],row[3],row[4].Split(' ',StringSplitOptions.RemoveEmptyEntries))).ToArray();
    public static readonly Dictionary<string,CommandInfo> Words=Book.SelectMany(c=>c.Aliases.Prepend(c.Name).Select(a=>(a,c)))
        .ToDictionary(p=>p.a,p=>p.c,StringComparer.OrdinalIgnoreCase);
    public static readonly Dictionary<string,string[]> Topics=Book.GroupBy(c=>c.Topic)
        .ToDictionary(t=>t.Key,t=>t.Select(c=>c.Usage).ToArray());
    public static CommandInfo? Lookup(string name)=>Words.GetValueOrDefault(name);
    public static string Canonical(string name)=>Lookup(name)?.Name??name.ToLowerInvariant();
    public static CommandInfo[] Search(string pattern)
    {
        var words=pattern.Trim().Split(' ',StringSplitOptions.RemoveEmptyEntries);
        return Book.Where(info=>words.All(info.Matches))
            .OrderByDescending(c=>c.Name.Equals(pattern,StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(c=>c.Name.StartsWith(pattern,StringComparison.OrdinalIgnoreCase)).ToArray();
    }
    private Reply Manual(string verb)
    {
        string term=string.Join(' ',_args.Skip(1));
        if(verb=="complete")
        {
            var items=Complete(term);
            return Reply.Yes(string.Join("\n",items),items);
        }
        if(verb=="help" && Lookup(term) is {} card)return Reply.Yes(card.LongHelp,card);
        if(verb=="help" && term=="")
            return Reply.Yes($"{Book.Length} 条命令   {Words.Count-Book.Length} 个别名   ·   help 指挥   ·   help tp   ·   search 补给\n"+
                string.Join("\n",Topics.Select(p=>p.Key+"   "+string.Join("  ",p.Value.Select(u=>u.Split(' ')[0])))),Topics);
        var results=term is "all" or "全部"?Book:verb=="catalog" && term!=""?Book.Where(e=>e.Topic==term).ToArray():Search(term);
        return results.Length==0?Reply.No("没有匹配的命令，请输入 help 获取分类"):
            Reply.Yes(string.Join("\n",results.Select(e=>$"{e.Usage}    ·    {e.Summary}")),results);
    }

    // Returns complete input lines. The GUI and a console-driven agent can
    // use the same completion candidates without executing any of them.
    public string[] Complete(string input,int limit=60)
    {
        string trimmed=input.TrimStart();
        var parts=trimmed.Split(' ');
        int n=parts.Length-1;
        string fragment=parts[n];
        string prefix=trimmed[..(trimmed.Length-fragment.Length)];
        bool Prefix(string option)=>option.StartsWith(fragment,StringComparison.OrdinalIgnoreCase);
        if(n==0)
        {
            var matches=Words.Keys.Where(Prefix).OrderBy(s=>s.Length).ThenBy(s=>s,StringComparer.Ordinal).Take(limit).ToArray();
            return matches.Length>0?matches:Search(fragment).Take(limit).Select(c=>c.Name).ToArray();
        }
        var c=Game.Player;
        var verb=Canonical(parts[0]);
        IEnumerable<string> ids=c?.Armies.Select(u=>u.Id.ToString())??[];
        IEnumerable<string> officers=c?.Officers.Select(o=>o.Id.ToString())??[];
        var tags=Game.Active.Select(k=>k.Tag).ToArray();
        string[] goods=["guns","tanks","trucks","planes","ships","convoys","fuel","steel","rubber","coal"];
        string[] orders=["move","attack","front","plan","line","land","hold","execute","auto"];
        string[] party=["democratic","communism","fascism","neutrality"];
        IEnumerable<string> options=(verb,n) switch
        {
            ("help",1)=>Topics.Keys.Concat(Words.Keys),
            ("catalog",1)=>Topics.Keys,
            ("research",1)=>Simulation.Techs.Keys.Prepend("all"),
            ("unlock",1)=>Simulation.Techs.Keys,
            ("roadmap",1)=>["research"],
            ("roadmap",2)=>["show","preview","add","first","remove","clear"],
            ("roadmap",3)=>Simulation.Techs.Keys,
            ("build" or "setbuilding",1)=>Simulation.Buildings.Keys,
            ("fallback",1) when c!=null=>Game.Pockets(c).Select(p=>p.At.ToString()),
            ("procure",1)=>["auto","apply","manual","works"],
            ("procure",2) when parts[1]=="works"=>["0","25","50","75","100"],
            ("motorize",2)=>["1","2","3","0"],
            ("motorize",1) when c!=null=>c.Columns.Keys.Select(i=>i.ToString()).Concat(
                Game.BusyStations(c).Where(n=>n.At>0 && Game.Controller(n.At)==c).Select(n=>n.Name)).Distinct(),
            ("law",1)=>["draft","economy"],
            ("doctrine",1)=>["机动","筑垒","纵深","制海","步兵","游击"],
            ("spawn" or "train",1)=>Simulation.UnitKinds,
            ("cancel",1)=>["build","research","train","deal","justify"],
            ("cancel",2) when parts[1]=="research"=>c?.Studies.Select(t=>t.Id)??[],
            ("add_equipment",2) or ("stock",1)=>goods,
            ("relays" or "aid",2)=>["guns","oil","trucks","tanks","planes"],
            ("aid",4) when c!=null && S.Countries.TryGetValue(parts[1].ToUpperInvariant(),out var recipient)=>
                Game.RegionalAidRoutes(c,recipient).Select(r=>r.Code).Prepend("direct"),
            ("trade",2) or ("freight",2) or ("suppliers",1)=>Simulation.Raw,
            ("delegate",1) or ("instantconstruction",1) or ("instanttraining",1) or
            ("ai_invasion",1) or ("fow",1) or ("tdebug",1) or ("research_on_icon_click",1) or
            ("godmode",1) or ("allowdiplo",1) or
            ("ai" or "forced_ai",2)=>["on","off"],
            ("posture",1)=>["rapid","balanced","cautious","hold"],
            ("lineup" or "tactic" or "tactics",1)=>Game.S.Battles.Select(e=>Map[e.To].Name),
            ("tactic",2)=>Simulation.FieldMethods.Keys,
            ("rotation",1)=>Game.S.Battles.SelectMany(b=>b.Troops)
                .Where(t=>t.Left<0 && t.Tag==Game.S.Player).Select(t=>t.Unit.ToString()),
            ("rotation",2)=>["auto","priority","reserve","swap","lead"],
            ("orders",1)=>new[]{"all"}.Concat(S.FieldPlans.Where(p=>p.Tag==c?.Tag).Select(p=>"@"+p.Id)).Concat(ids),
            ("orders",2)=>["waiting","moving","fighting","posted","all"],
            ("stance",2)=>["rapid","balanced","cautious"],
            ("delay",2)=>["6","12","24","dawn","now"],
            ("occupation",1)=>["local","standard","guard"],
            ("partisans" or "airdrop" or "restoregov",1)=>Game.ResistanceFiles().Select(r=>r.Tag),
            ("move" or "attack" or "front" or "plan" or "land" or "hold" or "auto" or "execute" or
                "split" or "stance" or "order" or "delay" or "support" or "line" or "unit" or "assign" or "unassign" or "rename" or "org" or
                "forecast" or "teleport" or "disband" or "setstrength" or "deleteunit",1) or ("merge",1 or 2)=>ids,
            ("leader" or "promote" or "group" or "ability" or "gain_xp" or "set_trait",1) or ("assign",2)=>officers,
            ("group" or "order",2)=>orders,
            ("ability",2)=>Simulation.Directives.Keys,
            ("set_trait",2)=>Simulation.Specialties.Keys,
            ("intel" or "staging" or "proposals",1 or 2) or ("forceplan" or "fueluse" or "recon" or "transports" or "ammo",1)=>tags,
            ("wing",1)=>["create","task","rebase","disband"],
            ("wing",4) when parts[1]=="create"=>Simulation.AirOrders,
            ("wing",3) when parts[1]=="task"=>Simulation.AirOrders,
            ("wing",2) when parts[1]!="create"=>c?.Wings.Select(w=>w.Id.ToString())??[],
            ("air",1)=>["support","superiority","bomb","reserve"],
            ("navy",1)=>["escort","raid","supremacy","reserve"],
            ("seas",1) or ("searoute",1 or 2) or ("navy",2)=>Oceans.Waters.Select(w=>w.Code),
            ("load" or "save",1)=>Saves(),
            ("campaign" or "reform" or "add_party_popularity" or "set_ruling_party",1)=>party,
            ("rununtil",1)=>["decision","battle","war","peace","tech","event","end"],
            ("rank",1)=>["divisions","industry","fuel","ships","aircraft","losses"],
            ("district" or "tiles",1)=>Districts.Values.Select(t=>Map[t[0]].DistrictName),
            ("clip" or "article",1)=>S.News.AsEnumerable().Reverse().Select(e=>e.Id.ToString()),
            ("unclip",1)=>S.Clippings.Select(i=>i.ToString()),
            ("decide",1)=>S.Choices.Select(q=>q.Id.ToString()),
            ("decide",2)=>["a","b"],
            ("setowner" or "setcontroller" or "set_state_owner" or "set_state_controller" or "tag" or
                "forced_ai" or "freight" or "trade" or "relays" or "aid" or "annex" or "deleteallunits" or
                "add_autonomy" or "add_opinion" or "remove_from_faction" or "free",1)=>tags,
            ("ai",1)=>new[]{"on","off"}.Concat(tags),
            ("declarewar" or "giveguarantee" or "diplomatic_status" or "puppet" or "add_to_faction" or "border" or
                "revoke_guarantee" or "revokeaccess" or "allowaccess" or "whitepeace" or "objectives",1 or 2)=>tags,
            _=>Fallback()
        };
        IEnumerable<string> Fallback()
        {
            var usage=Lookup(verb)?.Usage.Split(' ');
            if(usage==null || n>=usage.Length)return [];
            var field=usage[n];
            if(field.Contains("TAG") || field.Contains('国'))return tags;
            if(field.Contains("地块") || field.Contains("起点") || field.Contains("终点") || field.Contains("城市") || verb=="find")
                return Hubs.OrderByDescending(p=>p.Value+(Game.R(p.Id).Control==S.Player?20:0)).Select(p=>p.Name);
            return [];
        }
        return options.Where(Prefix).Distinct().Take(limit).Select(s=>prefix+s).ToArray();
    }
}
