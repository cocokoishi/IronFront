using System.Globalization;
using System.Text;
using System.Text.Json;

namespace IronFront.Core;

/// <summary>Read-only scenario definitions shared by every simulation instance.</summary>
public static class Catalog
{
    public const int Width = 8192, Height = 4608;
    public static readonly DateOnly Epoch = new(1936, 1, 1);
    public static readonly Dictionary<string, Nation> Nations = Rows("Nations")
        .Select(x => new Nation(x)).ToDictionary(x => x.Tag);
    public static readonly Place[] Map = LoadMap();
    public static readonly Place[] Hubs = Array.FindAll(Map,p=>p.IsHub);
    public static readonly Place[] Ports = Array.FindAll(Map,p=>p.Port);
    public static readonly Dictionary<int,int[]> Catchments = Map.Skip(1).GroupBy(p=>p.Hub)
        .ToDictionary(g=>g.Key,g=>g.Select(p=>p.Id).ToArray());
    public static readonly Dictionary<int,int[]> Districts = Map.Skip(1).GroupBy(p=>p.District)
        .ToDictionary(g=>g.Key,g=>g.Select(p=>p.Id).ToArray());
    public static readonly Dictionary<string, int> Capitals = Map.Where(p => p.Capital)
        .ToDictionary(p => p.Tag, p => p.Id);
    public static readonly Dictionary<string, int[]> Origins = Nations.Keys.ToDictionary(
        tag => tag, tag => Map.Where(p => p.Tag == tag).Select(p => p.Id).ToArray());

    public static readonly Yield[] Deposits = ResourceMap.Load();
    public static readonly Corridor[] Corridors = Corridor.Load();
    public static readonly Corridor[][] Departures = Corridor.Index(Corridors,true);
    public static readonly Corridor[][] Junctions = Corridor.Index(Corridors,false);

    public static string Text(string file)
    {
        using var input = typeof(Catalog).Assembly.GetManifestResourceStream(file)
            ?? throw new FileNotFoundException("找不到内嵌资料 " + file);
        using var reader = new StreamReader(input, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    public static IEnumerable<string[]> Rows(string name) =>
        Text(name + ".psv").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Where(line => !line.StartsWith('#')).Select(line => line.Split('|'));

    private static Place[] LoadMap()
    {
        var map = JsonSerializer.Deserialize<Place[]>(Text("Atlas.json"))!;
        Dictionary<string,int> provinceIds=[];
        for (int id = 0; id < map.Length; id++)
        {
            var p = map[id];
            p.Id = id;
            if (id == 0) continue;
            if(p.Province!="")
            {
                if(!provinceIds.TryGetValue(p.Province,out int group))
                    provinceIds[p.Province]=group=32768+provinceIds.Count;
                p.District=group;
            }
            else p.District=p.Hub;
            if (!Nations.ContainsKey(p.Tag) || p.Hub<=0 || p.Hub>=map.Length ||
                map[p.Hub].Hub!=p.Hub || !p.Adjacent.All(b => map[b].Adjacent.Contains(id)))
                throw new InvalidDataException("无效的地形网络 " + p.Name);
        }
        return map;
    }

    public static int Find(string text, string prefer = "")
    {
        if (int.TryParse(text.TrimStart('#'), out int id)) return id > 0 && id < Map.Length ? id : 0;
        if (Capitals.TryGetValue(text.ToUpperInvariant(), out int at)) return at;
        if (text.Contains('/'))
        {
            var parts = text.Split('/', 2);
            prefer = parts[0].ToUpperInvariant();
            text = parts[1];
        }
        text=text switch {
            "都拉斯" or "Durrës" or "Durres"=>"地拉那","地拉那·南港"=>"地拉那",
            "萨兰达·西北" or "Vlore"=>"弗洛勒","梅梅尔" or "Memel"=>"克莱佩达",
            "北京"=>"北平","汉口"=>"武汉","石门"=>"石家庄","沈阳"=>"奉天",
            "关东州"=>"大连","新京"=>"长春","乌鲁木齐"=>"迪化","呼和浩特"=>"归绥",
            "通州"=>"通县","宛平"=>"卢沟桥","张家口市"=>"张家口","首尔"=>"京城",
            "伏尔加格勒"=>"斯大林格勒","圣彼得堡"=>"列宁格勒",_=>text
        };
        if (prefer.Length > 0)
        {
            var p = Array.Find(Map, p => p.Tag == prefer && p.Name == text);
            if (p != null) return p.Id;
        }
        return Array.Find(Map, p => p.Name == text)?.Id ?? 0;
    }

    public static string Name(string tag) => Nations.GetValueOrDefault(tag)?.Name ?? (tag == "" ? "观察者" : tag);

    public static double Distance(int a, int b) => Map[a].Distance(Map[b]);
    public static double Limit(double x, double low = 0, double high = 1) => Math.Clamp(x, low, high);
    public static string Format(int day) => Epoch.AddDays(day).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public static string Format(int day,int hour)=>Format(day)+$" {hour:00}:00";
    public static int HourIndex(string stamp)
    {
        string[] parts=stamp.Trim().Split(['T','t',' '],StringSplitOptions.RemoveEmptyEntries);
        if(parts.Length is <1 or >2)throw new FormatException("时间格式为 YYYY-MM-DD HH:00");
        int day=Day(parts[0]),hour=0;
        if(parts.Length==2)
        {
            var clock=parts[1].Split(':');
            if(clock.Length>2 || clock.Length==2 && clock[1]!="00" ||
                clock[0].Length>2 || !int.TryParse(clock[0],NumberStyles.None,CultureInfo.InvariantCulture,out hour) || hour>23)
                throw new FormatException("请指定 00 至 23 的整点");
        }
        return day*24+hour;
    }
    public static string Elapsed(int hours)=>hours%24==0?$"{hours/24} 天":
        hours<24?$"{hours} 小时":$"{hours/24} 天 {hours%24} 小时";
    public static int Day(string date) => DateOnly.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture).DayNumber - Epoch.DayNumber;
}

public sealed class Place
{
    public int Id;
    public int Hub { get; set; }
    public int District;
    public string Province { get; set; } = "";
    public bool IsHub=>Id!=0 && Id==Hub;
    public string DistrictName=>Province!=""?Province:Catalog.Map[Hub].Name+"地区";
    public bool Coastal=>Flags.Contains('b');
    public string Tag { get; set; } = "";
    public string Name { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
    public int Value { get; set; }
    public string Flags { get; set; } = "";
    public int Area { get; set; }
    public string Terrain { get; set; } = "海域";
    public int[] Adjacent { get; set; } = [];
    public bool Port => Flags.Contains('p');
    public bool Capital => Flags.Contains('c');
    public bool River => Rivers.At(Id).Count>0;
    public double Longitude => X * 360.0 / Catalog.Width - 180;
    public double Latitude => 84 - Y / 32.0;
    public double Difficulty => Terrain switch { "山地" => 1.48, "丘陵" => 1.19, "丛林" => 1.42, "森林" => 1.25, "沙漠" => 1.16, _ => 1 };
    public double Distance(Place b)
    {
        double dx = Math.Abs(Longitude - b.Longitude);
        dx = Math.Min(dx,360-dx) * Math.Cos((Latitude + b.Latitude) * Math.PI / 360);
        double dy = Latitude - b.Latitude;
        return Math.Sqrt(dx * dx + dy * dy) * 111.2;
    }
}

public sealed class Nation(string[] row)
{
    public readonly string Tag = row[0], Name = row[1], Capital = row[2], Color = row[5],
        Government = row[6], Bloc = row[7] == "无" ? "" : row[7], Doctrine = row[18];
    public readonly double Population = double.Parse(row[8], CultureInfo.InvariantCulture);
    public readonly int Civil = int.Parse(row[9]), Arms = int.Parse(row[10]), Docks = int.Parse(row[11]),
        Divisions = int.Parse(row[12]), Air = int.Parse(row[13]), Fleet = int.Parse(row[14]),
        Oil = int.Parse(row[15]), Steel = int.Parse(row[16]), Rubber = int.Parse(row[17]), Coal = int.Parse(row[19]);
    public bool GreatPower => Tag is "GER" or "SOV" or "FRA" or "ITA" or "JAP" or "CHI" or "USA" or "ENG";
    public bool Expansionist => Tag is "GER" or "ITA" or "JAP" or "SPA";
}

