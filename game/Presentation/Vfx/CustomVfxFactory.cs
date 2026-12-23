using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using VLKT.Core;
using VLKT.Presentation.Vfx.Mdx;

namespace VLKT.Presentation.Vfx;

/// <summary>
/// Dựng VFX thay thế từ file ngoài: model glb (chạy hoạt hoạ đầu tiên) hoặc flipbook PNG trên một quad
/// (shader flipbook có sẵn, hoặc shader .gdshader đi kèm bộ xuất như Eteru-ThreeJS-VFX).
/// </summary>
public static class CustomVfxFactory
{
    private static readonly Dictionary<string, Texture2D> Textures = new();
    private static readonly Dictionary<string, Shader> Shaders = new();

    /// <summary>Xoá bộ nhớ đệm texture/shader (khi file trên đĩa vừa bị thay trong phòng thử).</summary>
    public static void ClearCache() { Textures.Clear(); Shaders.Clear(); }

    public static MdxEffect? Create(VfxOverrideEntry e, string dir, float holdSeconds)
    {
        // Preset dựng thẳng bằng shader/lưới trong Godot: không có file.
        if (e.Kind == "preset") return Native.NativeVfxPresets.Effect(e, holdSeconds);
        string file = Path.Combine(dir, e.File);
        if (!File.Exists(file)) { GD.PushWarning($"[VFX] thiếu file thay thế {file}"); return null; }
        if (OS.GetEnvironment("VLKT_FXDEBUG") != "") GD.Print($"[VFX] thay thế {e.Kind} {file} hold={holdSeconds}");
        var root = new Node3D { Name = Path.GetFileNameWithoutExtension(file) };
        var inner = new Node3D { Scale = Vector3.One * (float)Math.Max(0.01, e.Scale), Position = new Vector3(0, (float)e.OffsetY, 0) };
        root.AddChild(inner);
        return e.Kind == "flipbook" ? Flipbook(e, dir, file, root, inner, holdSeconds) : Glb(e, file, root, inner, holdSeconds);
    }

    private static MdxEffect? Glb(VfxOverrideEntry e, string file, Node3D root, Node3D inner, float hold)
    {
        var doc = new GltfDocument(); var st = new GltfState();
        if (doc.AppendFromFile(file, st) != Error.Ok || doc.GenerateScene(st) is not Node3D scene) { root.Free(); return null; }
        inner.AddChild(scene);
        var ap = ActorAnimator.FindAnimationPlayer(scene);
        float animLen = 0;
        if (ap != null && ap.GetAnimationList().Length > 0)
        {
            string clip = ap.GetAnimationList()[0];
            var anim = ap.GetAnimation(clip);
            anim.LoopMode = e.Loop || hold < 0 ? Animation.LoopModeEnum.Linear : Animation.LoopModeEnum.None;
            animLen = (float)anim.Length;
            ap.Play(clip);
        }
        return MdxEffect.Custom(root, hold, (float)e.NaturalLife(animLen), null);
    }

    private static MdxEffect? Flipbook(VfxOverrideEntry e, string dir, string file, Node3D root, Node3D inner, float hold)
    {
        var tex = LoadTexture(file);
        if (tex == null) { root.Free(); return null; }
        float size = (float)Math.Max(0.05, e.Size);
        // Giữ tỉ lệ khung theo ô atlas.
        float aspect = tex.GetHeight() > 0 ? (tex.GetWidth() / (float)e.Cols) / (tex.GetHeight() / (float)e.Rows) : 1f;
        var quadSize = aspect >= 1 ? new Vector2(size, size / aspect) : new Vector2(size * aspect, size);
        Mesh mesh = e.Billboard == "ground" ? new PlaneMesh { Size = quadSize } : new QuadMesh { Size = quadSize };
        ShaderMaterial mat;
        bool custom = e.Shader != "" && File.Exists(Path.Combine(dir, e.Shader));
        if (custom) mat = CustomShaderMaterial(Path.Combine(dir, e.Shader), tex, e);
        else
        {
            mat = new ShaderMaterial { Shader = DefaultShader(e.Additive) };
            mat.SetShaderParameter("atlas", tex);
            mat.SetShaderParameter("cols", e.Cols);
            mat.SetShaderParameter("rows", e.Rows);
            mat.SetShaderParameter("billboard", e.Billboard switch { "camera" => 1, "y" => 2, _ => 0 });
            mat.SetShaderParameter("tint", ParseTint(e.Tint));
            mat.SetShaderParameter("inset", (float)e.Inset);
        }
        var mi = new MeshInstance3D { Mesh = mesh, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        if (e.Billboard == "ground") mi.Position = new Vector3(0, 0.03f, 0);
        inner.AddChild(mi);
        var frameParams = custom ? FindParams(mat, "frame", "current_frame", "frame_index") : new List<string> { "frame" };
        // Shader của Eteru tự chạy theo uniform age_seconds (không dùng TIME): đẩy thời gian hiệu ứng vào mỗi khung.
        var ageParams = custom ? FindParams(mat, "age_seconds", "age", "elapsed", "time_seconds") : new List<string>();
        // Shader ngoài thường vẽ lên mặt phẳng cố định: tự xoay quad về camera theo kiểu billboard đã chọn.
        bool faceCamera = custom && e.Billboard is "camera" or "y";
        int last = -1;
        void Tick(float t)
        {
            foreach (var p in ageParams) mat.SetShaderParameter(VLKT.Presentation.Interned.Name(p), t);
            if (faceCamera && mi.IsInsideTree() && mi.GetViewport().GetCamera3D() is { } cam)
            {
                var to = cam.GlobalPosition - mi.GlobalPosition;
                if (e.Billboard == "y") to.Y = 0;
                if (to.LengthSquared() > 1e-6f)
                {
                    var z = to.Normalized();
                    var up = Mathf.Abs(z.Dot(Vector3.Up)) > 0.99f ? Vector3.Forward : Vector3.Up;
                    var x = up.Cross(z).Normalized();
                    var sc = mi.GlobalBasis.Scale;
                    mi.GlobalBasis = new Basis(x * sc.X, z.Cross(x) * sc.Y, z * sc.Z);
                }
            }
            int f = e.FrameAt(t);
            if (f == last) return;
            last = f;
            foreach (var p in frameParams) mat.SetShaderParameter(VLKT.Presentation.Interned.Name(p), f);
        }
        Tick(0);
        return MdxEffect.Custom(root, hold, (float)e.NaturalLife(), Tick);
    }

    private static Texture2D? LoadTexture(string file)
    {
        long stamp = File.GetLastWriteTimeUtc(file).Ticks;
        string key = file + "|" + stamp;
        if (Textures.TryGetValue(key, out var t) && GodotObject.IsInstanceValid(t)) return t;
        var img = Image.LoadFromFile(file);
        if (img == null || img.IsEmpty()) return null;
        t = ImageTexture.CreateFromImage(img);
        Textures[key] = t;
        return t;
    }

    private static ShaderMaterial CustomShaderMaterial(string shaderFile, Texture2D tex, VfxOverrideEntry e)
    {
        string key = shaderFile + "|" + File.GetLastWriteTimeUtc(shaderFile).Ticks;
        if (!Shaders.TryGetValue(key, out var sh)) Shaders[key] = sh = new Shader { Code = File.ReadAllText(shaderFile) };
        var mat = new ShaderMaterial { Shader = sh };
        var samplers = VfxOverrideSet.SamplerUniforms(sh.Code);
        if (samplers.Count > 0) mat.SetShaderParameter(samplers[0], tex);
        foreach (var p in FindParams(mat, "cols", "columns", "h_frames", "hframes", "frames_x", "grid_x", "tiles_x")) mat.SetShaderParameter(p, e.Cols);
        foreach (var p in FindParams(mat, "rows", "v_frames", "vframes", "frames_y", "grid_y", "tiles_y")) mat.SetShaderParameter(p, e.Rows);
        foreach (var p in FindParams(mat, "fps", "frame_rate", "framerate", "speed")) mat.SetShaderParameter(p, e.Fps);
        foreach (var p in FindParams(mat, "frame_count", "frames", "total_frames")) mat.SetShaderParameter(p, e.FrameCount);
        return mat;
    }

    /// <summary>Tên uniform có trong shader (so không phân biệt hoa thường).</summary>
    private static List<string> FindParams(ShaderMaterial mat, params string[] names)
    {
        var found = new List<string>();
        foreach (var d in mat.Shader.GetShaderUniformList())
        {
            string n = d.AsGodotDictionary()["name"].AsString();
            foreach (var want in names)
                if (string.Equals(n, want, StringComparison.OrdinalIgnoreCase)) { found.Add(n); break; }
        }
        return found;
    }

    private static Color ParseTint(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return Colors.White;
        return Color.HtmlIsValid(s) ? Color.FromHtml(s) : Colors.White;
    }

    private static Shader DefaultShader(bool additive)
    {
        string key = additive ? "@add" : "@mix";
        if (Shaders.TryGetValue(key, out var sh)) return sh;
        sh = new Shader
        {
            Code = $$"""
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, {{(additive ? "blend_add" : "blend_mix")}};
uniform sampler2D atlas : source_color, filter_linear, repeat_disable;
uniform int cols = 1;
uniform int rows = 1;
uniform int frame = 0;
uniform int billboard = 1;
uniform vec4 tint : source_color = vec4(1.0);
uniform float inset = 0.0;

void vertex() {
    if (billboard == 1) {
        MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
    } else if (billboard == 2) {
        MODELVIEW_MATRIX = VIEW_MATRIX * mat4(vec4(normalize(cross(vec3(0.0, 1.0, 0.0), INV_VIEW_MATRIX[2].xyz)), 0.0),
            vec4(0.0, 1.0, 0.0, 0.0), vec4(normalize(cross(INV_VIEW_MATRIX[0].xyz, vec3(0.0, 1.0, 0.0))), 0.0), MODEL_MATRIX[3]);
    }
    if (billboard != 0) {
        MODELVIEW_MATRIX = MODELVIEW_MATRIX * mat4(vec4(length(MODEL_MATRIX[0].xyz), 0.0, 0.0, 0.0),
            vec4(0.0, length(MODEL_MATRIX[1].xyz), 0.0, 0.0), vec4(0.0, 0.0, length(MODEL_MATRIX[2].xyz), 0.0), vec4(0.0, 0.0, 0.0, 1.0));
        MODELVIEW_NORMAL_MATRIX = mat3(MODELVIEW_MATRIX);
    }
}

void fragment() {
    int c = max(cols, 1);
    int r = max(rows, 1);
    vec2 cell = vec2(1.0 / float(c), 1.0 / float(r));
    vec2 local = vec2(inset) + clamp(UV, vec2(0.001), vec2(0.999)) * (1.0 - 2.0 * inset);
    vec2 uv = (vec2(float(frame % c), float(frame / c)) + local) * cell;
    vec4 col = texture(atlas, uv) * tint;
    ALBEDO = col.rgb;
    ALPHA = col.a;
}
"""
        };
        Shaders[key] = sh;
        return sh;
    }
}
