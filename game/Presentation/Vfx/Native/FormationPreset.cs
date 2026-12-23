using System;
using System.Collections.Generic;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Nền chung cho trận pháp đặt xuống đất (trận kỳ Minh Giáo): gốc ở tâm vùng, phủ đúng bán kính sát thương, sống theo hold
/// của bước, bùng lên / tắt dần theo <see cref="FormationTimeline.Envelope"/>, mỗi đợt sát thương một nhịp
/// (<see cref="FormationTimeline.Wave"/>). Không vẽ vòng phẳng: lớp con dựng ranh giới bằng vật có khối của hệ,
/// và một đèn thấp ở tâm chiếu sáng mặt đất thật.
/// </summary>
public abstract class FormationPreset : NativePreset
{
    /// <summary>Thời gian sống khi bước không giữ (xem trong phòng thử).</summary>
    private const float DefaultDuration = 10f;

    protected readonly float Radius;
    protected readonly float Interval;
    private readonly OmniLight3D? _light;
    private HeightPatch? _ground;
    private bool _placed;
    private float _now;
    private float? _endAt;
    private float _struckAt = float.NegativeInfinity;

    /// <summary>
    /// Đường đặt ranh giới. Vật trên hàng rào lệch tối đa <see cref="FenceJitter"/>, nên mép ngoài của hàng rào đúng bằng bán kính sát thương.
    /// </summary>
    protected float FenceRadius => Radius - FenceJitter;

    protected const float FenceJitter = 0.15f;

    /// <summary>Số nạn nhân tối đa được vẽ đòn riêng trong một đợt.</summary>
    protected int MaxTargets { get; }

    /// <summary>Chân các nạn nhân của đợt gần nhất (toạ độ của trận); rỗng khi chưa trúng ai.</summary>
    protected IReadOnlyList<Vector3> Targets { get; private set; } = Array.Empty<Vector3>();

    /// <summary>Giây kể từ đợt gần nhất có người trúng.</summary>
    protected float StrikeAge => _now - _struckAt;

    /// <summary>Số thứ tự đợt trúng, để mỗi đợt một dáng.</summary>
    protected int StrikeIndex { get; private set; }

    protected FormationPreset(float radius, float interval, Color light)
    {
        Radius = radius;
        Interval = interval;
        MaxTargets = Math.Clamp(Budget.Count(12), 6, 12);
        _light = AddLight(light, radius + 3f);
        if (_light != null) { _light.Position = new Vector3(0, 2.2f, 0); _light.OmniAttenuation = 0.7f; }
    }

    /// <summary>Đợt cuối rơi đúng lúc hết hold, nên trận tắt dần sau đó.</summary>
    public override float Life => _endAt ?? (Hold > 0 ? Hold : DefaultDuration) + FormationTimeline.FadeSeconds;

    public override void EndEarly(float t) => _endAt = MathF.Min(Life, t + FormationTimeline.FadeSeconds);

    public override void Strike(IReadOnlyList<Vector3> victims)
    {
        if (victims.Count == 0 || !Root.IsInsideTree()) return;
        StrikeIndex++;
        _struckAt = _now;
        var toLocal = Root.GlobalTransform.AffineInverse();
        // Đông hơn mức vẽ thì mỗi đợt xoay sang nhóm nạn nhân kế.
        int n = Math.Min(MaxTargets, victims.Count), from = victims.Count > n ? StrikeIndex * n % victims.Count : 0;
        var local = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            var p = toLocal * victims[(from + i) % victims.Count];
            local[i] = new Vector3(p.X, Ground(p.X, p.Z), p.Z);
        }
        Targets = local;
    }

    public sealed override void Tick(float t)
    {
        _now = t;
        if (!_placed && Root.IsInsideTree())
        {
            _placed = true;
            float scale = Root.GlobalTransform.Basis.Scale.X;
            if (MathF.Abs(scale - 1) > 0.01f)
                GD.PushWarning($"[VFX] {GetType().Name}: hình rộng {Radius * scale:0.00} m nhưng vùng sát thương {Radius:0.00} m; để scale 1 trong overrides.json");
            _ground = SampleGround(28, Radius + 1.5f);
            OnPlaced();
        }
        float env = FormationTimeline.Envelope(t, Life);
        var (wave, age) = FormationTimeline.Wave(t, Interval);
        // Nhịp đợt: bật mạnh trong 0.05 s rồi tắt dần mũ, như lực phụt của một đợt sát thương.
        float surge = wave < 0 ? 0 : VfxEase.Smooth(age / 0.05f) * MathF.Exp(-age * 4.5f);
        Draw(t, env, wave, age, surge);
        if (_light != null) _light.LightEnergy = env * LightEnergy(t, surge);
    }

    /// <summary>Độ cao mặt đất tại (x, z) so với gốc trận.</summary>
    protected float Ground(float x, float z) => _ground?.At(x, z) ?? 0;

    /// <summary>Điểm trên mặt đất theo góc và khoảng cách từ tâm, nâng thêm <paramref name="lift"/> mét.</summary>
    protected Vector3 OnGround(float angle, float distance, float lift = 0)
    {
        float x = MathF.Cos(angle) * distance, z = MathF.Sin(angle) * distance;
        return new Vector3(x, Ground(x, z) + lift, z);
    }

    /// <summary>Điểm trên mặt đất cách <paramref name="target"/> một đoạn theo góc.</summary>
    protected Vector3 Beside(Vector3 target, float angle, float distance, float lift = 0)
    {
        float x = target.X + MathF.Cos(angle) * distance, z = target.Z + MathF.Sin(angle) * distance;
        return new Vector3(x, Ground(x, z) + lift, z);
    }

    /// <summary>
    /// Đĩa cực (vòng × nan) bám độ cao đất, UV.x = khoảng cách tới tâm / mép đĩa. reach: bán kính theo bội số của vùng, nên lớn hơn 1 vì bờ tan vào trong.
    /// </summary>
    protected ArrayMesh GroundDisc(float reach, float lift)
    {
        const int rings = 26, spokes = 56;
        var v = new Vector3[(rings + 1) * (spokes + 1)];
        var uv = new Vector2[v.Length];
        var n = new Vector3[v.Length];
        var idx = new int[rings * spokes * 6];
        int o = 0;
        for (int i = 0; i <= rings; i++)
            for (int k = 0; k <= spokes; k++)
            {
                float u = i / (float)rings;
                int at = i * (spokes + 1) + k;
                v[at] = OnGround(k * MathF.Tau / spokes, u * Radius * reach, lift);
                uv[at] = new Vector2(u, 0);
                n[at] = Vector3.Up;
                if (i == rings || k == spokes) continue;
                int d = at + spokes + 1;
                idx[o++] = at; idx[o++] = d; idx[o++] = at + 1;
                idx[o++] = at + 1; idx[o++] = d; idx[o++] = d + 1;
            }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = v;
        arrays[(int)Mesh.ArrayType.Normal] = n;
        arrays[(int)Mesh.ArrayType.TexUV] = uv;
        arrays[(int)Mesh.ArrayType.Index] = idx;
        var m = new ArrayMesh();
        m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return m;
    }

    /// <summary>Nền đất bám địa hình dùng <see cref="ElementShaders.Ground"/>; lưới gán ở <see cref="OnPlaced"/>.</summary>
    protected MeshInstance3D AddGround(Color tint, Color alt, Color glow, float cover, float crack)
    {
        var mat = new ShaderMaterial { Shader = NativeVfxShaders.Get(ElementShaders.Ground), RenderPriority = -1 };
        mat.SetShaderParameter("tint", tint);
        mat.SetShaderParameter("alt", alt);
        mat.SetShaderParameter("glow", glow);
        mat.SetShaderParameter("cover", cover);
        mat.SetShaderParameter("crack", crack);
        mat.SetShaderParameter("seed", (float)(Seed % 89));
        var node = new MeshInstance3D { Name = "Ground", MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        Root.AddChild(node);
        return node;
    }

    /// <summary>Lan nền đất từ tâm ra trong 0.6 s đầu, rực theo nhịp đợt và theo vòng sóng đi ra mép.</summary>
    protected static void DrawGround(MeshInstance3D node, float t, float env, int wave, float age, float surge)
    {
        node.Visible = env > 0.002f;
        var mat = (ShaderMaterial)node.MaterialOverride;
        mat.SetShaderParameter(Interned.Name("gain"), env);
        mat.SetShaderParameter(Interned.Name("reach"), Smooth(t / 0.6f));
        mat.SetShaderParameter(Interned.Name("pulse"), surge);
        mat.SetShaderParameter(Interned.Name("wave_at"), wave < 0 ? 9f : age / 0.5f);
    }
    /// <summary>Gọi một lần khi trận đã vào cảnh và biết địa hình (dựng lưới bám đất).</summary>
    protected virtual void OnPlaced() { }

    /// <summary>Vẽ các lớp của hệ. env: độ hiện 0..1; wave/age: đợt hiện tại và tuổi; surge: nhịp đợt 0..1.</summary>
    protected abstract void Draw(float t, float env, int wave, float age, float surge);

    /// <summary>Năng lượng đèn tâm (trước khi nhân độ hiện).</summary>
    protected abstract float LightEnergy(float t, float surge);
}
