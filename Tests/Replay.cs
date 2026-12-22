using IronFront.Core;
using static IronFront.Core.Catalog;
using static System.Console;

internal static class Replay
{
    internal static void DamagedSaves()
    {
        var dir=Directory.CreateTempSubdirectory("if-save-");
        try
        {
            var original=new Simulation(13,"CHI");
            var desk=new Desk(original,dir.FullName);
            var path=desk.PathFor("战役_1936");
            if(!desk.Run("save 战役_1936").Ok)throw new Exception("Save rejected");
            string good=File.ReadAllText(path);
            var edited=Simulation.Deserialize(good);
            edited.C("CHI").Armies[0].Route.Add(Map.Length+1);
            try {edited.Save(path);throw new Exception("Invalid route accepted");}
            catch(InvalidDataException){}
            if(File.ReadAllText(path)!=good || dir.GetFiles().Length!=1)
                throw new Exception("A failed write damaged the existing slot");
            WriteLine("PASS  Existing slot and temporary file cleanup on write failure");
            var corrupt=desk.PathFor("other");
            var empty=Simulation.Deserialize(good);empty.S.Countries.Remove("ENG");
            var missing=Simulation.Deserialize(good);missing.S.Regions[1]=null!;
            var badTech=Simulation.Deserialize(good);badTech.C("GER").Studies.Add(new Study{Id="?"});
            foreach(string payload in new[]{"null","{","{}",edited.Serialize(),empty.Serialize(),missing.Serialize(),badTech.Serialize()})
            {
                File.WriteAllText(corrupt,payload);
                if(desk.Run("load other").Ok || desk.Game!=original || desk.Game.Serialize()!=good)
                    throw new Exception("Broken slot replaced the live scenario");
            }
            if(desk.Run("save ../escaped").Ok || desk.Run("load ../../escaped").Ok)
                throw new Exception("Slot path traversal accepted");
            WriteLine("PASS  Reject incomplete, truncated, inconsistent and out-of-folder saves");
            if(!desk.Run("load 战役_1936").Ok || desk.Game.Serialize()!=good || desk.Game==original)
                throw new Exception("UTF-8 slot did not restore");
            WriteLine("PASS  Named save restores the entire game state");
        }
        finally {dir.Delete(true);}
    }

    internal static void CampaignReplay(int seed)
    {
        var run=new Simulation(seed);
        var slot=Directory.CreateTempSubdirectory("if-replay-");
        string name=Path.Combine(slot.FullName,"roundtrip.save.json");
        try
        {
            int end=Day("1948-01-01");
            int saves=0,activeFights=0;
            while(run.D<end)
            {
                run.Advance(Math.Min(97,end-run.D));
                run.Save(name);
                run=Simulation.Load(name);
                saves++;activeFights+=run.S.Battles.Count;
            }
            var direct=new Simulation(seed);
            direct.Advance(end);
            string a=direct.Serialize(), b=run.Serialize();
            if(a!=b)
            {
                int first=0;
                while(first<Math.Min(a.Length,b.Length) && a[first]==b[first])first++;
                throw new Exception($"Divergence at offset {first} after {saves} save/load cycles");
            }
            if(activeFights==0)throw new Exception("No battle was present at any checkpoint");
            WriteLine($"PASS  {seed} · {end} days · {saves} complete save cycles · {activeFights} ongoing battle snapshots · identical final JSON");
        }
        finally {slot.Delete(true);}
    }
}
