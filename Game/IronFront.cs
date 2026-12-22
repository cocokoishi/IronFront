using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
using System.Diagnostics;

namespace IronFront.Game;

public partial class IronFront : Control
{
    private WarTable _map=null!;
    private Miniatures _models=null!;
    private Simulation _game=null!;
    private int _frame;
    private string[] _args=[];
    private bool _benchmark;
    private readonly Stopwatch _timer=new();
    private double _last;
    private bool _moving;
    private int _lastPicked;
    private string Opt(string key,string fallback="")
    {
        int i=Array.IndexOf(_args,"--"+key);
        return i>=0 && i+1<_args.Length?_args[i+1]:fallback;
    }
    public override void _Ready()
    {
        Engine.MaxFps=60;
        _args=OS.GetCmdlineUserArgs();
        _game = new Simulation(1936,Opt("country","GER"));
        _map=new WarTable(this);
        _models=new Miniatures(_map);
        _map.SetQuality(int.Parse(Opt("quality",_map.Software?"1":"2")));
        _map.Tilt=float.Parse(Opt("tilt","59"));
        _map.Focus(Find(Opt("focus","布拉格")),float.Parse(Opt("zoom","1.48")));
        _map.Recolor(_game);
        Refresh();
        _benchmark=_args.Contains("--bench");
        GD.Print($"IronFront world · {_game.Active.Count()} polities · {Map.Length-1} regions · {_models.Count} 3D models");
    }
    private void Refresh()
    {
        if(!_map.Dirty)return;
        if(_map.NeedsRender())_models.Sync(_game);
        _map.Refresh();
        QueueRedraw();
    }
    public override void _Process(double delta)
    {
        _frame++;
        if(_benchmark)
        {
            if(_frame==10)_timer.Restart();
            if(_frame>=10 && _frame<50){_map.Pan(new Vector2(4,0));Refresh();}
            if(_frame==50)
            {
                _last=_timer.Elapsed.TotalMilliseconds;
                GD.Print($"Bench motion {40000/_last:0.0} fps · {_map.VisibleTiles} tiles · {_models.Count} miniatures · {_map.View.Size}");
                _timer.Restart();
            }
            if(_frame==90)
            {
                GD.Print($"Bench stationary {40000/_timer.Elapsed.TotalMilliseconds:0.0} fps");
                GetTree().Quit();
            }
        }
        if(_frame==9 && _args.Contains("--capture"))
        {
            GetViewport().GetTexture().GetImage().SavePng(Opt("capture"));
            if(!_benchmark)GetTree().Quit();
        }
    }
    public override void _Input(InputEvent e)
    {
        if(_map==null)return;
        if(e is InputEventMouseButton m)
        {
            if(m.ButtonIndex==MouseButton.Middle)_moving=m.Pressed;
            if(m.Pressed && m.ButtonIndex==MouseButton.WheelUp)_map.ScaleAt(m.Position,1.22f);
            if(m.Pressed && m.ButtonIndex==MouseButton.WheelDown)_map.ScaleAt(m.Position,1/1.22f);
            if(m.Pressed && m.ButtonIndex==MouseButton.Left)
            {
                _lastPicked=_map.Pick(m.Position);
                _map.Selected=_lastPicked;_map.Dirty=true;
                GD.Print($"Picked {_lastPicked} · {AtName(_lastPicked)}");
            }
        }
        if(e is InputEventMouseMotion motion && _moving)_map.Pan(motion.Relative);
        if(e is InputEventKey{Pressed:true} k && k.Keycode is Key.Q or Key.E)
        {
            _map.Tilt+=k.Keycode==Key.Q?-5:5;
            _map.Orient();
        }
        Refresh();
    }
    private string AtName(int id)=>Map[id].Name;
    public override void _Draw()
    {
        DrawTextureRectRegion(_map.Texture,new Rect2(0,0,1600,900),_map.Source);
    }
}
