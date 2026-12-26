using IronFront.Core;
using static IronFront.Core.Catalog;
using System.Text.Json;

internal static class Vocabulary
{
    public static int Run(string[] args)
    {
        string folder=Directory.CreateTempSubdirectory("IronFront-commands-").FullName;
        int passed=0,aliases=0,failed=0;
        try
        {
            foreach(var entry in Desk.Book)
            {
                if(args.Length>1 && !args.Contains(entry.Topic) && !args.Contains(entry.Name))continue;
                var sim=new Simulation(1936,"GER");
                var desk=new Desk(sim,folder);
                try
                {
                    foreach(string alias in entry.Aliases)
                    {
                        if(Desk.Canonical(alias.ToUpperInvariant())!=entry.Name ||
                            !desk.Run("help "+alias).Message.Contains(entry.Example))throw new Exception("Alias "+alias);
                        aliases++;
                    }
                    var command=entry.Example;
                    if(Desk.Canonical(command.Split(' ')[0])!=entry.Name)throw new Exception("Example belongs to another command");
                    void Need(string line)
                    {
                        var answer=desk.Run(line);
                        if(!answer.Ok)throw new Exception("Setup "+line+" → "+answer.Message);
                    }
                    switch(entry.Name)
                    {
                        case "airdrop":case "restoregov":
                            Need("ai off");Need("declarewar GER YUG");
                            if(!sim.Annex(sim.C("GER"),sim.C("YUG"),"defeat").Ok)throw new Exception("Missing occupation");
                            foreach(int i in Origins["YUG"])sim.R(i).Resistance=42;
                            Need("step 7");Need("tag ENG");Need("declarewar ENG GER");Need("pp 160");
                            sim.C("ENG").Fuel=9000;sim.C("ENG").Guns=14000;sim.R(48).Airfield=3;
                            if(entry.Name=="restoregov")
                            {
                                var cache=sim.S.Resistance["YUG"];cache.Organization=55;
                                var bn=sim.C("ENG");
                                if(!sim.Reassign(bn,Origins["YUG"],false).Ok ||
                                    !sim.MoveNow(bn,bn.Armies[0],989).Ok)throw new Exception("Missing control");
                            }
                            break;
                        case "delay":Need("move 1 马格德堡");break;
                        case "negotiate":
                            Need("annex AUS");Need("allowdiplo on");Need("ally ITA");
                            Need("ally ROM");Need("declarewar ITA GRE");break;
                        case "portexit":Need("tag USA");Need("tp 48 纽约");break;
                        case "save":case "load":case "saves":Need("save east");break;
                        case "build":case "train":case "path":case "air":Need("tag CHI");break;
                        case "doctrine":Need("xp 20");break;
                        case "law":case "embargo":Need("tag USA");break;
                        case "cancel":case "prioritize":Need("build arms 柏林 2");break;
                        case "decide":
                            Need("rununtil decision 60");
                            command="decide "+sim.S.Choices.First().Id+" a";break;
                        case "merge":
                            Need("split 1");
                            command="merge 1 "+sim.Player!.Armies.Last().Id;break;
                        case "evacuate":Need("tag CHI");Need("declarewar JAP CHI");Need("coordinate JAP");break;
                        case "retiretemplate":case "refit":
                            Need("design 轻步兵 7 0 0 0 0");break;
                        case "coordinate":Need("tag CHI");Need("declarewar JAP CHI");break;
                        case "assist":case "recall":
                            Need("tag SIC");Need("declarewar JAP CHI");Need("coordinate JAP");
                            if(entry.Name=="recall")Need("assist all CHI JAP 武汉");break;
                        case "requestforces":Need("allowdiplo on");Need("ally AUS");Need("declarewar ITA GER");break;
                        case "ally":case "access":case "pact":case "declare":Need("allowdiplo on");break;
                        case "peace":Need("tag ETH");Need("allowdiplo on");break;
                        case "support":case "odds":case "breakoff":case "lineup":case "rotation":case "battleair":case "combatdays":case "tactics":case "tactic":
                            Need("declarewar GER POL");Need("tp 1 6539");
                            if(entry.Name is "breakoff" or "lineup" or "rotation" or "battleair" or "combatdays" or "tactic" or "tactics"){Need("attack 1 但泽");Need("step 1");}
                            break;
                        case "fallback":
                            Need("declarewar GER POL");Need("tp 1 2108");
                            foreach(int id in Map[2108].Adjacent.Where(i=>i!=sim.Player!.Capital))
                                Need($"setcontroller POL {id}");
                            break;
                        case "attack":Need("declarewar GER POL");break;
                        case "land":Need("declarewar GER ENG");Need("tp 4 汉堡");break;
                        case "rejoin":Need("plan 1 华沙");Need("order 1 hold");break;
                        case "operation":Need("plan 1 华沙");break;
                        case "retarget":case "phase":Need("offensive 1 波兹南");break;
                        case "reshape":case "fillline":Need("borderplan 1 POL 2115");break;
                        case "execute":Need("front 1 汉堡");break;
                        case "release":Need("annex LUX");break;
                        case "unclip":Need("clip 1");break;
                        case "promote":Need("gain_xp 1 100");break;
                        case "reform":Need("add_popularity d 62");break;
                        case "revokeaccess":Need("allowaccess GER ITA");break;
                        case "remove_from_faction":Need("add_to_faction ITA GER");break;
                        case "create_faction":Need("leave");break;
                        case "repair":Need("damage 北平 70");break;
                    }
                    var response=desk.Run(command);
                    if(!response.Ok)throw new Exception(command+" → "+response.Message);
                    _=JsonSerializer.Serialize(response.Data,Simulation.Json);
                    desk.Game.Validate();
                    if(entry.Name is "preview" or "setcontroller" or "spawn" or "free" or "teleport" or "set_ruling_party" or "group" or "add_core" or "ability")
                    {
                        var save=desk.Game.Serialize();
                        if(Simulation.Deserialize(save).Serialize()!=save)throw new Exception("Save changed in "+entry.Name);
                    }
                    passed++;
                }
                catch(Exception e)
                {
                    failed++;
                    Console.WriteLine("FAIL "+entry.Name+"   "+e.Message);
                }
                if((passed+failed)%30==0)Console.WriteLine($"Checked {passed+failed} · failures {failed}");
            }
            Console.WriteLine($"Commands {passed} passed, {failed} failed · {aliases} aliases");
            return failed==0?0:1;
        }
        finally{Directory.Delete(folder,true);}
    }
}
