using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>Các phần dựng chung của khe vực gọi Quỷ Vương: khe đất hắt đỏ, vuốt đá đen, cột âm khí. Bố cục cố định để đoạn gồng và đoạn hiện hình khớp nhau.</summary>
public abstract class AbyssPreset : GuPreset
{
    protected const float Width = 1.5f;
    private const uint Layout = 4021;
    private const int Claws = 9;
    protected const int ColumnPuffs = 40, Ribbons = 7, RibbonPuffs = 14;
    private readonly SolidBatch _claws, _rubble;
    protected readonly BillboardBatch Dark;
    private readonly OmniLight3D? _light;
    private ShaderMaterial? _crack;

    protected AbyssPreset()
    {
        _claws = Solids(Claws, GuMeshes.Talon, CorpseLooks.BlackStone, "Claws");
        _rubble = Solids(30, ElementMeshes.Rock, CorpseLooks.BlackStone, "Rubble");
        Dark = Mist(ColumnPuffs + Ribbons * RibbonPuffs, CorpseLooks.VoidTint, CorpseLooks.VoidUnder);
        _light = AddLight(CorpseLooks.BloodLight, 5f);
    }

    /// <summary>Khe đất quanh at: open = phần đã mở, heat = độ đỏ.</summary>
    protected void Rift(Vector3 at, float t, float open, float heat, Func<float, float, float> ground)
    {
        if (_crack == null)
        {
            _crack = new ShaderMaterial { Shader = NativeVfxShaders.Get(CorpseShaders.Fissure), RenderPriority = -1 };
            _crack.SetShaderParameter("seed", 5.3f);
            _crack.SetShaderParameter("cell", 0.95f);
            _crack.SetShaderParameter("blood", 1f);
            _crack.SetShaderParameter("damp", new Color("0f0b0b"));
            _crack.SetShaderParameter("glow", new Color("7a0d06"));
            Root.AddChild(new MeshInstance3D
            {
                Name = "Rift", Position = new Vector3(at.X, 0, at.Z), MaterialOverride = _crack, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Mesh = CorpseKit.GroundSheet((x, z) => ground(x + at.X, z + at.Z), Width * 1.25f, 0.03f),
            });
        }
        _crack.SetShaderParameter("open", 1.25f * open);
        _crack.SetShaderParameter("gain", Smooth(open * 3));
        _crack.SetShaderParameter("clock", t);
        if (_light != null) { _light.Position = at + Vector3.Up * 0.7f; _light.LightEnergy = 2.1f * heat * open; }
        var rng = new VfxStream(Layout, 2);
        for (int i = 0; i < 30; i++)
        {
            var p = CorpseKit.Spread(i, 30, 0.7f) * Width * 1.2f;
            float size = 0.05f + 0.16f * rng.Next() * rng.Next(), seed = rng.Next(), x = at.X + p.X, z = at.Z + p.Y;
            _rubble.Emit(Tumble(new Vector3(x, ground(x, z) + size * (0.2f - 1.2f * (1 - open)), z), size, seed, 0), new Color(seed, 0, 1, 0));
        }
    }

    /// <summary>Vuốt đá đen mọc quanh khe, khum vào trong như bàn tay; up = phần đã trồi của từng vuốt theo thứ tự late (0..1).</summary>
    protected void Hand(Vector3 at, Func<float, float> up, float squeeze, Func<float, float, float> ground)
    {
        var rng = new VfxStream(Layout, 1);
        for (int i = 0; i < Claws; i++)
        {
            float a = i * MathF.Tau / Claws + 0.45f * (rng.Next() - 0.5f), late = rng.Next(), tall = 0.75f + 1.35f * rng.Next() * rng.Next() + 0.3f * (i % 3), seed = rng.Next(), rise = up(late);
            if (rise < 0.02f) continue;
            float r = Width * (0.92f + 0.16f * rng.Next()), x = at.X + MathF.Cos(a) * r, z = at.Z + MathF.Sin(a) * r;
            var inward = -Radial(a, 0, 1);
            var axis = (Vector3.Up + inward * (0.12f + 0.25f * squeeze)).Normalized();
            var side = inward.Cross(axis).Normalized();
            var hook = axis.Cross(side).Normalized();
            if (hook.Dot(inward) < 0) { hook = -hook; side = -side; }
            float fat = tall * 0.8f;
            _claws.Emit(new Transform3D(new Basis(hook * fat, axis * tall, side * fat), new Vector3(x, ground(x, z) - tall * (1 - rise) - 0.05f, z)), new Color(seed, 0.03f, 1, 0));
        }
    }

    /// <summary>Cột âm khí đứng trên khe; height = phần còn lại tính từ chân, tan từ đỉnh xuống khi nhỏ hơn 1.</summary>
    protected void Column(Vector3 at, float t, float opacity, float height, float burst)
    {
        for (int i = 0; i < ColumnPuffs; i++)
        {
            float h = (i + 0.5f) / ColumnPuffs, gone = Smooth((h - height) / 0.12f);
            if (gone >= 1 && burst <= 0) continue;
            float a = i * 2.4f + t * (1.6f + h), out_ = gone * 1.3f, r = 0.42f * (1 - 0.3f * h) + out_, wide = 0.75f + 0.35f * MathF.Sin(i * 1.9f) + 0.5f * out_;
            Dark.Emit(at + Radial(a, 0.15f + 3.1f * h, r), wide, wide * Mathf.Lerp(1.9f, 1.1f, gone), new Color(i * 0.137f % 1, 0.95f * opacity * (1 - gone), 0.15f + 0.6f * gone, 0));
        }
    }
}

/// <summary>Vô Thiên Ma Công lúc gồng ba giây: đất nứt hắt đỏ trước mặt, âm khí đen rút lên thành dải dọc, vuốt đá đen trồi dần quanh khe.</summary>
public sealed class AbyssRisePreset : AbyssPreset
{
    private const float Seconds = 3f;
    private readonly float _forward;

    public AbyssRisePreset(float forward) => _forward = forward;

    public override float Life => Seconds;

    protected override void Draw(float t)
    {
        var at = SoulGatherPreset.AheadOf(Root, _forward);
        KeepUpright();
        var ground = GroundNow(8, _forward + Width * 1.3f);
        at.Y = ground(at.X, at.Z);
        float full = Smooth(t / Seconds);
        Rift(at, t, Smooth(t / 1.4f), 0.35f + 0.65f * full + 0.12f * MathF.Sin(t * 7), ground);
        Hand(at, late => Smooth((t - 0.7f - 1.4f * late) / 0.35f), 0.4f + 0.6f * full, ground);
        // Dải khí mảnh và cao rút từ đất lên, dồn dần vào giữa khe rồi thành cột.
        for (int s = 0; s < Ribbons; s++)
        {
            float a = s * MathF.Tau / Ribbons + 0.5f * MathF.Sin(s * 2.7f) + 0.5f * t, r = Mathf.Lerp(1.75f, 0.35f, full) * (0.75f + 0.25f * MathF.Sin(s * 4.1f)), top = (1.6f + 0.5f * MathF.Sin(s * 1.9f) + 1.1f * full) * Smooth((t - 0.12f * s) / 0.9f);
            for (int i = 0; i < RibbonPuffs; i++)
            {
                float k = (i + (t * 2.2f + s * 0.37f) % 1) / RibbonPuffs, b = a + 0.9f * k + 0.2f * MathF.Sin(k * 7 - t * 3 + s), w = r * (1 - 0.45f * k), x = at.X + MathF.Cos(b) * w, z = at.Z + MathF.Sin(b) * w, size = (0.5f - 0.24f * k) * (0.8f + 0.3f * full);
                Dark.Emit(new Vector3(x, ground(x, z) + 0.1f + top * k, z), size, size, new Color((s * 0.31f + i * 0.07f) % 1, 1.2f * Smooth(t / 0.6f) * (1 - k * k), 0.15f, 0));
            }
        }
        Column(at, t, Smooth((t - 1.7f) / 1.1f), 1.2f, 0);
    }
}

/// <summary>Quỷ Vương hiện hình: cột đen vỡ từ trên xuống, vuốt đá giữ thêm một nhịp rồi rút, khe đất khép lại.</summary>
public sealed class AbyssAppearPreset : AbyssPreset
{
    private readonly SolidBatch _shards;

    public AbyssAppearPreset() => _shards = Solids(26, ElementMeshes.Spike, CorpseLooks.BlackStone, "Shards");

    public override float Life => 2.5f;

    protected override void Draw(float t)
    {
        KeepUpright();
        var ground = GroundNow(6, 2.4f);
        float close = 1 - Smooth((t - 1.3f) / 1.1f), height = 1.1f - 1.3f * Smooth(t / 0.65f);
        var at = Vector3.Up * ground(0, 0);
        Rift(at, t, close, 1 + 0.8f * (1 - Smooth(t / 0.5f)), ground);
        Hand(at, late => 1 - Smooth((t - 1.1f - 0.4f * late) / 0.55f), 1 - 0.8f * Smooth(t / 0.4f), ground);
        Column(at, t, 1 - Smooth((t - 0.75f) / 0.5f), height, 1 - Sat(t / 1.2f));
        var rng = new VfxStream(Seed, 4);
        for (int i = 0; i < 26; i++)
        {
            // Mảnh cột bắn ra theo đúng độ cao đang vỡ.
            float h = rng.Next(), a = rng.Next() * MathF.Tau, age = t - 0.5f * (1 - h), seed = rng.Next(), size = 0.12f + 0.24f * rng.Next();
            if (age <= 0) { continue; }
            var p = at + Radial(a, 0.4f + 2.7f * h + 1.2f * age - 4.6f * age * age, 0.4f + (1.3f + 1.4f * seed) * age);
            if (p.Y < at.Y) continue;
            _shards.Emit(Tumble(p, size, seed, age, 9), new Color(seed, 0.25f, 1, 0));
        }
        for (int i = 0; i < 24; i++)
        {
            float k = Smooth((t - 0.1f) / 1.3f), a = i * 2.4f, r = 0.4f + (1.1f + 0.9f * (i * 0.37f % 1)) * k, size = 0.7f + 0.7f * k, x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
            Dark.Emit(new Vector3(x, ground(x, z) + 0.25f, z), size, size, new Color(i * 0.29f % 1, 0.75f * Smooth(t / 0.15f) * (1 - k), k, 0));
        }
    }
}

/// <summary>Quỷ Vương hết giờ: khe mở lại, vuốt đá chụp vào, cột âm khí kéo tụt xuống rồi đất khép.</summary>
public sealed class AbyssSinkPreset : AbyssPreset
{
    public override float Life => 1.7f;

    protected override void Draw(float t)
    {
        KeepUpright();
        var ground = GroundNow(6, 2.4f);
        var at = Vector3.Up * ground(0, 0);
        float pull = Smooth((t - 0.15f) / 0.75f), close = 1 - Smooth((t - 0.95f) / 0.7f);
        Rift(at, t, Smooth(t / 0.12f) * close, 1, ground);
        Hand(at, late => Smooth((t - 0.08f * late) / 0.14f) * (1 - Smooth((t - 0.6f - 0.15f * late) / 0.45f)), 0.6f + 1.6f * pull, ground);
        for (int i = 0; i < ColumnPuffs; i++)
        {
            float h = (i + 0.5f) / ColumnPuffs, a = i * 2.4f + 5 * pull, y = Mathf.Lerp(0.2f + 2.6f * h, -0.5f, Smooth(pull * (1.5f - 0.5f * h)));
            float wide = Mathf.Lerp(0.85f, 0.4f, pull);
            Dark.Emit(at + Radial(a, y, 0.5f * (1 - 0.7f * pull)), wide, wide * (1.2f + pull), new Color(i * 0.137f % 1, 0.95f * (1 - Smooth((pull - 0.75f) / 0.25f)), 0.2f + 0.3f * pull, 0));
        }
    }
}

/// <summary>Cửu U Sách Mệnh Đao: lưỡi hái đen viền đỏ quạt hết bề ngang vùng, đổi góc theo từng nhát; mỗi người trúng một vết nứt đen đỏ. Rất ngắn vì đánh hai nhát mỗi giây.</summary>
public sealed class ReaperCleavePreset : PetStrikePreset
{
    private readonly SolidBatch _blades, _cracks;
    private readonly BillboardBatch _smoke;

    public ReaperCleavePreset() : base(WaveRadius("n08Y"))
    {
        _blades = Slashes(3, SlashLook.Reaper);
        _cracks = Shaded(MaxVictims, GuMeshes.Claw, GuShaders.Claw, "Cracks", 3);
        _cracks.Material.SetShaderParameter("core", new Color("0c0405"));
        _cracks.Material.SetShaderParameter("rim", new Color("c22a18"));
        _smoke = Mist(18, CorpseLooks.VoidTint, CorpseLooks.VoidUnder);
    }

    public override float Life => 0.46f;

    protected override void DrawBlow(float t)
    {
        float roll = 0.25f + 0.6f * (Blow.Turn * 0.37f % 1), k = Sat(t / 0.15f), swept = 1 - (1 - k) * (1 - k), reach = Radius * 1.5f;
        var ahead = Radial(Heading, 0, 1);
        var across = Radial(Heading + MathF.PI / 2, 0, 1) * Side;
        var toward = (across * MathF.Cos(roll) + Vector3.Down * MathF.Sin(roll)).Normalized();
        var centre = Vector3.Up * (Ground(0, 0) + 1.35f) - ahead * (reach - Radius * 0.6f);
        for (int i = 0; i < 3; i++)
            SlashTrail.Emit(_blades, centre + Vector3.Up * (0.12f * i), ahead, toward, 1.9f, reach * (1 - 0.13f * i), 1.5f - 0.35f * i, swept - 0.06f * i, Smooth((t - 0.16f - 0.02f * i) / 0.26f), 1 - 0.25f * i, (Blow.Turn * 0.31f + i * 0.4f) % 1);
        for (int i = 0; i < 18; i++)
        {
            float u = i / 17f, a = (u - 0.5f) * 1.7f, late = Sat((t - 0.12f * u) / 0.34f), size = 0.7f + 0.7f * late;
            if (late <= 0) continue;
            _smoke.Emit(centre + (ahead * MathF.Cos(a) + toward * MathF.Sin(a)) * (reach * 0.86f) + Vector3.Up * (0.25f * late), size, size, new Color(i * 0.23f % 1, 0.5f * (1 - late) * Smooth(late * 6), late, 0));
        }
        int n = 0;
        foreach (var v in Victims)
        {
            float age = t - 0.07f - 0.01f * n++;
            if (age <= 0) continue;
            var toPet = PetAt - v.Feet;
            toPet.Y = 0;
            var face = toPet.LengthSquared() > 0.01f ? toPet.Normalized() : -ahead;
            var up = (Vector3.Up * MathF.Cos(roll + 0.4f) - across * MathF.Sin(roll + 0.4f)).Normalized();
            var x = up.Cross(face).Normalized();
            float len = 1.7f * v.Chest;
            _cracks.Emit(new Transform3D(new Basis(x * len * 1.2f, up * len, x.Cross(up) * len), v.Feet + Vector3.Up * v.Chest + face * 0.4f), new Color(n * 0.29f % 1, 1, Math.Max(0.001f, Sat(age / 0.07f)), Smooth((age - 0.14f) / 0.22f)));
        }
    }
}
