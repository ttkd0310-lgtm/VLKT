using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class PlaytestRecorderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "vlkt-playtest-" + Guid.NewGuid().ToString("N"));
    private double _clock;

    private PlaytestRecorder NewRecorder() =>
        new(_dir, "20261222-101500", new Dictionary<string, object?> { ["protocol"] = 9 }, () => _clock);

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private List<JsonElement> ReadEvents(PlaytestRecorder rec) =>
        File.ReadAllLines(rec.EventsPath).Select(l => JsonDocument.Parse(l).RootElement).ToList();

    [Fact]
    public void SessionName_UsesSortableLocalTime()
    {
        Assert.Equal("20261222-090503", PlaytestRecorder.SessionName(new DateTime(2026, 12, 22, 9, 5, 3)));
    }

    [Fact]
    public void Events_AreAppendedWithTimeAndTypeAndReadableVietnamese()
    {
        var rec = NewRecorder();
        _clock = 12.5;
        rec.Event("msg", ("text", "Nhận nhiệm vụ Dã Tẩu"));
        rec.Flush();
        rec.Event("death", ("player", "Diệp Kiếm Thu"), ("level", 42));
        rec.Flush();

        var events = ReadEvents(rec);
        Assert.Equal(new[] { "session_start", "msg", "death" }, events.Select(e => e.GetProperty("type").GetString()));
        Assert.Equal(9, events[0].GetProperty("protocol").GetInt32());
        Assert.Equal(12.5, events[1].GetProperty("t").GetDouble(), 2);
        Assert.Equal(42, events[2].GetProperty("level").GetInt32());
        Assert.Contains("Nhận nhiệm vụ Dã Tẩu", File.ReadAllText(rec.EventsPath));
    }

    [Fact]
    public void SkillStats_CountCastsStrikesAndCastsThatNeverStruck()
    {
        var rec = NewRecorder();
        rec.Cast(1, "ngu_doc/co_su", "NDCS3");
        rec.Cast(2, "ngu_doc/co_su", "NDCS3");
        rec.Cast(3, "ngu_doc/co_su", "NDCS3");
        rec.Strike(1, "ngu_doc/co_su", "NDCS3", hits: 2, dodged: 1, crits: 1, kills: 1, damage: 300, maxHit: 200);
        rec.Strike(1, "ngu_doc/co_su", "NDCS3", hits: 1, dodged: 0, crits: 0, kills: 0, damage: 50, maxHit: 50);
        rec.Strike(2, "ngu_doc/co_su", "NDCS3", hits: 0, dodged: 0, crits: 0, kills: 0, damage: 0, maxHit: 0);

        var s = rec.SkillStats["ngu_doc/co_su|NDCS3"];
        Assert.Equal(3, s.Casts);
        Assert.Equal(2, s.CastsWithStrike);
        Assert.Equal(3, s.Strikes);
        Assert.Equal(1, s.EmptyStrikes);
        Assert.Equal(3, s.Hits);
        Assert.Equal(1, s.Dodged);
        Assert.Equal(1, s.Crits);
        Assert.Equal(1, s.Kills);
        Assert.Equal(350, s.Damage);
        Assert.Equal(200, s.MaxHit);
    }

    [Fact]
    public void SkillStats_AreSeparatePerCasterKind()
    {
        var rec = NewRecorder();
        rec.Cast(1, "mob:n00R", "boss_fan");
        rec.Cast(2, "vo_dang/dao_gia", "boss_fan");
        Assert.Equal(1, rec.SkillStats["mob:n00R|boss_fan"].Casts);
        Assert.Equal(1, rec.SkillStats["vo_dang/dao_gia|boss_fan"].Casts);
    }

    [Fact]
    public void RepeatedError_IsCountedButLoggedOnce()
    {
        var rec = NewRecorder();
        _clock = 1;
        rec.Error("error", "Thiếu model", "Vfx.cs:10 Load");
        _clock = 5;
        rec.Error("error", "Thiếu model", "Vfx.cs:10 Load");
        rec.Error("warning", "Thiếu model", "Vfx.cs:10 Load");
        rec.Flush();

        var stat = rec.ErrorStats["error: Thiếu model @ Vfx.cs:10 Load"];
        Assert.Equal(2, stat.Count);
        Assert.Equal(1, stat.FirstAt);
        Assert.Equal(5, stat.LastAt);
        Assert.Equal(2, ReadEvents(rec).Count(e => e.GetProperty("type").GetString() == "error"));
    }

    [Fact]
    public void DistinctErrors_AreCapped()
    {
        var rec = NewRecorder();
        for (int i = 0; i < PlaytestRecorder.MaxDistinctErrors + 25; i++) rec.Error("error", "lỗi " + i);
        Assert.Equal(PlaytestRecorder.MaxDistinctErrors, rec.ErrorStats.Count);
    }

    [Fact]
    public void LongText_IsClipped()
    {
        var rec = NewRecorder();
        rec.Event("msg", ("text", new string('a', PlaytestRecorder.MaxTextLength + 100)));
        rec.Flush();
        string text = ReadEvents(rec).Last().GetProperty("text").GetString()!;
        Assert.Equal(PlaytestRecorder.MaxTextLength + 1, text.Length);
    }

    [Fact]
    public void PerfSample_ReportsWindowThenResets()
    {
        var rec = NewRecorder();
        rec.Frame(0.010);
        rec.Frame(0.010);
        rec.Frame(0.100);
        rec.HostTick(2);
        rec.HostTick(6);
        rec.SnapshotSent(1000);
        rec.SnapshotSent(3000);
        rec.SnapshotReceived(10);
        rec.SnapshotReceived(11);
        rec.SnapshotReceived(15);
        rec.PerfSample(("pingMs", 35.0));
        rec.PerfSample();
        rec.Flush();

        var perf = ReadEvents(rec).Where(e => e.GetProperty("type").GetString() == "perf").ToList();
        Assert.Equal(25.0, perf[0].GetProperty("fps").GetDouble(), 1);
        Assert.Equal(100.0, perf[0].GetProperty("frameMaxMs").GetDouble(), 1);
        Assert.Equal(1, perf[0].GetProperty("slowFrames").GetInt32());
        Assert.Equal(4.0, perf[0].GetProperty("hostTickAvgMs").GetDouble(), 2);
        Assert.Equal(6.0, perf[0].GetProperty("hostTickMaxMs").GetDouble(), 2);
        Assert.Equal(2000, perf[0].GetProperty("snapAvgBytes").GetDouble());
        Assert.Equal(3, perf[0].GetProperty("snapReceived").GetInt32());
        Assert.Equal(3, perf[0].GetProperty("snapLost").GetInt32());
        Assert.Equal(35.0, perf[0].GetProperty("pingMs").GetDouble());
        Assert.False(perf[1].TryGetProperty("fps", out _));
        Assert.False(perf[1].TryGetProperty("snapReceived", out _));
    }

    [Fact]
    public void Summary_HoldsHeaderSkillsErrorsAndWorstFrame()
    {
        var rec = NewRecorder();
        rec.SetHeader("role", "host");
        rec.Cast(1, "cai_bang/o_y", "CBB4");
        rec.Error("warning", "chậm");
        rec.Frame(0.2);
        rec.HostTick(7.5);
        _clock = 90;
        rec.Flush();

        var root = JsonDocument.Parse(File.ReadAllText(rec.SummaryPath)).RootElement;
        Assert.Equal("host", root.GetProperty("header").GetProperty("role").GetString());
        Assert.Equal(90, root.GetProperty("seconds").GetDouble());
        Assert.Equal(1, root.GetProperty("skills").GetProperty("cai_bang/o_y|CBB4").GetProperty("Casts").GetInt32());
        Assert.Equal(1, root.GetProperty("errors").GetProperty("warning: chậm").GetProperty("Count").GetInt32());
        Assert.Equal(200, root.GetProperty("worstFrameMs").GetDouble(), 1);
        Assert.Equal(7.5, root.GetProperty("worstHostTickMs").GetDouble(), 2);
        Assert.Equal(1, root.GetProperty("slowFrames").GetInt32());
    }
}
