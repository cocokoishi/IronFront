using Godot;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private bool _orbit;
    private sealed record CameraFlight(Vector2 Focus,Vector2 From,Vector2 To,float StartZoom,float EndZoom,
        float StartTilt,float EndTilt,float StartYaw,float EndYaw,float Duration);
    private CameraFlight? _flight;
    private float _travelTime;

    private static float SurveyPitch(float zoom)=>65-27*Mathf.SmoothStep(2.45f,7.5f,zoom);

    private void FocusLens(Vector2 focus,Vector2 cursor,float zoom,float pitch,float yaw,float seconds)
    {
        var world=new Vector3(focus.X,_map.Ground(focus.X,focus.Y),focus.Y);
        var start=_map.Project(world.X,world.Z,world.Y);
        _flight=new(focus,start,cursor,_map.Zoom,Math.Clamp(zoom,.197f,16f),_map.Tilt,Math.Clamp(pitch,30,89),
            _map.Yaw,_map.Yaw+Mathf.Wrap(yaw-_map.Yaw,-180,180),seconds);
        _travelTime=0;
    }

    private void Dolly(Vector2 cursor,float multiplier)
    {
        _followVessel=false;
        float z=_flight?.EndZoom??_map.Zoom;
        float to=Math.Clamp(z*multiplier,.197f,16f);
        float pitch=_flight?.EndTilt??_map.Tilt;
        if(!_map.Flat)pitch+=SurveyPitch(to)-SurveyPitch(z);
        FocusLens(_map.Unproject(cursor),cursor,to,pitch,_map.Yaw,.17f);
    }

    private void ToggleGround()
    {
        var pivot=_map.Unproject(WarTable.ScreenMid);
        if(Unit is {} a && Full.HasPoint(_map.Project(a.At)))pivot=new(Map[a.At].X,Map[a.At].Y);
        else if(_panel=="area" && Full.HasPoint(_map.Project(_area)))pivot=new(Map[_area].X,Map[_area].Y);
        bool close=_map.Zoom>=4.65f;
        _map.Flat=false;
        FocusLens(pivot,new Vector2(_panel!=""?911:790,455),close?1.8f:9.4f,close?65:36,
            close?0:_map.Yaw-18,.65f);
    }

    private void Orbit(float turn,float pitch)
    {
        _flight=null;
        var mid=WarTable.ScreenMid;
        _map.FramePoint(_map.Unproject(mid),mid,_map.Zoom,_map.Tilt+pitch,_map.Yaw+turn);
    }

    private void MoveLens(float dt)
    {
        if(_flight is {} flight)
        {
            _travelTime+=dt;
            float t=Mathf.SmoothStep(0,flight.Duration,_travelTime);
            float zoom=flight.StartZoom*Mathf.Pow(flight.EndZoom/flight.StartZoom,t);
            bool perspective=_map.Perspective,closePassage=PassageOpen && _map.Zoom>=2.95f;
            _map.FramePoint(flight.Focus,flight.From.Lerp(flight.To,t),zoom,
                Mathf.Lerp(flight.StartTilt,flight.EndTilt,t),Mathf.Lerp(flight.StartYaw,flight.EndYaw,t));
            // The compass, zoom readout and overview rectangle are already
            // updated on the live locator layer. Rebuild the full instrument
            // buffer only if its 3D switch or passage key needs to change.
            if(perspective!=_map.Perspective || closePassage!=(PassageOpen && _map.Zoom>=2.95f))RequestInterface();
            if(_travelTime>=flight.Duration)_flight=null;
        }
        if((!CabinetKeys || Input.IsKeyPressed(Key.Alt)) && Input.IsKeyPressed(Key.Z)!=Input.IsKeyPressed(Key.C))
            Orbit((Input.IsKeyPressed(Key.Z)?1:-1)*60*dt,0);
    }

    private void ResetSurvey()
    {
        _followVessel=false;
        _flight=null;
        _map.Tilt=65;_map.Yaw=0;
        _map.Focus(Side.Capital,1.8f);
    }
}
