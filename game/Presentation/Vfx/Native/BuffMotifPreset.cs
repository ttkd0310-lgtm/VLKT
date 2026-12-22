using System;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation.Vfx.Native;

/// <summary>
/// Hình buff / debuff trên người (gốc ở chân). Một kiểu hình (<see cref="BuffMotif"/>) = một chuyển động riêng; seed của buff
/// đổi sắc màu, chiều quay, số hạt. Hai chế độ:
/// <list type="bullet">
/// <item>burst: loé lúc vừa nhận (sóng dưới chân + hạt bùng mạnh + đèn), ~1.2 s;</item>
/// <item>aura: hào quang nhẹ giữ suốt thời gian buff (không đèn, ít hạt) để không che nhân vật.</item>
/// </list>
/// Không trạng thái: mỗi khung tính lại toàn bộ hình từ t như các preset khác.
/// </summary>
public sealed class BuffMotifPreset : NativePreset
{
    private readonly BuffMotif _m;
    private readonly bool _burst;
    private readonly float _h, _r;
    private readonly NativePalette _p;
    private readonly SparkBatch _sparks;
    private readonly SurfacePart? _seal, _wave;
    private readonly OmniLight3D? _light;
    private readonly float _spin;
    private readonly int _variant;
    /// <summary>Chiêu mang nghĩa ngũ hành (<see cref="BuffLook.FiveElements"/>): hạt đổi màu theo góc quanh người qua đủ năm hành.</summary>
    private readonly Color[]? _ring;

    public const float BurstLife = 1.25f;

    public BuffMotifPreset(BuffLook look, float height, bool burst)
    {
        _m = look.Motif; _burst = burst;
        _h = Mathf.Clamp(height, 0.8f, 9f);
        _r = Mathf.Clamp(_h * 0.32f, 0.45f, 3f);
        _p = PaletteFor(look);
        _spin = (look.Seed & 1) == 0 ? 1f : -1f;
        _variant = (int)(look.Seed >> 3 & 3);
        if (look.FiveElements) _ring = BuffColorRule.FiveElementRing.Select(ToColor).ToArray();
        _sparks = AddSparks(burst ? 90 : 40);
        int flavor = SealFlavor(_m);
        if (flavor >= 0) _seal = AddSeal(_p, flavor);
        if (burst)
        {
            _wave = AddWave(_p, false);
            _light = AddLight(_p.Light, 4f + _r);
            if (_light != null) _light.Position = new Vector3(0, _h * 0.55f, 0);
        }
    }

    public override float Life => _burst ? BurstLife : 1f;

    private static int SealFlavor(BuffMotif m) => m switch
    {
        BuffMotif.Guard or BuffMotif.Root => 0,
        BuffMotif.Immune or BuffMotif.Seal or BuffMotif.Slow or BuffMotif.Blessing or BuffMotif.Sunder => 1,
        BuffMotif.Vital or BuffMotif.Fortune => 2,
        _ => -1,
    };

    /// <summary>Màu gốc của từng kiểu hình (bảng trong <see cref="BuffColorRule.MotifColor"/>).</summary>
    public static Color BaseColor(BuffMotif m) => ToColor(BuffColorRule.MotifColor(m));

    public static Color ToColor(Rgb c) => Color.Color8(c.R, c.G, c.B);

    /// <summary>
    /// Màu nhấn của buff: theo <see cref="BuffColorRule.Accent(BuffLook)"/> (loại buff pha về ngũ hành của chiêu);
    /// seed lệch sắc ±0.035 và độ đậm ±0.1 để hai buff cùng loại vẫn khác nhau. Có ngũ hành thì lệch nhỏ hơn để giữ tông môn phái.
    /// </summary>
    public static Color TintFor(BuffLook look)
    {
        bool hasElement = BuffColorRule.HasSectColour(look);
        if (look.Motif == BuffMotif.Blessing && !hasElement) return Color.FromHsv(((look.Seed >> 8) & 1023) / 1023f, 0.45f, 1f);
        var c = ToColor(BuffColorRule.Accent(look));
        float spread = hasElement ? 0.5f : 1f;
        float j = (((look.Seed >> 8) & 255) / 255f - 0.5f) * spread, k = (((look.Seed >> 16) & 255) / 255f - 0.5f) * spread;
        return Color.FromHsv(Mathf.PosMod(c.H + j * 0.07f, 1f), Mathf.Clamp(c.S + k * 0.2f, 0.05f, 1f), Mathf.Max(0.75f, c.V));
    }

    public static NativePalette PaletteFor(BuffLook look)
    {
        var c = TintFor(look);
        // Thân (ấn, vòng) theo tông nền ngũ hành nếu biết; bất lợi sẫm hơn để đọc ra "xấu" ngay cả khi cùng sắc với buff có lợi.
        bool sect = BuffColorRule.HasSectColour(look);
        var bodyBase = sect ? ToColor(BuffColorRule.Base(look)) : c;
        var body = look.IsDebuff ? bodyBase.Darkened(0.55f) : bodyBase.Darkened(0.3f);
        // Tia lửa cộng màu (blend add) dễ cháy trắng: giữ sắc đậm cho viền / tia, lõi chỉ pha vừa phải về màu sáng của hành
        // (hoặc của ngoại lệ, vd. lửa xanh bích); không có tông môn phái thì pha trắng.
        var hi = sect ? ToColor(BuffColorRule.Highlight(look)) : Colors.White;
        return new NativePalette(body, c.Lerp(hi, 0.12f), c.Lerp(hi, look.IsDebuff ? 0.25f : 0.45f), c, c);
    }

    public override void Tick(float t)
    {
        _sparks.Clear();
        float env, pw;
        if (_burst)
        {
            env = Sat(t / 0.12f) * (1f - Smooth(Sat((t - 0.35f) / (BurstLife - 0.35f))));
            pw = 1.6f;
            if (_wave != null)
            {
                float w = Sat(t / 0.5f);
                _wave.Set("age", w);
                _wave.Show(_r * (0.6f + 1.6f * Smooth(w)), 0.9f * (1f - w));
            }
            if (_light != null) _light.LightEnergy = 2.2f * env * env;
        }
        else
        {
            env = Smooth(Sat(t / 0.4f));
            pw = 1.0f;
        }
        DrawMotif(t, env, pw);
        _sparks.Flush();
    }

    private Vector3 Ring(float a, float r, float y) => new(MathF.Cos(a) * r, y, MathF.Sin(a) * r);

    // Cỡ chung ×1.6 / ×1.25 so với tia của hiệu ứng chiêu: buff phải đọc được ở tầm camera mặc định.
    private void E(Vector3 p, Vector3 d, float rad, float len, Color c, float power)
        => _sparks.Emit(p, d, rad * 1.6f, len * 1.25f, _ring == null ? c : RingColor(p, c), power);

    /// <summary>
    /// Năm cung quanh người theo vòng tương sinh; giữ độ sáng tương đối của màu gốc (lõi sáng, viền đậm)
    /// để thứ bậc sáng của kiểu hình không đổi. Cung xoay chậm theo vị trí hạt chứ không theo thời gian để không nhấp nháy.
    /// </summary>
    private Color RingColor(Vector3 p, Color c)
    {
        float a = Mathf.PosMod(MathF.Atan2(p.Z, p.X) / MathF.Tau, 1f);
        var seg = _ring![(int)(a * _ring.Length) % _ring.Length];
        float lift = c == _p.Core ? 0.45f : c == _p.Edge ? 0.12f : 0f;
        return seg.Lerp(Colors.White, lift);
    }

    private void DrawMotif(float t, float env, float pw)
    {
        float H = _h, R = _r, s = _spin;
        var spark = _p.Spark; var edge = _p.Edge; var core = _p.Core;
        int n;
        switch (_m)
        {
            case BuffMotif.Power:
            case BuffMotif.Burn:
            {
                // Lửa: lưỡi lửa bốc từ vòng quanh eo lên quá đầu, rung theo nhiễu; Burn phủ thấp hơn và loạn hơn.
                bool burn = _m == BuffMotif.Burn;
                n = Budget.Count(_burst ? 70 : (burn ? 40 : 34));
                for (int i = 0; i < n; i++)
                {
                    float h = (i * 0.618f + t * (burn ? 0.9f : 0.7f)) % 1f;
                    float a = i * 2.39996f + MathF.Sin(t * 3f + i) * 0.4f;
                    float r = R * (burn ? 0.95f : 0.85f) * (1f - 0.25f * h);
                    var p = Ring(a, r, (burn ? 0.1f : 0.35f) * H + h * H * (burn ? 0.95f : 0.85f));
                    float flick = 0.6f + 0.4f * MathF.Sin(t * 17f + i * 3.1f);
                    var col = h < 0.4f ? core : h < 0.75f ? spark : edge;
                    E(p, new Vector3(MathF.Sin(t * 5 + i) * 0.2f, 1, 0), 0.03f * (1f - h * 0.5f), 0.22f + 0.2f * (1 - h), col,
                        pw * env * flick * MathF.Sin(MathF.PI * h) * 1.3f);
                }
                if (_m == BuffMotif.Power)
                    for (int k = 0; k < 2; k++)   // hai đốm lửa ở tay quay quanh người
                    {
                        float a = t * 2.4f * s + k * MathF.PI;
                        E(Ring(a, R * 0.8f, H * 0.5f), Vector3.Up, 0.09f, 0.18f, core, pw * env * 1.4f);
                    }
                break;
            }
            case BuffMotif.Guard:
            case BuffMotif.Sunder:
            {
                // Khiên vòm: điểm sáng trên mặt bán cầu quay chậm, nối bằng vệt tiếp tuyến; Sunder = mảnh vỡ rơi xuống.
                bool broken = _m == BuffMotif.Sunder;
                if (_seal != null) { _seal.Set("stamp", t * 0.4f * s); _seal.Show(R * 1.25f, (broken ? 0.35f : 0.55f) * env); }
                int rings = 3, per = Budget.Count(_burst ? 14 : 9);
                for (int k = 0; k < rings; k++)
                    for (int i = 0; i < per; i++)
                    {
                        float lat = 0.25f + k * 0.4f;
                        float a = i * MathF.Tau / per + t * 0.6f * s * (k % 2 == 0 ? 1 : -1);
                        float rr = R * 1.15f * MathF.Cos(lat);
                        float y = H * 0.85f * MathF.Sin(lat) + 0.1f;
                        var p = Ring(a, rr, y);
                        if (broken)
                        {
                            float fall = ((t * 0.6f + i * 0.37f + k * 0.21f) % 1f);
                            p += new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * fall * 0.4f - Vector3.Up * fall * H * 0.5f;
                            E(p, new Vector3(MathF.Cos(a * 3), 1, MathF.Sin(a * 2)), 0.05f, 0.09f, (i % 2 == 0 ? edge : spark),
                                pw * env * (1f - fall) * 1.2f);
                        }
                        else
                            E(p, new Vector3(-MathF.Sin(a), 0, MathF.Cos(a)), 0.02f, 0.22f, (i + k) % 3 == 0 ? core : edge,
                                pw * env * (0.7f + 0.3f * MathF.Sin(t * 4 + i + k)));
                    }
                break;
            }
            case BuffMotif.Swift:
            {
                // Gió: ba vệt dài chạy vòng nhanh quanh chân/gối, nghiêng nhẹ.
                int streaks = 3 + _variant % 2;
                n = Budget.Count(_burst ? 14 : 9);
                for (int k = 0; k < streaks; k++)
                    for (int i = 0; i < n; i++)
                    {
                        float a = t * 7f * s + k * MathF.Tau / streaks - i * 0.11f * s;
                        float y = H * (0.08f + 0.14f * k) + MathF.Sin(a * 2) * 0.05f;
                        var p = Ring(a, R * (1.0f + 0.1f * k), y);
                        float tail = 1f - i / (float)n;
                        E(p, new Vector3(-MathF.Sin(a), 0.1f, MathF.Cos(a)) * s, 0.018f * tail + 0.006f, 0.2f, i == 0 ? core : edge, pw * env * tail * 1.2f);
                    }
                break;
            }
            case BuffMotif.Vital:
            case BuffMotif.Poison:
            case BuffMotif.Fortune:
            {
                // Đốm bay lên: Vital = hạt tròn xanh lá trôi chậm; Poison = bong bóng to nhỏ lắc lư; Fortune = lấp lánh chớp tắt.
                if (_seal != null) { _seal.Set("stamp", t * 0.3f); _seal.Show(R * 1.1f, 0.4f * env); }
                n = Budget.Count(_burst ? 50 : (_m == BuffMotif.Fortune ? 18 : 22));
                for (int i = 0; i < n; i++)
                {
                    float speed = _m == BuffMotif.Poison ? 0.45f : 0.35f;
                    float h = (i * 0.618f + t * speed) % 1f;
                    float a = i * 2.39996f + (_m == BuffMotif.Poison ? MathF.Sin(t * 2 + i) * 0.5f : t * 0.3f * s);
                    float r = R * (0.35f + 0.6f * ((i * 0.377f) % 1f));
                    var p = Ring(a, r, h * H * 1.1f);
                    float power = pw * env * MathF.Sin(MathF.PI * h);
                    if (_m == BuffMotif.Fortune)
                    {
                        float tw = MathF.Max(0, MathF.Sin(t * 6f + i * 1.7f));
                        E(p, Vector3.Up, 0.012f, 0.16f * tw, core, power * tw * 2f);
                        E(p, Vector3.Right, 0.012f, 0.16f * tw, spark, power * tw * 2f);
                    }
                    else
                    {
                        float size = _m == BuffMotif.Poison ? 0.035f + 0.03f * ((i * 0.53f) % 1f) : 0.035f;
                        E(p, Vector3.Up, size, size * 1.3f, i % 3 == 0 ? core : spark, power * 1.2f);
                    }
                }
                break;
            }
            case BuffMotif.Spirit:
            {
                // Xoắn kép lam bốc lên quanh thân.
                n = Budget.Count(_burst ? 30 : 16);
                for (int k = 0; k < 2; k++)
                    for (int i = 0; i < n; i++)
                    {
                        float h = (i / (float)n + t * 0.4f) % 1f;
                        float a = h * MathF.Tau * 1.5f * s + k * MathF.PI + t * 1.2f * s;
                        var p = Ring(a, R * 0.85f, h * H);
                        E(p, new Vector3(-MathF.Sin(a), 0.6f, MathF.Cos(a)) * s, 0.025f, 0.12f, i % 4 == 0 ? core : edge,
                            pw * env * MathF.Sin(MathF.PI * h) * 1.3f);
                    }
                break;
            }
            case BuffMotif.Precision:
            {
                // Bốn mũi sáng nằm ngang quay quanh ngực + chấm sáng nhấp nháy trên đầu.
                int blades = 4 + _variant % 3;
                for (int k = 0; k < blades; k++)
                {
                    float a = t * 2.2f * s + k * MathF.Tau / blades;
                    var dir = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
                    E(dir * R * 0.95f + Vector3.Up * H * 0.6f, dir, 0.035f, 0.35f, edge, pw * env * 1.3f);
                    E(dir * R * 1.2f + Vector3.Up * H * 0.6f, dir, 0.018f, 0.12f, core, pw * env * 1.5f);
                }
                float blink = 0.5f + 0.5f * MathF.Sin(t * 8f);
                E(Vector3.Up * (H + 0.25f), Vector3.Up, 0.02f, 0.18f, core, pw * env * blink * 2f);
                E(Vector3.Up * (H + 0.25f), Vector3.Right, 0.02f, 0.18f, core, pw * env * blink * 2f);
                break;
            }
            case BuffMotif.Immune:
            case BuffMotif.Seal:
            {
                // Vòng ấn nằm ngang: Immune ở ngang ngực (khiên tâm), Seal ở trên đầu (khoá huyệt) kèm hạt chúi xuống.
                bool seal = _m == BuffMotif.Seal;
                float y = seal ? H + 0.2f : H * 0.55f;
                float rr = seal ? R * 0.65f : R * 1.05f;
                if (_seal != null)
                {
                    _seal.Node.Position = new Vector3(0, y, 0);
                    _seal.Set("stamp", t * 0.9f * s);
                    _seal.Show(rr, (0.75f + 0.25f * MathF.Sin(t * 5)) * env);
                }
                n = Budget.Count(_burst ? 24 : 12);
                for (int i = 0; i < n; i++)
                {
                    float a = i * MathF.Tau / n - t * 1.5f * s;
                    var p = Ring(a, rr, y);
                    float ph = (t * 1.3f + i * 0.31f) % 1f;
                    if (seal) E(p - Vector3.Up * ph * 0.6f, Vector3.Down, 0.02f, 0.16f, edge, pw * env * (1 - ph) * 1.3f);
                    else E(p + Vector3.Up * (ph - 0.5f) * 0.5f, Vector3.Up, 0.018f, 0.2f, i % 2 == 0 ? core : edge, pw * env * MathF.Sin(MathF.PI * ph) * 1.3f);
                }
                break;
            }
            case BuffMotif.Toxin:
            case BuffMotif.Curse:
            case BuffMotif.Weaken:
            {
                // Toxin: khói xoáy quanh tay; Curse: đốm sẫm quay chậm ngang hông; Weaken: mũi tên chúi xuống quanh người.
                n = Budget.Count(_burst ? 40 : 18);
                for (int i = 0; i < n; i++)
                {
                    if (_m == BuffMotif.Weaken)
                    {
                        float ph = (t * 0.8f + i * 0.618f) % 1f;
                        float a = i * 2.39996f;
                        var p = Ring(a, R * 0.9f, H * (1f - ph));
                        E(p, Vector3.Down, 0.03f, 0.22f, i % 3 == 0 ? core : edge, pw * env * MathF.Sin(MathF.PI * ph) * 1.3f);
                    }
                    else
                    {
                        bool toxin = _m == BuffMotif.Toxin;
                        float a = t * (toxin ? 1.8f : 0.8f) * s + i * MathF.Tau / n;
                        float wob = MathF.Sin(t * 2.5f + i * 1.3f);
                        var p = Ring(a, R * (toxin ? 0.8f : 1.0f) + wob * 0.08f, H * (toxin ? 0.45f : 0.5f) + wob * H * 0.12f);
                        E(p, new Vector3(-MathF.Sin(a), 0, MathF.Cos(a)) * s, 0.045f, 0.09f, i % 3 == 0 ? core : spark, pw * env * 1.1f);
                    }
                }
                break;
            }
            case BuffMotif.Stun:
            {
                // Sao vàng quay vòng trên đầu.
                n = 5;
                for (int i = 0; i < n; i++)
                {
                    float a = t * 4f * s + i * MathF.Tau / n;
                    var p = Ring(a, R * 0.55f, H + 0.25f + 0.05f * MathF.Sin(t * 6 + i));
                    E(p, Vector3.Up, 0.05f, 0.11f, core, pw * env * 2f);
                    E(p, Vector3.Right, 0.05f, 0.11f, spark, pw * env * 2f);
                }
                break;
            }
            case BuffMotif.Root:
            {
                // Ấn đất dưới chân + gai mọc lên rồi rút quanh chân.
                if (_seal != null) { _seal.Set("stamp", t * 0.2f * s); _seal.Show(R * 1.1f, 0.6f * env); }
                n = Budget.Count(_burst ? 16 : 10);
                for (int i = 0; i < n; i++)
                {
                    float a = i * MathF.Tau / n + 0.2f * MathF.Sin(i * 7f);
                    float grow = 0.6f + 0.4f * MathF.Sin(t * 3f + i * 1.9f);
                    var basep = Ring(a, R * 0.75f, 0);
                    var dir = new Vector3(-MathF.Cos(a) * 0.35f, 1, -MathF.Sin(a) * 0.35f);
                    E(basep, dir, 0.05f, H * 0.32f * grow, edge, pw * env * 1.2f);
                }
                break;
            }
            case BuffMotif.Slow:
            {
                // Băng vụn rơi chậm quanh người + vòng sương dưới chân.
                if (_seal != null) { _seal.Set("stamp", t * 0.15f * s); _seal.Show(R * 1.1f, 0.5f * env); }
                n = Budget.Count(_burst ? 36 : 18);
                for (int i = 0; i < n; i++)
                {
                    float ph = (t * 0.35f + i * 0.618f) % 1f;
                    float a = i * 2.39996f + t * 0.2f;
                    var p = Ring(a, R * (0.5f + 0.5f * ((i * 0.41f) % 1f)), H * 1.05f * (1f - ph));
                    E(p, new Vector3(MathF.Sin(i), 1, MathF.Cos(i)), 0.03f, 0.07f, i % 2 == 0 ? core : edge, pw * env * MathF.Sin(MathF.PI * ph) * 1.4f);
                }
                break;
            }
            case BuffMotif.Confuse:
            {
                // Đốm hồng chạy hình số 8 trên đầu, đuôi mờ dần.
                n = Budget.Count(14);
                for (int k = 0; k < 2; k++)
                    for (int i = 0; i < n; i++)
                    {
                        float u = t * 3f * s - i * 0.09f + k * MathF.PI;
                        var p = new Vector3(MathF.Sin(u) * R * 0.7f, H + 0.3f + 0.08f * MathF.Sin(u * 3), MathF.Sin(u) * MathF.Cos(u) * R * 0.7f);
                        float tail = 1f - i / (float)n;
                        E(p, Vector3.Up, 0.04f * tail + 0.01f, 0.06f, k == 0 ? core : spark, pw * env * tail * 1.6f);
                    }
                break;
            }
            case BuffMotif.Wounded:
            {
                // Giọt máu rơi từ ngực xuống đất.
                n = Budget.Count(_burst ? 20 : 12);
                for (int i = 0; i < n; i++)
                {
                    float ph = (t * 0.9f + i * 0.618f) % 1f;
                    float a = i * 2.39996f;
                    var p = Ring(a, R * 0.85f, H * 0.75f * (1f - ph * ph));
                    E(p, Vector3.Down, 0.04f, 0.1f + 0.12f * ph, edge, pw * env * 1.6f * (1f - ph * 0.5f));
                }
                break;
            }
            case BuffMotif.Knock:
            {
                n = Budget.Count(24);
                for (int i = 0; i < n; i++)
                {
                    float a = i * MathF.Tau / n;
                    var p = Ring(a, R * (0.6f + t * 1.2f), H * 0.3f);
                    E(p, new Vector3(MathF.Cos(a), 0.3f, MathF.Sin(a)), 0.03f, 0.25f, edge, pw * env);
                }
                break;
            }
            default:
            {
                // Blessing: vòng mảnh dưới chân + vài đốm lượn lên.
                if (_seal != null) { _seal.Set("stamp", t * 0.5f * s); _seal.Show(R * 1.05f, 0.5f * env); }
                n = Budget.Count(_burst ? 30 : 12);
                for (int i = 0; i < n; i++)
                {
                    float h = (i * 0.618f + t * 0.3f) % 1f;
                    float a = i * 2.39996f + t * 0.8f * s;
                    E(Ring(a, R * 0.9f, h * H), Vector3.Up, 0.025f, 0.12f, i % 2 == 0 ? core : edge, pw * env * MathF.Sin(MathF.PI * h) * 1.2f);
                }
                break;
            }
        }
        // Burst: thêm tia bùng toả ra từ ngực cho mọi kiểu (cảm giác "vừa nhận").
        if (_burst)
        {
            n = Budget.Count(26);
            float ph = Sat(t / 0.6f);
            for (int i = 0; i < n; i++)
            {
                float a = i * 2.39996f, el = -0.2f + ((i * 0.618f) % 1f) * 1.2f;
                var dir = new Vector3(MathF.Cos(a) * MathF.Cos(el), MathF.Sin(el), MathF.Sin(a) * MathF.Cos(el));
                var p = Vector3.Up * H * 0.55f + dir * (0.2f + ph * R * 2.2f);
                E(p, dir, 0.02f, 0.3f * (1 - ph) + 0.05f, i % 4 == 0 ? core : spark, 1.5f * (1f - ph));
            }
        }
    }
}
