using Xunit;
namespace VLKT.Core.Tests;

public class SnapshotInterpolationTests
{
    [Fact]
    public void TimelineInterpolatesBetweenSamples()
    {
        var tl = new PositionTimeline();
        tl.Add(1.00, 0, 0);
        tl.Add(1.05, 1, 2);
        Assert.True(tl.TrySample(1.025, out double x, out double z));
        Assert.Equal(0.5, x, 6);
        Assert.Equal(1.0, z, 6);
    }

    [Fact]
    public void TimelineHoldsFirstSampleBeforeItsTime()
    {
        var tl = new PositionTimeline();
        tl.Add(2.0, 3, 4);
        tl.Add(2.05, 5, 4);
        tl.TrySample(1.9, out double x, out double z);
        Assert.Equal((3.0, 4.0), (x, z));
    }

    [Fact]
    public void TimelineBridgesALostSnapshot()
    {
        // Mất khung 1.05: vẫn trượt đều từ 1.00 tới 1.10 thay vì đứng rồi nhảy.
        var tl = new PositionTimeline();
        tl.Add(1.00, 0, 0);
        tl.Add(1.10, 2, 0);
        tl.TrySample(1.05, out double x, out _);
        Assert.Equal(1.0, x, 6);
    }

    [Fact]
    public void TimelineExtrapolatesAtMostTheCapThenStops()
    {
        var tl = new PositionTimeline();
        tl.Add(1.00, 0, 0);
        tl.Add(1.05, 0.5, 0); // 10 m/s
        tl.TrySample(1.10, out double x1, out _);
        Assert.Equal(1.0, x1, 6);
        tl.TrySample(1.50, out double x2, out _);
        Assert.Equal(0.5 + 10 * PositionTimeline.MaxExtrapolateSeconds, x2, 6);
    }

    [Fact]
    public void TimelineSnapsAcrossTeleports()
    {
        var tl = new PositionTimeline();
        tl.Add(1.00, 0, 0);
        tl.Add(1.05, 50, 0);
        tl.TrySample(1.04, out double before, out _);
        Assert.Equal(0.0, before);
        tl.TrySample(1.20, out double after, out _);
        Assert.Equal(50.0, after);
    }

    [Fact]
    public void TimelineIgnoresOutOfOrderSamplesAndCapsSize()
    {
        var tl = new PositionTimeline();
        tl.Add(1.0, 0, 0);
        tl.Add(0.9, 9, 9);
        Assert.Equal(1, tl.Count);
        for (int i = 1; i <= 40; i++) tl.Add(1.0 + i * 0.05, i, 0);
        Assert.Equal(PositionTimeline.MaxSamples, tl.Count);
    }

    [Fact]
    public void EmptyTimelineHasNoSample()
        => Assert.False(new PositionTimeline().TrySample(1, out _, out _));

    [Fact]
    public void ClockFollowsEarliestArrivalAndDriftsDownSlowly()
    {
        var c = new SnapshotClock();
        c.Observe(hostTime: 10.0, localTime: 100.0);
        Assert.Equal(-90.0, c.Offset, 6);
        c.Observe(10.05, 100.03); // gói đến sớm hơn: lấy ngay
        Assert.Equal(-89.98, c.Offset, 6);
        c.Observe(10.10, 100.33); // gói muộn 0.25 s: chỉ kéo xuống 0.05 s/s * 0.3 s
        Assert.Equal(-89.98 - SnapshotClock.DriftDownPerSecond * 0.3, c.Offset, 6);
        Assert.Equal(100.5 + c.Offset - 0.1, c.RenderTime(100.5, 0.1), 6);
    }

    [Fact]
    public void ClockResetsWhenHostTimeJumpsBack()
    {
        var c = new SnapshotClock();
        c.Observe(500.0, 100.0);
        c.Observe(1.0, 101.0);
        Assert.Equal(-100.0, c.Offset, 6);
    }
}

public class SnapshotPlayoutTests
{
    private const double Interval = 0.05, Frame = 1.0 / 144;

    /// <summary>Chạy một mạng giả: gói i rời host lúc i*0.05, tới sau <paramref name="latency"/>(i). Trả khoảng hết mẫu dài nhất và bước vẽ nhỏ/lớn nhất.</summary>
    private static (double starved, double minStep, double maxStep, double delay) Run(Func<int, double> latency, double seconds, double measureFrom)
    {
        var p = new SnapshotPlayout();
        var arrivals = new List<(double at, double host)>();
        // Gói muộn chặn các gói sau nó (hàng đợi của VPN / máy chủ khựng), như đường truyền thật.
        for (int i = 0; i * Interval < seconds; i++)
            arrivals.Add((Math.Max(i * Interval + latency(i), i == 0 ? 0 : arrivals[^1].at), i * Interval));
        int next = 0;
        double newest = 0, last = double.NaN, starved = -9, minStep = 9, maxStep = 0;
        for (double t = 0; t < seconds; t += Frame)
        {
            for (; next < arrivals.Count && arrivals[next].at <= t; next++)
            {
                if (arrivals[next].host < newest) continue;
                newest = arrivals[next].host;
                p.Observe(newest, t, Interval);
            }
            if (!p.IsInitialized) continue;
            double r = p.Advance(t);
            if (t > measureFrom)
            {
                starved = Math.Max(starved, r - newest);
                minStep = Math.Min(minStep, r - last);
                maxStep = Math.Max(maxStep, r - last);
            }
            last = r;
        }
        return (starved, minStep, maxStep, p.DelaySeconds);
    }

    [Fact]
    public void SteadyNetworkKeepsTheTwoIntervalDelay()
    {
        var r = Run(_ => 0.03, 10, 2);
        Assert.True(r.starved < 0);
        Assert.InRange(r.delay, 0.1, 0.115);
    }

    [Fact]
    public void JitteryNetworkAddsDelayInsteadOfRunningOutOfSamples()
    {
        // Cứ 8 gói lại có một gói muộn thêm 140 ms: đệm cố định 100 ms sẽ hết mẫu, đệm tự chỉnh thì không.
        var r = Run(i => i % 8 == 0 ? 0.17 : 0.03, 20, 5);
        Assert.True(r.starved <= 0.001, $"hết mẫu {r.starved * 1000:F0} ms");
        Assert.InRange(r.delay, 0.15, SnapshotPlayout.MaxDelaySeconds);
    }

    [Fact]
    public void RenderTimeAlwaysMovesForwardSmoothly()
    {
        var r = Run(i => i is > 100 and < 160 && i % 7 == 0 ? 0.2 : 0.03, 20, 1);
        Assert.InRange(r.minStep, Frame * 0.89, Frame);
        Assert.InRange(r.maxStep, Frame, Frame * 1.11);
    }

    [Fact]
    public void DelayReturnsToNormalWhenTheNetworkSettles()
    {
        var r = Run(i => i < 60 && i % 5 == 0 ? 0.18 : 0.03, 20, 15);
        Assert.InRange(r.delay, 0.1, 0.115);
    }
}

public class SaveWriteQueueTests
{
    [Fact]
    public void RunsInOrderAndKeepsOnlyLatestPendingWritePerKey()
    {
        var log = new List<string>();
        var gate = new ManualResetEventSlim(false);
        var q = new SaveWriteQueue();
        q.Enqueue("block", () => gate.Wait());
        q.Enqueue("a", () => { lock (log) log.Add("a1"); });
        q.Enqueue("b", () => { lock (log) log.Add("b1"); });
        q.Enqueue("a", () => { lock (log) log.Add("a2"); });
        gate.Set();
        Assert.True(q.Flush(TimeSpan.FromSeconds(30)));
        Assert.Equal(new[] { "a2", "b1" }, log);
    }

    [Fact]
    public void ReportsErrorsAndKeepsGoing()
    {
        var errors = new List<string>();
        bool ranAfter = false;
        var q = new SaveWriteQueue((key, _) => { lock (errors) errors.Add(key); });
        q.Enqueue("bad", () => throw new IOException("disk"));
        q.Enqueue("good", () => ranAfter = true);
        Assert.True(q.Flush(TimeSpan.FromSeconds(30)));
        Assert.Equal(new[] { "bad" }, errors);
        Assert.True(ranAfter);
    }

    [Fact]
    public void WriteWithBackupRotatesFiles()
    {
        string root = Path.Combine(Path.GetTempPath(), "vlkt-savequeue-" + Guid.NewGuid().ToString("N"));
        try
        {
            SaveSystem.WriteWithBackup(root, "p1", "{\"v\":1}");
            SaveSystem.WriteWithBackup(root, "p1", "{\"v\":2}");
            Assert.Equal("{\"v\":2}", File.ReadAllText(Path.Combine(root, "p1", "character.json")));
            Assert.Equal("{\"v\":1}", File.ReadAllText(Path.Combine(root, "p1", "character.bak1.json")));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
}
