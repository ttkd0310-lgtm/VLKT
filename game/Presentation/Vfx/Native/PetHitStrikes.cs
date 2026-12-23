using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>Độc Vĩ Hạt: đuôi vồng qua đầu bổ xuống, để lại vệt độc sánh theo đúng đường đuôi; ngòi cắm vào mục tiêu, độc vỡ toé.</summary>
public sealed class PetStingPreset : PetStrikePreset
{
    private const float Drop = 0.12f;
    private readonly SolidBatch _trail, _sting, _drops;
    private readonly BillboardBatch _splash, _bubbles;

    public PetStingPreset() : base(0)
    {
        _trail = Slashes(3, SlashLook.Venom);
        _sting = Solids(1, GuMeshes.Talon, new SolidLook(new("1d2530"), new("33404c"), new("9aa85a"), 0.15f, 0.25f, 5f), "Sting");
        _drops = Solids(34, ElementMeshes.Drop, CorpseLooks.Venom, "Drops");
        _splash = Splashes(3, new("474f1c"), new("a0a474"));
        _bubbles = Bubbles(6);
        _bubbles.Material.SetShaderParameter("tint", new Color("9aa84a"));
    }

    public override float Life => 0.6f;

    protected override void DrawBlow(float t)
    {
        if (Victims.Count == 0) return;
        var v = Victims[0];
        var ahead = Radial(Heading, 0, 1);
        var hit = v.Feet + Vector3.Up * v.Chest - ahead * 0.15f;
        float swept = Sat(t / Drop), stab = swept * swept, draw = Smooth((t - 0.26f) / 0.22f), arc = 0.75f * Blow.PetHeight * Bulk;
        // Đuôi quất từ sau lưng qua đỉnh đầu rồi cắm xuống.
        var outward = ahead + Vector3.Up * 0.35f;
        var arrive = Vector3.Down + ahead * 0.35f;
        for (int i = 0; i < 3; i++)
            SlashTrail.EmitInto(_trail, hit + Vector3.Down * (0.1f * i), outward, arrive, 2.5f, arc * (1 - 0.13f * i), (0.9f - 0.2f * i) * Bulk, stab - 0.06f * i, Smooth((t - Drop - 0.02f * i) / 0.3f), 0.95f - 0.25f * i, (Blow.Turn * 0.37f + i * 0.31f) % 1);
        if (draw < 1)
        {
            var axis = (ahead * 0.55f + Vector3.Down).Normalized();
            float size = 1.2f * Bulk * (1 - 0.6f * draw);
            var root = hit - axis * (size * 0.85f + 1.6f * (1 - stab) + 0.9f * draw);
            var side = axis.Cross(Vector3.Up).Normalized();
            var hook = side.Cross(axis).Normalized();
            if (hook.Dot(ahead) < 0) { hook = -hook; side = -side; }
            _sting.Emit(new Transform3D(new Basis(hook * size, axis * size, side * size), root), new Color(0.4f, 0.1f, 1, 0));
        }
        float age = t - Drop;
        if (age <= 0) return;
        for (int i = 0; i < 3; i++)
        {
            float k = age / (0.34f + 0.05f * i), size = (1.5f - 0.35f * i) * Bulk;
            if (k < 1) _splash.Emit(hit + Radial(i * 2.1f, -0.45f, 0.28f * i), size, size, new Color(i * 0.31f, 0.9f, k, 0));
        }
        var rng = new VfxStream(Seed, 1);
        for (int i = 0; i < 34; i++)
            Fling(_drops, hit, -ahead * (0.8f * rng.Next()) + Radial(rng.Next() * MathF.Tau, 1 + 2.6f * rng.Next(), 0.6f + 1.8f * rng.Next()), age, 0.06f + 0.08f * rng.Next(), v.Feet.Y, 0.2f, rng.Next());
        for (int i = 0; i < 6; i++)
        {
            float k = Sat((age - 0.04f * i) / 0.38f), size = 0.12f + 0.05f * (i % 3);
            _bubbles.Emit(v.Feet + Radial(i * 2.4f, v.Chest * (0.5f + 0.16f * i) + 0.2f * k, 0.36f), size, size, new Color(i * 0.17f, 0.9f * Smooth(k * 5), Sat(k * 4 - 3), 0));
        }
    }
}

/// <summary>Cá Sấu Chúa: hai hàm răng lớn đớp sập từ trên và dưới, mỗi hàm kéo theo vệt cắn; lúc khép thì đất vụn và bụi bật tung.</summary>
public sealed class PetBitePreset : PetStrikePreset
{
    private const int Teeth = 11;
    private const float Snap = 0.12f;
    private readonly SolidBatch _teeth, _trail, _clods;
    private readonly BillboardBatch _dust;

    public PetBitePreset() : base(WaveRadius("n004"))
    {
        _trail = Slashes(6, SlashLook.Bone);
        _teeth = Solids(Teeth * 2, ElementMeshes.Spike, new SolidLook(new("b8ab88"), new("85765a"), new("efe5c8"), 0f, 0.35f, 4f), "Teeth");
        _clods = Solids(26, ElementMeshes.Rock, CorpseLooks.GraveSoil, "Clods");
        _dust = Mist(18, CorpseLooks.DustTint, CorpseLooks.DustUnder);
    }

    public override float Life => 0.6f;

    protected override void DrawBlow(float t)
    {
        float shut = Sat(t / Snap), gone = Smooth((t - 0.22f) / 0.16f), y = Ground(0, 0) + 0.95f;
        shut *= shut;
        var ahead = Radial(Heading, 0, 1);
        var across = Radial(Heading + MathF.PI / 2, 0, 1);
        for (int jaw = 0; jaw < 2; jaw++)
        {
            float sign = jaw == 0 ? 1 : -1, gap = Mathf.Lerp(1.7f, 0.05f, shut);
            for (int i = 0; i < Teeth; i++)
            {
                // Hàm hình móng ngựa mở về phía con thú, răng nanh dài ngắn xen kẽ.
                float u = (i + (jaw == 0 ? 0 : 0.5f)) / (Teeth - 0.5f) * 2 - 1, a = Heading + u * 1.8f, size = (0.62f + 0.22f * MathF.Cos(u * 9)) * (1 - gone);
                if (size < 0.03f) continue;
                var outward = Radial(a, 0, 1);
                var axis = (Vector3.Down * sign - outward * 0.22f).Normalized();
                var side = axis.Cross(outward).Normalized();
                _teeth.Emit(new Transform3D(new Basis(-outward * size * 0.5f, axis * size, side * size * 0.5f), new Vector3(0, y + sign * (gap + size * 0.7f), 0) + outward * Radius * 0.74f), new Color((i * 0.17f + jaw * 0.4f) % 1, 0, 1, 0));
            }
            for (int i = 0; i < 3; i++)
            {
                var end = across * ((i - 1) * Radius * 0.55f) + ahead * (Radius * (i == 1 ? 0.7f : 0.45f)) + Vector3.Up * (y + sign * 0.1f);
                SlashTrail.EmitInto(_trail, end, ahead, Vector3.Down * sign, 1.75f, Radius * 1.05f, 0.62f, shut, Smooth((t - Snap) / 0.24f), 0.8f, (i * 0.31f + jaw * 0.47f) % 1);
            }
        }
        float age = t - Snap;
        if (age <= 0) return;
        var rng = new VfxStream(Seed, 1);
        for (int i = 0; i < 26; i++)
        {
            float a = rng.Next() * MathF.Tau, r = Radius * (0.3f + 0.4f * rng.Next()) + 1.5f * age, up = 1.6f + 2.2f * rng.Next(), seed = rng.Next(), x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
            if (age * 4.6f < up) _clods.Emit(Tumble(new Vector3(x, Ground(x, z) + up * age - 4.6f * age * age, z), 0.07f + 0.13f * seed, seed, age, 9), new Color(seed, 0, 1, 0));
        }
        for (int i = 0; i < 18; i++)
        {
            float k = Sat(age / 0.46f), a = i * 2.4f, r = Radius * (0.4f + 0.5f * k), size = 0.55f + 0.7f * k, x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
            _dust.Emit(new Vector3(x, Ground(x, z) + 0.25f + 0.4f * k, z), size, size, new Color(i * 0.23f % 1, 0.55f * Smooth(k * 8) * (1 - k), k, 0));
        }
    }
}

/// <summary>Hoàng Hổ Vương: bốn vệt vuốt song song quạt chéo hết vùng, cú sau ngược chiều; vuốt để lại vết toạc trên từng người, đất cày tung theo hướng vả.</summary>
public sealed class PetSwipePreset : PetStrikePreset
{
    private const int Claws = 4;
    private readonly SolidBatch _swipe, _cuts, _clods;
    private readonly BillboardBatch _dust;

    public PetSwipePreset() : base(WaveRadius("n005"))
    {
        _swipe = Slashes(Claws, SlashLook.Amber);
        _cuts = Shaded(MaxVictims * 3, GuMeshes.Claw, GuShaders.Claw, "Claws", 3);
        _cuts.Material.SetShaderParameter("core", new Color("3a1206"));
        _cuts.Material.SetShaderParameter("rim", new Color("b98a52"));
        _clods = Solids(24, ElementMeshes.Rock, CorpseLooks.GraveSoil, "Clods");
        _dust = Mist(16, CorpseLooks.DustTint, CorpseLooks.DustUnder);
    }

    public override float Life => 0.52f;

    protected override void DrawBlow(float t)
    {
        var ahead = Radial(Heading, 0, 1);
        var across = Radial(Heading + MathF.PI / 2, 0, 1) * Side;
        // Vả từ trên cao một bên xuống thấp bên kia.
        var toward = (across + Vector3.Down * 0.75f).Normalized();
        var spread = ahead.Cross(toward) * Side;
        if (spread.Y < 0) spread = -spread;
        float y = Ground(0, 0) + 1.15f, reach = Radius * 1.55f;
        for (int i = 0; i < Claws; i++)
        {
            float late = 0.012f * i, k = Sat((t - late) / 0.14f), off = i - (Claws - 1) * 0.5f;
            var centre = Vector3.Up * y - ahead * (reach - Radius * 0.72f) + spread * (off * 0.62f);
            SlashTrail.Emit(_swipe, centre, ahead, toward, 2.0f, reach * (1 - 0.07f * MathF.Abs(off)), 0.46f, 1 - (1 - k) * (1 - k), Smooth((t - 0.15f - late) / 0.28f), 1, (i * 0.27f + Blow.Turn * 0.13f) % 1);
        }
        var face = -ahead;
        var up = (Vector3.Up * 0.8f - across * 0.75f).Normalized();
        var x = up.Cross(face).Normalized();
        foreach (var v in Victims)
            for (int i = 0; i < 3; i++)
            {
                float len = (1.5f - 0.2f * Math.Abs(i - 1)) * (v.Chest / 1.15f), open = Sat((t - 0.05f - 0.015f * i) / 0.08f), gone = Smooth((t - 0.24f - 0.02f * i) / 0.26f);
                if (open <= 0) continue;
                _cuts.Emit(new Transform3D(new Basis(x * len * 1.5f, up * len, x.Cross(up) * len), v.Feet + Vector3.Up * v.Chest + face * 0.45f + x * ((i - 1) * 0.3f)), new Color(i * 0.27f + 0.1f, 1, Math.Max(0.001f, open), gone));
            }
        var rng = new VfxStream(Seed, 1);
        for (int i = 0; i < 24; i++)
        {
            float u = rng.Next(), age = t - 0.04f - 0.08f * u, up2 = 1.4f + 2 * rng.Next(), seed = rng.Next(), depth = rng.Next() - 0.5f;
            if (age <= 0 || age * 4.6f > up2) continue;
            var p = across * (Radius * (1.4f * u - 0.6f) + 2.4f * age) + ahead * (depth * Radius);
            _clods.Emit(Tumble(p with { Y = Ground(p.X, p.Z) + up2 * age - 4.6f * age * age }, 0.06f + 0.12f * seed, seed, age, 10), new Color(seed, 0, 1, 0));
        }
        for (int i = 0; i < 16; i++)
        {
            float k = Sat((t - 0.04f) / 0.46f), s = (i / 15f - 0.5f) * 2, size = 0.45f + 0.6f * k;
            var p = across * (s * Radius * 0.75f + 0.7f * k) + ahead * (0.45f * Radius * MathF.Sin(i * 2.1f));
            _dust.Emit(p with { Y = Ground(p.X, p.Z) + 0.2f + 0.35f * k }, size, size, new Color(i * 0.29f % 1, 0.5f * Smooth(k * 7) * (1 - k), k, 0));
        }
    }
}

/// <summary>Thực Nhân Thảo: phun một luồng dịch độc sánh vòng cung từ miệng, đổ ập xuống vùng thành cột toé cao, bọt sủi trên người trúng.</summary>
public sealed class PetSpitPreset : PetStrikePreset
{
    private const float Fly = 0.17f;
    private readonly SolidBatch _stream, _drops;
    private readonly BillboardBatch _splash, _mist, _bubbles;

    public PetSpitPreset() : base(WaveRadius("n006"))
    {
        _stream = Slashes(3, SlashLook.Venom);
        _drops = Solids(74, ElementMeshes.Drop, CorpseLooks.Venom, "Venom");
        _splash = Splashes(10, new("474f1c"), new("a0a474"));
        _mist = Mist(16, CorpseLooks.MiasmaTint, CorpseLooks.MiasmaUnder);
        _bubbles = Bubbles(MaxVictims * 4);
        _bubbles.Material.SetShaderParameter("tint", new Color("9aa84a"));
    }

    public override float Life => 0.75f;

    protected override void DrawBlow(float t)
    {
        var ahead = Radial(Heading, 0, 1);
        var mouth = PetAt + Vector3.Up * (0.72f * Blow.PetHeight) + ahead * 0.4f;
        var to = new Vector3(0, Ground(0, 0) + 0.45f, 0);
        var chord = to - mouth;
        float half = 0.62f, dist = Math.Max(0.6f, chord.Length()), radius = dist / 2 / MathF.Sin(half);
        var toward = chord.Normalized();
        var lift = toward.Cross(Vector3.Up).Normalized().Cross(toward).Normalized();
        var centre = (mouth + to) / 2 - lift * (radius * MathF.Cos(half));
        var side = toward.Cross(lift);
        float swept = Sat(t / Fly), dry = Smooth((t - Fly * 1.1f) / 0.22f);
        for (int i = 0; i < 3; i++)
            SlashTrail.Emit(_stream, centre + side * ((i - 1) * 0.12f), lift, toward, half * 2, radius * (1 - 0.03f * i), (0.75f - 0.15f * i) * Bulk, swept, dry, 1, (i * 0.37f + Blow.Turn * 0.19f) % 1);
        var rng = new VfxStream(Seed, 1);
        for (int i = 0; i < 26; i++)
        {
            // Giọt to đi đầu, đuôi nhỏ dần, bám sát luồng.
            float u = t / Fly - 0.04f * i, seed = rng.Next(), jitter = rng.Next() - 0.5f, size = (0.3f - 0.008f * i) * Bulk;
            if (u is <= 0 or >= 1) continue;
            float a = half * (2 * u - 1);
            var p = centre + (lift * MathF.Cos(a) + toward * MathF.Sin(a)) * radius + side * (0.24f * jitter);
            var f = (toward * MathF.Cos(a) - lift * MathF.Sin(a)).Normalized();
            _drops.Emit(new Transform3D(new Basis(side * size, f * size * 1.8f, side.Cross(f) * size), p), new Color(seed, 0.1f, 1, 0));
        }
        float hit = t - Fly;
        if (hit <= 0) return;
        for (int i = 0; i < 10; i++)
        {
            float k = hit / (i == 0 ? 0.42f : 0.36f), a = i * 0.7f, r = i == 0 ? 0 : Radius * (0.4f + 0.25f * (i % 2)), x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
            if (k < 1) _splash.Emit(new Vector3(x, Ground(x, z), z), i == 0 ? 2.6f : 1.35f, i == 0 ? 2.5f : 1.3f, new Color(i * 0.17f % 1, 0.92f, k, 0));
        }
        for (int i = 0; i < 48; i++)
            Fling(_drops, to, Radial(rng.Next() * MathF.Tau, 1.2f + 3.6f * rng.Next(), Radius * (0.5f + 1.3f * rng.Next())), hit, 0.07f + 0.1f * rng.Next(), Ground(0, 0), 0.12f, rng.Next());
        for (int i = 0; i < 16; i++)
        {
            float k = hit / 0.56f, a = i * 2.4f, r = Radius * (0.25f + 0.5f * k), size = 0.7f + 0.6f * k, x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
            if (k < 1) _mist.Emit(new Vector3(x, Ground(x, z) + 0.3f + 0.35f * k, z), size, size, new Color(i * 0.21f % 1, 0.6f * (1 - k), k, 0));
        }
        int n = 0;
        foreach (var v in Victims)
            for (int i = 0; i < 4; i++)
            {
                float k = Sat((hit - 0.05f * i) / 0.46f), a = n++ * 2.4f, size = 0.15f + 0.05f * (i % 3);
                _bubbles.Emit(v.Feet + Radial(a, v.Chest * (0.5f + 0.25f * i) + 0.25f * k, 0.38f), size, size, new Color(a % 1, 0.9f * Smooth(k * 5), Sat(k * 4 - 3), 0));
            }
    }
}

/// <summary>Mị Ảnh Hồ Ly: chùm mảnh sáng vàng nhạt xoè như đuôi cáo quét qua vùng, đợt sau quét ngược.</summary>
public sealed class PetTailPreset : PetStrikePreset
{
    private const int Tails = 5, PerTail = 13;
    private readonly SolidBatch _shards;
    private readonly SparkBatch _glints;

    public PetTailPreset() : base(WaveRadius("n007"))
    {
        _shards = Plumes(Tails * PerTail, SongMeshes.Feather, new PlumeLook(new("6b5426"), new("a58a4c"), new("cdb87c"), new("d8c48c"), 0.15f), "Shards");
        _glints = Dust(24);
    }

    public override float Life => 0.6f;

    protected override void DrawBlow(float t)
    {
        float k = Sat(t / 0.34f), sweep = Side * Mathf.Lerp(-1.5f, 1.5f, 1 - (1 - k) * (1 - k)), gone = Smooth((t - 0.26f) / 0.3f);
        var foot = -Radial(Heading, 0, Radius * 0.85f);
        for (int j = 0; j < Tails; j++)
        {
            // Mỗi đuôi là một dải lông cong, đuôi giữa dài nhất; cả chùm quạt qua vùng.
            float spread = (j - 2) * 0.3f, a = Heading + sweep * 0.55f + spread, len = Radius * (1.75f - 0.16f * Math.Abs(j - 2));
            for (int i = 0; i < PerTail; i++)
            {
                float u = (i + 0.5f) / PerTail, curl = a - Side * 0.75f * u * (1 - 0.6f * k), size = (0.42f + 0.34f * MathF.Sin(MathF.PI * u)) * (1 - gone);
                if (size < 0.04f) continue;
                var p = foot + Radial(curl, 0.35f + 0.9f * MathF.Sin(u * 2.4f) + 0.12f * j, len * u * Smooth(t / 0.1f));
                p.Y += Ground(p.X, p.Z);
                var f = Radial(curl - Side * 0.5f * u, 0.55f * MathF.Cos(u * 2.4f), 1);
                _shards.Emit(Pose(p, f, Vector3.Up.Rotated(f.Normalized(), (i % 3 - 1) * 0.8f), size), new Color((i * 0.17f + j * 0.29f) % 1, 1, 1, 0));
            }
        }
        for (int i = 0, n = Budget.Count(24); i < n; i++)
        {
            var rng = new VfxStream(Seed, 10 + i);
            float a = Heading + sweep * 0.55f + (rng.Next() - 0.5f) * 1.4f, r = Radius * 1.7f * rng.Next();
            var p = foot + Radial(a, 0.3f + 1.2f * rng.Next(), r);
            _glints.Emit(p, Radial(a + Side * 1.5f, 0.2f, 1).Normalized(), 0.01f, 0.12f, new Color("ffeeb8"), (1 - gone) * 0.9f);
        }
    }
}
