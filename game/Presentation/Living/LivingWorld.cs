using System;
using Godot;
using VLKT.Core;
using VLKT.World;

namespace VLKT.Presentation;

// Cosmetic client systems. No collision, quest actors, simulation RNG or network state.
public partial class LivingWorld : Node3D
{
    private MainController _game = null!;
    private StreetCrowd _crowd = null!;
    private LocalSoundscape _audio = null!;
    private Node3D _fx = null!;
    private Node? _plants;
    private Node3D? _lastHero;
    private Vector3 _prev, _press = Vector3.Inf;
    private bool _air, _left;
    private float _stride, _cooldown, _push;
    public int StepCount { get; private set; }
    public int Landings { get; private set; }
    public int Pedestrians => _crowd.VisibleCount;

    public static void Install(MainController main)
    {
        if (DisplayServer.GetName()=="headless" || Array.Exists(OS.GetCmdlineUserArgs(),
            a=>a is "host-dedicated" or "ui-capture" or "no-street-life")) return;
        main.AddChild(new LivingWorld { Name="LivingWorld", ProcessPriority=15 });
    }

    public override void _Ready()
    {
        _game = (MainController)GetParent();
        _plants = _game.GetNodeOrNull("Wildlife");
        _fx = GD.Load<PackedScene>("res://Presentation/Living/StreetFx.tscn").Instantiate<Node3D>();
        AddChild(_fx);
        _fx.Call("setup",_game.World);
        _audio = new LocalSoundscape(this,_game.World);
        _crowd = new StreetCrowd(this,_game);
        _game.Net.OnCombatVfxEvent += Impact;
    }

    public override void _ExitTree()
    {
        _audio?.Stop();
        if (_game?.Net != null && IsInstanceValid(_game.Net)) _game.Net.OnCombatVfxEvent -= Impact;
    }

    private void Impact(string skill, float x, float z, float damage, bool crit)
    {
        // Đòn đánh thường lặp liên tục và đã có hình riêng: không thổi vòng bụi theo từng nhát, kể cả chí mạng.
        if (skill is VLKT.Core.CombatWorld.PetAttackSkillId or "attack" or "companion") return;
        if (_cooldown>0 || damage<=0 || (!crit && skill == "mob_attack")) return;
        var p = new Vector3(x,_game.World.SampleActorHeight(x,z),z);
        if (p.DistanceSquaredTo(_game.Wc3Cam.GlobalPosition)>625) return;
        _cooldown=.28f;
        Gust(p,crit ? 3.5f : 2.35f);
    }

    private void Gust(Vector3 p,float radius)
    {
        _fx.Call(VLKT.Presentation.Interned.Name("gust"),p,radius,Surface(p));
        _plants?.Call(VLKT.Presentation.Interned.Name("push_plants"),p,radius);
    }

    // A flat, accessible spot for the birds, away from water and steps.
    public Vector3 Perch(Vector3 p)
    {
        if (_game.Net.Pathing is not { } map || _game.World.Terrain is not { } terrain)
            return Vector3.Inf;
        var (x,z)=map.SnapToWalkable(p.X,p.Z,5,.37);
        if (!map.IsWalkable(x,z,.37) || HasWater(terrain,Tile(terrain,(float)x,(float)z)))
            return Vector3.Inf;
        float y=_game.World.SampleActorHeight((float)x,(float)z);
        return Mathf.Abs(y-p.Y)<.8f ? new Vector3((float)x,y,(float)z) : Vector3.Inf;
    }

    private string Surface(Vector3 p)
    {
        var land=_game.World;
        if (land.Terrain is not { } t) return "earth";
        if (land.WalkableSurfaces.SampleDeck(p.X,p.Z).HasValue) return "wood";
        int i=Tile(t,p.X,p.Z);
        int n=t.GroundTexture[i];
        string kind=n<t.Meta.GroundTiles.Length ? t.Meta.GroundTiles[n] : "";
        if (kind is "cIc1" or "Idki") return "snow";
        if (kind=="Zsan" && (t.GroundVariation[i]&31) is 11 or 12 or 14 or 15) return "wood";
        if (HasWater(t,i) || _game.Graphics.RoadWetness>.42f) return "wet";
        return kind switch {
            "Adrg" or "Zdrg" or "Lgrd" or "Lgrs" or "Fdrg" => "grass",
            "Ldro" or "Ldrt" or "cVc2" => "earth", _ => "stone"
        };
    }

    internal static int Tile(TerrainData t,float x,float z)
    {
        var m=t.Meta;
        int u=Math.Clamp((int)((x/TerrainData.Wc3ToGodotScale-m.OffsetX)/m.TileSize),0,m.Width-1);
        int v=Math.Clamp((int)((-z/TerrainData.Wc3ToGodotScale-m.OffsetY)/m.TileSize),0,m.Height-1);
        return v*m.Width+u;
    }

    internal static bool HasWater(TerrainData t,int i) =>
        (t.Flags[i]&4)!=0 && t.WaterLevel[i]-t.GroundHeight[i]>9.6f;

    public override void _Process(double delta)
    {
        float dt=Mathf.Min(.1f,(float)delta);
        var hero=_game.LocalActor;
        bool present=hero!=null && IsInstanceValid(hero) && hero.IsInsideTree();
        var focus=_game.Wc3Cam.GlobalPosition;
        var pos=present ? hero!.GlobalPosition : Vector3.One*10000;
        var g=_game.Graphics;
        bool open=g.OutdoorScene && present;
        bool streets=open && ZoneSpace.IsOverworld(_game.World.CurrentZone.Id);
        _cooldown-=dt;
        _audio.Update(dt,focus,g,open,present);
        _crowd.Update(dt,focus,pos,streets,g.TimeOfDayHours,g.RainIntensity);
        _fx.Call(VLKT.Presentation.Interned.Name("tick"),dt,focus,pos,streets,g.TimeOfDayHours,g.RainIntensity,g.SnowIntensity);
        if (!present)
        {
            _lastHero=null;
            return;
        }
        var travel=pos-_prev;
        _prev=pos;
        travel.Y=0;
        bool flying=hero!.GetNodeOrNull<Node3D>(VLKT.Presentation.Interned.Path("ModelRoot")) is { } visual && visual.Position.Y>.22f;
        if (_lastHero!=hero || travel.LengthSquared()>16f)
        {
            _lastHero=hero;
            _stride=0;
            _air=flying;
            _press=Vector3.Inf;
        }
        else if (_air!=flying)
        {
            _air=flying;
            _stride=0;
            if (!flying) Landings++;
            if (pos.DistanceSquaredTo(focus)<1600)
            {
                Gust(pos,flying ? 2.1f : 3.45f);
                _audio.Play(flying ? "rush" : Surface(pos)+"0",pos,-3f);
            }
        }
        else if (!flying && travel.LengthSquared()>.0000001f)
        {
            _stride+=travel.Length();
            if (_stride>=.92f)
            {
                _stride%=.92f;
                StepCount++;
                _left=!_left;
                var dir=travel.Normalized();
                var foot=pos+new Vector3(-dir.Z,0,dir.X)*(_left ? .135f : -.135f);
                foot.Y=_game.World.SampleActorHeight(foot.X,foot.Z)+.026f;
                string surface=Surface(foot);
                _audio.Play(surface+(_left ? "0" : "1"),foot,-3.5f);
                _fx.Call(VLKT.Presentation.Interned.Name("step_mark"),foot,dir,surface,_left);
            }
        }
        _push-=dt;
        var brush=flying ? Vector3.One*10000 : pos;
        if (_push<=0 && brush.DistanceSquaredTo(_press)>.012f)
        {
            _push=.04f;
            _press=brush;
            _plants?.Call(VLKT.Presentation.Interned.Name("brush"),brush);
        }
    }
}
