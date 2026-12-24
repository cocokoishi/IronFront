using System.Text.Json;
using System.Text.Encodings.Web;
using System.Globalization;
using static IronFront.Core.Catalog;

namespace IronFront.Core;

/// <summary>The authoritative rules. No Godot, wall clock or display state is used here.</summary>
public sealed partial class Simulation
{
    public static readonly double[] DraftRates = [.01,.025,.05,.075,.12,.18];
    public static readonly string[] DraftNames = ["志愿兵役","有限征兵","广泛征兵","战时征召","全民动员","最后预备队"];
    public static readonly string[] EconomyNames = ["民用经济","预备动员","部分动员","战时经济","总动员"];
    public static readonly string[] UnitKinds = ["infantry","armor","motor","militia","marines"];
    public static readonly string[] UnitNames = ["步兵","装甲","摩托化","民兵","海军陆战"];
    public static string UnitName(string type) => UnitNames[Math.Max(0, Array.IndexOf(UnitKinds,type))];
    public static readonly JsonSerializerOptions Json = new()
    {
        IncludeFields = true, RespectNullableAnnotations = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, MaxDepth = 64,
    };
    public GameState S { get; private set; }
    public int D => S.Day;
    public int Hour=>S.Hour;
    public int TotalHours=>D*24+Hour;
    public string Timestamp=>Format(D,Hour);
    public DateOnly Date => Epoch.AddDays(D);
    public string Today => Format(D);
    public Country? Player => S.Countries.GetValueOrDefault(S.Player);
    public IEnumerable<Country> Active => S.Countries.Values.Where(c => c.Active);
    public IEnumerable<War> Fighting => S.Wars.Where(w => w.Active);
    public Country C(string tag) => S.Countries[tag];
    public Region R(int n) => S.Regions[n];
    public bool AI(Country c) => S.GlobalAI && c.Auto;
    public bool Allies(Country a,Country b) => a==b || (a.Bloc!="" && a.Bloc==b.Bloc) ||
        a.Overlord==b.Tag || b.Overlord==a.Tag || (a.Overlord!="" && a.Overlord==b.Overlord);
    public War? Conflict(string a,string b)
    {
        for(int i=S.Wars.Count-1;i>=0;i--)
        {
            var w=S.Wars[i];
            if(w.Active && w.Involves(a) && w.Involves(b))return w;
        }
        return null;
    }
    public bool Agreement(string a,string b,string kind)
    {
        foreach(var r in S.Agreements)if(r.Kind==kind && r.Matches(a,b))return true;
        return false;
    }
    public Country Controller(int i) => _holder[i];
    public string At(int id) => Map[id].Name;
    public string ControlOf(string location) => R(Find(location)).Control;
    public bool Ready(string key,int interval) => !S.Timers.TryGetValue(key,out var t) || D-t>=interval;
    public bool Mark(string key,int interval)
    {
        if(!Ready(key,interval)) return false;
        S.Timers[key]=D;
        return true;
    }

    // One simulation has one ordered stream. Deserialization must never draw from it.
    public double Roll()
    {
        ulong n = S.RandomState;
        n ^= n >> 12;
        n ^= n << 25;
        n ^= n >> 27;
        S.RandomState=n;
        return ((n * 2685821657736338717UL)>>11)*(1.0/(1UL<<53));
    }

    public int Random(int n) => n<=1 ? 0 : (int)(Roll()*n);
    public static int Shift(string tag) => (tag[0]*11+tag[1]*7+tag[2]*3);
    public bool Every(Country c, int interval) => (D+Shift(c.Tag))%interval==0;
    public double Range(double low,double high) => low+(high-low)*Roll();

    public Simulation(int seed=1936,string player="")
    {
        S=new GameState { HasJournal=true,LocalResources=true,FiniteAmmo=true,CoalLedger=true,PreparedBelts=true,AdriaticPorts=true,SurveyedTrunks=true,Seed=seed,RandomState=0x9E3779B97F4A7C15UL^(uint)seed };
        S.Regions = Map.Select(p => new Region {
            Owner=p.Tag,Control=p.Tag,
            Rail=SurveyRail(p),
            Fort=InitialFortLevel(p.Id),
            Port=ChartedPort(p.Id),
            Airfield=p.Capital?4:p.Value>=5?2:0
        }).ToArray();
        foreach(var n in Nations.Values) S.Countries.Add(n.Tag,Create(n));
        Reindex();
        foreach(var c in Active)
        {
            InitialForces(c);
            InitialMagazines(c);
            // Deployment represents forces already mobilized before the scenario.
            c.Mobilized=c.Fielded;
            c.Reserves=Math.Max(500,c.Population*c.DraftFraction-c.Mobilized);
        }
        foreach(var side in new[]{"GER","ITA","JAP","SOV","CHI","ENG","FRA","USA"})
        {
            var c=C(side);
            foreach(var other in Active)
                if(other!=c) c.Trust[other.Tag]=Allies(c,other)?62:
                    c.Def.Expansionist==other.Def.Expansionist && other.Def.GreatPower ? 18 :
                    other.Government==c.Government ? 15 : -5;
        }
        C("ENG").Guarantees.AddRange(["BEL","EGY"]);
        C("FRA").Guarantees.Add("BEL");
        C("USA").Guarantees.Add("PHI");
        C("JAP").Guarantees.AddRange(["MAN","EHB"]);
        C("SOV").Guarantees.Add("MON");
        C("HOL").Guarantees.Add("INS");
        C("GER").Trust["SOV"]=-72;
        C("SOV").Trust["GER"]=-60;
        C("JAP").Trust["CHI"]=-70;
        C("CHI").Trust["JAP"]=-85;
        // The Italo-Ethiopian war is already in progress at the scenario start.
        C("ITA").Rivals.Add("ETH");
        C("ETH").Rivals.Add("ITA");
        C("ITA").FirstWar=C("ETH").FirstWar=0;
        S.Wars.Add(new War { Id=S.NextWar++,A="ITA",B="ETH",Start=0,Reason="意埃战争",Type="land",Surprise=.12 });
        foreach(var c in Active)
        {
            c.AirStations=Stations(c);
            c.FactoryFlow=MillRate(c);c.Consumption=Burn(c);c.OilFlow=Extraction(c,"oil")-c.Consumption;
        }
        DeployFleets();
        Switch(player);
        MonthlyRecord();
        var opening=Beginning();opening.Id=S.NextNotice++;S.News.Add(opening);
    }

    private static Notice Beginning()=>new() { Day=0,Category="国际",Topic="opening",Severity=2,Photo=0,
        Title="意大利与埃塞俄比亚仍在交战",Actor="ITA",Other="ETH",At=Capitals["ETH"],
        Text="1936 年初，意大利与埃塞俄比亚的战争仍在继续。埃塞俄比亚政府驻地为亚的斯亚贝巴。意大利在东非的部队依靠海港和陆路维持补给，航线途经的海峡和运河可能影响战局。" };

    private Country Create(Nation n)
    {
        if(LaterGovernments.Contains(n.Tag))return Unformed(n);
        int cap=Capitals.GetValueOrDefault(n.Tag);
        bool poor=n.Tag is "PRC" or "ETH" or "CHI" or "MAN" or "SHX" or "GXC" or "XSM" or "SIK" or "YUN" or "TIB" or "NIN" or "YUE" or "EHB" or "SIC";
        bool open=n.Government is "议会" or "共和";
        var c=new Country {
            Tag=n.Tag, Capital=cap, OriginalCapital=cap, Exists=cap>0,
            Government=n.Government, Bloc=n.Bloc, Doctrine=n.Doctrine,
            Overlord=n.Tag switch { "MAN" or "EHB"=>"JAP", "RAJ" or "MAL"=>"ENG","INS"=>"HOL","PHI"=>"USA",_=>"" },
            Population=n.Population*1e6, IndustryBase=n.Civil, ArmsBase=n.Arms, Yards=n.Docks,
            Steel=n.Steel*32+240, Rubber=n.Rubber*25+n.Arms*15+70,Coal=n.Coal*17,
            Fuel=n.Oil*110+n.Arms*155+n.Fleet*12+350, Guns=n.Divisions*(poor?230:585)+500,
            Tanks=n.Tag switch { "SOV"=>5400,"FRA"=>2150,"GER"=>1180,"ENG"=>710,"JAP"=>530, _=>n.Arms*22 },
            Trucks=n.Divisions*(poor?12:75)+n.Civil*11,
            Aircraft=n.Air, Crews=n.Air*1.08, Ships=n.Fleet, Convoys=Origins[n.Tag].Any(i=>Map[i].Port)?15+n.Docks*10+n.Fleet*.45:0,
            BaseOil=n.Oil, BaseSteel=n.Steel, BaseRubber=n.Rubber,BaseCoal=n.Coal,
            Stability=n.Tag switch { "SPR"=>36,"GER"=>73,"CHI"=>42,"FRA"=>51,"USA"=>64, _=>Range(53,79) },
            Support=n.Tag switch { "USA"=>14,"FRA"=>30,"ENG"=>27,"CHI"=>58,"ETH"=>87,"SOV"=>45, _=>n.Expansionist?69:Range(27,45) },
            Power=120,Experience=n.Tag is "ITA" or "JAP" or "CHI" ? 21:5,
            Unity=n.Tag switch { "FRA"=>.46,"CHI"=>.86,"SOV"=>.9,"GER"=>.81,"ENG"=>.8,"JAP"=>.87,"PRC"=>.95,_=>.62 },
            Training=n.Tag switch { "GER"=>.88,"SOV"=>.57,"FRA"=>.76,"JAP"=>.83,"ENG"=>.8,"USA"=>.72,
                "FIN"=>.85,"ETH"=>.38,_=>poor?.44:.63 },
            Readiness=n.Tag switch { "USA"=>.18,"FRA"=>.36,"ENG"=>.38,"SOV"=>.4,"GER"=>.56,"ITA"=>.66,
                "JAP"=>.59, "ETH"=>.8,"CHI"=>.53, _=>.43 },
            Economy=n.Tag is "USA"?0:n.Expansionist || n.Tag=="SOV"?2:1,
            Conscription=n.Tag is "USA" or "ENG" ? 0 : n.Expansionist || n.Tag=="ETH" ? 2 : 1,
            Supply=1, Efficiency=poor?.49:.64, Bank=n.Civil*32+120,
            ResearchSlots=n.Civil>=28?3:n.Civil>=8||n.Arms>=5?2:1,
            Production=n.Tag switch { "GER"=>[33,28,20,19],"CHI" or "ETH"=>[70,2,22,6],
                "SOV"=>[52,22,14,12],"ENG" or "JAP" or "USA"=>[29,14,16,41], _=>[48,15,19,18] },
            SeaMission=n.Tag switch { "GER"=>"raid", "JAP" or "ITA"=>"supremacy", _=>"escort" },
            Posture=n.Expansionist?"rapid":n.Doctrine=="筑垒"?"hold":"balanced",
            NextPlan=1+Shift(n.Tag)%13,NextInitiative=1+Shift(n.Tag)%31,
            NextReport=30+Shift(n.Tag)%120,LastDraft=-150
        };
        if(n.Tag is "GER" or "FRA" or "USA" or "SOV" or "ENG" or "JAP" or "ITA") c.Technologies.Add("machine");
        if(n.Tag is "GER" or "ENG") c.Technologies.Add("radio");
        if(n.Tag is "SOV" or "FRA" or "GER") c.Technologies.Add("armor");
        if(n.Tag is "USA" or "ENG" or "JAP") c.Technologies.Add("carrier");
        Staff(c);Politics(c);return c;
    }

    private void InitialForces(Country c)
    {
        var n=c.Def;
        var locations=Origins[c.Tag].OrderByDescending(i => Map[i].Value - (Distance(i,c.Capital)>2300?4:0)).ToList();
        string preferred=c.Tag switch {
            "GER"=>"柏林 科隆 柯尼斯堡 布雷斯劳 慕尼黑 汉堡 德累斯顿",
            "ITA"=>"阿斯马拉 摩加迪沙 罗马 米兰 的黎波里 威尼斯 都灵",
            "SOV"=>"莫斯科 明斯克 基辅 列宁格勒 海参崴 哈尔科夫 斯摩棱斯克 敖德萨 罗斯托夫 维捷布斯克 图拉 巴库 伯力 斯大林格勒",
            "FRA"=>"巴黎 梅斯 斯特拉斯堡 里尔 马赛 阿尔及尔 色当 南锡 河内",
            "ENG"=>"伦敦 多佛 朴次茅斯 香港 海法 马耳他",
            "CHI"=>"南京 北平 上海 武汉 天津 济南 南口 杭州 郑州 西安 徐州 保定 长沙",
            "EHB"=>"通县 唐山 秦皇岛",
            "SHX"=>"太原 大同 归绥 集宁",
            "MAN"=>"奉天 长春 哈尔滨 承德 锦州",
            "SIC"=>"成都 重庆 宜宾 广元 万县",
            "YUE"=>"广州 韶关 汕头 海口",
            "PRC"=>"瓦窑堡 吴起 保安",
            "JAP"=>"东京 大连 京城 釜山 札幌 广岛",
            "USA"=>"华盛顿 纽约 旧金山 珍珠港 圣迭戈",
            "POL"=>"华沙 波兹南 卡托维兹 但泽 利沃夫 布列斯特",
            _=>"" };
        if(preferred!="") locations=preferred.Split(' ').Select(x=>Find(x,c.Tag))
            .Where(i=>i>0 && R(i).Control==c.Tag).Concat(locations).Distinct().ToList();
        int left=n.Divisions, index=0;
        int group=n.Divisions>=65?8:n.Divisions>=25?6:n.Divisions>=10?4:3;
        while(left>0)
        {
            int count=Math.Min(left,group);
            string type=index==0 && c.Tanks>550 ? "armor" :
                c.Tag is "ETH" or "PRC" || (c.Tag=="CHI" && index%3==0) ? "militia" :
                index==1 && c.Trucks>2000 ? "motor" : "infantry";
            var army=Raise(c,type,count,locations[index%locations.Count]);
            army.Strength=Range(.76,.98);
            army.Org=Range(.64,.94);
            army.Experience=c.Training*.48;
            left-=count;
            index++;
        }
    }

    public Army Raise(Country c,string kind,int count,int at)
    {
        int id=S.NextArmy++;
        var army=new Army { Id=id,Type=kind,Divisions=count,At=at,Name=$"第 {c.Armies.Count+1} {UnitName(kind)}军",
            Org=.55,Strength=1,Experience=c.Training*.28 };
        PlaceUnderCommand(c,army);
        c.Armies.Add(army);
        CargoChanged(c);
        return army;
    }

    public void Switch(string tag)
    {
        tag=tag.ToUpperInvariant();
        if(tag!="" && (!S.Countries.TryGetValue(tag,out var c) || !c.Active)) throw new ArgumentException("未找到可操作政权 "+tag);
        if(Player!=null) Player.Auto=true;
        S.Player=tag;
        if(Player!=null) Player.Auto=false;
    }

    private readonly Dictionary<string,List<int>> _areas=[];
    public IReadOnlyList<int> Lands(string tag) => _areas[tag];
    private void Reindex()
    {
        _nextWithdrawalCheck=0;
        _areas.Clear();
        foreach(var tag in S.Countries.Keys) _areas[tag]=[];
        for(int i=1;i<S.Regions.Length;i++) _areas[R(i).Control].Add(i);
        ResetTerritory();
    }

    private void Transfer(int id,string to,bool annex=false)
    {
        var p=R(id);
        if(annex && p.Owner!=to){p.Owner=to;S.Revision++;if(p.Control==to)p.Resistance=0;}
        if(p.Control==to) return;
        LoseColumns(C(p.Control),id,C(to));
        _areas[p.Control].Remove(id);
        var land=_areas[to];
        int k=land.BinarySearch(id);
        if(k<0) land.Insert(~k,id);
        ChangeHolder(id,C(to));p.Control=to;
        p.LastChange=D;
        p.Entrenchment=0;
        p.Resistance=p.Owner==to?0:Math.Max(6,p.Resistance);
        _networks.Clear();
        S.Revision++;
    }

    private void MonthlyRecord()
    {
        var record = new Month { Day=D,Wars=Fighting.Count(),Tension=S.Tension };
        foreach(var c in Active.Where(c=>c.Def.GreatPower || c.Tag==S.Player))
            record.Powers[c.Tag]=new Snapshot { Industry=(int)c.TotalFactories, Divisions=c.Divisions,
                Men=c.Fielded, Losses=c.Losses, Fuel=c.Fuel, Stability=c.Stability, Provinces=Lands(c.Tag).Count };
        S.History.Add(record);
        if(S.History.Count>360) S.History.RemoveAt(0);
    }

    private Simulation(GameState s)
    {
        S=s;
        foreach(string tag in LaterGovernments)
            if(!s.Countries.ContainsKey(tag))s.Countries.Add(tag,Unformed(Nations[tag]));
        if(s.Schema!=2 || s.Regions.Length!=Map.Length || s.Countries.Count!=Nations.Count)
            throw new InvalidDataException("存档版本或地图不匹配");
        if(!s.FiniteAmmo)
        {
            foreach(var side in s.Countries.Values)InitialMagazines(side);
            s.FiniteAmmo=true;
        }
        if(!s.LocalResources)
        {
            // In older campaigns completed programmes wrote flat bonuses
            // directly to the national base. Remove those entries once;
            // retain manual base edits and all existing stocks.
            foreach(var side in s.Countries.Values)
            {
                if(side.PreviousProgrammes?.Contains("heavy")==true)side.BaseSteel=Math.Max(0,side.BaseSteel-12);
                if(side.PreviousProgrammes?.Contains("oilfields")==true)side.BaseOil=Math.Max(0,side.BaseOil-5);
                if(side.PreviousProgrammes?.Contains("investment")==true)side.BaseRubber=Math.Max(0,side.BaseRubber-6);
            }
            s.LocalResources=true;
        }
        // Keep completed construction, manpower and inventories. The former
        // national queue charged 10 points up front for the active order.
        foreach(var side in s.Countries.Values)
        {
            if(!string.IsNullOrEmpty(side.PreviousOrder))side.Power=Math.Min(600,side.Power+10);
            side.PreviousOrder=null;side.PreviousProgrammes=null;
        }
        // AZOV was appended to the chart. Existing patrol fractions keep
        // their original indices and the new district starts unassigned.
        foreach(var c in s.Countries.Values)
            if(c.FleetShare.Length==Oceans.Waters.Length-1 && Oceans.Waters[^1].Code=="AZOV")
            {
                Array.Resize(ref c.FleetShare,Oceans.Waters.Length);
                foreach(var u in c.Armies)
                    if(u.Convoy is {} v && u.To>0 && u.To<Map.Length && v.Track.Length>0 &&
                        v.Track[^1]!=Oceans.Harbor[u.To] && Oceans.Harbor[u.To]>=0 &&
                        v.Zone>=0 && v.Zone<Oceans.Waters.Length)
                    {
                        v.Track=Shipping(0).Path(v.Zone,Oceans.Harbor[u.To]);u.Depart=s.Day;
                    }
            }
        foreach(var c in s.Countries.Values.Where(c=>c.Officers.Count==0))
        {
            Staff(c);
            foreach(var army in c.Armies)PlaceUnderCommand(c,army);
        }
        foreach(var c in s.Countries.Values.Where(c=>c.Popularity.Length==0))Politics(c);
        foreach(var e in s.Battles.Where(e=>e.Id==0))e.Id=s.NextBattle++;
        ValidateReferences();
        RestoreNewsIndex();
        Reindex();
        RestoreBelts();
        RestoreTrunks();
        if(!S.AdriaticPorts)
        {
            foreach(int i in Origins["ALB"])
                if(Map[i].Port && R(i).Port==0 && R(i).LastChange<0 && R(i).Damage==0)R(i).Port=ChartedPort(i);
            S.AdriaticPorts=true;
        }
        if(!s.CoalLedger)RestoreCoalSurvey();
        if(Active.Any(c=>c.FleetShare.Length==0))DeployFleets();
        foreach(var c in Active.Where(c=>c.Crews<0))
        {
            c.Crews=c.Def.Air;c.AirStations=Stations(c);
        }
        Validate();
    }

    public string Serialize() => JsonSerializer.Serialize(S,Json);
    public static Simulation Deserialize(string json)
    {
        try
        {
            var snapshot=JsonSerializer.Deserialize<GameState>(json,Json);
            return new Simulation(snapshot??throw new InvalidDataException("空存档"));
        }
        catch(Exception e) when(e is JsonException or KeyNotFoundException or ArgumentException or
            NullReferenceException or IndexOutOfRangeException or OverflowException)
        {
            throw new InvalidDataException("无法读取存档，数据缺失或已损坏",e);
        }
    }

    public void Save(string path)
    {
        ValidateReferences();Validate();
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        try
        {
            File.WriteAllText(temp,Serialize());
            File.Move(temp,path,true);
        }
        finally { if(File.Exists(temp)) File.Delete(temp); }
    }
    public static Simulation Load(string path) => Deserialize(File.ReadAllText(path));

    public void Validate()
    {
        void Require(bool good,string failure)
        {
            if(!good) throw new InvalidDataException(Today+" · "+failure);
        }
        Require(S.Player=="" || S.Countries.ContainsKey(S.Player),"玩家代号");
        Require(S.RandomState!=0 && S.Day>=0 && S.Day<=1000000 && S.Hour is >=0 and <24,"时间或随机状态");
        Require(S.Tension>=0 && S.Tension<=100,"紧张度");
        var ids=new HashSet<int>();
        foreach(var c in S.Countries.Values)
        {
            Require(Nations.ContainsKey(c.Tag),"国家数据");
            Require(ValidMix(c.Production) && c.MerchantShare is >=0 and <=100,c.Tag+" 生产比例");
            Require(c.Tooling.Length==4 && c.Tooling.All(x=>x is >=.5 and <=1),c.Tag+" 转产熟练度");
            Require(c.Conscription>=0 && c.Conscription<DraftRates.Length && c.Economy>=0 && c.Economy<EconomyNames.Length,c.Tag+" 法律");
            Require(c.Fuel>=-.01 && c.Reserves>=-.01 && c.Guns>=-.01 && c.Aircraft>=-.01 && c.Ships>=-.01,c.Tag+" 库存为负");
            Require(!c.Active || c.Capital>0 && c.Capital<Map.Length,c.Tag+" 首都");
            foreach(var t in c.Rivals)
                Require(c.Active && t!=c.Tag && C(t).Hostile(c.Tag) && Conflict(c.Tag,t)!=null,c.Tag+" 战争关系 "+t);
            foreach(var army in c.Armies)
                Require(ids.Add(army.Id) && army.At>0 && army.At<Map.Length && army.Divisions>0 &&
                    army.Strength>=0 && army.Strength<=1.0001 && army.Org>=0 && army.Org<=1.0001,c.Tag+" 部队 "+army.Id);
        }
        foreach(var w in Fighting)
            Require(C(w.A).Hostile(w.B) && C(w.B).Hostile(w.A),w.Reason+" 交战状态");
        foreach(var p in Map.Skip(1))
            Require(S.Countries.ContainsKey(R(p.Id).Owner) && S.Countries.ContainsKey(R(p.Id).Control) &&
                _areas[R(p.Id).Control].BinarySearch(p.Id)>=0,p.Name+" 控制权");
    }
}

