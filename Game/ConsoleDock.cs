using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
using System.Globalization;

namespace IronFront.Game;

public partial class IronFront
{
    private readonly List<string> _transcript=[];
    private int _scrollback,_indexTop,_cycle=-1;
    private string[] _completions=[];
    private string _topic="入门",_typed="",_lastCandidate="";
    private bool _debugFps,_instantMove,_library;
    private string _draft="";
    private const int ConsoleRows=11;
    private static bool ConsoleToggle(InputEventKey key)=>key.Keycode is Key.Quoteleft or Key.Asciitilde ||
        key.PhysicalKeycode==Key.Quoteleft || key.Unicode is 96 or 126;
    private void OpenLibrary()
    {
        _library=!_library;_indexTop=0;_input.GrabFocus();RequestInterface();
    }
    private static readonly CommandInfo[] LensCommands=[
        new("goto","视角","goto 地块","定位城市、首都或地块","goto 卢沟桥",["center_on"]),
        new("mapmode","视角","mapmode 编号或名称","切换图层，0 至 8","mapmode 补给",["mode"]),
        new("zoom","视角","zoom 倍率","设置近远比例，0.197 至 16","zoom 9",[]),
        new("tilt","视角","tilt 角度","相机俯仰角，30 至 89 度","tilt 38",[]),
        new("rotate","视角","rotate 角度","转动相机观察方向","rotate 40",["yaw"]),
        new("speed","视角","speed 1-5","退出控制台后按指定速度推演","speed 2",[]),
        new("pause","视角","pause","切换游戏暂停状态","pause",[]),
        new("fps","视角","fps","同时显示帧率与实际推演速度","fps",[]),
        new("clear","视角","clear","清空控制台的输出历史","clear",["cls"]),
        new("resetview","视角","resetview","返回首都并重置镜头","resetview",[])
    ];
    private static readonly string[] Shelves=[..Desk.Topics.Keys,"视角"];
    private static CommandInfo? LocalCommand(string key)=>LensCommands.FirstOrDefault(c=>c.Name==key || c.Aliases.Contains(key));
    private static string[] ConsoleWords(string text)=>text.Split(' ',StringSplitOptions.RemoveEmptyEntries);

    private void EditLine(string text,bool user=true)
    {
        _input.Text=text;_input.CaretColumn=text.Length;_input.GrabFocus();
        if(user)LineEdited(text);
        else RequestInterface();
    }
    private void LineEdited(string text)
    {
        _cycle=-1;_completions=[];_indexTop=0;
        if(_modal=="countries")_navigated=0;
        if(_modal=="console")RequestInterface();else RequestRedraw();
    }
    private void AddTranscript(string content)
    {
        foreach(string row in content.Replace("\r","").Split('\n'))
        {
            if(row.Length==0){_transcript.Add("");continue;}
            for(int i=0;i<row.Length;)
            {
                int max=Math.Min(76,row.Length-i);
                if(Measure(_zh,16,row.Substring(i,max))>570)
                {
                    int min=1;
                    while(min<max)
                    {
                        int mid=(min+max+1)/2;
                        if(Measure(_zh,16,row.Substring(i,mid))<=570)min=mid;else max=mid-1;
                    }
                }
                _transcript.Add(row.Substring(i,max));i+=max;
            }
        }
        if(_transcript.Count>750)_transcript.RemoveRange(0,_transcript.Count-750);
        _scrollback=0;
    }
    private void Welcome()
    {
        _library=false;
        if(_transcript.Count==0 && _history.Count==0)
            AddTranscript("help 查询命令    ·    ↑ ↓ 历史    ·    Tab 补全    ·    F1 目录");
    }
    private string[] Picks(string input)
    {
        if(!input.Contains(' '))
            return _desk.Complete(input,100).Concat(LensCommands.Select(t=>t.Name).Where(k=>k.StartsWith(input,StringComparison.OrdinalIgnoreCase))).ToArray();
        var first=input.Split(' ')[0].ToLowerInvariant();
        if(first=="mapmode")return WarTable.Modes.Select(m=>"mapmode "+m).Where(m=>m.StartsWith(input)).ToArray();
        if(first=="goto")return _desk.Complete("tile "+input[5..]).Select(opt=>"goto "+opt[5..]).ToArray();
        return _desk.Complete(input,100);
    }
    private bool ConsoleKey(InputEventKey e)
    {
        if(ConsoleToggle(e)){if(!e.Echo)Close();return true;}
        if(e.Keycode==Key.F1){if(!e.Echo)OpenLibrary();return true;}
        if(e.Keycode==Key.Escape && _library){OpenLibrary();return true;}
        if(e.Keycode==Key.Tab)
        {
            if(_cycle<0 || _input.Text!=_lastCandidate)
            {
                _completions=Picks(_input.Text.TrimStart());_cycle=-1;
            }
            if(_completions.Length==0)return true;
            int direction=e.ShiftPressed?-1:1;
            if(_cycle==-1 && e.ShiftPressed)_cycle=0;
            _cycle=(_cycle+direction+_completions.Length)%_completions.Length;
            _lastCandidate=_completions[_cycle];
            EditLine(_lastCandidate,false);return true;
        }
        if(e.Keycode is Key.Up or Key.Down)
        {
            if(_past==_history.Count)_typed=_input.Text;
            _past=Math.Clamp(_past+(e.Keycode==Key.Up?-1:1),0,_history.Count);
            EditLine(_past<_history.Count?_history[_past]:_typed);return true;
        }
        if(e.Keycode is Key.Pageup or Key.Pagedown)
        {
            _scrollback+=e.Keycode==Key.Pageup?ConsoleRows-1:1-ConsoleRows;
            RequestInterface();return true;
        }
        if(e.CtrlPressed && e.Keycode==Key.L){_transcript.Clear();RequestInterface();return true;}
        return false;
    }

    private Reply? ClientCommand(string line)
    {
        var words=ConsoleWords(line);
        if(words.Length==0)return null;
        var name=words[0].ToLowerInvariant();
        string param=words.Length>1?words[1]:"";
        if(name is "help" or "?" && LocalCommand(param) is {} hint)return Reply.Yes(hint.LongHelp);
        if(name is "tp" or "teleport" && param=="")
        {
            _instantMove=!_instantMove;
            return Reply.Yes("右键瞬移 "+(_instantMove?"开启，选择部队后右键友军地块":"关闭"));
        }
        if(LocalCommand(name) is not {} local)return null;
        switch(local.Name)
        {
            case "clear":_transcript.Clear();return Reply.Yes("");
            case "resetview":ResetSurvey();return Reply.Yes("已复位");
            case "goto":
                int id=Find(param,S.Player);
                if(id==0)return Reply.No("找不到目标，使用 find 查询");
                _area=id;_flight=null;_map.Focus(id,Math.Max(2.67f,_map.Zoom),new Vector2(1191,464));
                return Reply.Yes("已定位 "+Map[id].Name+" #"+id);
            case "mapmode":
                if(!int.TryParse(param,out int mode))mode=Array.IndexOf(WarTable.Modes,param);
                if(mode<0 || mode>=WarTable.Modes.Length)return Reply.No(string.Join("  ",WarTable.Modes));
                SetMode(mode);return Reply.Yes(WarTable.Modes[mode]+"地图");
            case "zoom" or "tilt" or "rotate":
                if(!float.TryParse(param,NumberStyles.Float,CultureInfo.InvariantCulture,out float f) || !float.IsFinite(f))
                    return Reply.No(local.Usage);
                _flight=null;
                if(local.Name=="zoom")
                {
                    if(f is <.197f or >16)return Reply.No(local.Summary);
                    _map.FramePoint(_map.Unproject(WarTable.ScreenMid),WarTable.ScreenMid,f,SurveyPitch(f),_map.Yaw);
                }
                else if(local.Name=="tilt")Orbit(0,f-_map.Tilt);
                else Orbit(f,0);
                return Reply.Yes($"倍率 {_map.Zoom:0.00}   俯仰 {_map.Tilt:0}°   方位 {_map.Yaw:0}°");
            case "pause":TogglePause();return Reply.Yes(_paused?"已暂停":"关闭控制台后继续推演");
            case "speed":
                if(!int.TryParse(param,out int slot) || slot<1 || slot>5)return Reply.No(local.Usage);
                Speed(slot-1);return Reply.Yes("速度 "+slot);
            case "fps":_debugFps=!_debugFps;return Reply.Yes("帧率显示 "+(_debugFps?"开启":"关闭"));
        }
        return null;
    }
    private void RunLine(string text)
    {
        string line=text.Trim();
        if(line==""){_input.GrabFocus();return;}
        _draft="";
        if(_history.Count==0 || _history[^1]!=line)_history.Add(line);
        if(_history.Count>200)_history.RemoveAt(0);
        _past=_history.Count;_typed="";
        var result=ClientCommand(line)??Send(line,false);
        if(_modal=="")Modal("console");
        if(line=="help" || line=="?")_library=true;
        if(result.Message!="")AddTranscript("› "+line+"\n"+(result.Ok?"":"! ")+result.Message);
        if(_modal=="console")EditLine("");
        RequestRedraw();
    }
    private void ConsoleView()
    {
        // A single transparent history with an always-focused prompt.
        // The searchable library is an optional flyout, never a gate.
        const int x=15,y=105,w=615,h=340;
        Box(x+3,y+4,w,h,Op(Black,.24f));
        Box(x,y,w,h,new Color("0b0f12dd"));
        Frame(x,y,w,h,new Color("6a7373"));
        Box(x+1,y+1,w-2,31,new Color("1a2226e8"));
        string tag=S.Player==""?"OBS":S.Player;
        LabelAt(x+14,y+5,tag,15,Gold,61,_mono);
        LabelAt(x+67,y+5,Game.Timestamp,15,Muted,225,_mono);
        Button(x+w-107,y+3,68,25,"F1 目录",OpenLibrary,"查看命令和示例    F1",active:_library,size:13);
        Button(x+w-33,y+3,27,25,"",Back,"关闭控制台    ~ / Esc",glyph:"close");
        int rows=_transcript.Count;
        _scrollback=Math.Clamp(_scrollback,0,Math.Max(0,rows-ConsoleRows));
        int first=Math.Max(0,rows-ConsoleRows-_scrollback);
        for(int i=0;i<ConsoleRows && first+i<rows;i++)
        {
            string text=_transcript[first+i];
            Color tone=text.StartsWith('›')?Gold:text.StartsWith('!')?Red:
                text.StartsWith("help 查询")?Muted:new Color("e5e9e7");
            LabelAt(x+14,y+38+i*21,text,16,tone,583);
        }
        if(rows>ConsoleRows)
        {
            const int track=225;
            Box(x+w-8,y+40,3,track,Op(Steel,.66f));
            Box(x+w-9,y+40+track*(float)first/rows,4,Math.Max(5,track*(float)ConsoleRows/rows),Brass);
        }
        string typed=_input.Text.TrimStart();
        if(typed!="")
        {
            string verb=ConsoleWords(typed).FirstOrDefault()?.ToLowerInvariant()??"";
            var card=Desk.Lookup(verb)??LocalCommand(verb);
            string hint=card!=null?card.Usage+"    ·    "+card.Summary:"";
            if(typed.Contains(' ') || card==null)
            {
                var matches=Picks(typed).Take(5).ToArray();
                if(matches.Length>0)
                {
                    string Short(string command)
                    {
                        string last=command.Split(' ')[^1];
                        return S.Countries.TryGetValue(last,out var nation)?last+" "+nation.Name:last;
                    }
                    hint="Tab   "+string.Join("     ",matches.Select(Short));
                }
            }
            LabelAt(x+14,y+270,hint,14,Brass,w-25,_zh);
        }
        else if(_scrollback>0)Right(x+w-15,y+270,$"上方历史    {_scrollback} 行",14,Muted,_zh,270);
        Box(x+1,y+295,w-2,44,new Color("050809ab"));
        Box(x+1,y+294,w-2,1,Op(Brass,.72f));
        LabelAt(x+12,y+299,"›",26,Gold,22,_bold);
        HitArea(Rect(x,y+32,w,h-32),"输入命令",()=>_input.GrabFocus());
        if(_library)
        {
            Casting(639,105,393,576,new Color("172024fa"),true);
            LabelAt(655,120,"命令目录",18,Paper,190,_bold);
            Right(1005,121,"左键填入   右键示例",14,Muted,_zh,225);
            ConsoleIndex();
        }
    }

    private void ConsoleIndex()
    {
        const float x=647,w=372;
        float step=w/5;
        for(int i=0;i<Shelves.Length;i++)
        {
            var name=Shelves[i];
            Button(x+i%5*step,171+i/5*28,step-3,26,name,()=>{
                _topic=name;_indexTop=0;EditLine("");
            },name+"命令",_topic==name,size:14);
        }
        var typed=_input.Text.TrimStart();
        var words=ConsoleWords(typed);
        string verb=words.Length==0?"":words[0].ToLowerInvariant();
        var card=Desk.Lookup(verb)??LocalCommand(verb);
        bool complete=card!=null && typed.Contains(' ');
        CommandInfo[] commands=typed==""?_topic=="视角"?LensCommands:Desk.Book.Where(c=>c.Topic==_topic).ToArray():
            [..Desk.Search(typed),..LensCommands.Where(k=>k.Matches(typed))];
        var hints=complete?Picks(typed):[];
        bool parameters=hints.Length>0;
        if(complete && !parameters && card!=null)commands=[card];
        int size=parameters?hints.Length:commands.Length;
        string nameLabel=typed==""?_topic:parameters?"参数候选":"命令匹配";
        string note=complete?card!.Usage:"左键填入命令    右键填入示例";
        LabelAt(x+3,293,note,14,Gold,w-4,_bold);
        _indexTop=Math.Clamp(_indexTop,0,Math.Max(0,size-7));
        for(int i=0;i<7 && _indexTop+i<size;i++)
        {
            int k=_indexTop+i;
            var info=parameters?card!:commands[k];
            string value=parameters?hints[k]:info.Name;
            float y=323+i*42;
            string detail=info.Summary;
            if(parameters)
            {
                string last=value.Split(' ')[^1];
                if(S.Countries.TryGetValue(last,out var nation))detail=nation.Name+"  ·  "+nation.Government;
                else if(verb=="research" && Simulation.Techs.TryGetValue(last,out var tech))detail=tech.Name+" · "+tech.Effect;
                else if(verb=="help" && Desk.Lookup(last) is {} item)detail=item.Summary;
            }
            string command=parameters?value:info.Name+(info.Usage.Contains(' ')?" ":"");
            bool over=HitArea(Rect(x,y,w-3,40),"补全 "+value,()=>EditLine(command),info.LongHelp,()=>EditLine(info.Example));
            if(over)Box(x,y,w-3,40,Worn);
            LabelAt(x+7,y+1,value,15,over?White:Gold,w-19,_mono);
            LabelAt(x+7,y+19,detail,13,over?Bone:Muted,w-19);
            Stroke(x+3,y+40,x+w-8,y+40,Op(Line,.8f),1);
        }
        if(size==0)Small(x+8,373,"未找到相关命令，输入 help 显示目录。",Muted,w-11);
        LabelAt(x+3,634,$"{nameLabel}   {_indexTop+(size==0?0:1)} — {Math.Min(_indexTop+7,size)} / {size}",14,Muted,w-105,_bold);
        Button(x+w-91,626,40,32,"",_indexTop>0?()=>{_indexTop=Math.Max(0,_indexTop-7);_input.GrabFocus();}:null,
            "上一页",glyph:"prev");
        Button(x+w-47,626,40,32,"",_indexTop+7<size?()=>{_indexTop+=7;_input.GrabFocus();}:null,
            "下一页",glyph:"next");
    }
}
