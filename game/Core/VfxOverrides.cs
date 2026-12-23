using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace VLKT.Core;

/// <summary>
/// Một VFX thay thế lấy từ file ngoài (glb, flipbook PNG, flipbook + shader Godot) cho một model gốc hoặc một bước VFX của một chiêu.
/// File nằm trong thư mục ghi đè (data/vfx-custom), đường dẫn tương đối.
/// </summary>
public sealed class VfxOverrideEntry
{
    /// <summary>glb | flipbook | preset (hiệu ứng dựng thẳng trong Godot, không cần file: xem <see cref="Preset"/>).</summary>
    public string Kind { get; set; } = "glb";
    public string File { get; set; } = "";
    /// <summary>preset: tên hiệu ứng dựng sẵn (vd lightning_strike, thunder_nova, wind_aura).</summary>
    public string Preset { get; set; } = "";
    /// <summary>flipbook: shader .gdshader (tuỳ chọn) dùng thay shader flipbook mặc định; atlas gán vào sampler2D đầu tiên.</summary>
    public string Shader { get; set; } = "";
    public double Scale { get; set; } = 1;
    public double OffsetY { get; set; }
    /// <summary>Thời gian sống tối thiểu (giây); 0 = theo hoạt hoạ (glb) hoặc một vòng flipbook.</summary>
    public double Life { get; set; }
    public int Cols { get; set; } = 1;
    public int Rows { get; set; } = 1;
    /// <summary>Số khung thật dùng trong atlas (0 = Cols × Rows).</summary>
    public int Frames { get; set; }
    public double Fps { get; set; } = 24;
    /// <summary>Flipbook/glb lặp suốt thời gian giữ.</summary>
    public bool Loop { get; set; }
    /// <summary>flipbook: camera (quay về camera) | ground (nằm phẳng mặt đất) | y (quay quanh trục đứng) | none.</summary>
    public string Billboard { get; set; } = "camera";
    /// <summary>flipbook: kích thước quad (mét).</summary>
    public double Size { get; set; } = 2;
    /// <summary>flipbook: trộn cộng sáng (lửa, sét) thay vì trộn alpha thường.</summary>
    public bool Additive { get; set; } = true;
    /// <summary>flipbook: lề mỗi ô atlas tính theo tỉ lệ cạnh ô (Eteru: pad / size) để không lem sang ô bên cạnh.</summary>
    public double Inset { get; set; }
    /// <summary>Màu nhân (#rrggbb hoặc #rrggbbaa); trống = trắng.</summary>
    public string Tint { get; set; } = "";
    /// <summary>Chỉ cho bước thêm mới (Adds): kiểu bước (hit = tại từng kẻ trúng, attach = gắn người thi triển, point = đặt tại Anchor).</summary>
    public string StepKind { get; set; } = "hit";
    /// <summary>Chỉ cho bước thêm mới: origin | chest | overhead (attach), target | caster (point).</summary>
    public string Anchor { get; set; } = "target";
    /// <summary>Chỉ cho bước thêm mới: giây sau khi thi triển (hoặc sau khi gồng xong).</summary>
    public double At { get; set; }
    /// <summary>Chỉ cho bước thêm mới: giữ pha (giây) — với VFX thay thế là thời gian sống tối thiểu.</summary>
    public double Hold { get; set; }
    public int Repeat { get; set; } = 1;
    public double Every { get; set; }
    /// <summary>Hiệu ứng thứ mấy của chiêu (bước wave / linger / point thêm mới). Với bước hit thay thế: khác null thì chỉ hiện khi trúng bằng hiệu ứng này.</summary>
    public int? EffectIndex { get; set; }
    /// <summary>Bước hit: chỉ hiện ở đòn chính, bỏ qua các nhịp độc / đòn con sinh ra từ đòn chính.</summary>
    public bool DirectOnly { get; set; }
    /// <summary>Buff: "pet" = hình chỉ dành cho thú triệu hồi; người khác mang cùng buff (đồng minh trong hào quang) thì không vẽ gì. Trống = mọi người.</summary>
    public string Wearer { get; set; } = "";
    /// <summary>Bước thêm mới: hiện trong lúc gồng rồi tắt khi gồng xong.</summary>
    public bool DuringChannel { get; set; }
    /// <summary>Model gốc mà khoá bước chiêu đã thay (điền khi áp vào dữ liệu chiêu, không lưu).</summary>
    [JsonIgnore] public string Original { get; set; } = "";

    public int FrameCount => Frames > 0 ? Math.Min(Frames, Math.Max(1, Cols * Rows)) : Math.Max(1, Cols * Rows);

    /// <summary>Thời gian một vòng flipbook (giây).</summary>
    public double CycleSeconds => Fps > 0 ? FrameCount / Fps : 0;

    /// <summary>Khung flipbook tại thời điểm t giây: lặp thì quay vòng, không lặp thì dừng ở khung cuối.</summary>
    public int FrameAt(double t)
    {
        int n = FrameCount;
        if (Fps <= 0 || t <= 0) return 0;
        int f = (int)Math.Floor(t * Fps + 1e-9);
        return Loop ? f % n : Math.Min(f, n - 1);
    }

    /// <summary>Thời gian hiệu ứng sống khi không bị giữ: Life nếu đặt, nếu không thì một vòng flipbook (glb: do bên hiển thị quyết theo hoạt hoạ).</summary>
    public double NaturalLife(double animationSeconds = 0)
    {
        if (Life > 0) return Life;
        if (Kind == "flipbook") return CycleSeconds > 0 ? CycleSeconds : 1;
        return animationSeconds > 0 ? animationSeconds : 1;
    }

    public VfxOverrideEntry Clone() => (VfxOverrideEntry)MemberwiseClone();
}

/// <summary>
/// Bộ VFX thay thế: theo tên model gốc (mọi chiêu dùng model đó) hoặc theo bước của một chiêu ("&lt;skillId&gt;#&lt;bước&gt;", thêm ":centre" / ":end" / "channel").
/// Áp vào dữ liệu chiêu bằng cách đổi tên model của bước thành "@khoá"; thư viện VFX dịch "@khoá" về file thay thế, hoặc về model gốc khi tắt thay thế.
/// </summary>
public sealed class VfxOverrideSet
{
    public const string FileName = "overrides.json";
    public Dictionary<string, VfxOverrideEntry> Models { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, VfxOverrideEntry> Steps { get; set; } = new(StringComparer.Ordinal);
    /// <summary>Bước VFX thêm mới cho chiêu (chiêu chưa có model gốc, hoặc thêm hiệu ứng trúng địch): khoá "&lt;skillId&gt;#+&lt;tên&gt;".</summary>
    public Dictionary<string, VfxOverrideEntry> Adds { get; set; } = new(StringComparer.Ordinal);
    /// <summary>Hình riêng của một buff / debuff theo id, thay cho hình chung theo loại (chỉ dùng kind = preset).</summary>
    public Dictionary<string, VfxOverrideEntry> Buffs { get; set; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Hình cho sự kiện không phải bước của chiêu (chỉ dùng kind = preset), khoá "&lt;mã&gt;:&lt;việc&gt;":
    /// "&lt;mã đơn vị&gt;:attack" / ":expired" (thú ra đòn, thú hết giờ), "&lt;mã chiêu&gt;:created" / ":sealed" / ":fizzle" / ":blast" (gọi thú, phong ấn xác, hụt, nổ thú).
    /// </summary>
    public Dictionary<string, VfxOverrideEntry> Events { get; set; } = new(StringComparer.Ordinal);

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static VfxOverrideSet Parse(string json)
    {
        var s = JsonSerializer.Deserialize<VfxOverrideSet>(json, Json) ?? new VfxOverrideSet();
        s.Models = new Dictionary<string, VfxOverrideEntry>(s.Models ?? new(), StringComparer.OrdinalIgnoreCase);
        s.Steps = new Dictionary<string, VfxOverrideEntry>(s.Steps ?? new(), StringComparer.Ordinal);
        s.Adds = new Dictionary<string, VfxOverrideEntry>(s.Adds ?? new(), StringComparer.Ordinal);
        s.Buffs = new Dictionary<string, VfxOverrideEntry>(s.Buffs ?? new(), StringComparer.Ordinal);
        s.Events = new Dictionary<string, VfxOverrideEntry>(s.Events ?? new(), StringComparer.Ordinal);
        return s;
    }

    public string ToJson() => JsonSerializer.Serialize(new
    {
        models = Models.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase).ToDictionary(k => k.Key, k => k.Value),
        steps = Steps.OrderBy(k => k.Key, StringComparer.Ordinal).ToDictionary(k => k.Key, k => k.Value),
        adds = Adds.OrderBy(k => k.Key, StringComparer.Ordinal).ToDictionary(k => k.Key, k => k.Value),
        buffs = Buffs.OrderBy(k => k.Key, StringComparer.Ordinal).ToDictionary(k => k.Key, k => k.Value),
        events = Events.OrderBy(k => k.Key, StringComparer.Ordinal).ToDictionary(k => k.Key, k => k.Value),
    }, Json);

    /// <summary>Đọc &lt;dir&gt;/overrides.json; thiếu file thì trả bộ rỗng.</summary>
    public static VfxOverrideSet Load(string dir)
    {
        string f = Path.Combine(dir, FileName);
        return System.IO.File.Exists(f) ? Parse(System.IO.File.ReadAllText(f)) : new VfxOverrideSet();
    }

    public void Save(string dir)
    {
        Directory.CreateDirectory(dir);
        System.IO.File.WriteAllText(Path.Combine(dir, FileName), ToJson());
    }

    public static string StepKey(string skillId, int stepIndex, string field = "model") => field switch
    {
        "centre" => $"{skillId}#{stepIndex}:centre",
        "end" => $"{skillId}#{stepIndex}:end",
        _ => $"{skillId}#{stepIndex}",
    };

    public static string ChannelKey(string skillId) => $"{skillId}#channel";

    public static string AddKey(string skillId, string name) => $"{skillId}#+{name}";

    /// <summary>Tên bước thêm mới chưa dùng của chiêu (1, 2, …).</summary>
    public string NextAddKey(string skillId)
    {
        for (int i = 1; ; i++) if (!Adds.ContainsKey(AddKey(skillId, i.ToString()))) return AddKey(skillId, i.ToString());
    }

    /// <summary>
    /// Áp các bước thay thế vào dữ liệu chiêu: tên model của bước thành "@khoá", ghi model gốc vào Original.
    /// Gọi lại được nhiều lần; bước bị bỏ thay (không còn khoá) được trả về model gốc. Trả số bước đang bị thay.
    /// </summary>
    public int ApplyTo(IEnumerable<SkillDefinition> skills)
    {
        int n = 0;
        foreach (var s in skills)
        {
            for (int i = 0; i < s.Vfx.Steps.Count; i++)
            {
                var st = s.Vfx.Steps[i];
                if (st.Model.StartsWith("@" + s.Id + "#+", StringComparison.Ordinal)) continue;
                st.Model = Swap(st.Model, StepKey(s.Id, i));
                st.CentreModel = Swap(st.CentreModel, StepKey(s.Id, i, "centre"));
                st.EndModel = Swap(st.EndModel, StepKey(s.Id, i, "end"));
            }
            if (s.Vfx.Channel is { } ch) ch.Model = Swap(ch.Model, ChannelKey(s.Id));
            // Bước thêm mới: bỏ bước đã gỡ, thêm/cập nhật bước còn khoá.
            string prefix = "@" + s.Id + "#+";
            s.Vfx.Steps.RemoveAll(st => st.Model.StartsWith(prefix, StringComparison.Ordinal) && !Adds.ContainsKey(st.Model[1..]));
            foreach (var (key, e) in Adds)
            {
                if (!key.StartsWith(s.Id + "#+", StringComparison.Ordinal)) continue;
                var step = s.Vfx.Steps.FirstOrDefault(st => st.Model == "@" + key);
                if (step == null) { step = new VfxStep { Model = "@" + key }; s.Vfx.Steps.Add(step); }
                step.Kind = e.StepKind; step.Anchor = e.Anchor; step.At = e.At; step.Hold = e.Hold;
                step.Repeat = Math.Max(1, e.Repeat); step.Every = e.Every; step.Count = 1;
                step.EffectIndex = e.EffectIndex ?? 0; step.DuringChannel = e.DuringChannel;
                n++;
            }
        }
        return n;

        string Swap(string current, string key)
        {
            string original = OriginalOf(current);
            if (Steps.TryGetValue(key, out var e))
            {
                if (original == "" && e.Original == "") return current; // bước không có model: không có gì để thay
                if (e.Original == "") e.Original = original;
                n++;
                return "@" + key;
            }
            return original;
        }
    }

    /// <summary>"@khoá" → model gốc đã ghi; tên thường giữ nguyên.</summary>
    public string OriginalOf(string model)
    {
        if (string.IsNullOrEmpty(model) || model[0] != '@') return model ?? "";
        return Steps.TryGetValue(model[1..], out var e) ? e.Original : RememberedOriginals.TryGetValue(model[1..], out var o) ? o : "";
    }

    /// <summary>Model gốc của các khoá đã bị gỡ (để trả bước về đúng model sau khi bỏ thay).</summary>
    private readonly Dictionary<string, string> RememberedOriginals = new(StringComparer.Ordinal);

    public void RemoveStep(string key)
    {
        if (Steps.Remove(key, out var e) && e.Original != "") RememberedOriginals[key] = e.Original;
    }

    /// <summary>
    /// Tra model khi dựng hiệu ứng. Trả entry thay thế (khi bật thay thế) hoặc null kèm tên model gốc cần dựng.
    /// </summary>
    public VfxOverrideEntry? Resolve(string model, bool useOverrides, out string originalModel)
    {
        originalModel = OriginalOf(model);
        if (!useOverrides) return null;
        if (!string.IsNullOrEmpty(model) && model[0] == '@' && Steps.TryGetValue(model[1..], out var se)) return se;
        if (!string.IsNullOrEmpty(model) && model[0] == '@' && Adds.TryGetValue(model[1..], out var ae)) return ae;
        return !string.IsNullOrEmpty(originalModel) && Models.TryGetValue(Path.GetFileNameWithoutExtension(originalModel), out var me) ? me : null;
    }

    public static string ModelKey(string model) => Path.GetFileNameWithoutExtension(model ?? "");

    private static readonly Regex GridInName = new(@"(\d+)\s*[x×X]\s*(\d+)", RegexOptions.Compiled);

    /// <summary>
    /// Đoán lưới của atlas flipbook: file .json cùng tên (cols/columns/hframes, rows/vframes, fps/frameRate, frames/frameCount)
    /// hoặc "8x8" trong tên file (cột × hàng). Trả entry flipbook (File để trống).
    /// </summary>
    public static VfxOverrideEntry GuessFlipbook(string pngFileName, string? sidecarJson)
    {
        var e = new VfxOverrideEntry { Kind = "flipbook", Cols = 1, Rows = 1, Fps = 24 };
        var m = GridInName.Match(Path.GetFileNameWithoutExtension(pngFileName));
        if (m.Success) { e.Cols = int.Parse(m.Groups[1].Value); e.Rows = int.Parse(m.Groups[2].Value); }
        if (!string.IsNullOrWhiteSpace(sidecarJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(sidecarJson);
                var root = doc.RootElement;
                if (root.ValueKind == JsonValueKind.Object)
                {
                    if (Num(root, "cols", "columns", "hframes", "h_frames", "tilesX", "gridX") is { } c) e.Cols = (int)c;
                    if (Num(root, "rows", "vframes", "v_frames", "tilesY", "gridY") is { } r) e.Rows = (int)r;
                    if (Num(root, "fps", "frameRate", "framerate", "speed") is { } f) e.Fps = f;
                    if (Num(root, "frames", "frameCount", "totalFrames", "frame_count") is { } n) e.Frames = (int)n;
                    if (Num(root, "duration", "life", "lifetime") is { } d) e.Life = d;
                    // Bộ xuất Eteru-ThreeJS-VFX (effect.json): columns, rows, frames, duration, loop, size, pad; không có fps.
                    if (Num(root, "fps", "frameRate", "framerate", "speed") == null && e.Frames > 0 && e.Life > 0) e.Fps = e.Frames / e.Life;
                    if (Num(root, "pad", "padding", "gutter") is { } pad && Num(root, "size", "tileSize", "tile_size") is { } tile && tile > 0) e.Inset = Math.Clamp(pad / tile, 0, 0.45);
                    if (Bool(root, "loop", "looping") is { } l) e.Loop = l;
                    if (Bool(root, "additive") is { } a) e.Additive = a;
                    if (Str(root, "blend", "blending") is { } b) e.Additive = b.Contains("add", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (JsonException) { }
        }
        e.Cols = Math.Max(1, e.Cols); e.Rows = Math.Max(1, e.Rows);
        if (e.Fps <= 0) e.Fps = 24;
        return e;
    }

    private static double? Num(JsonElement o, params string[] names)
    {
        foreach (var p in o.EnumerateObject())
            if (names.Any(n => string.Equals(n, p.Name, StringComparison.OrdinalIgnoreCase)))
            {
                if (p.Value.ValueKind == JsonValueKind.Number) return p.Value.GetDouble();
                if (p.Value.ValueKind == JsonValueKind.String && double.TryParse(p.Value.GetString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v)) return v;
            }
        foreach (var p in o.EnumerateObject())
            if (p.Value.ValueKind == JsonValueKind.Object && Num(p.Value, names) is { } inner) return inner;
        return null;
    }

    private static bool? Bool(JsonElement o, params string[] names)
    {
        foreach (var p in o.EnumerateObject())
            if (names.Any(n => string.Equals(n, p.Name, StringComparison.OrdinalIgnoreCase)) && p.Value.ValueKind is JsonValueKind.True or JsonValueKind.False)
                return p.Value.GetBoolean();
        return null;
    }

    private static string? Str(JsonElement o, params string[] names)
    {
        foreach (var p in o.EnumerateObject())
            if (names.Any(n => string.Equals(n, p.Name, StringComparison.OrdinalIgnoreCase)) && p.Value.ValueKind == JsonValueKind.String)
                return p.Value.GetString();
        return null;
    }

    /// <summary>Tên uniform sampler2D trong mã shader Godot (theo thứ tự xuất hiện).</summary>
    public static List<string> SamplerUniforms(string shaderCode)
    {
        var list = new List<string>();
        foreach (Match m in Regex.Matches(shaderCode, @"uniform\s+sampler2D\s+(\w+)"))
            list.Add(m.Groups[1].Value);
        return list;
    }
}
