using System;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>Kiếm Vương: đại kiếm bổ chéo theo đúng tầm lưỡi, ba nhát ba góc; đường kiếm dài quá người trúng, thép toé lửa và để lại vết chém sáng.</summary>
public sealed class PetSwordCutPreset : PetStrikePreset
{
    // Góc nghiêng của đường kiếm so với phương thẳng đứng (rad), theo thứ tự nhát.
    private static readonly float[] Tilts = { 0.6f, -0.75f, 1.25f };
    private readonly SolidBatch _blade, _cut;
    private readonly SparkBatch _sparks;

    public PetSwordCutPreset() : base(0)
    {
        _blade = Slashes(3, SlashLook.Steel);
        _cut = Shaded(1, GuMeshes.Claw, GuShaders.Claw, "Cut", 3);
        _cut.Material.SetShaderParameter("core", new Color("e9f1f4"));
        _cut.Material.SetShaderParameter("rim", new Color("ffffff"));
        _sparks = Dust(46);
    }

    public override float Life => 0.42f;

    protected override void DrawBlow(float t)
    {
        if (Victims.Count == 0) return;
        var v = Victims[0];
        var chest = v.Feet + Vector3.Up * v.Chest;
        var ahead = Radial(Heading, 0, 1);
        var across = Radial(Heading + MathF.PI / 2, 0, 1);
        float tilt = Tilts[Blow.Turn % 3], k = Sat(t / 0.12f), swept = 1 - (1 - k) * (1 - k), radius = 1.75f * Bulk;
        var toward = Vector3.Down * MathF.Cos(tilt) + across * MathF.Sin(tilt);
        // Giữa cung hơi ngước lên để nhát bổ bắt đầu trên đầu và dừng sát đất.
        var mid = (ahead - toward * 0.3f).Normalized();
        toward = (toward - mid * toward.Dot(mid)).Normalized();
        var centre = chest + ahead * 0.35f - ahead * radius;
        for (int i = 0; i < 3; i++)
            SlashTrail.Emit(_blade, centre, mid, toward, 2.3f, radius * (1 - 0.1f * i), (0.95f - 0.22f * i) * Bulk, swept - 0.07f * i, Smooth((t - 0.13f - 0.025f * i) / 0.24f), 1 - 0.32f * i, (Blow.Turn * 0.37f + i * 0.2f) % 1);
        float age = t - 0.06f;
        if (age <= 0) return;
        var face = -ahead;
        var x = toward.Cross(face).Normalized();
        float len = 2.1f * v.Chest;
        _cut.Emit(new Transform3D(new Basis(x * len * 0.8f, -toward * len, x.Cross(-toward) * len), chest + face * 0.45f), new Color(0.3f, 1, Math.Max(0.001f, Sat(age / 0.05f)), Smooth((age - 0.05f) / 0.18f)));
        var rng = new VfxStream(Seed, 1);
        for (int i = 0, n = Budget.Count(46); i < n; i++)
        {
            var d = (toward * 1.6f + ahead * 0.5f + Radial(rng.Next() * MathF.Tau, rng.Next() * 1.6f - 0.3f, 1)).Normalized();
            float speed = 2.5f + 6 * rng.Next(), last = 0.18f + 0.16f * rng.Next();
            _sparks.Emit(chest + d * (0.15f + speed * age) + Vector3.Down * (4.6f * age * age), (d * speed + Vector3.Down * (9.2f * age)).Normalized(), 0.016f, 0.32f, new Color("fff0cc"), 2f * (1 - Sat(age / last)));
        }
    }
}

/// <summary>Lãnh Hương Lăng: dải lụa đỏ sẫm bản rộng quét xoáy quanh vùng, sương lạnh bám theo.</summary>
public sealed class PetSilkPreset : PetStrikePreset
{
    private readonly SolidBatch _silk;
    private readonly BillboardBatch _frost;

    public PetSilkPreset() : base(WaveRadius("n00F"))
    {
        _silk = Qi(4, new QiLook(new("1c0306"), new("5e0c14"), new("9c2a2c")), 0.1f, sweep: true, stand: true, name: "Silk");
        _frost = Mist(26, new("6c7f8a"), new("c3d6de"));
    }

    public override float Life => 0.7f;

    protected override void DrawBlow(float t)
    {
        float k = Sat(t / 0.55f), go = 1 - MathF.Pow(1 - k, 2), gone = Smooth((t - 0.36f) / 0.32f), y = Ground(0, 0);
        for (int i = 0; i < 4; i++)
        {
            // Hai dải ngoài sát mép, hai dải trong thấp hơn và lệch pha nên không thành vòng kín.
            float r = Radius * (i < 2 ? 0.94f - 0.1f * i : 0.62f - 0.14f * (i - 2)), a = Heading + Side * (go * 5.2f + i * 2.3f), tilt = 0.14f * (i % 2 == 0 ? 1 : -1);
            var basis = new Basis(Radial(a, 0, 1), tilt);
            Arc(_silk, new Vector3(0, y + 0.35f + 0.28f * i, 0), basis, a, Side * (1.9f - 0.2f * i) * Smooth(t / 0.12f), r, (1.35f - 0.18f * i) * Bulk, 0.95f, gone, (i * 0.29f + Blow.Turn * 0.13f) % 1);
        }
        for (int i = 0; i < 26; i++)
        {
            float a = Heading + Side * (go * 5.2f - 0.11f * i), r = Radius * (0.55f + 0.35f * (i * 0.618f % 1)), late = Sat(t / Life), size = 0.55f + 0.5f * late, x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
            _frost.Emit(new Vector3(x, Ground(x, z) + 0.3f + 0.4f * (i * 0.37f % 1), z), size, size, new Color(i * 0.21f % 1, 0.42f * Smooth(t / 0.1f) * (1 - late), late, 0));
        }
    }
}

/// <summary>Thương Thần Doanh Thiên: mũi thương lửa phóng xuyên qua mục tiêu, lửa xoắn quanh cán và phụt ra sau lưng; bốn lần đâm dồn mỗi lần một độ cao.</summary>
public sealed class PetSpearPreset : PetStrikePreset
{
    private readonly SolidBatch _spear, _shell, _swirl;
    private readonly BillboardBatch _flames;
    private readonly SparkBatch _sparks;
    private readonly OmniLight3D? _light;

    public PetSpearPreset() : base(0)
    {
        _spear = Solids(1, ElementMeshes.Spike, MobBoltPreset.Steel, "Spear");
        _shell = Shaded(3, ElementMeshes.Tube, ElementVolumeShaders.FlameShell, "Shell", 1);
        _swirl = Slashes(4, SlashLook.Ember);
        _flames = Boards(14, ElementShaders.Flame, "Flames", 2);
        _sparks = Dust(44);
        _light = AddLight(new Color("ff8a3a"), 4.5f);
    }

    public override float Life => 0.42f;

    protected override void DrawBlow(float t)
    {
        if (Victims.Count == 0) return;
        var v = Victims[0];
        int beat = Blow.Turn % 4;
        float off = (beat - 1.5f) * 0.2f, k = Smooth(t / 0.08f), back = Smooth((t - 0.15f) / 0.18f), gone = Smooth((t - 0.16f) / 0.22f), len = 1.3f * Bulk;
        var chest = v.Feet + Vector3.Up * (v.Chest + off);
        var axis = Radial(Heading + off * 1.2f, 0.14f * (beat - 1.5f), 1).Normalized();
        var side = axis.Cross(Vector3.Up).Normalized();
        var top = side.Cross(axis);
        var tip = chest + axis * (Mathf.Lerp(-1.6f, 1.15f, k) - 0.7f * back);
        Basis Along(float wide, float tall) => new(side * wide, axis * tall, side.Cross(axis) * wide);
        if (gone < 1) _spear.Emit(new Transform3D(Along(0.62f * (1 - gone), len), tip - axis * len), new Color(0.3f, 0.35f, 1, 0));
        for (int i = 0; i < 3; i++) _shell.Emit(new Transform3D(Along((0.26f + 0.14f * i) * (1 - 0.7f * gone), (2.0f - 0.35f * i) * Bulk), tip - axis * ((1.7f - 0.3f * i) * Bulk)), new Color(i * 0.4f, 1 - gone, t * 1.6f + beat, i % 2 == 0 ? 6 : -6));
        // Lửa xoắn dọc cán thành vệt dài, càng về mũi càng rộng.
        for (int i = 0; i < 4; i++)
        {
            float a = i * 2.2f + beat * 1.3f + 7 * t, late = 0.012f * (3 - i);
            var mid = side * MathF.Cos(a) + top * MathF.Sin(a);
            var toward = (axis.Cross(mid) + axis * 1.1f).Normalized();
            mid = (mid - toward * mid.Dot(toward)).Normalized();
            SlashTrail.Emit(_swirl, tip - axis * (0.35f + 0.5f * i) * Bulk, mid, toward, 2.5f, (0.72f - 0.09f * i) * Bulk, 0.5f * Bulk, Sat((t - late) / 0.1f), Smooth((t - 0.13f - late) / 0.22f), 0.95f, (i * 0.27f + beat * 0.2f) % 1);
        }
        for (int i = 0; i < 14; i++)
        {
            // Lửa phụt ra sau lưng người trúng theo hướng đâm.
            float a = Sat((t - 0.06f - 0.004f * i) / 0.32f), s = (0.6f + 0.05f * (i % 5)) * MathF.Sin(MathF.PI * a), u = i / 13f;
            _flames.Emit(chest + axis * (0.3f + (0.5f + 1.3f * u) * a) + (side * MathF.Cos(i * 2.4f) + top * MathF.Sin(i * 2.4f)) * (0.15f + 0.45f * a * (1 - 0.5f * u)) + Vector3.Down * 0.25f, s, s * 1.7f, new Color(i * 0.13f % 1, 0.95f * (1 - a), 0.5f, 0));
        }
        var rng = new VfxStream(Seed, 1);
        for (int i = 0, n = Budget.Count(44); i < n; i++)
        {
            float age = t - 0.06f;
            if (age <= 0) break;
            var d = (axis * 2.2f + Radial(rng.Next() * MathF.Tau, rng.Next() * 1.5f - 0.3f, 1)).Normalized();
            _sparks.Emit(chest + d * (3 + 6 * rng.Next()) * age + Vector3.Down * (3 * age * age), d, 0.016f, 0.26f, new Color("ffb060"), 1.9f * (1 - Sat(age / 0.32f)));
        }
        if (_light != null) { _light.Position = chest; _light.LightEnergy = 1.8f * (1 - Smooth((t - 0.05f) / 0.3f)); }
    }
}

/// <summary>Phi Thường Đạo Nhân: nét bút mực đen quệt chéo cả vùng, mỗi nét một hướng, giọt mực bắn theo.</summary>
public sealed class PetInkPreset : PetStrikePreset
{
    private readonly SolidBatch _strokes, _drops;
    private readonly BillboardBatch _wash;

    public PetInkPreset() : base(WaveRadius("n093"))
    {
        _strokes = Shaded(3, ElementMeshes.Stroke, ElementShaders.Ink, "Strokes", 2);
        _strokes.Material.SetShaderParameter("gold", new Color("5a5f68"));
        _drops = Solids(26, ElementMeshes.Drop, new SolidLook(new("0c0c10"), new("0c0c10"), new("6d7684"), 0.2f, 0.15f, 2f), "InkDrops");
        _wash = Mist(18, CorpseLooks.VoidTint, CorpseLooks.VoidUnder);
    }

    public override float Life => 0.6f;

    protected override void DrawBlow(float t)
    {
        float turn = Heading + (Blow.Turn % 3 - 1) * 1.05f + (Side > 0 ? 0 : MathF.PI), k = Sat(t / 0.16f), go = 1 - (1 - k) * (1 - k), fade = 1 - Smooth((t - 0.22f) / 0.36f), y = Ground(0, 0);
        var dir = Radial(turn, 0, 1);
        var side = Radial(turn + MathF.PI / 2, 0, 1);
        for (int i = 0; i < 3; i++)
        {
            float len = Radius * 1.9f * go * (1 - 0.18f * i), wide = i == 0 ? 0.95f : 0.5f, off = i == 0 ? 0 : (i * 2 - 3) * Radius * 0.42f;
            if (len < 0.1f) continue;
            // Nét nghiêng ngửa như vung bút lớn, đầu nét nhấc lên.
            var f = (dir + Vector3.Up * 0.12f).Normalized();
            var up = (Vector3.Up * 1.1f + side * (i == 0 ? 0.35f : -0.3f)).Normalized();
            var at = -dir * Radius * 0.95f + dir * len + side * off + Vector3.Up * (y + 0.75f + 0.12f * len + 0.2f * i);
            _strokes.Emit(new Transform3D(new Basis(f * len, up * wide, f.Cross(up) * wide), at), new Color((Blow.Turn * 0.29f + i * 0.37f) % 1, 0.9f * fade, 1, 0));
        }
        var rng = new VfxStream(Seed, 2);
        for (int i = 0; i < 26; i++)
        {
            float u = rng.Next(), age = t - 0.14f * u;
            if (age <= 0) { rng.Next(); rng.Next(); rng.Next(); continue; }
            var from = dir * Radius * (1.8f * u - 0.9f) + Vector3.Up * (y + 1.1f);
            Fling(_drops, from, dir * (1.5f + 3 * rng.Next()) + side * (rng.Next() - 0.5f) * 3 + Vector3.Up * (0.6f + 1.5f * rng.Next()), age, 0.05f + 0.07f * u, y, 0.05f, i * 0.037f);
        }
        for (int i = 0; i < 18; i++)
        {
            float u = (i + 0.5f) / 18, late = Sat((t - 0.14f * u) / 0.45f), size = 0.6f + 0.6f * late;
            var p = dir * Radius * (1.7f * u - 0.85f) + side * MathF.Sin(i * 2.3f) * Radius * 0.45f;
            _wash.Emit(p with { Y = Ground(p.X, p.Z) + 0.35f }, size, size, new Color(i * 0.23f % 1, 0.5f * Smooth(late * 8) * (1 - late), late, 0));
        }
    }
}

/// <summary>Tiêu Thiên Hựu: quét thương trọn vòng quanh thân, lưỡi thép sáng chạy sát mép vùng, bụi cuốn theo.</summary>
public sealed class PetSteelRingPreset : PetStrikePreset
{
    private readonly SolidBatch _edge, _chips;
    private readonly BillboardBatch _dust;
    private readonly SparkBatch _sparks;

    public PetSteelRingPreset() : base(WaveRadius("n094"))
    {
        _edge = Qi(4, new QiLook(new("2b3036"), new("aab6bf"), new("ffffff")), 0.2f, sweep: true, name: "Edge");
        _chips = Solids(26, ElementMeshes.Rock, SolidLook.Stone, "Chips");
        _dust = Mist(30, CorpseLooks.DustTint, CorpseLooks.DustUnder);
        _sparks = Dust(40);
    }

    public override float Life => 0.55f;

    protected override void DrawBlow(float t)
    {
        float k = Sat(t / 0.24f), go = 1 - MathF.Pow(1 - k, 1.6f), turn = Heading + Side * (MathF.Tau * go - 0.8f), gone = Smooth((t - 0.16f) / 0.3f), y = Ground(0, 0);
        for (int i = 0; i < 4; i++)
        {
            var tilt = new Basis(Radial(Heading + Blow.Turn * 1.1f, 0, 1), Side * (0.1f + 0.05f * i));
            Arc(_edge, new Vector3(0, y + 1.0f + 0.1f * i, 0), tilt, turn - Side * 0.25f * i, Side * 3.2f * Smooth(t / 0.08f), Radius * (0.98f - 0.17f * i), 0.12f, 1 - 0.2f * i, Math.Min(1, gone + 0.08f * i), (i * 0.23f + Blow.Turn * 0.31f) % 1);
        }
        for (int i = 0; i < 30; i++)
        {
            float a = turn - Side * 0.12f * i, late = Sat((t - 0.007f * i) / 0.5f), r = Radius * (0.72f + 0.22f * (i * 0.618f % 1)), size = 0.5f + 0.7f * late, x = MathF.Cos(a) * r, z = MathF.Sin(a) * r;
            _dust.Emit(new Vector3(x, Ground(x, z) + 0.2f + 0.3f * late, z), size, size, new Color(i * 0.29f % 1, 0.45f * Smooth(t / 0.08f) * (1 - late), late, 0));
        }
        var rng = new VfxStream(Seed, 1);
        for (int i = 0; i < 26; i++)
        {
            float u = rng.Next(), a = Heading + Side * (MathF.Tau * u - 0.8f), age = t - 0.2f * u, size = 0.05f + 0.1f * rng.Next(), seed = rng.Next(), up = 1.6f + 2 * rng.Next();
            if (age <= 0 || age * 4.6f > up) continue;
            var p = Radial(a, 0, Radius * 0.88f) + Radial(a + Side * 1.2f, 0, 1.6f * age);
            _chips.Emit(Tumble(p with { Y = Ground(p.X, p.Z) + up * age - 4.6f * age * age }, size, seed, age, 10), new Color(seed, 0, 1, 0));
        }
        for (int i = 0, n = Budget.Count(40); i < n; i++)
        {
            float a = turn - Side * 0.4f * rng.Next(), r = Radius * (0.7f + 0.3f * rng.Next());
            _sparks.Emit(Radial(a, y + 0.9f + 0.5f * rng.Next(), r), Radial(a + Side * MathF.PI / 2, 0, 1), 0.01f, 0.3f, new Color("eef4f8"), 1.3f * (1 - gone) * Smooth(t / 0.05f));
        }
    }
}

/// <summary>Ngô Việt Lão Tổ: một kiếm khí nước chạy thẳng từ thú, rẽ nước hai bên; giọt lam rời khỏi người trúng (bị hút nội lực).</summary>
public sealed class PetWaterBladePreset : PetStrikePreset
{
    private const float Length = 950 / 64f, Fly = 0.42f;
    private readonly SolidBatch _blade, _drops;
    private readonly BillboardBatch _splash;

    public PetWaterBladePreset() : base(100 / 64f)
    {
        _blade = Shaded(3, ElementMeshes.Crescent, CorpseShaders.DarkBlade, "Blade", 2).Steel(new("1d5c74"), new("6db8cf"), new("eefcff"));
        _drops = Solids(46, ElementMeshes.Drop, SolidLook.WaterDrop, "Drops");
        _splash = Splashes(12, new("4a98b4"), new("e4f6fb"));
    }

    public override float Life => 0.75f;

    protected override void DrawBlow(float t)
    {
        var dir = Radial(Heading, 0, 1);
        var side = Radial(Heading + MathF.PI / 2, 0, 1);
        var start = LineFrom(Length, out float run);
        float at = run * Sat(t / Fly), gone = Smooth((t - Fly + 0.08f) / 0.14f);
        for (int i = 0; i < 3; i++)
        {
            var p = start + dir * Math.Max(0, at - 0.32f * i);
            CorpseKit.Blade(_blade, p with { Y = Ground(p.X, p.Z) + 1.05f }, dir, MathF.PI / 2 - 0.22f * (i - 1), Radius * 1.6f, (Blow.Turn * 0.23f + i * 0.2f) % 1, (1 - 0.35f * i) * Smooth(t / 0.05f), Math.Min(1, gone + 0.12f * i), 2.4f);
        }
        for (int i = 0; i < 12; i++)
        {
            float u = (i + 0.7f) / 12, k = (t - Fly * u) / 0.3f;
            if (k is <= 0 or >= 1) continue;
            var p = start + dir * (run * u) + side * ((i % 2 * 2 - 1) * 0.35f * k);
            _splash.Emit(p with { Y = Ground(p.X, p.Z) }, 0.95f, 0.85f, new Color(i * 0.17f % 1, 0.85f, k, 0));
        }
        var rng = new VfxStream(Seed, 1);
        for (int i = 0; i < 30; i++)
        {
            float u = rng.Next(), sign = i % 2 * 2 - 1;
            var p = start + dir * (run * u);
            p.Y = Ground(p.X, p.Z) + 0.15f;
            Fling(_drops, p, side * sign * (1.2f + 1.6f * rng.Next()) + dir * 2 + Vector3.Up * (1.4f + 1.8f * rng.Next()), Math.Max(0, t - Fly * u), t < Fly * u ? 0 : 0.05f + 0.06f * rng.Next(), p.Y - 0.1f, 0.1f, i * 0.033f);
        }
        int n = 0;
        foreach (var v in Victims)
            for (int i = 0; i < 4 && n < 16; i++, n++)
            {
                float k = Sat((t - 0.12f - 0.05f * i) / 0.5f), size = 0.13f * MathF.Sin(MathF.PI * k);
                if (size < 0.01f) continue;
                _drops.Emit(new Transform3D(Basis.FromScale(new Vector3(size, size * 1.3f, size)), v.Feet + Radial(i * 1.6f, v.Chest + 0.9f * k, 0.35f + 0.25f * k)), new Color(i * 0.2f, 0.4f, 1, 0));
            }
    }
}
