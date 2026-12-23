using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using VLKT.Core;
using VLKT.World;

namespace VLKT.Presentation;

/// <summary>Người qua đường chỉ có hình ảnh. Không thêm vào danh sách NPC có thể chọn.</summary>
internal sealed class StreetCrowd
{
    private sealed class Resident
    {
        public required string Model;
        public required Vector2[] Stops;
        public required float Height;
        public required float Speed;
        public required bool Patrol;
        /// <summary>Chỉ có mặt trong khoảng giờ này (qua nửa đêm được); null thì theo lịch thường.</summary>
        public (float From,float To)? Shift;
        /// <summary>Quầy hàng dựng cạnh người bán rong, dọn đi cùng người.</summary>
        public Node3D? Stall;
        public Node3D? Body;
        public AnimationPlayer? Player;
        public string? Stand, Walk, Gesture;
        public readonly Queue<Vector2> Waypoints = new();
        public int Stop;
        public float Wait;
        public bool Walking;
        public float Turn;
        public float Stride;
        public double Cycle;
        public bool Ready;
        public bool Returning;
        public bool Home;
        public float Dusk;
        public float Fade;
        public readonly List<GeometryInstance3D> Meshes=new();
    }

    private readonly MainController _game;
    private readonly Node3D _ferry;
    private bool _boatmanReady;
    private readonly Node3D _root;
    private readonly List<Resident> _people = new();
    private readonly RandomNumberGenerator _rng = new() { Seed=5329 };
    public int VisibleCount { get; private set; }

    internal StreetCrowd(Node3D root,MainController game)
    {
        _game=game;
        _ferry=root.GetNode<Node3D>("StreetFx").Get("ferry").As<Node3D>();
        _root=new Node3D { Name="StreetCrowd" };
        root.AddChild(_root);
        // Quảng trường, chợ và hai lối sang thành.
        Add("4",1.71f,1.4f,(-320,329),(-308,328.8f),(-306,326.1f),(-324,328.8f));
        // Khách và người bán dừng lại ở hai phía quầy.
        Add("3",1.89f,1.32f,(-304.2f,325.8f),(-303.8f,327.1f),(-299.4f,327.45f)).Wait=5.6f;
        Add("4",1.62f,1.45f,(-305.8f,326.1f),(-310,329),(-303,329)).Wait=5.6f;
        Add("tonnhilien",1.98f,1.82f,(-309,327.4f),(-317,327.4f),(-316,315),(-316,326),(-304,327.4f));
        Add("lieuvantung",1.91f,1.6f,(-316.7f,320),(-316.7f,330),(-318,336),(-318,341));
        Add("36",1.91f,1.2f,(-326.2f,327.4f),(-330,327.4f),(-328,329),(-326,329));
        Add("39",2.22f,2.05f,(-307,328.6f),(-283,328.6f),(-303,327),(-329,327));
        Add("69",2.22f,2.05f,(-305,328.6f),(-281,328.6f),(-301,327),(-327,327));
        Add("dieptuthu",1.98f,1.65f,(-335,339),(-335,355),(-344,356),(-335,347));
        Add("4",1.64f,1.5f,(-339,344),(-328,344),(-329,354));
        Add("31",2.05f,2.25f,(-318,345),(-296,344),(-277,344),(-268,344));
        Add("3",1.97f,1.35f,(-371,300),(-379,300),(-379,306));
        Add("36",1.95f,1.18f,(-74,327),(-67,327),(-70,320));
        Add("3",2.04f,1.35f,(-78,323),(-69,324),(-71,333));
        Add("69",2.21f,1.8f,(175,425),(190,425),(183,417));
        Add("tonnhilien",1.94f,1.38f,(244,245),(250,245),(248,232));
        Add("dieptuthu",1.94f,1.5f,(12,215),(12,224),(15,219));
        Add("lieuvantung",1.9f,1.55f,(302,379),(310,375),(299,371));
        Add("4",1.72f,1.48f,(398,467),(405,467),(400,460));
        Add("3",1.93f,1.47f,(198,-149),(208,-149),(201,-145));
        Add("tonnhilien",1.95f,1.65f,(-48,-402),(-49,-411),(-44,-404));
        Add("39",2.21f,1.94f,(-208,-240),(-197,-240),(-201,-235));
        Add("dieptuthu",1.89f,1.44f,(62,-71),(72,-69),(70,-74));
        Add("4",1.62f,1.44f,(99,-82),(105,-79),(99,-75));
        Add("39",2.14f,1.86f,(132,-65),(126,-63),(138,-64));
        Add("lieuvantung",1.96f,1.66f,(322,-71),(329,-74),(322,-80));
        Add("4",1.65f,1.48f,(330,-72),(320,-75),(325,-68));
        Add("3",1.97f,1.25f,(179,391),(185,391),(183,403));
        Add("31",1.97f,1.6f,(-332,71),(-327,69),(-324,75));
        if (WorldLayout.Active!=null) AddTownSchedule();
    }

    private static readonly (float From,float To) StallHours=(6,19), NightWatch=(19.5f,5);

    /// <summary>Lịch của nội dung "Mở rộng" (tự thiết kế): ban ngày có người bán rong, ban đêm thêm lính tuần.
    /// Chỉ là hình ảnh, NPC nhiệm vụ và cửa hàng của map gốc vẫn đứng suốt ngày đêm.</summary>
    private void AddTownSchedule()
    {
        Vendor("36",(-325,333)); Vendor("3",(-296,331)); Vendor("4",(-340,350)); // Biện Kinh
        Vendor("36",(-73,322)); Vendor("3",(181,420)); Vendor("4",(248,240));
        Vendor("36",(14,220)); Vendor("3",(305,374)); Vendor("4",(402,463));
        Watch("39",(-322,334),(-300,331),(-318,345),(-335,345));
        Watch("69",(-316,320),(-290,329),(-277,344),(-318,336));
        Watch("31",(-335,355),(-335,339),(-344,356));
        Watch("39",(-74,327),(-67,320),(-78,323)); Watch("69",(183,417),(190,425),(175,425));
        Watch("31",(244,245),(250,240),(248,232)); Watch("39",(302,379),(310,375),(299,371)); Watch("69",(12,215),(12,224),(15,219));
    }

    private void Vendor(string model,(float x,float z) at) => Add(model,1.8f,1.2f,at).Shift=StallHours;
    private void Watch(string model,params (float x,float z)[] path) => Add(model,2.15f,1.9f,path).Shift=NightWatch;

    private void BuildStall(Resident r)
    {
        var stall=VfxSidecarLoader.LoadModelWithVfx(Path.Combine(_game.World.RawDataDir,"models","war3mapImported","new217_quayhang1.glb"));
        if (stall==null) return;
        var at=r.Body!.Position+new Vector3(0,0,1.9f);
        stall.Position=Ground(Xz(at));
        stall.Scale=Vector3.One*.62f;
        _root.AddChild(stall);
        r.Stall=stall;
        r.Turn=-Mathf.Pi/2; // quay mặt ra quầy (+Z)
        foreach (var node in stall.FindChildren("*","GeometryInstance3D",true,false))
            if (node is GeometryInstance3D mesh) r.Meshes.Add(mesh);
    }

    private Resident Add(string model,float height,float speed,params (float x,float z)[] path)
    {
        var stops=Array.ConvertAll(path,p=>SeamlessWorldSwitch.Map(p.x,p.z));
        _people.Add(new Resident { Model=model, Height=height, Speed=speed, Stops=stops,
            Dusk=20.7f+(_people.Count%7)*.21f, Patrol=model is "39" or "69" or "31", Wait=_rng.RandfRange(.13f,2.6f) });
        return _people[^1];
    }

    private Vector3 Ground(Vector2 p) => new(p.X,_game.World.SampleActorHeight(p.X,p.Y),p.Y);
    private static Vector2 Xz(Vector3 p) => new(p.X,p.Z);

    private void Create(Resident r,PathingMap map)
    {
        r.Ready=true;
        for (int i=0; i<r.Stops.Length; i++)
        {
            var (x,z)=map.SnapToWalkable(r.Stops[i].X,r.Stops[i].Y,10);
            if (!map.IsWalkable(x,z)) return;
            r.Stops[i]=new Vector2((float)x,(float)z);
        }
        Dress(r,_root,Ground(r.Stops[0]));
    }

    private void Dress(Resident r,Node3D parent,Vector3 position)
    {
        var file=Path.Combine(_game.World.RawDataDir,"models","war3mapImported","NPC_"+r.Model+".glb");
        var model=VfxSidecarLoader.LoadModelWithVfx(file);
        if (model==null) return;
        float raw=ModelBounds.MeasureInStandPose(model,_root,out float low,out _);
        var ap=ActorAnimator.FindAnimationPlayer(model);
        if (!float.IsFinite(raw) || raw<.08f || ap==null) { model.QueueFree(); return; }
        r.Stand=ActorAnimator.StandClip(ap);
        var clips=ap.GetAnimationList();
        r.Walk=Array.Find(clips,c=>c.Trim().Equals("walk",StringComparison.OrdinalIgnoreCase));
        r.Gesture=Array.Find(clips,c=>c.Trim().Equals("stand 2",StringComparison.OrdinalIgnoreCase));
        if (r.Walk==null || r.Stand==null) { model.QueueFree(); return; }
        r.Body=new Node3D { Name="Resident_"+r.Model, Position=position };
        parent.AddChild(r.Body,true);
        float scale=Mathf.Clamp(r.Height/raw,.1f,6f);
        model.Scale=Vector3.One*scale;
        model.Position=Vector3.Down*(low*scale);
        r.Body.AddChild(model);
        foreach (var node in model.FindChildren("*","GeometryInstance3D",true,false))
            if (node is GeometryInstance3D mesh) r.Meshes.Add(mesh);
        r.Player=ap;
        ActorAnimator.ConfigureLoopModes(ap);
        if (r.Stops.Length>0)
        {
            r.Stride=StreetGait.Install(r.Model,r.Body,ap,r.Height,ref r.Walk,ref r.Stand,ref r.Gesture);
            r.Cycle=ap.GetAnimation(r.Walk).Length;
            ap.CallbackModeProcess=AnimationMixer.AnimationCallbackModeProcess.Manual;
        }
        ap.PlaybackDefaultBlendTime=.105;
        ap.Play(r.Wait>3f ? r.Gesture??r.Stand : r.Stand,0);
        ap.Seek(_rng.RandfRange(0,.7f)*ap.CurrentAnimationLength,true);
        r.Turn=_rng.RandfRange(-2.9f,-.3f);
        r.Body.Rotation=new Vector3(0,r.Turn,0);
    }

    private static bool OnDuty((float From,float To) s,float hour) => s.From<s.To ? hour>=s.From && hour<s.To : hour>=s.From || hour<s.To;

    private void Route(Resident r,PathingMap map,Vector2 from)
    {
        r.Stop=r.Returning ? 0 : (r.Stop+1)%r.Stops.Length;
        var stop=r.Stops[r.Stop];
        foreach (var (x,z) in Pathfinder.FindPath(map,from.X,from.Y,stop.X,stop.Y,1300))
            r.Waypoints.Enqueue(new Vector2((float)x,(float)z));
        if (r.Waypoints.Count==0) r.Wait=2f;
    }

    internal void Update(float dt,Vector3 focus,Vector3 hero,bool streets,float hour,float rain)
    {
        VisibleCount=0;
        if (_game.Net.Pathing is not { } map) return;
        if (_ferry.Visible && !_boatmanReady)
        {
            _boatmanReady=true;
            var skipper=new Resident { Model="detuminhgiao", Stops=Array.Empty<Vector2>(), Speed=0, Height=1.72f, Patrol=false };
            Dress(skipper,_ferry.Get("hull").As<Node3D>(),new Vector3(1.46f,.226f,0));
            if (skipper.Body!=null) skipper.Body.Rotation=new Vector3(0,-.45f,0);
        }
        int createBudget=1;
        foreach (var r in _people)
        {
            var p=r.Body==null ? r.Stops[0] : Xz(r.Body.Position);
            bool nearby=streets && p.DistanceSquaredTo(Xz(focus))<55*55;
            bool late=r.Shift is { } shift ? !OnDuty(shift,hour) : !r.Patrol && (hour<5.4f || hour>r.Dusk);
            if (nearby && !late && !r.Ready && createBudget>0) { Create(r,map); if (r.Shift==StallHours && r.Body!=null) BuildStall(r); createBudget--; }
            if (r.Body==null || r.Player==null) continue;
            if (r.Returning!=late)
            {
                r.Returning=late;
                r.Home=false;
                r.Waypoints.Clear();
                r.Wait=0;
            }
            if (late && (!nearby || !r.Body.Visible || p.DistanceSquaredTo(r.Stops[0])<.35f || r.Wait>0))
                r.Home=true;
            float fade=nearby ? Mathf.MoveToward(r.Fade,r.Home ? 1 : 0,dt*1.2f) : 1;
            if (r.Fade!=fade)
            {
                r.Fade=fade;
                foreach (var mesh in r.Meshes) mesh.Transparency=fade;
            }
            bool show=nearby && fade<1;
            if (r.Body.Visible!=show)
            {
                r.Body.Visible=show;
                if (r.Stall!=null) r.Stall.Visible=show;
                r.Body.ProcessMode=show ? Node.ProcessModeEnum.Inherit : Node.ProcessModeEnum.Disabled;
            }
            if (!show) continue;
            VisibleCount++;
            p=Xz(r.Body.Position);
            r.Wait-=dt;
            if (!r.Home && r.Stops.Length>1 && r.Wait<=0 && r.Waypoints.Count==0) Route(r,map,p);
            float speed=r.Speed*(1+rain*.41f);
            bool moving=false;
            if (!r.Home && r.Waypoints.TryPeek(out Vector2 target))
            {
                var dir=(target-p).Normalized();
                var next=p.MoveToward(target,speed*dt);
                var toHero=Xz(hero)-p;
                bool yield=toHero.LengthSquared()<1.1f && dir.Dot(toHero)>.05f;
                foreach (var other in _people)
                {
                    if (other==r) break; // một người nhường, tránh cả hai cùng dừng
                    if (other.Body is not { Visible:true } || !other.Walking) continue;
                    var gap=Xz(other.Body.Position)-p;
                    if (gap.LengthSquared()<.65f && dir.Dot(gap)>.05f) { yield=true; break; }
                }
                if (yield)
                {
                    // Step aside on a clear stretch without crossing a wall or a planter.
                    var side=new Vector2(-dir.Y,dir.X);
                    var dodge=p+side*.85f;
                    if (map.HasClearance(p.X,p.Y,dodge.X,dodge.Y)
                        && map.HasClearance(dodge.X,dodge.Y,target.X,target.Y)
                        && dodge.DistanceSquaredTo(Xz(hero))>toHero.LengthSquared())
                    {
                        dir=side;
                        next=p.MoveToward(dodge,speed*dt);
                        yield=false;
                    }
                }
                if (!yield)
                {
                    if (dir.LengthSquared()>.01f) r.Turn=Mathf.Atan2(-dir.Y,dir.X);
                    // Turn towards the path before advancing, especially on a patrol U-turn.
                    float angle=Mathf.Abs(Mathf.AngleDifference(r.Body.Rotation.Y,r.Turn));
                    if (angle>.28f) next=p;
                    else
                    {
                        r.Body.Position=Ground(next);
                        moving=!next.IsEqualApprox(p);
                    }
                    if (next.IsEqualApprox(target))
                    {
                        r.Waypoints.Dequeue();
                        if (r.Waypoints.Count==0)
                        {
                            r.Wait=r.Patrol ? .54f : _rng.RandfRange(2.4f,6f)*(1-.75f*rain);
                            if (!r.Patrol) r.Turn+=_rng.RandfRange(-1.7f,1.7f);
                        }
                    }
                }
            }
            if (!moving && !r.Patrol && r.Stall==null && r.Waypoints.Count==0)
            {
                foreach (var other in _people)
                {
                    if (other==r || other.Body is not { Visible:true } || other.Walking) continue;
                    var gap=Xz(other.Body.Position)-p;
                    if (gap.LengthSquared() is >.64f and <8f) { r.Turn=Mathf.Atan2(-gap.Y,gap.X); break; }
                }
            }
            r.Body.Rotation=new Vector3(0,Mathf.RotateToward(r.Body.Rotation.Y,r.Turn,dt*7.2f),0);
            if (r.Walking!=moving)
            {
                r.Walking=moving;
                r.Player.Play(moving ? r.Walk! : r.Gesture??r.Stand!);
            }
            // Sample once after movement. Partial steps, rain and changes in frame rate
            // all use the distance actually covered, including the last step at a stop.
            float distance=p.DistanceTo(Xz(r.Body.Position));
            r.Player.SpeedScale=moving && dt>0 ? (float)(r.Cycle*distance/(r.Stride*dt)) : 1f;
            r.Player.Advance(dt);
        }
    }
}

