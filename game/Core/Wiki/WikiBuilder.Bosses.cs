using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core.Wiki;

/// <summary>Boss: mỗi con một trang với nơi và giờ xuất hiện, chỉ số, chiêu thức đọc từ dữ liệu chiêu, phần thưởng.</summary>
public static partial class WikiBuilder
{
    public static string BossId(string unitId) => "boss/" + unitId;

    private const string GroupGold = "Boss Hoàng Kim", GroupWorld = "Boss thế giới", GroupMaster = "Cao Thủ Môn Phái",
        GroupDungeon = "Boss phụ bản", GroupSummon = "Boss triệu hồi và nhiệm vụ", GroupField = "Boss ngoài trời";
    private static readonly string[] BossGroups = { GroupGold, GroupWorld, GroupMaster, GroupSummon, GroupField, GroupDungeon };

    /// <summary>Vật phẩm triệu hồi boss riêng và một điểm nằm trong vùng dùng được (toạ độ WC3, MapSummon.Resolve).</summary>
    private static readonly (int Item, double X, double Y)[] SummonItems =
    {
        (419, -21000, -21000), (420, 3000, -15000), (421, 6400, 8000), (422, 24000, -8000), (423, -7000, -12000), (425, 20800, 2000),
    };

    private static MapSummon? SummonFor(string unit, out int item)
    {
        foreach (var (id, x, y) in SummonItems)
            if (MapSummon.Resolve(MapSummon.KindFor(id), x, y, new System.Random(0)) is { } s && s.Unit == unit) { item = id; return s; }
        item = 0;
        return null;
    }

    private static string SummonSource(WikiContext c, string unit) => unit switch
    {
        BoPhiYenRules.UnitId => $"Đứng trong Dã Trư Lâm và dùng {c.ItemName(BoPhiYenRules.SummonItem)}. Tồn tại {Time(BoPhiYenRules.LifetimeSeconds)}, mỗi lúc chỉ có một con.",
        "n0BH" or "n0BJ" or "n0BI" => $"Khu vực bên ngoài Tần Lăng. Cứ {Time(TombBossSchedule.Period)} có một trong ba boss Tần Lăng xuất hiện, tồn tại {Time(TombBossSchedule.Lifetime)}.",
        _ => SummonFor(unit, out int item) is { } s
            ? $"Đến gần {c.Place(s.X / 64, -s.Y / 64)} và dùng {c.ItemName(item)}. Tồn tại {Time(MapSummon.Lifetime)}. Chỉ người triệu hồi tự tay hạ mới nhận thưởng." : "",
    };

    private sealed record BossSource(string Group, string Subtitle, List<string> Where, double Order)
    {
        public List<(DungeonDefinition Dungeon, DungeonStageDef Stage)> Stages { get; } = new();
    }

    private static Dictionary<string, BossSource> BossSources(WikiContext c)
    {
        var map = new Dictionary<string, BossSource>();
        BossSource Get(string id, string group, string sub, double order)
        {
            if (!map.TryGetValue(id, out var s)) map[id] = s = new BossSource(group, sub, new(), order);
            return s;
        }
        var wb = c.Db.WorldBosses;
        foreach (var h in wb.HoangKim)
            Get(h.UnitId, GroupGold, "Boss Hoàng Kim", h.Slot).Where.Add(
                $"{Cap(Announced(c, h.Announce, h.Spawns))}. Lần đầu sau {Time(h.PeriodSeconds)} từ khi mở trận, rồi cứ {Time(h.PeriodSeconds)} một lần. Không ai hạ thì biến mất sau {Time(h.LifetimeSeconds)}.");
        foreach (var o in wb.Once)
            Get(o.UnitId, GroupWorld, "Boss thế giới", o.AtSeconds).Where.Add(
                $"{Announced(c, o.Announce, new[] { o.Spawn })}. Xuất hiện một lần duy nhất, {Time(o.AtSeconds)} sau khi mở trận.");
        foreach (var f in wb.FollowUps)
            Get(f.UnitId, GroupWorld, "Boss thế giới", 1e6).Where.Add(
                $"{Announced(c, f.Announce, new[] { f.Spawn })}. Xuất hiện {Time(f.DelaySeconds)} sau khi {c.UnitName(f.AfterKill)} bị hạ, tồn tại {Time(f.LifetimeSeconds)}.");
        if (wb.CaoThu is { } ct)
            foreach (var e in ct.Entries)
                Get(e.BossUnitId, GroupMaster, "Cao Thủ Môn Phái", e.Index).Where.Add(
                    $"Khiêu chiến qua NPC {c.UnitName(e.NpcUnitId)}, {Announced(c, e.Announce, new[] { e.Spawn })}. Bạn có {Time(ct.FightLifetimeSeconds)} để hạ.");
        foreach (var d in c.Db.Dungeons.Values)
            foreach (var s in d.Stages)
                foreach (var id in StageBosses(s))
                {
                    var src = Get(id, GroupDungeon, DungeonName(d), 1000 * d.ReqChuyenSinh + s.StageIndex);
                    if (src.Stages.All(x => x.Dungeon != d)) src.Where.Add($"{DungeonName(d)}, {StageTitle(s)}.");
                    src.Stages.Add((d, s));
                }
        if (c.Db.Sandbox == null) return map;
        foreach (var u in c.Db.Sandbox.Units.Values.Where(u => u.IsBoss && !u.IsObject && !u.IsStaticDummy))
        {
            if (map.ContainsKey(u.UnitId)) continue;
            if (SummonSource(c, u.UnitId) is { Length: > 0 } summon) Get(u.UnitId, GroupSummon, "Boss đặc biệt", u.Level).Where.Add(summon);
            else if (c.Db.Story?.Goals.Values.SelectMany(g => g.Spawns).FirstOrDefault(s => s.Unit == u.UnitId) is { } sp)
                Get(u.UnitId, GroupSummon, "Boss nhiệm vụ", u.Level).Where.Add(sp.ByNpc is { } by ? $"Nhận nhiệm vụ rồi gặp {c.UnitName(by)} để gọi ra." : "Xuất hiện khi làm nhiệm vụ cốt truyện và hạ đủ số quái.");
            else if (c.Spawns(u.UnitId).Any())
            {
                string at = c.Where(u.UnitId);
                Get(u.UnitId, GroupField, LevelText(u.Level, u.ChuyenSinh), u.ChuyenSinh * 1000 + u.Level).Where.Add(
                    (at.Length > 0 ? Cap(at) + ". " : "") + $"Hồi sinh sau {Time(MobRespawnRules.Seconds(u.UnitId, true, false))}.");
            }
        }
        return map;
    }

    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];

    private static string Announced(WikiContext c, string announce, IReadOnlyList<WorldBossPoint> at)
    {
        string place = WikiContext.AnnouncedPlace(announce);
        if (place.Length == 0 && at.Count > 0) place = c.Place(at[0].X / 64, -at[0].Y / 64);
        return (place.Length > 0 ? place : "Xem thông báo trên kênh chat") + (at.Count > 1 ? $" (ngẫu nhiên một trong {at.Count} điểm)" : "");
    }

    public static IEnumerable<string> StageBosses(DungeonStageDef s) =>
        new[] { s.BossUnitId }.Concat(s.ExtraBosses?.Select(b => b.UnitId) ?? Enumerable.Empty<string>()).Where(i => !string.IsNullOrEmpty(i)).Distinct();

    private static IEnumerable<WikiPage> BossPages(WikiContext c)
    {
        var sources = BossSources(c);
        yield return SchedulePage(c);
        foreach (var group in BossGroups)
            foreach (var (id, src) in sources.Where(s => s.Value.Group == group).OrderBy(s => s.Value.Order))
                if (BossPage(c, id, src) is { } p) yield return p;
    }

    private static WikiPage SchedulePage(WikiContext c)
    {
        var wb = c.Db.WorldBosses;
        var p = new WikiPage("boss/schedule", Bosses, "Lịch xuất hiện") { Subtitle = "Giờ của mọi boss thế giới" };
        p.Text($"Giờ tính từ lúc mở trận. Kênh chat báo khi boss xuất hiện, giờ còn lại xem ở bảng đếm giờ{c.Key("activity")}.");
        p.Heading("Boss Hoàng Kim, xuất hiện lặp lại");
        foreach (var h in wb.HoangKim)
            p.Entry("", c.UnitName(h.UnitId), $"mỗi {Time(h.PeriodSeconds)}", Cap(Announced(c, h.Announce, h.Spawns)) + ".", BossId(h.UnitId));
        p.Heading("Boss thế giới, xuất hiện một lần");
        foreach (var o in wb.Once.OrderBy(o => o.AtSeconds))
            p.Entry("", c.UnitName(o.UnitId), $"sau {Time(o.AtSeconds)}", Cap(Announced(c, o.Announce, new[] { o.Spawn })) + ".", BossId(o.UnitId));
        if (wb.CaoThu is { } ct)
            p.Heading("Theo chu kỳ khác").Facts(
                ("Cao Thủ Môn Phái", $"mỗi {Time(ct.PeriodSeconds)}"),
                ("Boss Tần Lăng ngoài lăng", $"mỗi {Time(TombBossSchedule.Period)}"),
                ("Rương Tài Nguyên", $"mỗi {Time(ResourceChests.Period)}"));
        return p;
    }

    private static WikiPage? BossPage(WikiContext c, string id, BossSource src)
    {
        if (c.UnitName(id) is not { Length: > 0 } name) return null;
        var unit = c.Db.Sandbox?.Units.GetValueOrDefault(id);
        var p = new WikiPage(BossId(id), Bosses, name) { Group = src.Group, Subtitle = src.Subtitle };
        p.Heading("Xuất hiện").List(src.Where);
        foreach (var d in src.Stages.Select(s => s.Dungeon).Distinct()) p.Entry("", DungeonName(d), "Phụ bản", "", DungeonId(d.Id));
        if (unit != null)
            p.Heading("Chỉ số").Facts(
                ("Cấp", LevelText(unit.Level, unit.ChuyenSinh)),
                ("Sinh lực", src.Stages.Count > 0 ? "" : N((long)unit.MaxHp)),
                ("Tấn công", src.Stages.Count > 0 ? "" : $"{N((long)unit.Attack)} ({(unit.IsInternalAttack ? "nội công" : "ngoại công")})"),
                ("Ngoại phòng", src.Stages.Count > 0 ? "" : N((long)unit.NgoaiPhong)),
                ("Nội phòng", src.Stages.Count > 0 ? "" : N((long)unit.NoiPhong)));
        if (src.Stages.Count > 0) p.Text("Trong phụ bản, chỉ số boss tăng theo cấp chuyển sinh của đội.");
        AddMoves(p, id);
        bool ownReward = AddOwnReward(p, c, id, src);
        foreach (int cs in Enumerable.Range(0, 12))
            if (DungeonRewards.Manual(id, cs, 12) is { } book && DungeonRewards.Manual(id, cs + 1, 12) == null)
                p.Heading("Sách chuyển sinh").Entry(c.Item(book)?.IconPath ?? "", c.ItemName(book), $"cho người dưới chuyển sinh {cs + 1}", "Cần để chuyển sinh.", "grow/rebirth");
        foreach (string table in src.Stages.SelectMany(s => StageTables(s.Stage, id)).Append(src.Stages.Count == 0 && !ownReward ? unit?.DropTableId ?? "" : "").Where(t => t.Length > 0).Distinct())
            c.AddDrops(p, table, "Vật phẩm rơi");
        return p;
    }

    /// <summary>Boss có luật thưởng riêng: host xoá bảng rơi thường của chúng, nên wiki cũng không liệt kê bảng đó.</summary>
    private static bool AddOwnReward(WikiPage p, WikiContext c, string id, BossSource src)
    {
        if (c.Db.WorldBosses.KillRewards.GetValueOrDefault(id) is { } kill) { c.AddKillReward(p, kill); return true; }
        if (id == BoPhiYenRules.UnitId)
        {
            var r = BoPhiYenRules.Reward(1, new System.Random(0));
            c.AddKillReward(p, new WorldBossKillReward { Gear = r.Gear });
            p.Facts(("Cả đội", $"{N(r.Party!.DanhVong)} danh vọng và {N(r.Party.Silver)} bạc nhân với bậc của boss"), ("Bậc của boss", "bằng cấp chuyển sinh của người triệu hồi"),
                ("Người triệu hồi", "thêm Thiên Thạch và hiệp nghĩa theo bậc"));
            return true;
        }
        if (SummonFor(id, out _) != null)
        {
            p.Heading("Phần thưởng").Text($"Người triệu hồi nhận {c.ItemName(316)}, bạc và chân khí. Boss cấp càng cao thưởng càng nhiều.");
            return true;
        }
        if (c.Db.WorldBosses.CaoThu?.Entries.FirstOrDefault(e => e.BossUnitId == id) is not { } master || src.Group != GroupMaster)
        {
            if (TombBosses.Contains(id)) p.Heading("Thưởng cho cả đội").Text($"200 danh vọng, 6.000 bạc, {HoatBatRules.TombBoss} hoạt bát và 10% cơ hội nhận 100 hiệp nghĩa.");
            return false;
        }
        var rng = new System.Random(1);
        string At(int cs) => CaoThuMonPhaiEvent.RewardFor(cs, cs, rng, true) is { } w ? $"{N(w.DanhVong)} danh vọng, {N(w.SuMon)} cống hiến sư môn, {N(w.Exp)} kinh nghiệm" : "";
        p.Heading("Phần thưởng").Facts(("Cao thủ chuyển sinh 1", At(1)), ("Cao thủ chuyển sinh 6", At(6)), ("Cao thủ chuyển sinh 12", At(12)));
        p.Text("Mọi người đều nhận, trừ ai kém cao thủ hơn 2 cấp chuyển sinh.");
        var gear = Enumerable.Range(0, 300).SelectMany(_ => CaoThuMonPhaiEvent.Drops(master.Index, 1, 0, rng)).Distinct().Order().Select(c.Item).OfType<ItemDefinition>().ToList();
        if (gear.Count > 0) p.Entry(gear[0].IconPath, gear.Count == 1 ? gear[0].Name : $"Ngẫu nhiên 1 trong {gear.Count} món", "Chắc chắn", gear.Count == 1 ? "" : string.Join(", ", gear.Select(g => g.Name)) + ".");
        p.Entry(c.Item(CaoThuMonPhaiEvent.ThienTangQuyen)?.IconPath ?? "", c.ItemName(CaoThuMonPhaiEvent.ThienTangQuyen), "Tỉ lệ 30% · từ chuyển sinh 3", "Chắc chắn rơi khi người kết liễu cùng môn phái với cao thủ.");
        p.Text("Từ chuyển sinh 4, người kết liễu cùng môn phái còn nhận bảo điển trấn phái của nhánh mình.");
        return true;
    }

    private static readonly string[] TombBosses = { "n0BH", "n0BJ", "n0BI" };

    private static IEnumerable<string> StageTables(DungeonStageDef s, string boss) =>
        s.ExtraBosses?.FirstOrDefault(b => b.UnitId == boss) is { DropTableId.Length: > 0 } extra ? new[] { extra.DropTableId }
        : s.BossUnitId == boss ? new[] { s.DropTableId, s.ChestDropTableId } : new[] { s.DropTableId };

    private static void AddMoves(WikiPage p, string unitId)
    {
        if (MobSkillCatalog.For(unitId) is not { } kit) return;
        var moves = new List<(string Name, string Meta, string Text)>();
        void Add(SkillDefinition? s, string name, string aim)
        {
            if (s == null) return;
            string text = MoveText(s.Effects);
            if (text.Length > 0) moves.Add((name, s.Cooldown > 0 ? $"Hồi {Num(s.Cooldown)} giây" : "", aim + text));
        }
        Add(kit.Instant, "Chiêu quanh mình", "");
        Add(kit.Line, "Chiêu theo hướng", "Tung về phía mục tiêu. ");
        Add(kit.Point, "Chiêu nhắm vị trí", "Nhắm vào chỗ mục tiêu đang đứng, di chuyển ngay để tránh. ");
        Add(kit.Attack, "Đòn đánh thường", "Mỗi lần vung đòn có thêm: ");
        if (moves.Count == 0) return;
        p.Heading("Chiêu thức");
        foreach (var m in moves) p.Entry("", m.Name, m.Meta, m.Text);
    }

    /// <summary>Mô tả chiêu boss từ chính các hiệu ứng (mô tả gốc trong JASS là chữ rác nên không dùng).</summary>
    internal static string MoveText(IEnumerable<SkillEffectDef> effects)
    {
        var parts = new List<string>();
        foreach (var e in Flatten(effects))
        {
            var bits = new List<string>();
            bool hits = e.Kind is SkillEffectKind.Damage or SkillEffectKind.AoE or SkillEffectKind.Projectile || e.Kind == SkillEffectKind.Dash && e.DashDamages;
            if (e.Kind == SkillEffectKind.Dash) bits.Add("lao tới" + (e.DashDamages ? " và gây sát thương" : ""));
            else if (hits) bits.Add(DamageText(e));
            if (e.HealPctMaxHp > 0) bits.Add($"hồi {Num(e.HealPctMaxHp * 100)}% sinh lực");
            if (e.TargetHpLossPct > 0) bits.Add($"rút {Num(e.TargetHpLossPct * 100)}% sinh lực hiện có");
            if (e.PostDamageHpLossPct > 0) bits.Add($"rút thêm {Num(e.PostDamageHpLossPct * 100)}% sinh lực còn lại");
            if (e.TargetManaLossPct > 0) bits.Add($"rút {Num(e.TargetManaLossPct * 100)}% nội lực hiện có");
            if (e.KnockbackDistance > 0) bits.Add("đẩy lùi");
            if (e.KnockbackDistance < 0 || e.PullStopDistance != null) bits.Add("kéo lại gần");
            foreach (var b in e.HitBuffs)
                foreach (var (kind, _) in ControlText)
                    if ((b.Control & kind) != 0)
                        bits.Add($"gây {ControlName(kind).ToLowerInvariant()}" + (b.Duration > 0 ? $" {Num(b.Duration)} giây" : "") + (b.ControlRatePct is > 0 and < 100 ? $" (tỉ lệ gốc {Num(b.ControlRatePct)}%)" : ""));
            if (bits.Count > 0) parts.Add(Cap(string.Join(", ", bits.Distinct())) + ".");
        }
        return string.Join(' ', parts.Distinct());
    }

    private static IEnumerable<SkillEffectDef> Flatten(IEnumerable<SkillEffectDef> effects)
        => effects.SelectMany(e => new[] { e }.Concat(Flatten(e.OnHit)).Concat(Flatten(e.OnWave)).Concat(Flatten(e.OnEnd)));

    private static string DamageText(SkillEffectDef e)
    {
        string kind = e.DamageKind switch { DamageKind.Physical => "ngoại công", DamageKind.Internal => "nội công", _ => "độc" };
        string element = e.Quang ? " hệ Quang" : e.Element is { } el && e.DamageKind != DamageKind.Poison ? $" {(el == ElementType.VoHe ? "vô hệ" : $"hệ {UiTextFormatter.Element(el)}")}" : "";
        string area = e.Shape switch
        {
            SkillShape.SelfCircle => $" trong {Num(System.Math.Round(e.Radius, 1))} m quanh boss",
            SkillShape.TargetCircle => $" trong vòng {Num(System.Math.Round(e.Radius, 1))} m",
            SkillShape.Cone => $" hình quạt dài {Num(System.Math.Round(e.Length, 1))} m phía trước",
            SkillShape.Line => $" theo đường thẳng dài {Num(System.Math.Round(e.Length, 1))} m",
            _ => " lên một mục tiêu",
        };
        return $"gây sát thương {kind}{element}{area}" + (e.Waves > 1 ? $", {e.Waves} đợt" : "");
    }
}
