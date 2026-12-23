using System;
using System.IO;
using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.Presentation.Vfx;
using VLKT.Presentation.Vfx.Mdx;
using VLKT.UI;

namespace VLKT.Tools;

/// <summary>
/// Phòng thử hiệu ứng độc lập (không cần vào game/mạng): chọn model gốc, phát, lặp, giữ lâu, chỉnh tốc độ,
/// xoay/zoom camera để so sánh từng hiệu ứng với clip tham chiếu. Chạy: Godot --path game res://VfxLab.tscn
/// </summary>
public partial class VfxLab : Node3D
{
    public override void _ExitTree()
    {
        _lib?.ClearTemplates();
        _libOrig?.ClearTemplates();
        MdxEffect.ClearTemplates();
        CustomVfxFactory.ClearCache();
    }

    private VfxModelLibrary _lib = null!;
    private Camera3D _cam = null!;
    private Node3D _stage = null!;
    private ItemList _list = null!;
    private LineEdit _filter = null!;
    private SpinBox _hold = null!, _height = null!, _repeat = null!;
    private CheckBox _loop = null!;
    private Label _info = null!, _status = null!;
    private MdxEffect? _fx;
    private MeshInstance3D? _dummy;
    private string[] _all = Array.Empty<string>();
    private string _current = "";
    private float _yaw = 0.6f, _pitch = 0.45f, _dist = 17f, _loopT;
    private Vector3 _target = new(3, 1.5f, 0);

    public override void _Ready()
    {
        string raw = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "data", "raw"));
        _lib = new VfxModelLibrary(raw);
        _content = ContentDatabase.LoadFromDirectory(ProjectSettings.GlobalizePath("res://Content"));
        SetupOverrides(raw);
        _all = Directory.GetFiles(Path.Combine(raw, "vfx"), "*.glb").Select(f => Path.GetFileNameWithoutExtension(f)).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
        LoadActorLists(raw);
        var a0 = OS.GetCmdlineUserArgs();
        if (float.TryParse(a0.FirstOrDefault(a => a.StartsWith("target-dist="))?[12..], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var td)) _targetDist = td;
        SetupWorld();
        SetupUi();
        Refill();
        var args = OS.GetCmdlineUserArgs();
        string pre = args.FirstOrDefault(a => a.StartsWith("model="))?.Substring(6) ?? "";
        if (double.TryParse(args.FirstOrDefault(a => a.StartsWith("hold="))?.Substring(5), out var hv)) _hold.Value = hv;
        string hero = args.FirstOrDefault(a => a.StartsWith("hero="))?.Substring(5) ?? "";
        string boss = args.FirstOrDefault(a => a.StartsWith("boss="))?.Substring(5) ?? "";
        int hi = _heroes.FindIndex(h => h.Label == hero || h.Id == hero || h.Id.StartsWith(hero + ":")), bi = _bosses.FindIndex(b => b.Label.StartsWith(boss + " "));
        if (hero != "" && hi >= 0) { _heroPick.Select(hi + 1); SetCaster(_heroes[hi]); SelectSect(_heroes[hi].Id); }
        if (boss != "" && bi >= 0) { _bossPick.Select(bi + 1); SetTarget(_bosses[bi]); }
        // quality=Low|Medium|High: chụp ở mức đồ hoạ khác, chỉ trong lần chạy này.
        if (Enum.TryParse<GraphicsQuality>(Arg("quality"), true, out var wanted)) { UiSettings.Quality = wanted; UiSettings.Apply(GetWindow()); }
        SetupVictimArgs();
        if (args.Contains("chest")) _where.Select(1);
        if (pre != "") { _current = pre; Play(); }
        if (_fx != null && double.TryParse(args.FirstOrDefault(a => a.StartsWith("destroy-after="))?.Substring(14),
            System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double seconds)
            && double.IsFinite(seconds) && seconds >= 0) _fx.DestroyAfter(seconds);
        string? mobCast = args.FirstOrDefault(a => a.StartsWith("mob-cast="))?[9..];
        if (!string.IsNullOrEmpty(mobCast)) PreviewMobCast(mobCast, raw);
        if (Arg("pets") != null) { SetupVideo(args); PreviewPets(raw); return; }
        if (Arg("mob-attack") is { Length: > 0 } mobAttack) { SetupVideo(args); PreviewMobAttacks(mobAttack, raw); return; }
        string castId = args.FirstOrDefault(a => a.StartsWith("cast-id="))?[8..] ?? "";
        if (castId != "") GetTree().CreateTimer(0.8).Timeout += () => CastById(castId);
        if (float.TryParse(args.FirstOrDefault(a => a.StartsWith("quit="))?[5..], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var quitAt))
            GetTree().CreateTimer(quitAt).Timeout += () => GetTree().Quit();
        if (args.Contains("video")) SetupVideo(args);
        if (args.FirstOrDefault(a => a.StartsWith("bench="))?[6..] is { Length: > 0 } bench) RunBench(bench, args.FirstOrDefault(a => a.StartsWith("quality="))?[8..] ?? "");
        string castKey = args.FirstOrDefault(a => a.StartsWith("cast="))?.Substring(5) ?? "";
        if (castKey != "") GetTree().CreateTimer(0.6).Timeout += () => { var sk = _sectSkills.FirstOrDefault(x => x.Hotkey == castKey); if (sk != null) Cast(sk); };
        float shotAt = float.TryParse(args.FirstOrDefault(a => a.StartsWith("at="))?.Substring(3), out var sa) ? sa : 1.2f;
        string shot = args.FirstOrDefault(a => a.StartsWith("shot="))?.Substring(5) ?? "";
        if (shot != "" && Arg("shots") is { } series) ShootSeries(shot, series);
        else if (shot != "")
        {
            if (args.Contains("close")) { _dist = Number("dist", 7); _target = new Vector3(Number("look", 0), _dist < 6 ? 1.1f : 2, 0); UpdateCam(); }
            GetTree().CreateTimer(shotAt).Timeout += () => { GetViewport().GetTexture().GetImage().SavePng(shot); GetTree().Quit(); };
        }
    }

    private void SetupWorld()
    {
        var env = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.07f, 0.08f, 0.1f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.55f, 0.55f, 0.6f), AmbientLightEnergy = 0.8f };
        // Glow giống môi trường game (GraphicsUpgrade + vùng mặc định) để màu HDR của VFX loé đúng như lúc chơi.
        env.TonemapMode = Godot.Environment.ToneMapper.Filmic;
        env.GlowEnabled = true;
        env.GlowHdrThreshold = 1.25f;
        env.GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Softlight;
        env.GlowIntensity = 0.34f;
        env.GlowBloom = 0.08f;
        AddChild(new WorldEnvironment { Environment = env });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-55, 30, 0) });
        var ground = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(80, 80) } };
        ground.MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.32f, 0.3f, 0.26f) };
        AddChild(ground);
        // Lưới 1 m để ước lượng kích thước hiệu ứng.
        var im = new ImmediateMesh();
        im.SurfaceBegin(Mesh.PrimitiveType.Lines);
        for (int i = -10; i <= 10; i++)
        {
            im.SurfaceAddVertex(new Vector3(i, 0.01f, -10)); im.SurfaceAddVertex(new Vector3(i, 0.01f, 10));
            im.SurfaceAddVertex(new Vector3(-10, 0.01f, i)); im.SurfaceAddVertex(new Vector3(10, 0.01f, i));
        }
        im.SurfaceEnd();
        AddChild(new MeshInstance3D { Mesh = im, MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1, 1, 1, 0.12f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha } });
        // Nhân vật giả cao 1.8 m để so tỉ lệ.
        _dummy = new MeshInstance3D { Mesh = new CapsuleMesh { Radius = 0.3f, Height = 1.8f }, Position = new Vector3(0, 0.9f, 0), MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.6f, 0.65f, 0.8f) } };
        AddChild(_dummy);
        _stage = new Node3D { Name = "Stage" };
        AddChild(_stage);
        _cam = new Camera3D { Fov = 45, Current = true };
        AddChild(_cam);
        UpdateCam();
    }

    private void SetupUi()
    {
        var layer = _uiLayer = new CanvasLayer();
        AddChild(layer);
        var panel = new PanelContainer { Position = new Vector2(8, 8), CustomMinimumSize = new Vector2(330, 0) };
        layer.AddChild(panel);
        var v = new VBoxContainer();
        panel.AddChild(v);
        _filter = new LineEdit { PlaceholderText = "Lọc model (vd CLTS, tiaset, vanloi)…" };
        _filter.TextChanged += _ => Refill();
        v.AddChild(_filter);
        _list = new ItemList { CustomMinimumSize = new Vector2(0, 150) };
        _list.ItemSelected += i => { _current = _list.GetItemText((int)i); Play(); };
        v.AddChild(_list);
        SetupSkillUi(layer); SetupCastingUi(layer); SetupOverrideUi(layer, v);
        SetupActorUi(v);
        _hold = Spin(v, "Giữ pha Stand (giây, -1 = mãi):", 0, -1, 30, 0.1);
        _height = Spin(v, "Nâng cao so với mặt đất (m):", 0, 0, 5, 0.1);
        _loop = new CheckBox { Text = "Tự lặp lại" };
        v.AddChild(_loop);
        _repeat = Spin(v, "Chu kỳ lặp (giây):", 4, 1, 30, 0.5);
        var row = new HBoxContainer();
        v.AddChild(row);
        Btn(row, "Phát lại", Play);
        Btn(row, "Kết thúc (Death)", () => _fx?.Destroy());
        Btn(row, "Xoá", Clear);
        var sp = new HSlider { MinValue = 0.1, MaxValue = 2, Step = 0.05, Value = 1 };
        sp.ValueChanged += x => Engine.TimeScale = x;
        v.AddChild(new Label { Text = "Tốc độ phát (0.1x – 2x)" });
        v.AddChild(sp);
        _status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(300, 0) };
        v.AddChild(_status);
        _info = new Label { Position = new Vector2(350, 8) };
        layer.AddChild(_info);
    }

    private static SpinBox Spin(Container parent, string text, double val, double min, double max, double step)
    {
        parent.AddChild(new Label { Text = text });
        var s = new SpinBox { MinValue = min, MaxValue = max, Step = step, Value = val };
        parent.AddChild(s);
        return s;
    }

    internal static void Btn(Container parent, string text, Action act) { var b = new Button { Text = text }; b.Pressed += act; parent.AddChild(b); }

    private void Refill()
    {
        string f = _filter.Text.Trim();
        _list.Clear();
        foreach (var n in _all) if (f == "" || n.Contains(f, StringComparison.OrdinalIgnoreCase)) _list.AddItem(n);
        _status.Text = $"{_list.ItemCount}/{_all.Length} model · Chuột phải xoay · Chuột giữa kéo · Lăn zoom · Space phát lại";
    }

    private void Clear() { if (_fx != null && IsInstanceValid(_fx)) _fx.QueueFree(); _fx = null; }

    private void Play()
    {
        Clear();
        if (_current == "") return;
        _fx = _lib.SpawnEffect(_current, (float)_hold.Value);
        if (_fx == null) { _info.Text = $"Không dựng được {_current}"; return; }
        _stage.AddChild(_fx);
        _fx.Position = EffectAnchor();
        _loopT = 0;
    }

    public override void _Process(double delta)
    {
        if (_previewWorld is { } world)
        {
            world.Tick(delta);
            foreach (var entity in world.EntitySource()) entity.Tick(delta);
            _previewTargetTick?.Invoke(delta);
        }
        if (_fx != null && IsInstanceValid(_fx)) _info.Text = _fx.Describe();
        else if (_current != "") _info.Text = _current + "\n(đã xong)";
        _loopT += (float)delta / Mathf.Max((float)Engine.TimeScale, 0.01f);
        if (_loop.ButtonPressed && _current != "" && _loopT >= _repeat.Value) Play();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseMotion m)
        {
            if (m.ButtonMask.HasFlag(MouseButtonMask.Right)) { _yaw -= m.Relative.X * 0.008f; _pitch = Mathf.Clamp(_pitch + m.Relative.Y * 0.008f, -0.2f, 1.5f); UpdateCam(); }
            else if (m.ButtonMask.HasFlag(MouseButtonMask.Middle))
            {
                var b = _cam.GlobalTransform.Basis;
                _target += (-b.X * m.Relative.X + b.Y * m.Relative.Y) * 0.02f * (_dist / 14f);
                UpdateCam();
            }
        }
        else if (e is InputEventMouseButton w && w.Pressed)
        {
            if (w.ButtonIndex == MouseButton.WheelUp) { _dist = Mathf.Max(2, _dist * 0.9f); UpdateCam(); }
            else if (w.ButtonIndex == MouseButton.WheelDown) { _dist = Mathf.Min(80, _dist * 1.1f); UpdateCam(); }
            else if (w.ButtonIndex == MouseButton.Left) CancelChannel(); // click đất = lệnh đi: huỷ gồng
        }
        else if (e is InputEventKey k && k.Pressed && !k.Echo) { if (k.Keycode == Key.Space) Play(); else if (k.Keycode == Key.Escape) CancelChannel(); else TryHotkey(k.Keycode); }
    }

    private CanvasLayer _uiLayer = null!;

    /// <summary>
    /// Quay video duyệt VFX (Godot --write-movie): ẩn bảng điều khiển, khung hình nhìn cả hai hàng (mới / gốc),
    /// dòng tiêu đề trên cùng lấy từ tham số caption= (gạch dưới = dấu cách).
    /// </summary>
    private void SetupVideo(string[] args)
    {
        foreach (var c in _uiLayer.GetChildren()) if (c is CanvasItem ci) ci.Visible = false;
        string caption = (args.FirstOrDefault(a => a.StartsWith("caption="))?[8..] ?? "").Replace('_', ' ');
        var box = new PanelContainer { Position = new Vector2(12, 10) };
        box.AddChild(new Label { Text = caption, LabelSettings = new LabelSettings { FontSize = 26, OutlineSize = 4, OutlineColor = Colors.Black } });
        if (caption != "") _uiLayer.AddChild(box);
        float mid = _mode != null && _mode.Selected == 2 ? CompareZ / 2 : 0;
        _target = new Vector3(_targetDist / 2, 1.2f, mid);
        _dist = _mode != null && _mode.Selected == 2 ? 17f : 12f;
        _yaw = 0.42f; _pitch = 0.5f;
        if (float.TryParse(args.FirstOrDefault(a => a.StartsWith("cam-dist="))?[9..], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var cd)) _dist = cd;
        if (float.TryParse(args.FirstOrDefault(a => a.StartsWith("cam-yaw="))?[8..], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var cy)) _yaw = cy;
        if (float.TryParse(args.FirstOrDefault(a => a.StartsWith("cam-pitch="))?[10..], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var cp)) _pitch = cp;
        UpdateCam();
    }

    private void UpdateCam()
    {
        var off = new Vector3(Mathf.Sin(_yaw) * Mathf.Cos(_pitch), Mathf.Sin(_pitch), Mathf.Cos(_yaw) * Mathf.Cos(_pitch)) * _dist;
        _cam.Position = _target + off;
        _cam.LookAt(_target);
    }
}
