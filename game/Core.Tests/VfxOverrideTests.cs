using System.Collections.Generic;
using System.IO;
using System.Linq;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

/// <summary>VFX thay thế từ file ngoài (vfx-custom/overrides.json) cho phòng thử và game thật.</summary>
public class VfxOverrideTests
{
    private static SkillDefinition Skill(string id, params string[] models)
    {
        var s = new SkillDefinition { Id = id };
        foreach (var m in models) s.Vfx.Steps.Add(new VfxStep { Kind = "point", Model = m });
        return s;
    }

    [Fact]
    public void Step_override_renames_model_and_resolves_back_to_original_when_disabled()
    {
        var a = Skill("A", "Fire.mdl", "Smoke.mdl");
        a.Vfx.Steps[0].CentreModel = "Core.mdl";
        a.Vfx.Channel = new VfxChannel { Model = "Charge.mdl" };
        var set = new VfxOverrideSet();
        set.Steps["A#0"] = new VfxOverrideEntry { Kind = "flipbook", File = "A/fire_8x8.png" };
        set.Steps["A#0:centre"] = new VfxOverrideEntry { File = "A/core.glb" };
        set.Steps["A#channel"] = new VfxOverrideEntry { File = "A/charge.glb" };
        set.Steps["A#5"] = new VfxOverrideEntry { File = "A/none.glb" }; // bước không tồn tại: bỏ qua

        Assert.Equal(3, set.ApplyTo(new[] { a }));
        Assert.Equal("@A#0", a.Vfx.Steps[0].Model);
        Assert.Equal("@A#0:centre", a.Vfx.Steps[0].CentreModel);
        Assert.Equal("Smoke.mdl", a.Vfx.Steps[1].Model);
        Assert.Equal("@A#channel", a.Vfx.Channel.Model);

        var on = set.Resolve("@A#0", true, out var orig);
        Assert.Equal("A/fire_8x8.png", on!.File);
        Assert.Equal("Fire.mdl", orig);
        Assert.Null(set.Resolve("@A#0", false, out orig));
        Assert.Equal("Fire.mdl", orig);
        Assert.Null(set.Resolve("Smoke.mdl", true, out orig));
        Assert.Equal("Smoke.mdl", orig);

        // Áp lại không đổi gì (khi phòng thử thêm/bớt mục).
        Assert.Equal(3, set.ApplyTo(new[] { a }));
        Assert.Equal("@A#0", a.Vfx.Steps[0].Model);
        Assert.Equal("Fire.mdl", set.Steps["A#0"].Original);

        // Bỏ thay: bước trở về model gốc.
        set.RemoveStep("A#0");
        Assert.Equal(2, set.ApplyTo(new[] { a }));
        Assert.Equal("Fire.mdl", a.Vfx.Steps[0].Model);
    }

    [Fact]
    public void Model_override_applies_to_every_skill_using_that_model_by_file_name()
    {
        var set = new VfxOverrideSet();
        set.Models["CLTS_vanloi"] = new VfxOverrideEntry { File = "models/vanloi.glb" };
        Assert.Equal("models/vanloi.glb", set.Resolve("CLTS_vanloi.mdl", true, out _)!.File);
        Assert.Equal("models/vanloi.glb", set.Resolve("clts_VANLOI", true, out _)!.File);
        Assert.Null(set.Resolve("CLTS_vanloi.mdl", false, out var orig));
        Assert.Equal("CLTS_vanloi.mdl", orig);

        // Bước của chiêu thắng thay theo model; bước đã thay theo bước vẫn tra về model gốc khi tắt.
        var a = Skill("B", "CLTS_vanloi.mdl");
        set.Steps["B#0"] = new VfxOverrideEntry { File = "B/x.glb" };
        set.ApplyTo(new[] { a });
        Assert.Equal("B/x.glb", set.Resolve(a.Vfx.Steps[0].Model, true, out _)!.File);
    }

    [Fact]
    public void Json_round_trip_keeps_entries_and_skips_runtime_original()
    {
        var set = new VfxOverrideSet();
        set.Steps["TLVT3#2"] = new VfxOverrideEntry { Kind = "flipbook", File = "TLVT3/boom.png", Cols = 8, Rows = 4, Frames = 30, Fps = 30, Billboard = "ground", Additive = false, Scale = 1.5, OffsetY = 0.2, Tint = "#ffcc88", Original = "X.mdl" };
        set.Models["Abc"] = new VfxOverrideEntry { File = "models/abc.glb", Life = 2 };
        string json = set.ToJson();
        Assert.DoesNotContain("original", json);
        var back = VfxOverrideSet.Parse(json);
        var e = back.Steps["TLVT3#2"];
        Assert.Equal(("flipbook", "TLVT3/boom.png", 8, 4, 30, 30.0, "ground", false, 1.5, 0.2, "#ffcc88"),
            (e.Kind, e.File, e.Cols, e.Rows, e.Frames, e.Fps, e.Billboard, e.Additive, e.Scale, e.OffsetY, e.Tint));
        Assert.Equal(2, back.Models["abc"].Life);

        string dir = Path.Combine(Path.GetTempPath(), "vfxovr-" + System.Guid.NewGuid().ToString("N"));
        set.Save(dir);
        Assert.Equal("models/abc.glb", VfxOverrideSet.Load(dir).Models["Abc"].File);
        Assert.Empty(VfxOverrideSet.Load(Path.Combine(dir, "missing")).Steps);
        Directory.Delete(dir, true);
    }

    [Fact]
    public void Flipbook_frame_timing()
    {
        var e = new VfxOverrideEntry { Kind = "flipbook", Cols = 4, Rows = 4, Frames = 14, Fps = 20 };
        Assert.Equal(14, e.FrameCount);
        Assert.Equal(0.7, e.CycleSeconds, 6);
        Assert.Equal(0, e.FrameAt(0));
        Assert.Equal(1, e.FrameAt(0.05));
        Assert.Equal(13, e.FrameAt(0.69));
        Assert.Equal(13, e.FrameAt(5));      // không lặp: dừng ở khung cuối
        e.Loop = true;
        Assert.Equal(0, e.FrameAt(0.7));
        Assert.Equal(6, e.FrameAt(1.0));     // 20 % 14
        Assert.Equal(0.7, e.NaturalLife(), 6);
        e.Life = 2.5;
        Assert.Equal(2.5, e.NaturalLife());
        Assert.Equal(16, new VfxOverrideEntry { Cols = 4, Rows = 4, Frames = 99 }.FrameCount);
        Assert.Equal(1.8, new VfxOverrideEntry { Kind = "glb" }.NaturalLife(1.8));
        Assert.Equal(1, new VfxOverrideEntry { Kind = "glb" }.NaturalLife());
    }

    [Fact]
    public void Guess_flipbook_grid_from_name_and_sidecar()
    {
        var a = VfxOverrideSet.GuessFlipbook("explosion_8x6.png", null);
        Assert.Equal((8, 6, 48, 24.0), (a.Cols, a.Rows, a.FrameCount, a.Fps));

        var b = VfxOverrideSet.GuessFlipbook("fire.png", """{ "flipbook": { "columns": 5, "rows": "3", "frameCount": 13, "fps": 30 }, "loop": true, "blending": "normal" }""");
        Assert.Equal((5, 3, 13, 30.0, true, false), (b.Cols, b.Rows, b.FrameCount, b.Fps, b.Loop, b.Additive));

        // Gói "Engine shaders" của Eteru-ThreeJS-VFX: effect.json không có fps, có duration/size/pad.
        var eteru = VfxOverrideSet.GuessFlipbook("atlas.png", """{ "id": 726, "columns": 6, "rows": 6, "size": 256, "pad": 4, "frames": 36, "loop": false, "duration": 1.5, "name": "Sacred Bell", "phases": [] }""");
        Assert.Equal((6, 6, 36, 24.0, 1.5, false), (eteru.Cols, eteru.Rows, eteru.FrameCount, eteru.Fps, eteru.Life, eteru.Loop));
        Assert.Equal(4.0 / 256, eteru.Inset, 9);

        var c = VfxOverrideSet.GuessFlipbook("x.png", "not json");
        Assert.Equal((1, 1, 24.0), (c.Cols, c.Rows, c.Fps));
    }

    [Fact]
    public void Finds_sampler_uniforms_in_godot_shader()
    {
        const string code = "shader_type spatial;\nuniform sampler2D flipbook_tex : source_color;\nuniform int h_frames = 8;\nuniform sampler2D noise;\n";
        Assert.Equal(new[] { "flipbook_tex", "noise" }, VfxOverrideSet.SamplerUniforms(code));
    }

    [Fact]
    public void Real_skill_data_applies_and_restores()
    {
        var db = ContentDatabase.LoadFromDirectory(TestPaths.ContentDir);
        var s = db.Skills.Values.First(x => x.Vfx.Steps.Count > 1 && x.Vfx.Steps[1].Model != "");
        string before = s.Vfx.Steps[1].Model;
        var set = new VfxOverrideSet();
        set.Steps[VfxOverrideSet.StepKey(s.Id, 1)] = new VfxOverrideEntry { File = "x.glb" };
        Assert.Equal(1, set.ApplyTo(db.Skills.Values));
        Assert.Equal("@" + s.Id + "#1", s.Vfx.Steps[1].Model);
        set.RemoveStep(VfxOverrideSet.StepKey(s.Id, 1));
        Assert.Equal(0, set.ApplyTo(db.Skills.Values));
        Assert.Equal(before, s.Vfx.Steps[1].Model);
    }

    [Fact]
    public void Added_step_appears_on_skill_without_original_vfx_and_goes_away_when_removed()
    {
        var a = Skill("C");                       // chiêu kiểu buff, chưa có bước nào
        var set = new VfxOverrideSet();
        string key = set.NextAddKey("C");
        Assert.Equal("C#+1", key);
        set.Adds[key] = new VfxOverrideEntry { Kind = "flipbook", File = "C/aura.png", StepKind = "attach", Anchor = "origin", At = 0.2, Hold = 3 };
        Assert.Equal("C#+2", set.NextAddKey("C"));

        Assert.Equal(1, set.ApplyTo(new[] { a }));
        var st = Assert.Single(a.Vfx.Steps);
        Assert.Equal(("attach", "@C#+1", "origin", 0.2, 3.0), (st.Kind, st.Model, st.Anchor, st.At, st.Hold));
        Assert.Equal("C/aura.png", set.Resolve(st.Model, true, out var orig)!.File);
        Assert.Equal("", orig);                   // tắt thay thế: bản gốc không có gì
        Assert.Null(set.Resolve(st.Model, false, out _));

        set.Adds[key].At = 0.5;                   // sửa thông số rồi áp lại: cập nhật, không nhân đôi
        set.ApplyTo(new[] { a });
        Assert.Equal(0.5, Assert.Single(a.Vfx.Steps).At);

        set.Adds.Remove(key);
        Assert.Equal(0, set.ApplyTo(new[] { a }));
        Assert.Empty(a.Vfx.Steps);
        Assert.Contains("\"adds\"", set.ToJson());
    }

    [Fact]
    public void Buff_section_and_new_step_fields_survive_a_save_and_reach_the_added_step()
    {
        var set = new VfxOverrideSet();
        set.Buffs["poison"] = new VfxOverrideEntry { Kind = "preset", Preset = "gu_crawl" };
        set.Adds["A#+boom"] = new VfxOverrideEntry { Kind = "preset", Preset = "silk_burst", StepKind = "wave", EffectIndex = 2 };
        set.Steps["A#0"] = new VfxOverrideEntry { Kind = "preset", Preset = "silk_thread", EffectIndex = 0, DirectOnly = true };
        var back = VfxOverrideSet.Parse(set.ToJson());
        Assert.Equal("gu_crawl", back.Buffs["poison"].Preset);
        Assert.True(back.Steps["A#0"].DirectOnly);
        var a = Skill("A", "Hit.mdl");
        back.ApplyTo(new[] { a });
        Assert.True(a.Vfx.Steps[1].MatchesWave(2, 0));
        Assert.False(a.Vfx.Steps[1].MatchesWave(0, 0));
        Assert.Empty(VfxOverrideSet.Parse("{}").Buffs);
        set.Events["n00C:attack"] = new VfxOverrideEntry { Kind = "preset", Preset = "pet_quake" };
        Assert.Equal("pet_quake", VfxOverrideSet.Parse(set.ToJson()).Events["n00C:attack"].Preset);
        Assert.Empty(VfxOverrideSet.Parse("{}").Events);
    }
}
