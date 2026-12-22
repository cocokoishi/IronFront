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

    private void CreateCanvas()
    {
        _pen=this;
        _targets=_hits;
        _hudBuffer=new SubViewport
        {
            Name="InstrumentBuffer",Disable3D=true,TransparentBg=true,
            HandleInputLocally=false,Size2DOverride=new(1600,900),Size2DOverrideStretch=true,
            RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled
        };
        AddChild(_hudBuffer);
        _controls=new Control{Name="Instruments",Size=Full.Size,MouseFilter=MouseFilterEnum.Ignore};
        _hudBuffer.AddChild(_controls);
        _controls.Draw+=DrawCachedUi;
        _composite=new TextureRect
        {
            Name="InstrumentDisplay",Size=Full.Size,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
            Texture=_hudBuffer.GetTexture(),MouseFilter=MouseFilterEnum.Ignore,Visible=false,
            Material=new CanvasItemMaterial {BlendMode=CanvasItemMaterial.BlendModeEnum.PremultAlpha}
        };
        AddChild(_composite);
        _annotations=new Node2D {Name="MapLocator",Visible=false};
        AddChild(_annotations);
        _annotations.Draw+=DrawAnnotations;
        GetViewport().SizeChanged+=CanvasResized;
        CanvasResized();
    }
    private void CanvasResized()
    {
        float scale=Math.Clamp(GetViewport().GetFinalTransform().Scale.X,.6f,1.6f);
        _hudBuffer.Size=new Vector2I(Mathf.RoundToInt(1600*scale),Mathf.RoundToInt(900*scale));
        RequestRedraw();
    }
    private void RequestRedraw()
    {
        QueueRedraw();
        if(_hudBuffer==null)return;
        bool use=Buffered;
        _composite.Visible=use;_annotations.Visible=use;
        if(!use)return;
        _hudBuffer.RenderTargetUpdateMode=SubViewport.UpdateMode.Once;
        _controls.QueueRedraw();
        _annotations.QueueRedraw();
    }
    private void MapChanged()
    {
        QueueRedraw();
        if(Buffered)_annotations.QueueRedraw();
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
        _targets=buffered?_mapHits:_hits;
        _targets.Clear();
        if(HasMap)
        {
            DrawTextureRectRegion(_map.Texture,Full,_map.Source);
            DrawCartography();
        }
        else DrawTitle();
        if(buffered){UpdateTargets();return;}
        DrawControls();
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
        if(_screen==Screen.Campaign){Hud();SidePanel();}
        if(_modal!="")
        {
            _targets.Clear();HitArea(Full,"");
            Box(0,0,1600,900,Op(Black,.56f));
            DrawModal();
        }
    }
    private void DrawAnnotations()
    {
        _pen=Buffered?_annotations:this;
        if(_screen==Screen.Campaign && _modal=="")MiniLocator();
        if(_toastShown && _now<_notifyEnd)
        {
            float width=Math.Clamp(Measure(_zh,17,_notice)+75,245,850);
            float x=800-width/2;
            Bevel(x,785,width,44,Ink,_noticeColor==1?Rust:Brass);
            CenterText(x+8,793,width-16,_notice,17,_noticeColor==1?Red:Paper);
        }
        if(!_moving && _hoverSince<0)Tooltip();
        _pen=this;
    }
}
