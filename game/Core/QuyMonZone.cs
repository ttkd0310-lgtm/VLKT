namespace VLKT.Core;

public enum QuyMonEventKind { Spawn, Announce }

/// <param name="LifetimeSeconds">Tồn tại tối đa bao lâu; 0 = tới khi bị hạ.</param>
public readonly record struct QuyMonEvent(QuyMonEventKind Kind, string UnitId, string Text, double LifetimeSeconds = 0);

/// <summary>
/// Quỷ Môn Hồi Lang là khu mở chạy theo đồng hồ chung (zXW, hH5z7, gYv4, bUppc, kricz, lawg, jYtx, aTpm): bốn ngọn đèn
/// thắp theo thứ tự nào cũng được, đủ bốn thì La Thiên Quỷ Tổ rồi Xi Vưu xuất hiện.
/// Bản gốc mỗi trận chỉ có một lượt đèn; ở đây hết lượt thì đèn tắt để chơi lại, vì tiến trình không theo từng trận.
/// </summary>
public sealed class QuyMonZone
{
    public const string OanLinh = "n0BM", DaoBinh = "n0BN", ThiQuy = "n0BT", ThiHoang = "n0C6", HuyetLien = "n0BO", NuVuong = "n0BP",
        SatLuc = "n0BQ", VanCot = "n0BR", LaThien = "n0BS", XiVuu = "n0FE";
    public const int KillsForHuyetLien = 100, ThiQuyPerQueen = 9;
    public const double DaHanhPeriod = 1084, ThiQuyLifetime = 300, WanderSeconds = 5, HuyetLienLifetime = 600, VanCotDelay = 600,
        VanCotLifetime = 600, LaThienDelay = 300, LaThienLifetime = 900, XiVuuDelay = 300;

    /// <summary>Vùng Hj: Thi Quỷ xuất hiện và đi lang thang trong này.</summary>
    public const double WanderX = -210, WanderZ = -68.5, WanderWidth = 57, WanderDepth = 54;

    private static readonly IReadOnlyDictionary<string, (double X, double Z, int Stage)> Bosses = new Dictionary<string, (double, double, int)>
    {
        [HuyetLien] = (-225.25, -110.5, 1), [NuVuong] = (-187.75, -87, 2), [SatLuc] = (-156.25, -124.5, 3),
        [VanCot] = (-139.75, -74, 4), [LaThien] = (-225.75, -132.5, 5), [XiVuu] = (-225.75, -132.5, 6),
    };

    private readonly bool[] _lamps = new bool[4];
    private readonly List<(double at, string unit)> _pending = new();
    private double _clock, _nextDaHanh = DaHanhPeriod;
    private bool _huyetLienPresent, _laThienCalled;

    public int OanLinhKills { get; private set; }
    public int DaoBinhKills { get; private set; }
    /// <summary>VBu: Thi Quỷ thứ mấy của chuỗi đang chạy; 0 = không có chuỗi.</summary>
    public int ThiQuyIndex { get; private set; }
    public bool SatLucPresent { get; private set; }
    public IReadOnlyList<bool> Lamps => _lamps;

    public static (double X, double Z)? BossPosition(string unit) => Bosses.TryGetValue(unit, out var b) ? (b.X, b.Z) : null;
    /// <summary>Ải (1..6) chứa phần thưởng của thủ lĩnh; 0 = không phải thủ lĩnh Quỷ Môn.</summary>
    public static int StageOf(string unit) => Bosses.TryGetValue(unit, out var b) ? b.Stage : 0;
    /// <summary>Rect khu Quỷ Môn (−16704, 2240) – (−8032, 9920).</summary>
    public static bool Contains(double x, double z) => x is >= -261 and <= -125.5 && z is >= -155 and <= -35;

    public List<QuyMonEvent> Tick(double dt)
    {
        var events = new List<QuyMonEvent>();
        _clock += dt;
        while (_clock >= _nextDaHanh)
        {
            _nextDaHanh += DaHanhPeriod;
            ThiQuyIndex = 1;
            events.Add(Say("Dạ Hành Thi Quỷ xuất hiện!"));
            events.Add(Spawn(ThiQuy, ThiQuyLifetime));
        }
        foreach (var p in _pending.Where(p => _clock >= p.at).ToList())
        {
            _pending.Remove(p);
            events.Add(Spawn(p.unit, p.unit switch { VanCot => VanCotLifetime, LaThien => LaThienLifetime, _ => 0 }));
        }
        return events;
    }

    public List<QuyMonEvent> OnKill(string unit)
    {
        var events = new List<QuyMonEvent>();
        switch (unit)
        {
            case OanLinh: OanLinhKills++; CountForHuyetLien(events, "Oán Linh", OanLinhKills); break;
            case DaoBinh: DaoBinhKills++; CountForHuyetLien(events, "Quỷ Môn Đao Binh", DaoBinhKills); break;
            case ThiQuy when ThiQuyIndex > 0:
                if (++ThiQuyIndex >= ThiQuyPerQueen) { ThiQuyIndex = 0; events.Add(Spawn(NuVuong, 0)); }
                else
                {
                    events.Add(Say($"Dạ Hành Thi Quỷ thứ {ThiQuyIndex} xuất hiện!"));
                    events.Add(Spawn(ThiQuy, ThiQuyLifetime));
                }
                break;
            case ThiHoang: _pending.Add((_clock + VanCotDelay, VanCot)); break;
            case HuyetLien: ResetHuyetLien(); Light(0, events); break;
            case NuVuong: Light(1, events); break;
            case SatLuc: SatLucPresent = false; Light(2, events); break;
            case VanCot: Light(3, events); break;
            case LaThien: _pending.Add((_clock + XiVuuDelay, XiVuu)); break;
            case XiVuu: ResetLamps(); break;
        }
        return events;
    }

    /// <summary>Quái hết hạn mà chưa bị hạ.</summary>
    public void OnExpired(string unit)
    {
        switch (unit)
        {
            case HuyetLien: ResetHuyetLien(); break;
            case ThiQuy: ThiQuyIndex = 0; break;
            case SatLuc: SatLucPresent = false; break;
            case LaThien: ResetLamps(); break;
        }
    }

    /// <summary>lajys: đủ sát lục chi khí và Quỷ Đế chưa có mặt thì gọi ra.</summary>
    public QuyMonEvent? SummonSatLuc(ProgressionState owner)
    {
        if (SatLucPresent || !SatLucRules.TrySummon(owner)) return null;
        SatLucPresent = true;
        return Spawn(SatLuc, SatLucRules.BossLifetimeSeconds);
    }

    private void CountForHuyetLien(List<QuyMonEvent> events, string name, int count)
    {
        if (count <= KillsForHuyetLien && (count % 10 == 0 || count >= KillsForHuyetLien - 2))
            events.Add(Say($"Số lượng {name} đã tiêu diệt {count}/{KillsForHuyetLien}!"));
        if (_huyetLienPresent || OanLinhKills < KillsForHuyetLien || DaoBinhKills < KillsForHuyetLien) return;
        _huyetLienPresent = true;
        events.Add(Spawn(HuyetLien, HuyetLienLifetime));
    }

    private void Light(int lamp, List<QuyMonEvent> events)
    {
        _lamps[lamp] = true;
        events.Add(Say($"Ngọn đèn thứ {lamp + 1} ở Thiên Quỷ Bia đã được thắp sáng!"));
        if (_laThienCalled || !_lamps.All(l => l)) return;
        _laThienCalled = true;
        _pending.Add((_clock + LaThienDelay, LaThien));
        events.Add(Say("Cả 4 ngọn đèn ở Thiên Quỷ Bia được thắp sáng, La Thiên Quỷ Tổ sẽ xuất hiện sau 5 phút!"));
    }

    private void ResetHuyetLien() { _huyetLienPresent = false; OanLinhKills = DaoBinhKills = 0; }
    private void ResetLamps() { _laThienCalled = false; Array.Clear(_lamps); }
    private static QuyMonEvent Spawn(string unit, double life) => new(QuyMonEventKind.Spawn, unit, "", life);
    private static QuyMonEvent Say(string text) => new(QuyMonEventKind.Announce, "", text);
}
