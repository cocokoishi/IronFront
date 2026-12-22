using IronFront.Core;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;

// Capture each daily state for byte-for-byte replay and performance comparisons.
// File I/O and serialization are excluded from both cost counters.
internal static class DailyTrace
{
    public static void Run(string[] args)
    {
        int seed=args.Length>1?int.Parse(args[1]):1936;
        int days=args.Length>2?int.Parse(args[2]):4383;
        if(days is <1 or >36525)throw new ArgumentOutOfRangeException(nameof(days));
        var game=new Simulation(seed);
        bool detailed=args.FirstOrDefault()=="trace";
        long ticks=0,allocated=0;
        using var bytes=new MemoryStream(8_000_000);
        for(int i=0;i<days;i++)
        {
            long before=GC.GetAllocatedBytesForCurrentThread(),start=Stopwatch.GetTimestamp();
            game.Advance(1);
            ticks+=Stopwatch.GetTimestamp()-start;
            allocated+=GC.GetAllocatedBytesForCurrentThread()-before;
            if(!detailed && i+1!=days)continue;
            bytes.SetLength(0);bytes.Position=0;
            JsonSerializer.Serialize(bytes,game.S,Simulation.Json);
            var fingerprint=SHA256.HashData(bytes.GetBuffer().AsSpan(0,(int)bytes.Length));
            Console.WriteLine($"{game.D} {game.S.RandomState} {Convert.ToHexString(fingerprint)}");
        }
        game.Validate();
        Console.Error.WriteLine($"Days {days} · simulation time {ticks/(double)Stopwatch.Frequency:F3}s · allocated {allocated/1e6:F1} MB");
    }
}
