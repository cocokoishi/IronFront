using Godot;

namespace IronFront.Game;

public partial class IronFront
{
    // CPU rasterizers pay for every triangle and glyph even if a Godot draw
    // list is unchanged. Composite the controls once, independently of the
    // camera and its map markers. The last layer moves with the cursor.
    private SubViewport _hudBuffer=null!;
    private Control _controls=null!;
    private Node2D _annotations=null!;
    private TextureRect _composite=null!;
    private CanvasItem _pen=null!;
    private List<Hit> _targets=null!;
    private readonly List<Hit> _mapHits=[],_hudHits=[];
    private bool Buffered=>HasMap && _map.Software && !Has("direct-ui");

    // Reuse labels and counters for a stationary camera in either projection.
    // During parallel pans, move their hit rectangles by the same displacement
    // as the cached terrain. Perspective movement redraws against live depth.
    private SubViewport _chartBuffer=null!;
    private Node2D _chart=null!;
    private Vector2 _chartCenter;
    private Vector2 _chartOffset,_startOffset;
    private int _chartRevision=-1;
    private float _chartZoom;
    private readonly List<Hit> _chartHits=[];
    private const int ChartWidth=2048,ChartHeight=1152;
    private static readonly Vector2 ChartMargin=new(224,126);
    private bool UseChart=>Buffered && _paused && !_map.FastMotion && !Has("direct-chart");
    private ShaderMaterial? _surface;
    private TextureRect _surveyDisplay=null!;

    private void DrawSurvey(bool chart)
    {
        if(_surface==null)
        {
            _surface=new ShaderMaterial{Shader=GD.Load<Shader>("res://Game/SurveyComposite.gdshader")};
            _surface.SetShaderParameter("forces",_field.Texture);
            _surface.SetShaderParameter("chart",_chartBuffer.GetTexture());
            _surveyDisplay.Texture=_map.Texture;
            _surveyDisplay.Material=_surface;
        }
        static Vector4 Window(Rect2 region,Vector2 resolution)=>new(
            region.Position.X/resolution.X,region.Position.Y/resolution.Y,
            region.Size.X/resolution.X,region.Size.Y/resolution.Y);
        _surface.SetShaderParameter("has_forces",_field.Count>0);
        _surface.SetShaderParameter("has_chart",chart);
        _surface.SetShaderParameter("terrain_window",Window(_map.Source,_map.View.Size));
        _surface.SetShaderParameter("chart_window",Window(new(ChartMargin-_chartOffset,Full.Size),new(ChartWidth,ChartHeight)));
        _surveyDisplay.TextureFilter=_map.Perspective || _map.FastMotion?TextureFilterEnum.Linear:TextureFilterEnum.Nearest;
    }

    private Node2D _civilTime=null!;
    private bool SeparateClock=>_screen==Screen.Campaign && !_atlasOnly && _modal=="";
    private void DrawClockStamp()
    {
        if(!SeparateClock)return;
        var previous=_pen;_pen=_civilTime;
        ClockStamp();
        _pen=previous;
    }

    private void CreateCanvas()
    {
        _pen=this;
        _targets=_hits;
        _chartBuffer=new SubViewport
        {
            Name="SurveyBuffer",Disable3D=true,TransparentBg=true,HandleInputLocally=false,
            Size2DOverride=new(ChartWidth,ChartHeight),Size2DOverrideStretch=true,
            RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled
        };
        AddChild(_chartBuffer);
        _chart=new Node2D {Name="Cartography",Position=ChartMargin};
        _chartBuffer.AddChild(_chart);
        _chart.Draw+=DrawChart;
        _hudBuffer=new SubViewport
        {
            Name="InstrumentBuffer",Disable3D=true,TransparentBg=true,
            HandleInputLocally=false,Size2DOverride=new(1600,900),Size2DOverrideStretch=true,
            RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled
        };
        AddChild(_hudBuffer);
        _controls=new Control{Name="Instruments",TextureFilter=TextureFilterEnum.LinearWithMipmaps,Size=Full.Size,MouseFilter=MouseFilterEnum.Ignore};
        _hudBuffer.AddChild(_controls);
        _controls.Draw+=DrawCachedUi;
        _composite=new TextureRect
        {
            Name="InstrumentDisplay",Size=Full.Size,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
            TextureFilter=TextureFilterEnum.Nearest,Texture=_hudBuffer.GetTexture(),MouseFilter=MouseFilterEnum.Ignore,Visible=false,
            Material=new CanvasItemMaterial {BlendMode=CanvasItemMaterial.BlendModeEnum.PremultAlpha}
        };
        _surveyDisplay=new TextureRect
        {
            Name="SurveyDisplay",Size=Full.Size,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
            MouseFilter=MouseFilterEnum.Ignore,ShowBehindParent=true,Visible=false
        };
        AddChild(_surveyDisplay);
        _mapType=new Node2D{Name="CountryNames",Visible=false};
        AddChild(_mapType);
        _mapType.Draw+=()=>DrawCountryNames(_mapType);
        _signals=new Node2D{Name="FieldOrders"};
        AddChild(_signals);_signals.Draw+=DrawSignals;
        AddChild(_composite);
        _civilTime=new Node2D{Name="CampaignTime",Visible=false};
        AddChild(_civilTime);_civilTime.Draw+=DrawClockStamp;
        _annotations=new Node2D {Name="MapLocator",Visible=false};
        AddChild(_annotations);
        _annotations.Draw+=DrawAnnotations;
        GetViewport().SizeChanged+=CanvasResized;
        CanvasResized();
    }
    private void CanvasResized()
    {
        float scale=Math.Clamp(GetViewport().GetFinalTransform().Scale.X,.6f,1.6f);
        _chartBuffer.Size=new Vector2I(Mathf.RoundToInt(ChartWidth*scale),Mathf.RoundToInt(ChartHeight*scale));
        _hudBuffer.Size=new Vector2I(Mathf.RoundToInt(1600*scale),Mathf.RoundToInt(900*scale));
        RequestRedraw();
    }
    private void RequestRedraw()
    {
        _chartRevision=-1;
        RequestInterface();
    }
    private void RequestInterface()
    {
        QueueRedraw();
        if(_hudBuffer==null)return;
        _civilTime.Visible=SeparateClock;
        if(SeparateClock)_civilTime.QueueRedraw();
        bool use=Buffered;
        _composite.Visible=use;_annotations.Visible=use;
        _signals.Visible=use;if(use)_signals.QueueRedraw();
        if(!use)return;
        _hudBuffer.RenderTargetUpdateMode=SubViewport.UpdateMode.Once;
        _controls.QueueRedraw();
        _annotations.QueueRedraw();
    }
    private void CacheChart()
    {
        _chartOffset=_map.Project(_chartCenter.X,_chartCenter.Y,0)-WarTable.ScreenMid;
        if(_chartRevision==_map.DrawCount && _chartZoom==_map.Zoom &&
           Math.Abs(_chartOffset.X)<222 && Math.Abs(_chartOffset.Y)<124)return;
        _chartZoom=_map.Zoom;
        _chartRevision=_map.DrawCount;
        _chartCenter=_map.CapturedCenter;
        _chartOffset=_map.Project(_chartCenter.X,_chartCenter.Y,0)-WarTable.ScreenMid;
        if(Math.Abs(_chartOffset.X)>=222 || Math.Abs(_chartOffset.Y)>=124)
        {
            _chartCenter=_map.Center;_chartOffset=Vector2.Zero;
        }
        _startOffset=_chartOffset;
        _chart.Position=ChartMargin-_startOffset;
        _chartBuffer.RenderTargetUpdateMode=SubViewport.UpdateMode.Once;
        _chart.QueueRedraw();
    }
    private void DrawChart()
    {
        if(!UseChart)return;
        _targets=_chartHits;_chartHits.Clear();
        _pen=_chart;
        DrawCartography();
        PositionCountryNames(true);
        _pen=this;
        TranslateHits();
        UpdateTargets();
    }
    private void TranslateHits()
    {
        _mapHits.Clear();
        foreach(var hit in _chartHits)
            _mapHits.Add(hit with {Rect=new Rect2(hit.Rect.Position+(_chartOffset-_startOffset),hit.Rect.Size)});
    }
    private void MapChanged()
    {
        QueueRedraw();
        if(Buffered){_signals.QueueRedraw();_annotations.QueueRedraw();}
    }
    private void UpdateTargets()
    {
        _hits.Clear();
        if(_modal=="")_hits.AddRange(_mapHits);
        _hits.AddRange(_hudHits);
        _hoverIndex=HitAt(_pointer);
    }

    public override void _Draw()
    {
        _pen=this;
        bool buffered=Buffered;
        // Zooming can cross the projection threshold without redrawing
        // the HUD. Direct glyphs never inherit the layer compositing shader.
        bool chart=UseChart;
        _surveyDisplay.Visible=buffered;
        if(_mapType.Visible!=chart)
        {
            _mapType.Visible=chart;
            TextureFilter=chart?TextureFilterEnum.Nearest:TextureFilterEnum.Linear;
            _chartRevision=-1;
        }
        _targets=buffered?_mapHits:_hits;
        _targets.Clear();
        if(HasMap && !buffered)
        {
            DrawTextureRectRegion(_map.Texture,Full,_map.Source);
            if(_field.Count>0)DrawTextureRect(_field.Texture,Full,false);
        }
        if(chart)
        {
            CacheChart();
            PositionCountryNames(false);
            TranslateHits();
        }
        else if(HasMap)DrawCartography();
        else DrawTitle();
        if(buffered){DrawSurvey(chart);UpdateTargets();return;}
        DrawSignals();DrawControls();
        _hoverIndex=HitAt(_pointer);
        DrawAnnotations();
    }
    private void DrawCachedUi()
    {
        if(!Buffered)return;
        _pen=_controls;
        _targets=_hudHits;
        _targets.Clear();
        DrawControls();
        UpdateTargets();
        _pen=this;
    }
    private void DrawControls()
    {
        if(_screen==Screen.Setup)DrawSetup();
        if(_screen==Screen.Campaign && !_atlasOnly)
        {
            Hud();
            _hitShift=new(-MathF.Round(223*(1-Slide)),0);
            _pen.DrawSetTransform(_hitShift);
            SidePanel();
            _pen.DrawSetTransform(Vector2.Zero);_hitShift=Vector2.Zero;
        }
        if(_modal!="")
        {
            _targets.Clear();HitArea(Full,"");
            if(_modal!="console")Box(0,0,1600,900,Op(Black,.56f));
            DrawModal();
        }
    }
    private void DrawAnnotations()
    {
        _pen=Buffered?_annotations:this;
        if(_screen==Screen.Campaign && (_modal=="" || _modal=="console") && !_atlasOnly)MiniLocator();
        if(_screen==Screen.Campaign && _modal=="" && !_atlasOnly)
        {
            if(_hoverIndex>=0 && _hoverIndex<_hits.Count && (!Buffered || _hoverIndex<_mapHits.Count))
            {
                var hovered=_hits[_hoverIndex];
                if(!HighlightCounter(hovered) && UseChart)_pen.DrawRect(hovered.Rect,Gold,false,1.5f);
            }
            if(UseChart && Unit!=null && _order!="" && !DrawsFront)Arrow(_map.Project(Unit.At),_pointer,Paper,true);
        }
        if(_debugFps && HasMap && !_atlasOnly)
        {
            Bevel(1102,95,228,30,Ink,Line);
            LabelAt(1112,101,$"{Engine.GetFramesPerSecond():0} FPS",14,Green,83,_mono);
            Right(1319,101,_advanceRate==""?"暂停":_advanceRate,14,Bone,_zh,124);
        }
        if(_toastShown && _now<_notifyEnd && !(_fieldView && _screen==Screen.Campaign))
        {
            bool map=_screen==Screen.Campaign && _modal=="";
            float width=Math.Clamp(Measure(_zh,17,_notice)+66,245,map && WideDesk?490:map?623:850);
            float x=(map && WideDesk?1089:map && _panel!=""?866:800)-width/2;
            float y=map && _panel is "army" or "battle" or "forecast" or "command"?_order==""?663:614:map?737:785;
            Bevel(x,y,width,44,Ink,_noticeColor==1?Rust:Brass);
            CenterText(x+8,y+8,width-16,_notice,17,_noticeColor==1?Red:Paper);
        }
        if(!_moving && _hoverSince<0 && !_atlasOnly)Tooltip();
        _pen=this;
    }
}
