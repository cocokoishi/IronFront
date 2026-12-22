using Godot;
using System.Globalization;

namespace IronFront.Game;

// A camera path over a real running campaign, for regression tests and clips.
// Frame 0 is read back only after the terrain, moving pieces and UI have all
// been presented. It does not advance the world or alter any unit orders.
public partial class IronFront
{
    private string _recording="";
    private int _renderFrame,_length,_fps;
    private float _captureRate;
    private CameraFlight? _shot;
    private bool Recording=>_recording!="";
    private void BeginRecording()
    {
        if(!Has("record"))return;
        _recording=Path.GetFullPath(Opt("record"));
        Directory.CreateDirectory(_recording);
        if(Directory.EnumerateFiles(_recording,"field-*.png").Any())
        {
            GD.PrintErr("Choose an empty directory for the series.");Shutdown(1);return;
        }
        _fps=Math.Clamp(int.Parse(Opt("fps","24")),1,120);
        _length=Math.Clamp(int.Parse(Opt("frames","144")),1,36000);
        _captureRate=Math.Clamp(float.Parse(Opt("rate","1"),CultureInfo.InvariantCulture),.01f,90f);
        if(Has("sweep") || Has("zoom-to") || Has("tilt-to"))
        {
            float zoom=Has("zoom-to")?float.Parse(Opt("zoom-to")):_map.Zoom;
            float tilt=Has("tilt-to")?float.Parse(Opt("tilt-to")):_map.Tilt;
            Vector2 pixel=new(745,430);
            _shot=new(_map.Unproject(pixel),pixel,pixel,_map.Zoom,zoom,_map.Tilt,tilt,
                _map.Yaw,_map.Yaw+float.Parse(Opt("sweep","0")),_length/(float)_fps);
        }
        _now=0;_renderFrame=-3;
    }
    private void FilmFrame()
    {
        if(_renderFrame>=0)
        {
            using var pixels=GetViewport().GetTexture().GetImage();
            var error=pixels.SavePng(Path.Combine(_recording,$"field-{_renderFrame:D5}.png"));
            if(error!=Error.Ok){GD.PrintErr("Capture failed "+error);Shutdown(1);return;}
            if(_renderFrame%_fps==0)GD.Print($"Frame {_renderFrame} {Game.Today} · {_field.Formations} formations · {_field.Sorties} aircraft · {_field.Ships} ships");
        }
        if(++_renderFrame>=_length){GD.Print($"RECORDED {_length} at {_fps} fps");Shutdown();return;}
        if(_shot is {} s)
        {
            float t=Mathf.SmoothStep(0,1,Math.Max(0,_renderFrame)/(float)Math.Max(1,_length-1));
            _map.FramePoint(s.Focus,s.To,s.StartZoom*Mathf.Pow(s.EndZoom/s.StartZoom,t),
                Mathf.Lerp(s.StartTilt,s.EndTilt,t),Mathf.Lerp(s.StartYaw,s.EndYaw,t));
        }
    }
}
