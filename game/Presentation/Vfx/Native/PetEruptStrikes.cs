using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>Độc Giác Băng Thú: gai băng trồi từ tâm lan ra đúng mép vùng, hơi lạnh trườn trước, rồi gai vỡ rụng.</summary>
public sealed class PetIcePreset : PetStrikePreset
{
    private readonly SolidBatch _spikes, _chips;
    private readonly BillboardBatch _frost;

    public PetIcePreset() : base(WaveRadius("n008"))
    {
        _spikes = Solids(30, ElementMeshes.Spike, MobBoltPreset.Ice, "Ice");
        _chips = Solids(34, ElementMeshes.Rock, MobBoltPreset.Ice, "Chips");
        _frost = Mist(24, new("8fb0bd"), new("e2f1f6"));
    }

    public override float Life => 0.8f;

    protected override void DrawBlow(float t)
    {
        var rng = new VfxStream(Seed, 1);
        for (int i = 0; i < 30; i++)
        {
            var p = CorpseKit.Spread(i, 30, Seed % 6) * Radius * 0.93f;
            float u = p.Length() / Radius, born = 0.18f * u, seed = rng.Next(), size = (1.35f - 0.7f * u) * (0.65f + 0.6f * seed), rise = Smooth((t - born) / 0.07f) * (1 - Smooth((t - 0.4f - 0.15f * seed) / 0.14f));
            if (rise < 0.02f) continue;
            var lean = new Vector3(p.X, 0, p.Y).Normalized();
            var up = (Vector3.Up + lean * (0.2f + 0.65f * u)).Normalized();
            var side = up.Cross(lean).Normalized();
            _spikes.Emit(new Transform3D(new Basis(side * size * 0.75f, up * size * rise, side.Cross(up) * size * 0.75f), new Vector3(p.X, Ground(p.X, p.Y) - 0.05f, p.Y)), new Color(seed, 0.15f, 1, 0));
        }
        for (int i = 0; i < 34; i++)
        {
            float age = t - 0.42f - 0.12f * rng.Next(), a = rng.Next() * MathF.Tau, r = Radius * 0.85f * MathF.Sqrt(rng.Next()), h = 0.2f + 0.7f * rng.Next(), seed = rng.Next(), y = h + 0.8f * age - 4.6f * age * age;
            if (age <= 0 || y < 0) continue;
            float x = MathF.Cos(a) * (r + age), z = MathF.Sin(a) * (r + age);
            _chips.Emit(Tumble(new Vector3(x, Ground(x, z) + y, z), 0.06f + 0.12f * seed, seed, age, 9), new Color(seed, 0.2f, 1, 0));
        }
        for (int i = 0; i < 24; i++)
        {
            float k = Sat(t / 0.75f), a = i * 2.4f, r = Radius * (1 - MathF.Pow(1 - Sat(t / 0.25f), 2)) * (0.4f + 0.5f * (i * 0.37f % 1)), size = 0.55f + 0.7f * k, x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
            _frost.Emit(new Vector3(x, Ground(x, z) + 0.2f, z), size, size, new Color(i * 0.23f % 1, 0.45f * Smooth(t / 0.05f) * (1 - k), k, 0));
        }
    }
}

/// <summary>Lam Ngọc Châu: một vệt đá nhọn chạy trên mặt đất từ thú tới hết tầm, gai mọc rồi lún lần lượt.</summary>
public sealed class PetStoneLinePreset : PetStrikePreset
{
    private const float Length = 950 / 64f, Run = 0.4f;
    private readonly SolidBatch _spikes, _chips;
    private readonly BillboardBatch _dust;

    public PetStoneLinePreset() : base(100 / 64f)
    {
        _spikes = Solids(46, ElementMeshes.Spike, SolidLook.Stone, "Spikes");
        _chips = Solids(30, ElementMeshes.Rock, SolidLook.Stone, "Chips");
        _dust = Mist(26, CorpseLooks.DustTint, CorpseLooks.DustUnder);
    }

    public override float Life => 0.95f;

    protected override void DrawBlow(float t)
    {
        var dir = Radial(Heading, 0, 1);
        var side = Radial(Heading + MathF.PI / 2, 0, 1);
        var start = LineFrom(Length, out float run);
        var rng = new VfxStream(Seed, 1);
        for (int i = 0; i < 46; i++)
        {
            float u = (i + 0.4f) / 46, off = (rng.Next() + rng.Next() - 1) * Radius * 0.85f, seed = rng.Next(), age = t - Run * u;
            float rise = Smooth(age / 0.06f) * (1 - Smooth((age - 0.24f) / 0.24f)), size = (0.65f + 0.75f * seed) * (1.1f - 0.4f * MathF.Abs(off) / Radius);
            if (rise < 0.02f) continue;
            var p = start + dir * (0.7f + (run - 0.7f) * u) + side * off;
            var up = (Vector3.Up + dir * 0.4f + side * (off * 0.35f)).Normalized();
            var x = up.Cross(dir).Normalized();
            _spikes.Emit(new Transform3D(new Basis(x * size * 1.1f, up * size * rise, x.Cross(up) * size * 0.8f), p with { Y = Ground(p.X, p.Z) - 0.05f }), new Color(seed, 0, 1, 0));
        }
        for (int i = 0; i < 30; i++)
        {
            float u = rng.Next(), age = t - Run * u, up = 1.8f + 2.2f * rng.Next(), seed = rng.Next(), s = (rng.Next() - 0.5f) * 2;
            if (age <= 0 || age * 4.6f > up) continue;
            var p = start + dir * (run * u + age) + side * (s * Radius * (0.4f + age));
            _chips.Emit(Tumble(p with { Y = Ground(p.X, p.Z) + up * age - 4.6f * age * age }, 0.05f + 0.12f * seed, seed, age, 9), new Color(seed, 0, 1, 0));
        }
        for (int i = 0; i < 26; i++)
        {
            float u = (i + 0.5f) / 26, k = Sat((t - Run * u) / 0.5f), size = 0.5f + 0.75f * k;
            if (k <= 0) continue;
            var p = start + dir * (run * u) + side * (MathF.Sin(i * 2.3f) * Radius * 0.6f);
            _dust.Emit(p with { Y = Ground(p.X, p.Z) + 0.2f + 0.4f * k }, size, size, new Color(i * 0.29f % 1, 0.45f * Smooth(k * 9) * (1 - k), k, 0));
        }
    }
}

/// <summary>Hỏa Kỳ Lân: cột lửa có thân bùng lên giữa vùng, lửa thấp loang tới mép; mỗi người trúng bị một cột lửa nhỏ trùm.</summary>
public sealed class PetFirePreset : PetStrikePreset
{
    private readonly SolidBatch _shells;
    private readonly BillboardBatch _flames, _smoke;
    private readonly SparkBatch _embers;
    private readonly OmniLight3D? _light;

    public PetFirePreset() : base(WaveRadius("n00D"))
    {
        _smoke = Mist(12, new("2a2624"), new("6b5a4c"));
        _shells = Shaded(4 + MaxVictims * 2, ElementMeshes.Tube, ElementVolumeShaders.FlameShell, "Shells", 1);
        _flames = Boards(34, ElementShaders.Flame, "Flames", 2);
        _embers = Dust(46);
        _light = AddLight(new Color("ff8a3a"), Radius * 1.8f);
    }

    public override float Life => 0.85f;

    protected override void DrawBlow(float t)
    {
        float rise = Smooth(t / 0.1f) * (1 - Smooth((t - 0.32f) / 0.45f)), spread = 1 - MathF.Pow(1 - Sat(t / 0.25f), 2), y = Ground(0, 0);
        // Tâm cột lệch theo đợt nên ba đợt là ba cột nối nhau, không đè một chỗ.
        var core = Radial(Heading + (Blow.Turn % 3 - 1) * 2.1f, 0, Radius * 0.3f);
        core.Y = Ground(core.X, core.Z);
        void Pillar(Vector3 at, float wide, float tall, int layers, float seed)
        {
            for (int i = 0; i < layers; i++)
            {
                float w = wide * (0.6f + 0.4f * i / Math.Max(1, layers - 1)) * (0.4f + 0.6f * rise);
                _shells.Emit(new Transform3D(Basis.FromScale(new Vector3(w, tall * (1 - 0.2f * i) * (0.2f + 0.8f * Smooth(t / 0.13f)), w)), at), new Color((seed + i * 0.37f) % 1, rise, t + seed * 3, (i % 2 == 0 ? 1 : -1) * 4.6f));
            }
        }
        Pillar(core, 1.15f, 4.2f, Budget.Detail >= 1 ? 4 : 3, Blow.Turn * 0.23f % 1);
        int n = 0;
        foreach (var v in Victims) Pillar(v.Feet, 0.6f, v.Chest * 2.1f, 2, n++ * 0.31f % 1);
        for (int i = 0; i < 34; i++)
        {
            var p = CorpseKit.Spread(i, 34, Blow.Turn) * spread * (Radius - 0.4f);
            float u = p.Length() / Radius, env = Smooth((t - 0.16f * u) / 0.08f) * (1 - Smooth((t - 0.25f - 0.12f * u) / 0.4f)), h = (1.35f - 0.6f * u) * env * (0.85f + 0.15f * MathF.Sin(t * 20 + i * 2.1f));
            _flames.Emit(new Vector3(p.X, Ground(p.X, p.Y), p.Y), 1.05f * (0.4f + 0.6f * env), h * 1.75f, new Color(i * 0.17f % 1, 0.9f * env, 0.4f, 0));
        }
        for (int i = 0; i < 12; i++)
        {
            float k = Sat((t - 0.18f - 0.02f * i) / 0.6f), size = 0.8f + 1.1f * k;
            _smoke.Emit(core + Radial(i * 2.4f, 2.2f + 2 * k, 0.5f + 0.5f * k), size, size, new Color(i * 0.27f % 1, 0.4f * MathF.Sin(MathF.PI * k), k, 0));
        }
        var rng = new VfxStream(Seed, 1);
        for (int i = 0, m = Budget.Count(46); i < m; i++)
        {
            float a = rng.Next() * MathF.Tau, r = Radius * 0.8f * MathF.Sqrt(rng.Next()), v = 2 + 3.5f * rng.Next();
            _embers.Emit(Radial(a, y + v * t, r), Vector3.Up, 0.012f, 0.09f, new Color("ffb060"), 1.3f * rise * rng.Next());
        }
        if (_light != null) { _light.Position = core + Vector3.Up * 1.5f; _light.LightEnergy = 2.4f * rise; }
    }
}

/// <summary>Huyền Giác: rễ già trồi khắp vùng quấn lấy chân người trúng, đốm xanh rời họ bay về thú.</summary>
public sealed class PetRootPreset : PetStrikePreset
{
    private readonly SolidBatch _roots, _clods, _leaves;
    private readonly SparkBatch _motes;

    public PetRootPreset() : base(WaveRadius("n00G"))
    {
        _roots = Solids(28 + MaxVictims * 4, ElementMeshes.Root, SolidLook.RootBark, "Roots");
        _clods = Solids(30, ElementMeshes.Rock, CorpseLooks.GraveSoil, "Clods");
        _leaves = Solids(20, ElementMeshes.Leaf, SolidLook.LeafGreen, "Leaves");
        _motes = Dust(MaxVictims * 7);
    }

    public override float Life => 0.85f;

    protected override void DrawBlow(float t)
    {
        var rng = new VfxStream(Seed, 1);
        void Rootlet(Vector3 at, float face, float size, float born, float seed)
        {
            float grown = Smooth((t - born) / 0.16f), sink = Smooth((t - 0.48f) / 0.32f);
            if (grown < 0.03f || sink >= 1) return;
            _roots.Emit(new Transform3D(new Basis(Vector3.Up, -face).Scaled(Vector3.One * size), at + Vector3.Down * (0.1f + 1.4f * size * sink)), new Color(seed, 0, grown, 0.04f));
        }
        // Gom quanh một người thì thưa và thấp hơn để không che kín người đó.
        int field = Focused ? 11 : 28;
        float grow = Focused ? 0.75f : Bulk;
        for (int i = 0; i < field; i++)
        {
            var p = CorpseKit.Spread(i, field, Seed % 6) * Radius * 0.88f;
            float seed = rng.Next();
            Rootlet(new Vector3(p.X, Ground(p.X, p.Y), p.Y), MathF.Atan2(-p.Y, -p.X) + seed - 0.5f, (0.75f + 0.65f * seed) * grow, 0.14f * p.Length() / Radius, seed);
        }
        int n = 0;
        foreach (var v in Victims)
        {
            for (int i = 0; i < 4; i++)
            {
                float a = i * 1.57f + n;
                Rootlet(v.Feet + Radial(a, 0, 0.62f), a + MathF.PI, (Focused ? 1f : 1.45f) * v.Chest / 1.15f + 0.15f, 0.05f + 0.03f * i, (i * 0.3f + n * 0.17f) % 1);
            }
            for (int i = 0; i < 7; i++)
            {
                float k = Sat((t - 0.22f - 0.03f * i) / 0.5f);
                if (k is <= 0 or >= 1) continue;
                var from = v.Feet + Vector3.Up * v.Chest;
                var to = PetAt + Vector3.Up * (0.55f * Blow.PetHeight);
                var bend = Radial(i * 0.9f + n, 0.9f, 0.6f) * (4 * k * (1 - k));
                _motes.Emit(from.Lerp(to, k * k) + bend, (to - from).Normalized(), 0.028f, 0.16f, new Color("9ad05a"), 1.3f * MathF.Sin(MathF.PI * k));
            }
            n++;
        }
        for (int i = 0; i < 50; i++)
        {
            float a = rng.Next() * MathF.Tau, r = Radius * 0.9f * MathF.Sqrt(rng.Next()), up = 1.6f + 2 * rng.Next(), seed = rng.Next(), age = t - 0.14f * r / Radius, x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
            if (age <= 0 || age * 4.6f > up) continue;
            var pose = Tumble(new Vector3(x, Ground(x, z) + up * age - 4.6f * age * age, z), i < 30 ? 0.05f + 0.1f * seed : 0.2f, seed, age, 7);
            (i < 30 ? _clods : _leaves).Emit(pose, new Color(seed, 0, 1, 0));
        }
    }
}

/// <summary>Địa Sát Cuồng Thi: nện cột gỗ, sóng âm khí đen chạy sát đất tới mép vùng; hồn nhỏ rời người trúng bay về thú.</summary>
public sealed class PetDarkWavePreset : PetStrikePreset
{
    private const float Front = 0.34f;
    private readonly SolidBatch _slabs, _souls;
    private readonly BillboardBatch _wave, _dust;
    private ShaderMaterial? _crack;

    public PetDarkWavePreset() : base(WaveRadius("n092"))
    {
        _slabs = Solids(34, ElementMeshes.Spike, CorpseLooks.BlackStone, "Slabs");
        _souls = Shaded(MaxVictims, CorpseKit.WraithQuad, CorpseShaders.Wraith, "Souls", 2);
        _wave = Mist(66, CorpseLooks.VoidTint, CorpseLooks.VoidUnder);
        _dust = Mist(20, CorpseLooks.DustTint, CorpseLooks.DustUnder);
    }

    public override float Life => 1f;

    protected override void Begin()
    {
        _crack = new ShaderMaterial { Shader = NativeVfxShaders.Get(CorpseShaders.Fissure), RenderPriority = -1 };
        _crack.SetShaderParameter("seed", Seed % 71 * 0.43f);
        _crack.SetShaderParameter("cell", 1.5f);
        _crack.SetShaderParameter("fluid", new Color("08080a"));
        _crack.SetShaderParameter("sheen", new Color("000000"));
        _crack.SetShaderParameter("damp", new Color("1c1b1e"));
        Root.AddChild(new MeshInstance3D { Name = "Crack", Mesh = CorpseKit.GroundSheet(Ground, Radius * 0.7f, 0.03f), MaterialOverride = _crack, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    protected override void DrawBlow(float t)
    {
        float front = 1 - MathF.Pow(1 - Sat(t / Front), 1.7f), fade = 1 - Smooth((t - 0.45f) / 0.5f);
        _crack!.SetShaderParameter("open", Smooth(t / 0.14f) * (0.5f + 0.5f * fade));
        _crack.SetShaderParameter("level", 0f);
        _crack.SetShaderParameter("gain", Smooth(t / 0.05f) * fade);
        int n = Math.Max(30, Budget.Count(66));
        for (int i = 0; i < n; i++)
        {
            // Mặt sóng dày ở đầu, đuôi thưa dần về phía thú.
            float a = i * 2.4f, lag = i % 3 == 0 ? 0.35f + 0.45f * (i * 0.37f % 1) : 0.88f + 0.12f * (i * 0.61f % 1), size = 0.75f + 0.7f * front, r = Math.Min(Radius - 0.33f * size, Radius * front * lag), x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
            float curl = i % 3 == 0 ? 0 : 0.6f * MathF.Sin(MathF.PI * Sat(t / 0.5f));
            _wave.Emit(new Vector3(x, Ground(x, z) + 0.25f + curl * (i * 0.29f % 1), z), size, size * (1 + 0.4f * curl), new Color(i * 0.21f % 1, 0.8f * Smooth(t / 0.04f) * (1 - Smooth((t - 0.26f) / 0.5f)), Sat(t / 0.9f), 0));
        }
        var rng = new VfxStream(Seed, 1);
        for (int i = 0; i < 34; i++)
        {
            float u = 0.1f + 0.85f * MathF.Sqrt((i + rng.Next()) / 34f), a = i * 2.4f, seed = rng.Next(), born = Front * u * 0.75f, rise = Smooth((t - born) / 0.07f) * (1 - Smooth((t - born - 0.2f) / 0.3f)), size = (0.6f + 0.8f * seed) * (1.2f - 0.6f * u);
            if (rise < 0.02f) continue;
            float r = u * Radius, x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
            var up = (Radial(a, 0, 0.7f) + Vector3.Up).Normalized();
            var side = up.Cross(Radial(a, 0, 1)).Normalized();
            _slabs.Emit(new Transform3D(new Basis(side * size * 1.3f, up * size * rise, side.Cross(up) * size * 0.8f), new Vector3(x, Ground(x, z) - 0.06f, z)), new Color(seed, 0, 1, 0));
        }
        for (int i = 0; i < 20; i++)
        {
            float k = Sat(t / 0.7f), a = i * 2.4f, r = 0.8f + 1.6f * k, size = 0.7f + 0.8f * k, x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
            _dust.Emit(new Vector3(x, Ground(x, z) + 0.3f + 0.7f * k, z), size, size, new Color(i * 0.27f % 1, 0.45f * Smooth(t / 0.05f) * (1 - k), k, 0));
        }
        int s = 0;
        foreach (var v in Victims)
        {
            float k = Sat((t - 0.3f - 0.02f * s) / 0.6f), u = k * k;
            var from = v.Feet + Vector3.Up * v.Chest;
            var to = PetAt + Vector3.Up * (0.6f * Blow.PetHeight);
            Vector3 P(float w) => from.Lerp(to, w) + Vector3.Up * (1.1f * MathF.Sin(MathF.PI * w));
            CorpseKit.Wraith(_souls, P(u), P(u + 0.03f) - P(u - 0.01f), 1.1f, 0.45f, s++ * 0.23f % 1, 0.9f * Smooth(k / 0.15f), Smooth((k - 0.82f) / 0.18f), 0.7f);
        }
    }
}

/// <summary>Thi Hoàng: đất nứt rỉ dịch độc, bàn tay thi độc trồi lên chụp lấy từng người rồi kéo xuống, để lại khói độc.</summary>
public sealed class PetGraspPreset : PetStrikePreset
{
    private const int Fingers = 5, LooseHands = 5;
    private readonly SolidBatch _fingers, _clods, _drops;
    private readonly BillboardBatch _mist;
    private ShaderMaterial? _crack;

    public PetGraspPreset() : base(WaveRadius("n095"))
    {
        _fingers = Solids((MaxVictims + LooseHands) * Fingers, GuMeshes.Talon, new SolidLook(new("3f4634"), new("4d543e"), new("6f7a48"), 0f, 0.6f, 7f, 0.3f), "Fingers");
        _clods = Solids(32, ElementMeshes.Rock, CorpseLooks.GraveSoil, "Clods");
        _drops = Solids(26, ElementMeshes.Drop, CorpseLooks.Venom, "Venom");
        _mist = Mist(38, CorpseLooks.MiasmaTint, CorpseLooks.MiasmaUnder);
    }

    public override float Life => 1f;

    protected override void Begin()
    {
        _crack = new ShaderMaterial { Shader = NativeVfxShaders.Get(CorpseShaders.Fissure), RenderPriority = -1 };
        _crack.SetShaderParameter("seed", Seed % 67 * 0.47f);
        Root.AddChild(new MeshInstance3D { Name = "Fissure", Mesh = CorpseKit.GroundSheet(Ground, Radius, 0.03f), MaterialOverride = _crack, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    private void Hand(Vector3 at, float size, float face, float born, float t, float seed)
    {
        float rise = Smooth((t - born) / 0.1f), grip = Smooth((t - born - 0.08f) / 0.12f), sink = Smooth((t - born - 0.36f) / 0.28f);
        if (rise < 0.02f || sink >= 1) return;
        for (int f = 0; f < Fingers; f++)
        {
            // Năm ngón quanh người, ngón cái thấp hơn; khép vào khi chụp.
            float a = face + (f == 0 ? MathF.PI : (f - 2.5f) * 0.55f), tall = size * (f == 0 ? 0.75f : 1.15f - 0.12f * Math.Abs(f - 2.5f)), r = size * Mathf.Lerp(0.55f, 0.36f, grip);
            var inward = -Radial(a, 0, 1);
            var axis = (Vector3.Up + inward * (-0.35f + 0.6f * grip)).Normalized();
            var side = inward.Cross(axis).Normalized();
            var hook = axis.Cross(side).Normalized();
            if (hook.Dot(inward) < 0) { hook = -hook; side = -side; }
            _fingers.Emit(new Transform3D(new Basis(hook * tall * 0.85f, axis * tall, side * tall * 0.75f), at + Radial(a, -tall * (1 - rise) - 1.3f * tall * sink, r)), new Color((seed + f * 0.13f) % 1, 0.02f, 1, 0));
        }
    }

    protected override void DrawBlow(float t)
    {
        float fade = 1 - Smooth((t - 0.55f) / 0.4f);
        _crack!.SetShaderParameter("open", Smooth(t / 0.12f) * (0.5f + 0.5f * fade));
        _crack.SetShaderParameter("level", Smooth(t / 0.25f));
        _crack.SetShaderParameter("gain", Smooth(t / 0.06f) * fade);
        _crack.SetShaderParameter("clock", t);
        int n = 0;
        foreach (var v in Victims) { Hand(v.Feet, (Focused ? 1.25f : 1.6f) * v.Chest, n * 1.9f + Heading, 0.02f * n, t, n * 0.21f % 1); n++; }
        for (int i = 0; i < LooseHands; i++)
        {
            float a = i * MathF.Tau / LooseHands + Seed % 6, r = Radius * (0.62f + 0.2f * (i % 2)), x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
            Hand(new Vector3(x, Ground(x, z), z), (1.1f + 0.2f * (i % 3)) * (Focused ? 0.6f : 1), a, 0.05f + 0.03f * i, t, i * 0.17f);
        }
        var rng = new VfxStream(Seed, 1);
        for (int i = 0; i < 32; i++)
        {
            float a = rng.Next() * MathF.Tau, r = Radius * 0.85f * MathF.Sqrt(rng.Next()), up = 1.6f + 2.2f * rng.Next(), seed = rng.Next(), x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
            if (t * 4.6f < up) _clods.Emit(Tumble(new Vector3(x, Ground(x, z) + up * t - 4.6f * t * t, z), 0.05f + 0.13f * seed, seed, t, 8), new Color(seed, 0, 1, 0));
        }
        for (int i = 0; i < 26; i++)
        {
            var from = Victims.Count > 0 ? Victims[i % Victims.Count].Feet : Vector3.Zero;
            Fling(_drops, from + Vector3.Up * 0.5f, Radial(rng.Next() * MathF.Tau, 1.5f + 1.8f * rng.Next(), 0.8f + 1.2f * rng.Next()), t - 0.1f, 0.05f + 0.04f * rng.Next(), from.Y, 0.15f, rng.Next());
        }
        for (int i = 0; i < 38; i++)
        {
            var p = CorpseKit.Spread(i, 38, 0.9f) * (Radius - 0.4f);
            float k = Sat(t / 0.95f), size = 0.65f + 0.6f * k;
            _mist.Emit(new Vector3(p.X, Ground(p.X, p.Y) + 0.2f + 0.3f * k, p.Y), size, size, new Color(i * 0.23f % 1, 0.62f * Smooth(t / 0.12f) * (1 - Smooth(k)), k, 0));
        }
    }
}
