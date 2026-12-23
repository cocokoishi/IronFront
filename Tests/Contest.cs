using IronFront.Core;
using static IronFront.Core.Catalog;

internal static class Contest
{
    // Track repeated fighting at a single junction. The experiment observes
    // the live campaign and never directs a formation.
    public static int Run(string[] args)
    {
        var sim=Simulation.Load(args[1]);
        int tile=Find(args[2]);
        int until=Day(args[3]);
        if(tile<=0 || until<sim.D)return 2;
        int start=Array.IndexOf(args,"--from");
        int since=start<0?sim.D:Day(args[start+1]);
        int previous=0,changes=0,noGarrison=0,bloodless=0,days=0,vacant=0;
        string owner=sim.Controller(tile).Tag;
        var link=Map[tile].Adjacent;
        var occupiedBy=new Dictionary<string,int>();
        string Group(Army u)=>$"#{u.Id}×{u.Divisions} {u.Type} o{u.Org:0.00} s{u.Supply:0.00} {u.Duty}"+
            (u.Route.Count>0?"→"+Map[u.Route[^1]].Name:"");
        while(sim.D<until && sim.S.EndDay<0)
        {
            sim.Advance(1);
            var here=sim.Controller(tile);
            if(sim.D<since){owner=here.Tag;continue;}
            occupiedBy[here.Tag]=occupiedBy.GetValueOrDefault(here.Tag)+1;
            var at=here.Armies.Where(a=>a.At==tile).ToArray();
            var incoming=here.Armies.Where(u=>u.Route.LastOrDefault()==tile && u.At!=tile).ToArray();
            var e=sim.S.Battles.FirstOrDefault(e=>e.To==tile);
            var last=sim.S.BattleReports.LastOrDefault(e=>e.Finish==sim.D && e.To==tile);
            bool changed=here.Tag!=owner;
            if(changed)
            {
                changes++;
                if(last?.Garrison.Divisions==0)noGarrison++;
                if(last!=null && last.LossA+last.LossB==0)bloodless++;
                owner=here.Tag;
            }
            if(e!=null || last!=null)days++;
            if(at.Length==0)vacant++;
            if(e!=null && e.Begin==sim.D || last!=null || changed || args.Contains("--daily") ||
                sim.D==since || previous!=at.Sum(u=>u.Id))
            {
                var battle=e??last;
                string fight=battle==null?"":$"{battle.Attacker} from {Map[battle.From].Name} {battle.Directions} axes "+
                    $"{battle.Assault.Divisions}/{battle.Garrison.Divisions} div {battle.Attack:0}/{battle.Defense:0} loss "+
                    $"{battle.LossA:0}/{battle.LossB:0} {battle.Progress:0.00} {battle.Outcome} {battle.Reason}";
                var adjacent=link.Count(i=>sim.Controller(i)==here);
                Console.WriteLine($"{(changed?"!":" ")}{sim.Today} {owner} {adjacent}/{link.Length} {fight} | "+
                    $"{string.Join("; ",at.Select(Group))} | inbound {incoming.Sum(u=>u.Divisions)}");
            }
            previous=at.Sum(u=>u.Id);
        }
        Console.WriteLine($"{Map[tile].Name} · {changes} changes · {noGarrison} undefended on last day · {bloodless} bloodless · {vacant} vacant days · {days} contested days · "+
            string.Join(" ",occupiedBy.Select(k=>k.Key+"="+k.Value)));
        sim.Validate();
        int save=Array.IndexOf(args,"--save");
        if(save>=0)sim.Save(args[save+1]);
        return 0;
    }
}
