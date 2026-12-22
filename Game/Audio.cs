using Godot;

namespace IronFront.Game;

public partial class IronFront
{
    private AudioStreamPlayer? _orchestra;
    private readonly Dictionary<string,AudioStreamPlayer> _sounds=[];
    partial void SoundStart()
    {
        if(Has("mute") || DisplayServer.GetName()=="headless")return;
        if(_orchestra==null)
        {
            var music=GD.Load<AudioStreamOggVorbis>("res://Assets/Audio/NightPlatform.ogg");
            music.Loop=true;
            _orchestra=new AudioStreamPlayer {Name="NightPlatform",Stream=music,VolumeDb=-16};
            AddChild(_orchestra);
            foreach(var cue in new[]{"click","tick","wire"})
            {
                var stream=GD.Load<AudioStreamWav>($"res://Assets/Audio/{cue}.wav");
                var sound=new AudioStreamPlayer {Name=cue,Stream=stream,VolumeDb=cue=="wire"?-12:-9,MaxPolyphony=3};
                _sounds[cue]=sound;AddChild(sound);
            }
        }
        if(_music && !_orchestra.Playing)_orchestra.Play();
        if(!_music && _orchestra.Playing)_orchestra.Stop();
    }
    partial void Sound(string name)
    {
        if(_sfx && _sounds.TryGetValue(name,out var sound))sound.Play();
    }
}
