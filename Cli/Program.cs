using IronFront.Core;
using System.Text;
using System.Text.Json;
using System.Globalization;

Console.InputEncoding = new UTF8Encoding(false);
Console.OutputEncoding = new UTF8Encoding(false);
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
bool json=args.Contains("--json") || args.Contains("--jsonl");
bool verbose=args.Contains("--verbose");
int seed=1936;
string? tag=null, load=null, save=null, start=null, folder=null, opening=null;
bool staff=true;
var list=new List<string>();
try
{
    for(int i=0;i<args.Length;i++)
    {
        string Value()=>++i<args.Length?args[i]:throw new ArgumentException("缺少参数");
        switch(args[i])
        {
            case "--version" or "-V":
                Console.WriteLine("IronFront v"+System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(typeof(Simulation).Assembly)!.InformationalVersion.Split('+')[0]);
                return 0;
            case "--seed": seed=int.Parse(Value());break;
            case "--country" or "--tag": tag=Value();break;
            case "--observe": tag="";break;
            case "--start": start=Value();break;
            case "--opening": opening=Value().ToLowerInvariant();break;
            case "--manual": staff=false;break;
            case "--load": load=Value();break;
            case "--save": save=Value();break;
            case "--saves": folder=Value();break;
            case "--hours": list.Add("hour "+Value());break;
            case "--days": list.Add("step "+Value());break;
            case "--script": list.AddRange(File.ReadLines(Value()));break;
            case "--json" or "--jsonl" or "--verbose":break;
            case "-c" or "--command":list.Add(Value());break;
            case "--help" or "-h":
                Console.WriteLine("""
                IronFront · 铁锋     Godot 4 / C#  大战略推演
                ./ironfront [--seed 1936] [--tag GER|--observe] [--start 1941-06-01T09:00]
                            [--opening north|poland|lowlands|east] [--manual]
                            [--load file] [--save file] [--saves folder]
                            [-c "status"] [-c "step 30"] [--days 365] [--hours 6] [--script file]
                            [--json | --jsonl] [--verbose] [--version]
                无 -c / --script 时读取标准输入，输入 help 查看命令，quit 退出。
                JSONL 模式每条请求返回一行 JSON。可发送纯文本命令，或 {"id":1,"command":"status"}。
                """);return 0;
            default:
                if(args[i].StartsWith('-'))throw new ArgumentException("未知选项 "+args[i]);
                list.Add(string.Join(' ',args.Skip(i)));i=args.Length;break;
        }
    }
    if(opening!=null && (load!=null || start!=null || args.Contains("--seed")))
        throw new ArgumentException("--opening 使用存档中的时间和种子，不能和 --load、--start 或 --seed 一起使用");
    if(!staff && opening==null)throw new ArgumentException("--manual 仅用于 --opening");
    var campaign=opening!=null?Simulation.StartOpening(opening,tag,staff):load==null?new Simulation(seed):Simulation.Load(load);
    if(start!=null)
    {
        campaign.Switch("");
        campaign.AdvanceHours(Catalog.HourIndex(start)-campaign.TotalHours);
    }
    if(opening==null && tag!=null)campaign.Switch(tag);
    var desk=new Desk(campaign,folder);
    bool interactive=list.Count==0 && !Console.IsInputRedirected && !json;
    if(interactive)
    {
        Console.WriteLine("IRONFRONT   /   铁锋     输入 help 查看指令，quit 退出");
        Console.WriteLine(desk.Run("status").Message);
    }
    int errors=0;
    bool Execute(string line)
    {
        if(string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith('#'))return true;
        string command=line.Trim();
        JsonElement? id=null;
        Reply result;
        bool leaving=false;
        try
        {
            if(command.StartsWith('{'))
            {
                using var packet=JsonDocument.Parse(command);
                if(packet.RootElement.TryGetProperty("id",out var token))id=token.Clone();
                if(!packet.RootElement.TryGetProperty("command",out var content)||content.ValueKind!=JsonValueKind.String)
                    throw new JsonException("请求必须包含 command 字符串");
                command=content.GetString()!.Trim();
            }
            leaving=command is "exit" or "quit";
            result=leaving?Reply.Yes("退出推演"):desk.Run(command);
        }
        catch(JsonException ex){result=Reply.No(ex.Message);}
        if(!result.Ok)errors++;
        var sim=desk.Game;
        if(json)
            Console.WriteLine(JsonSerializer.Serialize(new{id,ok=result.Ok,day=sim.D,date=sim.Today,hour=sim.Hour,timestamp=sim.Timestamp,tag=sim.S.Player,
                message=result.Message,data=result.Data},Simulation.Json));
        else
        {
            if(!leaving)Console.WriteLine((result.Ok?"":"! ")+result.Message);
            if((verbose || command=="state") && result.Data!=null)
                Console.WriteLine(JsonSerializer.Serialize(result.Data,Simulation.Json));
        }
        return !leaving;
    }
    if(list.Count>0)
    {
        foreach(var line in list)if(!Execute(line))break;
    }
    else while(true)
    {
        if(interactive)Console.Write($"{desk.Game.Timestamp} [{(desk.Game.S.Player==""?"OBS":desk.Game.S.Player)}] > ");
        var line=Console.ReadLine();if(line==null || !Execute(line))break;
    }
    if(save!=null)desk.Game.Save(save);
    return list.Count>0 && errors>0?1:0;
}
catch(Exception ex)
{
    Console.Error.WriteLine("IronFront · "+ex.Message);
    return 2;
}

