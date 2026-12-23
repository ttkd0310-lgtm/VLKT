using System;
using System.Collections.Generic;
using System.IO;
using Godot;

namespace VLKT.Presentation.Vfx.Mdx;

/// <summary>
/// Một hiệu ứng dựng từ model MDX gốc: mesh và xương từ .glb, particle/ribbon/vật liệu từ .vfx.json.
/// Chạy các chuỗi hoạt hoạ giống game gốc: Birth → Stand (giữ theo thời gian yêu cầu) → Death, rồi chờ hạt tàn hết thì tự xoá.
/// </summary>
public partial class MdxEffect : Node3D
{
    private static readonly Dictionary<string, (Node3D scene, MdxSidecar? sc)> Templates = new();

    private MdxSidecar _sc = new();
    private Node3D _scene = null!;
    private AnimationPlayer? _anim;
    private readonly List<MdxParticleEmitter> _pe = new();
    private readonly List<MdxRibbonEmitter> _re = new();
    private readonly List<string> _stages = new();
    private int _stage = -1;
    private MdxSequence? _seq;
    private float _localMs;
    /// <summary>Thời gian đã ở pha hiện tại (không quay vòng), dùng để đếm thời gian giữ pha Stand.</summary>
    private float _stageMs;
    private bool _emitting = true;
    private bool _holdForever;
    private float _holdMs;
    private float _deadTimer;

    /// <summary>Số giây giữ pha Stand trước khi chuyển sang Death; âm = giữ mãi cho tới khi gọi Destroy().</summary>
    private MdxEffect(float holdSeconds) { _holdMs = holdSeconds * 1000f; _holdForever = holdSeconds < 0; }

    /// <summary>Dựng hiệu ứng từ file glb; trả null nếu thiếu file. Model chỉ có pha Death sẽ chạy Death ngay (giống AddSpecialEffect rồi DestroyEffect liền).</summary>
    public static MdxEffect? Create(string glbPath, float holdSeconds, bool followScale = false)
    {
        if (!Templates.TryGetValue(glbPath, out var t) || !GodotObject.IsInstanceValid(t.scene))
        {
            if (!File.Exists(glbPath)) return null;
            var doc = new GltfDocument(); var state = new GltfState();
            if (doc.AppendFromFile(glbPath, state) != Error.Ok || doc.GenerateScene(state) is not Node3D scene) return null;
            var sc = MdxSidecar.Load(Path.ChangeExtension(glbPath, ".vfx.json"));
            t = (scene, sc);
            Templates[glbPath] = t;
        }
        var fx = new MdxEffect(holdSeconds) { _sc = t.sc ?? new MdxSidecar(), FollowScale = followScale };
        fx._scene = (Node3D)t.scene.Duplicate();
        fx.AddChild(fx._scene);
        fx._anim = FindAnimationPlayer(fx._scene);
        fx.SetupSurfaces(fx._scene);
        return fx;
    }

    private static AnimationPlayer? FindAnimationPlayer(Node n)
    {
        if (n is AnimationPlayer ap) return ap;
        foreach (var c in n.GetChildren()) { var r = FindAnimationPlayer(c); if (r != null) return r; }
        return null;
    }

    private sealed class Surface { public ShaderMaterial Mat = null!; public MdxLayerDef Layer = null!; public MdxGeosetDef? Geo; public float LastAlpha = -1; public Color? LastTint; }
    private readonly List<Surface> _surfaces = new();

    /// <summary>Gán vật liệu riêng cho từng mặt lưới của hiệu ứng này (mỗi lớp của vật liệu MDX là một lớp trộn) để hoạt hoạ độ mờ không ảnh hưởng bản khác.</summary>
    private void SetupSurfaces(Node root)
    {
        int order = 0;
        void Walk(Node node)
        {
            if (node is MeshInstance3D mi && mi.Mesh != null)
                for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++, order++)
                {
                    var geo = order < _sc.Geosets.Count ? _sc.Geosets[order] : null;
                    int idx = geo?.MaterialId ?? -1;
                    if (OS.GetEnvironment("VLKT_FXDEBUG") != "") { var arr = mi.Mesh.SurfaceGetArrays(s); var vs = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var mn = vs.Length > 0 ? vs[0] : Vector3.Zero; var mx = mn; foreach (var v in vs) { mn = new Vector3(Mathf.Min(mn.X, v.X), Mathf.Min(mn.Y, v.Y), Mathf.Min(mn.Z, v.Z)); mx = new Vector3(Mathf.Max(mx.X, v.X), Mathf.Max(mx.Y, v.Y), Mathf.Max(mx.Z, v.Z)); } GD.Print($"[MDX] surf {order} verts={vs.Length} min={mn} max={mx} skin={mi.Skin != null} node={mi.Name}"); }
                    if (idx < 0)
                    {
                        string name = mi.Mesh.SurfaceGetMaterial(s)?.ResourceName ?? "";
                        if (!name.StartsWith("mat_") || !int.TryParse(name.AsSpan(4), out idx)) continue;
                    }
                    if (idx >= _sc.Materials.Count || _sc.Materials[idx].Layers.Count == 0) continue;
                    Material? first = null; ShaderMaterial? prev = null;
                    foreach (var l in _sc.Materials[idx].Layers)
                    {
                        var m = (ShaderMaterial)MdxMaterials.Make(l.Texture, MdxMaterials.BlendOfLayer(l.FilterMode), atlas: false, twoSided: true,
                            depthWrite: l.FilterMode <= 1, alphaCut: l.FilterMode == 1).Duplicate();
                        if (first == null) first = m; else prev!.NextPass = m;
                        prev = m;
                        _surfaces.Add(new Surface { Mat = m, Layer = l, Geo = geo });
                    }
                    mi.SetSurfaceOverrideMaterial(s, first);
                    if (OS.GetEnvironment("VLKT_FXDEBUG2") == order.ToString()) mi.SetSurfaceOverrideMaterial(s, new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = Colors.Red, CullMode = BaseMaterial3D.CullModeEnum.Disabled });
                }
            foreach (var c in node.GetChildren()) Walk(c);
        }
        Walk(root);
        if (OS.GetEnvironment("VLKT_FXDEBUG") != "") GD.Print($"[MDX] {_sc.Name} surfaces={order} geosets={_sc.Geosets.Count} layers={_surfaces.Count} pe={_sc.ParticleEmitters2.Count} re={_sc.RibbonEmitters.Count}");
    }

    private void UpdateSurfaces(float t, float s, float e)
    {
        foreach (var f in _surfaces)
        {
            float a = f.Layer.Tracks.Alpha != null && f.Layer.Tracks.Alpha.TrySample(t, s, e, _sc.GlobalSequences, out var lv) ? lv[0] : f.Layer.Alpha;
            var tint = Colors.White;
            if (f.Geo != null)
            {
                a *= f.Geo.Tracks.Alpha != null && f.Geo.Tracks.Alpha.TrySample(t, s, e, _sc.GlobalSequences, out var gv) ? gv[0] : f.Geo.Alpha;
                if (f.Geo.UseColor)
                {
                    var c = f.Geo.Color;
                    if (f.Geo.Tracks.Color != null && f.Geo.Tracks.Color.TrySample(t, s, e, _sc.GlobalSequences, out var cv) && cv.Length >= 3) c = cv;
                    tint = new Color(c[0], c[1], c[2]);
                }
            }
            if (Mathf.Abs(a - f.LastAlpha) > 1e-3f) { f.Mat.SetShaderParameter(VLKT.Presentation.Interned.Name("alpha_mul"), a); f.LastAlpha = a; }
            if (tint != f.LastTint) { f.Mat.SetShaderParameter(VLKT.Presentation.Interned.Name("tint"), new Vector3(tint.R, tint.G, tint.B)); f.LastTint = tint; }
        }
    }

    public static void ClearTemplates()
    {
        foreach (var template in Templates.Values)
            if (GodotObject.IsInstanceValid(template.scene)) template.scene.Free();
        Templates.Clear();
    }

    // VFX thay thế từ file ngoài (glb / flipbook): không có sidecar MDX, sống theo thời gian và tự xoá.
    private bool _custom;
    private float _customT, _customLife, _customTail;
    private Action<float>? _customTick;
    private bool _customEnding;
    private Native.NativePreset? _native;

    /// <summary>
    /// Bọc một nút hiệu ứng ngoài để mọi chỗ gọi (đặt, gắn, giữ, DestroyAfter) dùng như model gốc.
    /// holdSeconds âm = giữ tới khi Destroy(); không thì sống max(hold, lifeSeconds) giây. tick nhận thời gian đã trôi (đã nhân TimeScale).
    /// </summary>
    public static MdxEffect Custom(Node3D content, float holdSeconds, float lifeSeconds, Action<float>? tick, Native.NativePreset? native = null)
    {
        var fx = new MdxEffect(holdSeconds) { _custom = true, _customLife = Math.Max(0.05f, lifeSeconds), _customTick = tick, _native = native, _scene = content };
        fx.AddChild(content);
        return fx;
    }

    public bool IsCustom => _custom;

    public override void _Ready()
    {
        if (_custom) return;
        BuildEmitters();
        BuildStages();
        NextStage();
    }

    private void BuildEmitters()
    {
        var skel = FindSkeleton(_scene);
        foreach (var d in _sc.ParticleEmitters2) _pe.Add(new MdxParticleEmitter(d, _sc, this, Binder(this, skel, d.Name, d.Pivot), FollowScale));
        foreach (var d in _sc.RibbonEmitters) _re.Add(new MdxRibbonEmitter(d, _sc, this, Binder(this, skel, d.Name, d.Pivot)));
    }

    /// <summary>Vị trí/hướng của nút phát: xương cùng tên nếu có (đi theo hoạt hoạ), nếu không thì điểm gốc cố định của model.</summary>
    internal static Func<Transform3D> Binder(Node3D root, Skeleton3D? skel, string name, float[] pivot)
    {
        int bone = skel?.FindBone(name) ?? -1;
        if (skel != null && bone >= 0) return () => skel.GlobalTransform * skel.GetBoneGlobalPose(bone);
        var local = new Vector3(pivot[0], pivot[1], pivot[2]);
        return () => root.GlobalTransform * new Transform3D(Basis.Identity, local);
    }

    internal static Skeleton3D? FindSkeleton(Node n)
    {
        if (n is Skeleton3D s) return s;
        foreach (var c in n.GetChildren()) { var r = FindSkeleton(c); if (r != null) return r; }
        return null;
    }

    private void BuildStages()
    {
        bool birth = _sc.Sequence("birth") != null, stand = _sc.Sequence("stand") != null, death = _sc.Sequence("death") != null;
        if (birth) _stages.Add("birth");
        if (stand && (_holdMs > 0 || _holdForever)) _stages.Add("stand");
        if (death) _stages.Add("death");
        if (_stages.Count == 0 && _sc.Sequences.Count > 0) _stages.Add(_sc.Sequences[0].Name);
    }

    /// <summary>Báo hiệu ứng kết thúc (như DestroyEffect): chạy nốt Death rồi dọn.</summary>
    /// <summary>Tóm tắt nội dung model để hiển thị trong phòng thử hiệu ứng.</summary>
    public string Describe()
    {
        if (_custom) return $"VFX thay thế: {_scene.Name}\nĐã chạy {_customT:0.00}s / sống {(_holdForever ? "tới khi huỷ" : $"{Math.Max(_holdMs / 1000f, _customLife):0.00}s")}";
        string seqs = string.Join(", ", _sc.Sequences.ConvertAll(q => $"{q.Name} {(q.EndMs - q.StartMs) / 1000f:0.0#}s"));
        int live = 0; foreach (var p in _pe) live += p.Alive;
        return $"{_sc.Name}\nChuỗi: {seqs}\nParticle {_sc.ParticleEmitters2.Count} (đang sống {live}) · Ribbon {_sc.RibbonEmitters.Count} · Mặt lưới {_sc.Geosets.Count} · Lớp vật liệu {_surfaces.Count}\nGiai đoạn: {(_stage >= 0 && _stage < _stages.Count ? _stages[_stage] : "đã xong")}";
    }

    /// <summary>Hệ số tốc độ chạy hoạt hoạ, hạt và dải (BlzSetSpecialEffectTimeScale).</summary>
    public float TimeScale { get; set; } = 1f;
    /// <summary>true = cỡ hạt đi theo cỡ của nhân vật mang hiệu ứng (ngoại hình); false = cỡ gốc của map (chiêu thức). Đặt trước khi vào scene.</summary>
    public bool FollowScale { get; init; }

    public void Destroy()
    {
        if (_holdForever && _native is { FadesItself: true }) { Cancel(); return; }
        // Thay thế đang giữ mãi: mờ nhanh rồi xoá; có thời gian sống riêng thì chạy nốt như pha Death.
        if (_custom && _holdForever && !_customEnding) { _customEnding = true; _customTail = 0; }
        _holdForever = false; _holdMs = 0;
    }

    /// <summary>Báo một đợt sát thương trúng các vị trí này; chỉ hiệu ứng dựng sẵn biết vẽ đòn vào từng nạn nhân.</summary>
    public void Strike(IReadOnlyList<Vector3> victims) => _native?.Strike(victims);

    /// <summary>Hiệu ứng dựng sẵn bên trong; null với model gốc và file ngoài.</summary>
    public Native.NativePreset? Preset => _native;

    /// <summary>Kéo dài hiệu ứng dựng sẵn thêm seconds giây tính từ bây giờ (trúng lại thì giữ hình cũ thay vì dựng chồng).</summary>
    public void Extend(float seconds)
    {
        if (_native == null || _holdForever) return;
        _native.Hold = Math.Max(_native.Hold, _customT + seconds);
        _holdMs = _native.Hold * 1000f;
    }

    private bool _cancelled;

    /// <summary>Huỷ trước hạn dù đang giữ: hiệu ứng dựng sẵn tự tắt dần, model gốc chạy Death.</summary>
    public void Cancel()
    {
        if (_cancelled) return;
        _cancelled = true;
        if (_native != null)
        {
            _native.EndEarly(_customT);
            _holdForever = false; _holdMs = 0;
            _customLife = _native.Life;
            return;
        }
        if (_custom) _holdForever = true; // Destroy chỉ mờ nhanh khi đang giữ mãi
        DestroyAfter(0);
    }

    public void DestroyAfter(double seconds)
    {
        void Finish()
        {
            Destroy();
            if (_custom) return;
            int death = _stages.IndexOf("death");
            if (death < 0 || _stage >= death) return;
            _stage = death - 1;
            NextStage();
        }
        if (seconds <= 0) Finish();
        else CreateTween().TweenInterval(seconds).Finished += Finish;
    }

    private void NextStage()
    {
        _stage++;
        if (OS.GetEnvironment("VLKT_FXDEBUG") != "") GD.Print($"[MDX] {_sc.Name} stage->{_stage} of [{string.Join(',', _stages)}] hold={_holdMs} forever={_holdForever}");
        if (_stage >= _stages.Count) { _emitting = false; _seq = null; return; }
        _seq = _sc.Sequence(_stages[_stage]);
        _localMs = 0;
        _stageMs = 0;
        if (_seq != null && _anim != null)
        {
            string anim = FindAnim(_seq.Name);
            if (anim != "" && OS.GetEnvironment("VLKT_FXDEBUG3") == "")
            {
                // Stand lặp liên tục trong suốt thời gian giữ (như WC3); Birth/Death chạy một lần.
                bool loop = _seq.Name.Equals("stand", StringComparison.OrdinalIgnoreCase);
                _anim.GetAnimation(anim).LoopMode = loop ? Animation.LoopModeEnum.Linear : Animation.LoopModeEnum.None;
                _anim.Play(anim); _anim.SpeedScale = 1f;
            }
        }
    }

    private string FindAnim(string seq)
    {
        if (_anim == null) return "";
        foreach (var a in _anim.GetAnimationList()) if (string.Equals(a, seq, StringComparison.OrdinalIgnoreCase)) return a;
        return "";
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta * TimeScale;
        if (_custom) { ProcessCustom(dt); return; }
        float s = 0, e = 0, t = 0;
        if (_seq != null)
        {
            _localMs += dt * 1000f; _stageMs += dt * 1000f; s = _seq.StartMs; e = _seq.EndMs; t = s + _localMs;
            float len = e - s;
            bool isStand = _seq.Name.Equals("stand", StringComparison.OrdinalIgnoreCase);
            if (isStand && !_holdForever && _stageMs >= _holdMs) NextStage();
            else if (isStand && _localMs >= len) { _localMs %= Math.Max(1f, len); t = s + _localMs; }
            else if (!isStand && _localMs >= len) { NextStage(); }
        }
        UpdateSurfaces(t, s, e);
        _scene.Visible = _seq != null;
        foreach (var p in _pe) p.Update(dt, t, s, e, _emitting);
        foreach (var r in _re) r.Update(dt, t, s, e, _emitting);
        if (_emitting) return;
        // Đã hết các pha: chờ hạt và dải còn lại tàn rồi giải phóng.
        int alive = 0;
        foreach (var p in _pe) alive += p.Alive;
        foreach (var r in _re) alive += r.Alive;
        _deadTimer += dt;
        if (alive == 0 || _deadTimer > 8f) Cleanup();
    }

    private void ProcessCustom(float dt)
    {
        // VFX ngoài tính theo mét: gắn vào người (model có scale riêng) thì bù scale của cha để giữ đúng cỡ.
        if (GetParent() is Node3D par)
        {
            var ps = par.GlobalTransform.Basis.Scale;
            if (ps.X > 1e-4f && ps.Y > 1e-4f && ps.Z > 1e-4f) Scale = new Vector3(1f / ps.X, 1f / ps.Y, 1f / ps.Z);
        }
        if (_customT < 0.5f && _customT + dt >= 0.5f && System.Environment.GetEnvironmentVariable("VLKT_FXDEBUG") != null)
            GD.Print($"[VFX] custom at {GlobalPosition} scale {GlobalTransform.Basis.Scale} visible {IsVisibleInTree()} parent {GetParent()?.Name}");
        _customT += dt;
        _customTick?.Invoke(_customT);
        if (_customEnding)
        {
            // Huỷ khi đang giữ: mờ dần 0.25 s thay cho pha Death.
            _customTail += dt;
            float a = Mathf.Clamp(1f - _customTail / 0.25f, 0f, 1f);
            _scene.Scale = Vector3.One * Mathf.Max(0.001f, 0.6f + 0.4f * a);
            if (_customTail >= 0.25f) QueueFree();
            return;
        }
        if (_holdForever) return;
        if (_customT >= Math.Max(_holdMs / 1000f, _customLife)) QueueFree();
    }

    private void Cleanup()
    {
        foreach (var p in _pe) p.Free();
        foreach (var r in _re) r.Free();
        QueueFree();
    }

    public override void _ExitTree() { if (_custom) return; foreach (var p in _pe) p.Free(); foreach (var r in _re) r.Free(); }
}
