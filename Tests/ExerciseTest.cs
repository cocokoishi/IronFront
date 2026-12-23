using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class ExerciseTest
{
    internal static void Verify(Action<bool,string> check)
    {
        var desk=new Desk(new Simulation(1936,"GER"));
        foreach(var key in Simulation.Exercises.Keys)
        {
            check(desk.Run("exercise "+key).Ok && desk.Run("exercise status").Ok,
                $"{key} lesson can be selected and inspected through the shared desk");
            var game=desk.Game;var ex=game.S.Exercise!;
            var baseline=Simulation.Deserialize(game.Serialize());
            Act(desk,ex);
            game.Advance(1);
            var fromSave=Simulation.Deserialize(game.Serialize());
            game.Advance(ex.Until);fromSave.Advance(ex.Until);
            baseline.Advance(ex.Until);
            check(ex.Passed && ex.Bonus && baseline.S.Exercise is {Finished:true,Passed:false} &&
                game.Serialize()==fromSave.Serialize(),$"{key} responds to field orders and resumes mid-exercise");
        }
    }
    public static void Report(string[] args)
    {
        foreach(int seed in args.Length<2?[1936]:args.Skip(1).Select(int.Parse).ToArray())
        foreach(string key in Simulation.Exercises.Keys)
        foreach(bool act in new[]{true,false})
        {
            var demo=Simulation.Practice(key,seed);
            var drill=demo.S.Exercise!;
            var own=demo.C(drill.Side);var other=demo.C(drill.Enemy);
            var desk=new Desk(demo);
            if(act)Act(desk,drill);
            demo.Advance(drill.Until);
            demo.Validate();
            string text=string.Join(",",demo.S.BattleReports.Where(b=>b.Involves(drill.Side)).TakeLast(5)
                .Select(b=>$"{Map[b.To].Name} {b.Outcome}"));
            Console.WriteLine($"{seed} {key} {(act?"act":"idle")} {drill.Result} day{drill.End} bonus{drill.Bonus} loss{own.Losses:0}/{other.Losses:0}  {text}");
            if(Simulation.Deserialize(demo.Serialize()).Serialize()!=demo.Serialize())throw new Exception("Round trip "+key);
        }
    }
    internal static void Act(Desk desk,FieldExercise d)
    {
        string[] commands=d.Key switch {
            "assault"=>[$"attack {d.Lead} {d.Goal}",$"support {d.Support} {d.Goal}"],
            "defense"=>[$"move {d.Support} {d.Goal}",$"move {d.Reserve} {d.Goal}",$"ability {desk.Game.C(d.Side).Armies.Single(u=>u.Id==d.Lead).Leader} stand"],
            "channel"=>["navy escort 敦刻尔克","step 1",$"breakoff {d.Goal} 多佛"],
            _=>[$"thrust {d.Lead},{d.Support},{d.Reserve} {d.Goal}","operation 1 run"]
        };
        foreach(var line in commands)
        {
            var sent=desk.Run(line);
            if(!sent.Ok)throw new Exception(line+" → "+sent.Message);
        }
    }
}
