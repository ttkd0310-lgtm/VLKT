using Godot;
using System.Collections.Generic;
using VLKT.World;

namespace VLKT.Presentation;

internal sealed class LocalSoundscape
{
    private readonly WorldManager _world;
    private readonly AudioStreamPlayer3D[] _events = new AudioStreamPlayer3D[12];
    private readonly Dictionary<string,AudioStreamOggVorbis> _sounds = new();
    private readonly Dictionary<string,AudioStreamPlayer> _beds = new();
    private readonly RandomNumberGenerator _random = new() { Seed=128221 };
    private readonly AudioStreamPlayer3D _river;
    private int _cursor;
    private float _nextWater, _song=1.2f, _bell=2, _metal=4;
    private Vector3 _lastWaterCheck=Vector3.Inf;
    private float _shore;
    private readonly Vector2[] _markets = Placed(new(-312,329),new(-336,359),new(101,-73),new(180,400),new(327,-73),new(245,228));
    private readonly Vector2[] _temples = Placed(new(-71,323),new(-327,69),new(13,212),new(203,-151),new(246,238));
    private static Vector2[] Placed(params Vector2[] raw) => System.Array.ConvertAll(raw,p=>SeamlessWorldSwitch.Map(p.X,p.Y));

    internal LocalSoundscape(Node3D owner,WorldManager world)
    {
        _world=world;
        foreach (string name in new[]{"market","crickets","rain","wind"})
        {
            var player=new AudioStreamPlayer { Name=name, Bus=AudioManager.BusSfx, Stream=Clip(name,true), VolumeDb=-80 };
            owner.AddChild(player);
            _beds[name]=player;
        }
        for (int i=0;i<_events.Length;i++)
        {
            var p=new AudioStreamPlayer3D { Bus=AudioManager.BusSfx, UnitSize=24, MaxDistance=95, MaxDb=0 };
            owner.AddChild(p);
            _events[i]=p;
        }
        _river=new AudioStreamPlayer3D { Name="River", Bus=AudioManager.BusSfx, UnitSize=28, MaxDistance=90,
            Stream=Clip("stream",true), VolumeDb=-80 };
        owner.AddChild(_river);
    }

    private AudioStreamOggVorbis Clip(string name,bool loop=false)
    {
        if (_sounds.TryGetValue(name,out var cached)) return cached;
        var clip=GD.Load<AudioStreamOggVorbis>($"res://Presentation/Living/Audio/{name}.ogg");
        clip.Loop=loop;
        _sounds[name]=clip;
        return clip;
    }

    internal void Stop()
    {
        foreach (var player in _beds.Values)
        {
            player.Stop();
            player.Stream=null;
        }
        foreach (var player in _events)
        {
            player.Stop();
            player.Stream=null;
        }
        _river.Stop();
        _river.Stream=null;
        _sounds.Clear();
    }

    internal void Play(string name,Vector3 pos,float db)
    {
        var p=_events[_cursor];
        _cursor=(_cursor+1)%_events.Length;
        p.GlobalPosition=pos;
        p.VolumeDb=db;
        p.PitchScale=_random.RandfRange(.93f,1.08f);
        p.Stream=Clip(name);
        p.Play();
    }

    private static float Fade(float db,float target,float dt) =>
        Mathf.Lerp(db,target<.002f ? -80 : Mathf.LinearToDb(target),1f-Mathf.Exp(-dt*3.4f));

    private void Bed(string name,float amount,float dt)
    {
        var p=_beds[name];
        p.VolumeDb=Fade(p.VolumeDb,amount,dt);
        if (amount>.002f && !p.Playing) p.Play();
        if (p.VolumeDb < -68f && amount<=.002f && p.Playing) p.Stop();
    }

    private static float Nearest(Vector2 point,Vector2[] list,out Vector2 nearest)
    {
        nearest=list[0];
        foreach (var p in list)
            if (point.DistanceSquaredTo(p)<point.DistanceSquaredTo(nearest)) nearest=p;
        return point.DistanceTo(nearest);
    }

    private void Water(Vector3 focus,float dt,bool active)
    {
        _nextWater-=dt;
        if (active && (_nextWater<=0 || focus.DistanceSquaredTo(_lastWaterCheck)>25) && _world.Terrain is { } terrain)
        {
            _nextWater=.4f;
            _lastWaterCheck=focus;
            var sum=Vector3.Zero;
            float weight=0;
            for (int x=-18;x<=18;x+=2)
            for (int z=-18;z<=18;z+=2)
            {
                float k=1f-(x*x+z*z)/324f;
                if (k<=0 || !LivingWorld.HasWater(terrain,LivingWorld.Tile(terrain,focus.X+x,focus.Z+z))) continue;
                sum+=new Vector3(x,0,z)*k*k;
                weight+=k*k;
            }
            _shore=Mathf.SmoothStep(0,22,weight);
            if (weight>.01f) _river.GlobalPosition=focus+sum/weight;
        }
        float gain=active ? _shore*.52f : 0;
        _river.VolumeDb=Fade(_river.VolumeDb,gain,dt);
        if (gain>.002f && !_river.Playing) _river.Play();
        if (gain<.002f && _river.VolumeDb < -68f && _river.Playing) _river.Stop();
    }

    internal void Update(float dt,Vector3 center,GraphicsUpgrade g,bool open,bool present)
    {
        float h=g.TimeOfDayHours;
        float day=Mathf.SmoothStep(5f,7,h)*(1-Mathf.SmoothStep(17.5f,19.5f,h));
        var xz=new Vector2(center.X,center.Z);
        float town=1-Mathf.SmoothStep(12,46,Nearest(xz,_markets,out var market));
        float wet=g.RainIntensity;
        Bed("wind",open ? .18f+.16f*g.SnowIntensity+.08f*wet : 0,dt);
        Bed("market",open ? town*(.035f+.38f*day)*(1-.7f*wet) : 0,dt);
        Bed("rain",open ? wet*.56f : 0,dt);
        Bed("crickets",open ? (1-day)*(1-wet)*(.62f-town*.45f)*(1-g.SnowIntensity) : 0,dt);
        Water(center,dt,open);
        if (!open || !present) return;
        _song-=dt; _bell-=dt; _metal-=dt;
        if (_song<=0 && g.PollinatorActivity>.5f)
        {
            _song=_random.RandfRange(4.2f,10.5f);
            Play("song"+_random.RandiRange(0,2),center+new Vector3(_random.RandfRange(-14,14),4,-5),-8);
        }
        if (_bell<=0 && Nearest(xz,_temples,out var temple)<39f)
        {
            Play("bell",new Vector3(temple.X,4,temple.Y-6),-6);
            _bell=_random.RandfRange(31,54);
        }
        if (_metal<=0 && town>.42f && day>.5f)
        {
            _metal=_random.RandfRange(8,15);
            Play("hammer",new Vector3(market.X+8,center.Y,market.Y-4),-12);
        }
    }
}
