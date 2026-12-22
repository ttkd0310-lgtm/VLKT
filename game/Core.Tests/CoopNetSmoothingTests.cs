using System.Text;
using System.Text.Json;
using Xunit;
namespace VLKT.Core.Tests;

public class CoopNetSmoothingTests
{
    [Fact]
    public void NetCodec_RoundTripsAndShrinksSnapshotText()
    {
        var sb = new StringBuilder();
        for (int i = 0; i < 150; i++) sb.Append($"M|mob_{i}|Sơn Tặc Đầu Lĩnh|45|{i * 1.25:F2}|{-i * 0.5:F2}|12000|12000|0|n00A|270|0|Walk|{i};");
        string text = sb.ToString();
        byte[] packed = NetCodec.Pack(text);
        Assert.Equal(text, NetCodec.Unpack(packed));
        Assert.True(packed.Length * 4 < Encoding.UTF8.GetByteCount(text), $"{packed.Length} vs {Encoding.UTF8.GetByteCount(text)}");
        Assert.Equal("", NetCodec.Unpack(NetCodec.Pack("")));
        Assert.Null(NetCodec.Unpack(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF }));
        Assert.Null(NetCodec.Unpack(NetCodec.Pack(new string('a', 5000)), maxBytes: 4096));
    }

    [Fact]
    public void SnapshotFrames_ReceiveBytesReassemblesPackedFrame()
    {
        var text = string.Join(";", Enumerable.Range(0, 400).Select(i => $"P|{i}|Đường Môn|{i * 7919 % 1000}"));
        var packed = NetCodec.Pack(text);
        var r = new SnapshotFrames();
        var parts = SnapshotFrames.Split(packed).ToArray();
        byte[]? got = null;
        for (int i = 0; i < parts.Length; i++) got = r.ReceiveBytes(5, packed.Length, i, parts[i]);
        Assert.Equal(text, NetCodec.Unpack(got));
    }

    [Fact]
    public void MoveOrderThrottle_LimitsHoldToTenPerSecondAndHalfMeter()
    {
        var t = new MoveOrderThrottle();
        Assert.True(t.ShouldSend(0, 0));
        t.Tick(0.05);
        Assert.False(t.ShouldSend(5, 5));          // < 0.1s
        t.Tick(0.05);
        Assert.False(t.ShouldSend(0.3, 0.3));      // 0.42m < 0.5m
        Assert.True(t.ShouldSend(0.4, 0.4));       // 0.566m
        t.Tick(0.2);
        t.Force(10, 10);                           // click luôn gửi, đặt lại mốc
        Assert.False(t.ShouldSend(20, 20));
    }

    [Fact]
    public void Predictor_WalksAtHostSpeedAndKeepsPredictionWhileHostFollows()
    {
        var p = new LocalMovePredictor();
        Assert.False(p.Order(null, 10, 0));        // chưa có vị trí host
        p.Reconcile(0, 0);
        Assert.True(p.Order(null, 10, 0));
        double speed = 320 / 64.0;                 // 5 m/s
        for (int i = 0; i < 30; i++) p.Step(null, 1 / 60.0, speed, true);
        Assert.Equal(2.5, p.X, 6);
        Assert.Equal(0, p.Z, 6);
        Assert.Equal(0, p.FacingDeg, 6);
        // Host trễ ~0.2s: vẫn trên vết đi -> giữ dự đoán
        Assert.False(p.Reconcile(1.5, 0));
        Assert.True(p.Active);
        Assert.Equal(2.5, p.X, 6);
        // Đi tới đích rồi chờ SettleSeconds thì trả về theo host
        for (int i = 0; i < 120; i++) p.Step(null, 1 / 60.0, speed, true);
        Assert.Equal(10, p.X, 6);                  // như host: tới đúng waypoint
        Assert.False(p.IsMoving);
        for (int i = 0; i < 40; i++) p.Step(null, 1 / 60.0, speed, true);
        Assert.False(p.Active);
        p.Reconcile(9.9, 0.1);
        Assert.Equal(9.9, p.X, 9);
    }

    [Fact]
    public void Predictor_YieldsToHostWhenDivergedOrRooted()
    {
        var p = new LocalMovePredictor();
        p.Reconcile(0, 0);
        p.Order(null, 0, 10);
        for (int i = 0; i < 60; i++) p.Step(null, 1 / 60.0, 5, true);
        Assert.Equal(5, p.Z, 6);
        Assert.Equal(-90, p.FacingDeg, 6);         // yaw = atan2(-dz, dx)
        // Host bị kéo sang chỗ khác (khinh công / bị đẩy): cách vết đi > 1.6m -> bỏ dự đoán, nhảy theo host
        Assert.True(p.Reconcile(3, 2));
        Assert.False(p.Active);
        Assert.Equal((3.0, 2.0), (p.X, p.Z));
        // Bị choáng: không bước
        p.Order(null, 3, 8);
        p.Step(null, 0.5, 5, canMove: false);
        Assert.Equal(2, p.Z, 9);
    }

    [Fact]
    public void Predictor_UsesSamePathingAsHost()
    {
        var flags = new byte[80 * 80];
        Array.Fill(flags, (byte)0x40);
        var map = new PathingMap(80, 80, -1280, -1280, 32.0, flags);
        var p = new LocalMovePredictor();
        p.Reconcile(0, 0);
        Assert.True(p.Order(map, 6, 0));
        for (int i = 0; i < 180; i++) p.Step(map, 1 / 60.0, 5, true);
        Assert.InRange(6 - p.X, 0, LocalMovePredictor.WaypointReach);
        Assert.Equal(0, p.Z, 1);
    }

    [Fact]
    public void Predictor_ChaseStopsAtAttackRange()
    {
        var p = new LocalMovePredictor();
        p.Reconcile(0, 0);
        Assert.True(p.Order(null, 10, 0, stopWithin: 2.5));
        for (int i = 0; i < 300; i++) p.Step(null, 1 / 60.0, 5, true);
        Assert.InRange(p.X, 7.5 - 1e-9, 7.5 + 5 / 60.0);
        Assert.False(p.IsMoving);
    }

    [Fact]
    public void Predictor_ChaseInsideRangeOnlyTurns()
    {
        var p = new LocalMovePredictor();
        p.Reconcile(0, 0);
        Assert.True(p.Order(null, 0, 2, stopWithin: 2.5));
        Assert.False(p.IsMoving);
        Assert.True(p.Active);
        Assert.Equal(-90, p.FacingDeg, 6);
        p.Step(null, 1 / 60.0, 5, true);
        Assert.Equal((0.0, 0.0), (p.X, p.Z));
    }

    [Fact]
    public void LiveSelf_CarriesWalletExpAndMovement()
    {
        var inv = new Inventory { Silver = 1234, Gold = 56 };
        var host = new CombatEntity { Id = "h", IsPlayer = true, Level = 37, Exp = 98765, Inventory = inv };
        var dto = JsonSerializer.Deserialize<LiveSelfDto>(JsonSerializer.Serialize(LiveSelfSync.Build(host)))!;
        Assert.Equal(host.GetEffectiveStats().EffectiveMoveSpeed, dto.MoveSpeed, 9);
        Assert.True(dto.CanMove);
        var mirror = new CombatEntity { Id = "m", IsPlayer = true, Inventory = new Inventory() };
        LiveSelfSync.Apply(mirror, dto);
        Assert.Equal((37, 98765L, 1234L, 56L), (mirror.Level, mirror.Exp, mirror.Inventory!.Silver, mirror.Inventory.Gold));
        host.IsChanneling = true;
        Assert.False(LiveSelfSync.Build(host).CanMove);
    }
}
