using Godot;

namespace IronFront.Game;

public sealed partial class FieldStage
{
    public int HighlightConvoy;
    private MeshInstance3D? _swells;
    private ShaderMaterial? _water;

    // Periodic surface slopes from two crossing trains of short waves.
    // The normal field is made once. Only phases move during playback.
    private static ImageTexture RippleSlope()
    {
        const int n=192;
        var slopes=new float[2*n*n];
        var rnd=new Random(277);
        float strength=0;
        for(int j=0;j<72;j++)
        {
            int a=rnd.Next(-10,11),b=rnd.Next(4,27);
            float w=4/Mathf.Sqrt(b*b+a*a);
            float phase=rnd.NextSingle()*Mathf.Tau;
            strength+=w*w;
            for(int y=0;y<n;y++)
            {
                float p=y*Mathf.Tau*b/n+phase;
                for(int x=0;x<n;x++)
                {
                    float v=Mathf.Sin(x*Mathf.Tau*a/n+p)*w;
                    int k=(y*n+x)*2;
                    slopes[k]+=v*a/b;slopes[k+1]+=v;
                }
            }
        }
        var data=new byte[slopes.Length];
        strength=61/Mathf.Sqrt(strength);
        for(int i=0;i<data.Length;i++)data[i]=(byte)Math.Clamp(128+strength*slopes[i],0,255);
        using var img=Image.CreateFromData(n,n,false,Image.Format.Rg8,data);
        img.GenerateMipmaps();return ImageTexture.CreateFromImage(img);
    }

    private void Swells(bool on)
    {
        if(!on || HighlightConvoy==0 || _map.Zoom<2.95f || _map.Mode!=WarTable.NavalMode)
        {
            if(_swells!=null)_swells.Visible=false;
            return;
        }
        if(_swells==null)
        {
            _water=new ShaderMaterial{Shader=GD.Load<Shader>("res://Game/Swell.gdshader")};
            _water.SetShaderParameter("coast",_map.Coast);
            _water.SetShaderParameter("wave_slope",RippleSlope());
            int n=_map.Software?104:182;
            _swells=new MeshInstance3D{Mesh=new PlaneMesh{Size=new(770,760),SubdivideWidth=n,SubdivideDepth=n},
                MaterialOverride=_water,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            _scene.AddChild(_swells);
        }
        _swells.Visible=true;
        _swells.Position=new Vector3(_map.Center.X,-.21f,_map.Center.Y);
        _swells.Scale=Vector3.One*(5.8f/_map.Zoom);
        _water!.SetShaderParameter("phase",_time);
        Count++;
    }
}
