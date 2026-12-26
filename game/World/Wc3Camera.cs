using Godot;

namespace VLKT.World;

/// <summary>
/// Warcraft III style RTS/ARPG camera:
/// - Fixed isometric-ish pitch (~54 degrees)
/// - Mouse wheel zoom
/// - Edge-scroll when mouse nears screen borders + Middle-mouse pan + Arrow keys
/// - F1 snaps back to hero; F2 (camera_mode) toggles WC3 free camera / locked on hero
/// - F9 toggles debug free-cam
/// </summary>
public partial class Wc3Camera : Node3D
{
    // Gần hơn bản cũ (36) để nhân vật cao ~120 px trên màn 1080p ở mức mặc định.
    [Export] public float MinDistance { get; set; } = 14f;
    [Export] public float MaxDistance { get; set; } = 52f;
    [Export] public float Distance { get; set; } = 26f;
    /// <summary>Mỗi nấc cuộn chuột nhân/chia khoảng cách cho hệ số này (zoom tỉ lệ, gần không giật).</summary>
    [Export] public float ZoomStepFactor { get; set; } = 0.92f;
    [Export] public float PitchDegrees { get; set; } = 56f;
    [Export] public float PanSpeed { get; set; } = 32f;
    [Export] public float EdgeMarginPx { get; set; } = 14f;
    [Export] public bool EnableEdgeScroll { get; set; } = true;

    public Node3D? FollowTarget { get; set; }
    public bool FreeCam { get; private set; }
    public Camera3D Camera { get; private set; } = null!;

    private bool _followLocked = true;

    /// <summary>
    /// Chế độ camera: false = kiểu WC3 (kéo mép màn hình / chuột giữa / phím mũi tên tự do, F1 về nhân vật);
    /// true = luôn khóa theo nhân vật (bỏ kéo mép, kéo chuột giữa, phím mũi tên, bấm minimap). Lưu trong settings.cfg [camera].
    /// </summary>
    public bool LockOnHero
    {
        get => _lockOnHero;
        set
        {
            _lockOnHero = value;
            if (value) { _followLocked = true; _middleDragging = false; SnapToTarget(); }
            var cfg = new ConfigFile();
            cfg.Load(SettingsPath);
            cfg.SetValue("camera", "lock_on_hero", value);
            cfg.Save(SettingsPath);
        }
    }
    private bool _lockOnHero;
    private const string SettingsPath = "user://settings.cfg";
    private bool _middleDragging;
    /// <summary>Giây còn lại trước khi ghi mức zoom vào settings.cfg (chờ người chơi ngừng cuộn); âm = không chờ ghi.</summary>
    private float _zoomSaveDelay = -1f;
    private const float ZoomSaveDebounceSec = 0.5f;

    public override void _Ready()
    {
        Camera = GetNodeOrNull<Camera3D>("Camera3D") ?? new Camera3D { Name = "Camera3D" };
        if (Camera.GetParent() == null) AddChild(Camera);
        Camera.Current = true;
        Camera.Fov = 36f;
        Camera.Near = 0.25f;
        Camera.Far = 650f;
        if (!DisplayServer.GetName().Equals("headless"))
        {
            var listener = GetNodeOrNull<AudioListener3D>("AudioListener3D") ?? new AudioListener3D { Name = "AudioListener3D", Position = new Vector3(0f, 2f, 0f) };
            if (listener.GetParent() == null) AddChild(listener);
            listener.MakeCurrent();
        }
        var cfg = new ConfigFile();
        if (cfg.Load(SettingsPath) == Error.Ok)
        {
            _lockOnHero = (bool)cfg.GetValue("camera", "lock_on_hero", false);
            Distance = Mathf.Clamp((float)(double)cfg.GetValue("camera", "distance", (double)Distance), MinDistance, MaxDistance);
        }
        ApplyCameraTransform();
    }

    /// <summary>Kéo camera tới vị trí thế giới (bấm minimap). Nhấn Space/F1 để quay lại nhân vật.</summary>
    public void PanTo(float x, float z)
    {
        if (_lockOnHero && !FreeCam) return;
        _followLocked = false;
        GlobalPosition = new Vector3(x, GlobalPosition.Y, z);
    }

    /// <summary>Đặt khoảng cách camera (kẹp trong Min/MaxDistance), ví dụ cho chụp ảnh toàn cảnh.</summary>
    public void SetZoom(float distance)
    {
        Distance = Mathf.Clamp(distance, MinDistance, MaxDistance);
        ApplyCameraTransform();
    }

    /// <summary>Chụm / mở hai ngón: nhân khoảng cách camera với hệ số này và lưu mức zoom như khi cuộn chuột.</summary>
    public void ZoomBy(float factor) => ZoomByWheel(factor);

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed) ZoomByWheel(ZoomStepFactor);
            else if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed) ZoomByWheel(1f / ZoomStepFactor);
            else if (mb.ButtonIndex == MouseButton.Middle)
            {
                _middleDragging = mb.Pressed && (!_lockOnHero || FreeCam);
                if (mb.Pressed) _followLocked = false;
            }
        }
        else if (@event is InputEventMouseMotion mm && _middleDragging)
        {
            float scale = Distance * 0.0022f;
            GlobalPosition += new Vector3(-mm.Relative.X * scale, 0f, -mm.Relative.Y * scale);
        }
        else if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            // Space giờ là Khinh Công (phím phụ của ô C); về camera theo nhân vật bằng F1.
            if (key.Keycode == Key.F1)
            {
                _followLocked = true;
                SnapToTarget();
            }
            else if (key.Keycode == Key.F9)
            {
                FreeCam = !FreeCam;
                _followLocked = !FreeCam;
            }
        }
    }

    private void ZoomByWheel(float factor)
    {
        Distance = Mathf.Clamp(Distance * factor, MinDistance, MaxDistance);
        ApplyCameraTransform();
        _zoomSaveDelay = ZoomSaveDebounceSec;
    }

    /// <summary>Ghi mức zoom người chơi chọn, giữ nguyên các mục khác trong settings.cfg.</summary>
    private void SaveZoom()
    {
        var cfg = new ConfigFile();
        cfg.Load(SettingsPath);
        cfg.SetValue("camera", "distance", (double)Distance);
        cfg.Save(SettingsPath);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (_zoomSaveDelay >= 0f && (_zoomSaveDelay -= dt) < 0f) SaveZoom();
        Vector3 move = Vector3.Zero;

        if (Input.IsKeyPressed(Key.Up)) move.Z -= 1;
        if (Input.IsKeyPressed(Key.Down)) move.Z += 1;
        if (Input.IsKeyPressed(Key.Left)) move.X -= 1;
        if (Input.IsKeyPressed(Key.Right)) move.X += 1;

        if (_lockOnHero && !FreeCam) move = Vector3.Zero;
        else if (EnableEdgeScroll && !DisplayServer.GetName().Equals("headless"))
        {
            var vp = GetViewport();
            var size = vp.GetVisibleRect().Size;
            var mouse = vp.GetMousePosition();
            if (mouse.X >= 0 && mouse.Y >= 0 && mouse.X <= size.X && mouse.Y <= size.Y)
            {
                if (mouse.X < EdgeMarginPx) move.X -= 1;
                else if (mouse.X > size.X - EdgeMarginPx) move.X += 1;
                if (mouse.Y < EdgeMarginPx) move.Z -= 1;
                else if (mouse.Y > size.Y - EdgeMarginPx) move.Z += 1;
            }
        }

        if (move.LengthSquared() > 0.001f)
        {
            _followLocked = false;
            GlobalPosition += move.Normalized() * PanSpeed * dt;
        }
        else if (_followLocked && FollowTarget != null && IsInstanceValid(FollowTarget))
        {
            Vector3 target = FollowTarget.GlobalPosition;
            // Khóa nhân vật: bám sát tâm nhân vật; kiểu WC3: trôi mượt theo.
            GlobalPosition = _lockOnHero && !FreeCam ? target : GlobalPosition.Lerp(target, Mathf.Clamp(dt * 12f, 0f, 1f));
        }
    }

    public void SnapToTarget()
    {
        if (FollowTarget != null && IsInstanceValid(FollowTarget))
            GlobalPosition = FollowTarget.GlobalPosition;
    }

    /// <summary>Độ cao bề mặt dùng khi chọn điểm click (địa hình + mặt cầu); null = chỉ địa hình.</summary>
    public System.Func<float, float, float>? GroundHeightAt { get; set; }

    public Vector3? RaycastGround(Vector2 screenPos, float fallbackY = 0f, TerrainData? terrain = null)
    {
        float H(float x, float z) => GroundHeightAt?.Invoke(x, z) ?? terrain!.SampleHeightAtWorld(x, z);
        Vector3 origin = Camera.ProjectRayOrigin(screenPos);
        Vector3 dir = Camera.ProjectRayNormal(screenPos);

        // Exact analytical raymarch against TerrainData heightmap (100% reliable, never blocked by bad collision)
        if (terrain != null && dir.Y < -0.01f)
        {
            float tMin = 1f;
            float tMax = 180f;
            Vector3 prev = origin + dir * tMin;
            float prevDiff = prev.Y - H(prev.X, prev.Z);
            const int steps = 64;
            for (int i = 1; i <= steps; i++)
            {
                float t = tMin + (tMax - tMin) * (i / (float)steps);
                Vector3 p = origin + dir * t;
                float diff = p.Y - H(p.X, p.Z);
                if (diff <= 0f && prevDiff >= 0f)
                {
                    float frac = prevDiff / Mathf.Max(0.0001f, prevDiff - diff);
                    Vector3 hit = prev.Lerp(p, frac);
                    hit.Y = H(hit.X, hit.Z);
                    return hit;
                }
                prev = p;
                prevDiff = diff;
            }
        }

        // Fallback intersect Y = fallbackY plane
        if (Mathf.Abs(dir.Y) > 0.001f)
        {
            float t = (fallbackY - origin.Y) / dir.Y;
            if (t > 0) return origin + dir * t;
        }
        return null;
    }

    private void ApplyCameraTransform()
    {
        float pitchRad = Mathf.DegToRad(PitchDegrees);
        float y = Mathf.Sin(pitchRad) * Distance;
        float z = Mathf.Cos(pitchRad) * Distance;
        Camera.Position = new Vector3(0f, y, z);
        Camera.LookAt(GlobalPosition, Vector3.Up);
    }
}
