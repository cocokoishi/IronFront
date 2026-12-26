using System.IO.Compression;
using static IronFront.Core.Catalog;

namespace IronFront.Core;

public sealed record Opening(string Key,string Title,string Attacker,string Defender,string[] Cities,int Photo,
    string Push,string Hold)
{
    public int Day { get; init; }
    public int AttackingDivisions { get; init; }
    public int DefendingDivisions { get; init; }
    public int Seed { get; init; }
    public string Date=>Format(Day);
    public string Brief(string side)=>side==Attacker?Push:Hold;
}

public sealed partial class Simulation
{
    // Archived observer positions have no deadlines, AI overrides or
    // events of their own. The full world resumes from this exact hour.
    public static IReadOnlyList<Opening> Openings=>OpeningLibrary.Items;
    private static class OpeningLibrary
    {
        internal static readonly Opening[] Items=Read();
        private static Opening[] Read()
        {
            Opening[] entries=[
                new("north","平津战局","JAP","CHI",["北平","天津","保定"],28,
                    "从冀东进入平津。拿下铁路枢纽前，别让进攻部队远离补给。",
                    "北平和天津相互支援。预备队赶到前，守住南下保定的道路。"),
                new("poland","波兰战役","GER","POL",["波兹南","罗兹","华沙"],2,
                    "以步兵牵制正面，机动部队从侧翼向罗兹和华沙推进。",
                    "保护波兹南突出部的两翼。若敌军绕到侧后，从罗兹向华沙逐次收缩。"),
                new("lowlands","低地攻防","GER","BEL",["列日","布鲁塞尔","安特卫普"],3,
                    "有限的渡口会限制兵力展开。从另一条道路调来侧击部队。",
                    "守住列日通往布鲁塞尔的路口。确保安特卫普仍有向外运输的通道。"),
                new("east","东线开战","GER","SOV",["明斯克","斯摩棱斯克","莫斯科"],8,
                    "沿通往明斯克的铁路推进。检查油料和翼侧，避免长距离穿插被截断。",
                    "部队需要时间才能到位。保护后方铁路，保留能向突破口反击的机动兵力。")
            ];
            var index=Rows("Openings.Index").ToDictionary(row=>row[0]);
            return entries.Select(e=>
            {
                var data=index[e.Key];
                return e with{Day=int.Parse(data[1]),AttackingDivisions=int.Parse(data[2]),
                    DefendingDivisions=int.Parse(data[3]),Seed=int.Parse(data[4])};
            }).ToArray();
        }
    }

    public static Simulation ReadOpening(string key)
    {
        var entry=Openings.FirstOrDefault(e=>e.Key==key)??throw new ArgumentException("未知战局，请用 opening list 查看");
        using var data=typeof(Simulation).Assembly.GetManifestResourceStream($"Openings.{entry.Key}.br")
            ?? throw new InvalidDataException("缺少战局文件 "+entry.Key);
        using var packed=new BrotliStream(data,CompressionMode.Decompress);
        using var reader=new StreamReader(packed);
        var world=Deserialize(reader.ReadToEnd());
        if(world.D!=entry.Day || world.S.Seed!=entry.Seed || world.Hour!=0 || world.S.Player!="" ||
            world.Conflict(entry.Attacker,entry.Defender)==null || world.S.Exercise!=null ||
            world.C(entry.Attacker).Divisions!=entry.AttackingDivisions ||
            world.C(entry.Defender).Divisions!=entry.DefendingDivisions)
            throw new InvalidDataException("战局目录与推演存档不一致");
        return world;
    }
}
