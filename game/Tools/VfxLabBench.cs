using System;
using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.UI;

namespace VLKT.Tools;

/// <summary>
/// Đo tốc độ khung của hiệu ứng đặt trên đất: tham số bench=Q,W,E,R,T dựng cùng lúc mọi bước "point" có giữ của các chiêu đó
/// quanh gốc toạ độ, bỏ 2 giây đầu rồi đo 5 giây, in kết quả và thoát. bench=none đo nền trống; quality=Low|Medium|High chọn mức đồ hoạ
/// (chỉ trong lần chạy này, không lưu cài đặt). bench-mobs=10 debuffs=id,id thêm chừng đó cọc gỗ, mỗi cọc mang đủ các debuff liệt kê.
/// </summary>
public partial class VfxLab
{
    private const double BenchWarmup = 2, BenchSeconds = 5;

    /// <summary>Hình giữ suốt khúc đàn, mỗi nhịp trúng 15 nạn nhân (số người tối đa mỗi nhịp) theo đúng nhịp của chiêu.</summary>
    private void BenchSong(SkillDefinition song)
    {
        if (song.Vfx.Steps.FirstOrDefault(s => s.Kind is "channelPoint" or "attach") is not { } step || Spawn(step.Model, Vector3.Zero, -1f) is not { } fx) return;
        float reach = (float)Math.Max(3, song.Effects[song.Cast!.PulseEffectIndex].Radius);
        var victims = Enumerable.Range(0, 15).Select(i => new Vector3(Mathf.Cos(i * 2.4f), 0, Mathf.Sin(i * 2.4f)) * reach * Mathf.Sqrt((i + 0.5f) / 15)).ToList();
        var beat = new Timer { WaitTime = song.Effects[song.Cast.PulseEffectIndex].WaveInterval, Autostart = true };
        beat.Timeout += () => { fx.Preset?.Beat(); fx.Strike(victims); };
        AddChild(beat);
    }

    private async void RunBench(string keys, string quality)
    {
        try
        {
            UiSettings.VSync = false; UiSettings.MaxFps = 0;
            UiSettings.Quality = Enum.TryParse<GraphicsQuality>(quality, true, out var q) ? q : GraphicsQuality.High;
            UiSettings.Apply(GetWindow());
            bool full = UiSettings.Quality != GraphicsQuality.Low;
            GetViewport().Msaa3D = full ? Viewport.Msaa.Msaa2X : Viewport.Msaa.Disabled;
            foreach (var sun in GetChildren().OfType<DirectionalLight3D>()) sun.ShadowEnabled = full;
            var skills = keys.Split(',').Select(k => _sectSkills.FirstOrDefault(s => s.Hotkey == k)).OfType<SkillDefinition>().ToList();
            var live = new System.Collections.Generic.List<VLKT.Presentation.Vfx.Mdx.MdxEffect>();
            for (int i = 0; i < skills.Count; i++)
                foreach (var st in skills[i].Vfx.Steps.Where(s => s.Kind == "point" && s.Hold > 0))
                {
                    // Các trận chồng mép nhau như khi đặt quanh một nhóm quái.
                    float a = i * Mathf.Tau / skills.Count, r = skills.Count > 1 ? 4f : 0f;
                    if (Spawn(st.Model, new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r), (float)st.Hold) is { } fx) { fx.Scale = Vector3.One * (float)st.Scale; live.Add(fx); }
                }
            foreach (var song in skills.Where(s => s.Cast is { HoldFromPulses: true, PulseEffectIndex: >= 0 })) BenchSong(song);
            int mobs = (int)Number("bench-mobs", 0);
            for (int i = 0; i < mobs; i++)
            {
                float a = i * Mathf.Tau / mobs, r = i % 2 == 0 ? 2.5f : 4.5f;
                WearBuffs(Arg("debuffs"), MakePost(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r)), _caster);
            }
            await ToSignal(GetTree().CreateTimer(BenchWarmup), SceneTreeTimer.SignalName.Timeout);
            // Mỗi giây một đợt trúng như trong trận thật, để đo cả đòn vào từng nạn nhân.
            var beat = new Timer { WaitTime = 1, Autostart = true };
            beat.Timeout += () => live.Where(IsInstanceValid).ToList().ForEach(fx => fx.Strike(ZoneVictims));
            AddChild(beat);
            int frames = 0; double worst = 0;
            ulong start = Time.GetTicksUsec(), last = start;
            while (last - start < BenchSeconds * 1e6)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ulong now = Time.GetTicksUsec();
                worst = Math.Max(worst, (now - last) / 1000.0);
                last = now; frames++;
            }
            double ms = (last - start) / 1000.0 / frames;
            GD.Print($"[BENCH] {keys} {UiSettings.AppliedQuality} {GetViewport().GetVisibleRect().Size} fps={1000 / ms:0} ms={ms:0.00} worst={worst:0.0} process={Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000:0.00}ms draws={Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)}");
        }
        catch (Exception e) { GD.PushError($"[BENCH] {e}"); }
        GetTree().Quit();
    }
}