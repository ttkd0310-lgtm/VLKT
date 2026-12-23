using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace VLKT.Core;

/// <summary>Một chuỗi nhiệm vụ cốt truyện: EU[cS] (tên), lZ[cS] (số bước), mô tả bước (tooltip ability E4[cS]).</summary>
public sealed class StoryChainDef
{
    public string Name { get; set; } = "";
    public int Steps { get; set; }
    public int Level { get; set; }
    public string Npc { get; set; } = "";
    public string Location { get; set; } = "";
    public List<string> StepText { get; set; } = new();
}

/// <summary>Boss nhiệm vụ triệu hồi (iZqd, vqx0o...): CreateUnit tại tâm rect, biến toàn cục giữ unit, tự mất sau Seconds.</summary>
public sealed class StorySpawnDef
{
    public string Global { get; set; } = "";
    public string Unit { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    public double Facing { get; set; } = 270;
    public double Seconds { get; set; } = 300;
    public bool HidesNpcInRect { get; set; }
}

/// <summary>
/// story-quests.json (tools/extract/src/extract-story-quests.mjs): cây lệnh trích nguyên văn từ JASS
/// z_y (hội thoại NPC), zfx (hạ quái thường), zfw (hạ boss TAUREN). Game chạy lại cây này nên mọi điều kiện,
/// phần thưởng và thứ tự bước giữ đúng như bản gốc.
/// </summary>
public sealed class StoryQuestCatalog
{
    public Dictionary<int, StoryChainDef> Chains { get; } = new();
    public Dictionary<string, StorySpawnDef> Spawns { get; } = new();
    /// <summary>Boss chỉ do nhiệm vụ triệu hồi (JASS iZqd, vqx0o...: sống Seconds giây), không được đặt sẵn trên bản đồ.</summary>
    public bool IsQuestSummoned(string unitId) => Spawns.Values.Any(s => s.Unit == unitId);
    public JsonElement Talk { get; private set; }
    public JsonElement CreepKill { get; private set; }
    public JsonElement BossKill { get; private set; }
    /// <summary>Trigger vùng (Vvb) có z_k: bước "đi tới nơi".</summary>
    public List<StoryRegionDef> Regions { get; } = new();
    /// <summary>Mã quái mà zfw (hạ boss TAUREN) xét: game dùng để chạy zfw cho cả công trình như Tháp Canh / Kho Lương Thực.</summary>
    public HashSet<string> BossKillUnits { get; } = new();

    private Dictionary<(int Chain, int Step), StoryStepGoal>? _goals;
    /// <summary>(chuỗi, bước) → việc cần làm, suy ra từ cây lệnh (StoryObjectives.Build).</summary>
    public IReadOnlyDictionary<(int Chain, int Step), StoryStepGoal> Goals => _goals ??= StoryObjectives.Build(this);

    /// <summary>Chuỗi đếm cho danh hiệu Hoàng Kim (z_J): 1..7 và 18.</summary>
    public static readonly int[] HoangKimChains = { 1, 2, 3, 4, 5, 6, 7, 18 };

    public static StoryQuestCatalog Parse(string json)
    {
        var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var c = new StoryQuestCatalog
        {
            Talk = root.GetProperty("talk").Clone(),
            CreepKill = root.GetProperty("creepKill").Clone(),
            BossKill = root.GetProperty("bossKill").Clone(),
        };
        foreach (var p in root.GetProperty("chains").EnumerateObject())
            c.Chains[int.Parse(p.Name)] = p.Value.Deserialize<StoryChainDef>(opts)!;
        foreach (var p in root.GetProperty("spawns").EnumerateObject())
            c.Spawns[p.Name] = p.Value.Deserialize<StorySpawnDef>(opts)!;
        if (root.TryGetProperty("regions", out var regs))
            foreach (var r in regs.EnumerateArray())
            {
                var def = r.Deserialize<StoryRegionDef>(opts)!;
                def.Body = r.GetProperty("body").Clone();
                c.Regions.Add(def);
            }
        CollectLw(c.BossKill, c.BossKillUnits);
        return c;
    }

    private static void CollectLw(JsonElement e, HashSet<string> into)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.Array: foreach (var x in e.EnumerateArray()) CollectLw(x, into); break;
            case JsonValueKind.Object:
                if (e.TryGetProperty("k", out var k) && k.GetString() == "bin" && e.GetProperty("l") is var l
                    && l.TryGetProperty("n", out var n) && n.GetString() == "lw" && e.GetProperty("r").TryGetProperty("v", out var v)
                    && e.GetProperty("r").GetProperty("k").GetString() == "raw")
                    into.Add(v.GetString()!);
                foreach (var p in e.EnumerateObject()) CollectLw(p.Value, into);
                break;
        }
    }

    public int MaxStep(int chain) => Chains.TryGetValue(chain, out var d) ? d.Steps : 0;
}

/// <summary>Bảng lY (bước), E9 / m8 (bộ đếm) theo chuỗi. Chuỗi 15 (Tân Thủ) nằm ở RepeatableQuestState như trước.</summary>
public sealed class StoryQuestState
{
    public Dictionary<int, int> Step { get; set; } = new();
    public Dictionary<int, int> Count { get; set; } = new();
    public Dictionary<int, int> Count2 { get; set; } = new();
}

/// <summary>Phần thế giới mà cây lệnh cần: triệu hồi boss, kiểm tra boss còn sống, rơi vật phẩm nhiệm vụ.</summary>
public sealed class StoryWorld
{
    public Func<string, bool> Spawn { get; init; } = _ => false;
    public Func<string, bool> SpawnAlive { get; init; } = _ => false;
    /// <summary>Rơi vật phẩm JASS (chỉ số, số lượng) tại chỗ quái chết, chỉ người hạ nhặt được (SetItemUserData).</summary>
    public Action<int, int> Drop { get; init; } = (_, _) => { };
    /// <summary>Nhận diện boss: hàm zfw chỉ chạy cho quái TAUREN.</summary>
    public bool KilledIsBoss { get; init; }
}

public static class StoryQuestRules
{
    public static int GetStep(RepeatableQuestEnv env, int chain) => GetStep(env.Prog, chain);

    public static int GetStep(ProgressionState p, int chain) => chain == 15
        ? p.Repeatable.TanThuStage
        : p.Story.Step.GetValueOrDefault(chain);

    private static void SetStep(RepeatableQuestEnv env, int chain, int v)
    {
        if (chain == 15) env.State.TanThuStage = v; else env.Prog.Story.Step[chain] = v;
    }

    private static int GetTab(RepeatableQuestEnv env, string tab, int chain) => tab switch
    {
        "lY" => GetStep(env, chain),
        "E9" => chain == 15 ? env.State.TanThuRabbits : env.Prog.Story.Count.GetValueOrDefault(chain),
        "m8" => env.Prog.Story.Count2.GetValueOrDefault(chain),
        _ => 0,
    };

    private static void SetTab(RepeatableQuestEnv env, string tab, int chain, int v)
    {
        switch (tab)
        {
            case "lY": SetStep(env, chain, v); break;
            case "E9": if (chain == 15) env.State.TanThuRabbits = v; else env.Prog.Story.Count[chain] = v; break;
            case "m8": env.Prog.Story.Count2[chain] = v; break;
        }
    }

    /// <summary>lZ (JASS 87439): số bước mỗi chuỗi.</summary>
    public static readonly IReadOnlyDictionary<int, int> Lz = new Dictionary<int, int>
    {
        [1] = 30, [2] = 51, [3] = 14, [4] = 25, [5] = 31, [6] = 50, [7] = 18, [8] = 5, [9] = 3,
        [10] = 2, [11] = 2, [12] = 2, [13] = 2, [14] = 2, [15] = 11, [18] = 76,
    };

    /// <summary>z_J: số chuỗi 1..7, 18 đã xong (lY == lZ).</summary>
    public static int HoangKimDone(ProgressionState prog) =>
        StoryQuestCatalog.HoangKimChains.Count(c => prog.Story.Step.GetValueOrDefault(c) == Lz[c]);

    /// <summary>z_y: người chơi chọn "Nhiệm Vụ" ở NPC. Ok = có ít nhất một thay đổi (bước, vật phẩm, thông điệp).</summary>
    public static RepeatableResult Talk(StoryQuestCatalog cat, RepeatableQuestEnv env, StoryWorld world, string npcUnitId) =>
        Run(cat, env, world, cat.Talk, npcUnitId);

    /// <summary>Vbf → zfw (boss TAUREN) hoặc Vbu → zfx (quái thường) khi người chơi hạ quái.</summary>
    /// <remarks>
    /// zfw chỉ xét quái TAUREN. Game không giữ phân loại TAUREN; quái có boss stats (IsBoss) hoặc là đích của zfw
    /// (Tháp Canh n037, Kho Lương Thực n038: công trình, không có boss stats) thì chạy zfw.
    /// </remarks>
    public static RepeatableResult OnKill(StoryQuestCatalog cat, RepeatableQuestEnv env, StoryWorld world, string unitId) =>
        Run(cat, env, world, world.KilledIsBoss || cat.BossKillUnits.Contains(unitId) ? cat.BossKill : cat.CreepKill, unitId);

    /// <summary>Trigger vùng (uXu6, iecnq, wMmr, souma): nhân vật đứng trong rect khi đang ở đúng bước.</summary>
    public static RepeatableResult OnEnterRegion(StoryQuestCatalog cat, RepeatableQuestEnv env, StoryWorld world, double wx, double wz)
    {
        bool any = false;
        int before = env.Lines.Count;
        foreach (var r in cat.Regions)
        {
            if (GetStep(env, r.Chain) != r.Step || !r.ContainsWorld(wx, wz)) continue;
            var x = new Exec(cat, env, world, "");
            try { x.Block(r.Body); } catch (ReturnSignal) { }
            any |= x.Changed;
        }
        return env.Done(any || env.Lines.Count > before);
    }

    /// <summary>
    /// zKY (JASS 99040): hạ Gia Luật Hạo Thiên, đại phá Thiên Môn Trận khi Thiên Môn Trận đang ở bước 24:
    /// 6 Kinh Mạch Đồng Nhân ($18C), 1500 kinh nghiệm, sang bước, +3 điểm Kinh Mạch (VaT).
    /// </summary>
    public static RepeatableResult ThienMonTranCleared(StoryQuestCatalog cat, RepeatableQuestEnv env)
    {
        if (GetStep(env, 4) != 24) return env.Done(false);
        env.GiveItem(0x18C, 6);
        env.GiveExp(0x5DC);
        Advance(cat, env, 4);
        env.Prog.AddKinhMachPoints(3);
        return env.Done(true);
    }

    private static RepeatableResult Run(StoryQuestCatalog cat, RepeatableQuestEnv env, StoryWorld world, JsonElement body, string unit)
    {
        var x = new Exec(cat, env, world, unit);
        int before = env.Lines.Count;
        try { x.Block(body); }
        catch (ReturnSignal) { }
        return env.Done(x.Changed || env.Lines.Count > before);
    }

    /// <summary>z_k: sang bước kế, thông báo mô tả bước, thưởng bạc (×1.3) và 100 danh vọng theo bảng lx của JASS.</summary>
    public static void Advance(StoryQuestCatalog cat, RepeatableQuestEnv env, int chain)
    {
        int ei = GetStep(env, chain);
        cat.Chains.TryGetValue(chain, out var def);
        env.Say($"Cập nhật nhiệm vụ {def?.Name ?? chain.ToString()}");
        if (def != null && ei < def.StepText.Count && def.StepText[ei] != "") env.Say(StripColor(def.StepText[ei]));
        int v = ei + 1;
        SetStep(env, chain, v);
        long lx = StepSilver(chain, v);
        env.GiveBac((long)(lx * 1.3));
        env.GiveDanhVong(100);
        env.Say($"Bạn nhận được {lx} bạc");
    }

    /// <summary>Bảng lx trong z_k (v = bước sau khi tăng).</summary>
    public static long StepSilver(int chain, int v)
    {
        const long Fh = RepeatableQuestConst.Fh;
        return chain switch
        {
            1 or 2 or 3 => Fh + 100 * v,
            4 => 2 * Fh - 500 + 200 * v,
            5 => 2 * Fh - 500 + 150 * v,
            6 => 3 * Fh + 120 * v,
            7 or 18 => 2 * Fh + 200 * v,
            8 or 9 => 2 * Fh,
            10 => 3 * Fh,
            11 => 5 * Fh,
            12 => 8 * Fh,
            13 => 12 * Fh,
            14 => 16 * Fh,
            15 => Fh,
            _ => 0,
        };
    }

    /// <summary>z_t: thưởng tài nguyên nhánh khi xong Tân Thủ (B2 4: +600 bao tên, 9: +150 Cơ Quan, 13: +300 Cổ loại 1).</summary>
    public static void BranchSupply(RepeatableQuestEnv env, int b2)
    {
        switch (b2)
        {
            case 4: env.Inv.AddItem("orig_12_bao_ten", 0x258 * 2 / 2); break;
            case 9: env.Inv.AddItem(DuongMonSupply.CoQuanItem, 0x96 * 3 / 3); break;
            case 13: env.Prog.CoMau.Add((CoKind)1, 0x12C); break;
        }
    }

    public static string StripColor(string s)
    {
        var sb = new System.Text.StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '|' && i + 1 < s.Length)
            {
                char n = char.ToLowerInvariant(s[i + 1]);
                if (n == 'c' && i + 9 < s.Length) { i += 9; continue; }
                if (n == 'r') { i += 1; continue; }
                if (n == 'n') { sb.Append('\n'); i += 1; continue; }
            }
            sb.Append(s[i]);
        }
        return sb.ToString();
    }

    private sealed class ReturnSignal : Exception { }

    /// <summary>Vật phẩm JASS vừa tạo (VN4 / zok / zo5 / zNT) trước khi trao cho nhân vật.</summary>
    private sealed record ItemToken(int Index, int Count);

    private sealed class Exec
    {
        private readonly StoryQuestCatalog _cat;
        private readonly RepeatableQuestEnv _env;
        private readonly StoryWorld _world;
        private readonly string _unit;
        private object? _eg;
        public bool Changed;

        public Exec(StoryQuestCatalog cat, RepeatableQuestEnv env, StoryWorld world, string unit)
        {
            _cat = cat; _env = env; _world = world; _unit = unit;
        }

        public void Block(JsonElement list)
        {
            foreach (var st in list.EnumerateArray()) Stmt(st);
        }

        private void Stmt(JsonElement s)
        {
            switch (s.GetProperty("t").GetString())
            {
                case "if":
                    foreach (var br in s.GetProperty("br").EnumerateArray())
                        if (Truthy(Eval(br.GetProperty("c")))) { Block(br.GetProperty("b")); return; }
                    if (s.TryGetProperty("els", out var els)) Block(els);
                    break;
                case "save":
                    SetTab(_env, s.GetProperty("tab").GetString()!, (int)Num(Eval(s.GetProperty("i"))), (int)Num(Eval(s.GetProperty("v"))));
                    Changed = true;
                    break;
                case "set":
                    if (s.GetProperty("v").GetString() == "EG") _eg = Eval(s.GetProperty("e"));
                    else Eval(s.GetProperty("e"));
                    break;
                case "call":
                    Call(s.GetProperty("f").GetString()!, s.GetProperty("a"));
                    break;
                case "return":
                    throw new ReturnSignal();
            }
        }

        private int B2 => KinhMachCatalog.ResolveWc3SectIndex(_env.Hero.SectId, _env.Hero.Branch);

        private void Call(string f, JsonElement a)
        {
            JsonElement Arg(int i) => a[i];
            switch (f)
            {
                case "z_k": Advance(_cat, _env, (int)Num(Eval(Arg(2)))); Changed = true; return;
                case "Vs8": _env.GiveExp((long)Num(Eval(Arg(1)))); Changed = true; return;
                case "V5k":
                case "Vf8": _env.Say(StripColor(Str(Eval(Arg(1))))); return;
                case "z_3": GiveToken(new ItemToken((int)Num(Eval(Arg(1))), 1)); return;
                case "Vpm": GiveToken(new ItemToken((int)Num(Eval(Arg(1))), (int)Num(Eval(Arg(2))))); return;
                case "VNe": if (Eval(Arg(2)) is ItemToken t) GiveToken(t); return;
                case "VaT": _env.Prog.AddKinhMachPoints(3); Changed = true; return;   // jx6v2: w2[24]+1 → +3 điểm Kinh Mạch
                case "z_t": BranchSupply(_env, B2); Changed = true; return;
                case "z_I": TanThuRules.GrantFinalReward(_env); Changed = true; return;
                case "zNK": return; // tự nhặt bằng thú cưng (XVyG): vật phẩm đã rơi cho người hạ
            }
            if (_cat.Spawns.ContainsKey(f)) { if (_world.Spawn(f)) Changed = true; return; }
            Func(f, a);
        }

        private void GiveToken(ItemToken t)
        {
            if (!_env.GiveItem(t.Index, Math.Max(1, t.Count)))
                System.Diagnostics.Trace.TraceWarning($"[Story] thiếu vật phẩm JASS {t.Index}");
            Changed = true;
        }

        private object? Eval(JsonElement e)
        {
            switch (e.GetProperty("k").GetString())
            {
                case "int": return e.GetProperty("v").GetInt64();
                case "real": return e.GetProperty("v").GetDouble();
                case "str": return e.GetProperty("v").GetString();
                case "raw": return e.GetProperty("v").GetString();
                case "bool": return e.GetProperty("v").GetBoolean();
                case "null": return null;
                case "not": return !Truthy(Eval(e.GetProperty("e")));
                case "neg": return Eval(e.GetProperty("e")) is double d ? -d : -Num(Eval(e.GetProperty("e")));
                case "and": return Truthy(Eval(e.GetProperty("l"))) && Truthy(Eval(e.GetProperty("r")));
                case "or": return Truthy(Eval(e.GetProperty("l"))) || Truthy(Eval(e.GetProperty("r")));
                case "q": return (long)GetTab(_env, e.GetProperty("tab").GetString()!, (int)Num(Eval(e.GetProperty("i"))));
                case "var": return Var(e.GetProperty("n").GetString()!);
                case "idx": return Index(e.GetProperty("n").GetString()!);
                case "bin": return Bin(e.GetProperty("op").GetString()!, Eval(e.GetProperty("l")), Eval(e.GetProperty("r")));
                case "call": return Func(e.GetProperty("f").GetString()!, e.GetProperty("a"));
            }
            throw new InvalidOperationException("story: biểu thức lạ " + e.GetRawText());
        }

        private object? Var(string n) => n switch
        {
            "lk" => 1L,
            "Fh" => (long)RepeatableQuestConst.Fh,
            "qp" => 1_000_000L,            // qp = 5·VON, VON = 200000 (verify-quest-init)
            "Szw" or "lw" => _unit,
            "EG" => _eg,
            "lC" => "player",
            "c7" or "cZ" => 0.0,
            "du" or "dl" => 0L,
            _ when _cat.Spawns.Values.FirstOrDefault(s => s.Global == n) is { } sp => _world.SpawnAlive(sp.Global) ? "unit" : null,
            _ => throw new InvalidOperationException("story: biến lạ " + n),
        };

        private object? Index(string n) => n switch
        {
            "Cc" => (long)_env.Hero.Level,
            "CF" => (long)_env.Hero.ChuyenSinh,
            // dP < 40 (hành trang vật phẩm) / mN < 16 (hành trang trang bị): game dùng một túi chung.
            "dP" => _env.HasFreeSlot ? 0L : 40L,
            "mN" => _env.HasFreeSlot ? 0L : 16L,
            "lb" or "cE" or "dT" => "handle",
            "df" => 0L,
            _ => throw new InvalidOperationException("story: mảng lạ " + n),
        };

        private object? Func(string f, JsonElement a)
        {
            object? A(int i) => Eval(a[i]);
            switch (f)
            {
                case "I2S": return Num(A(0)).ToString();
                case "VpV":   // có ≥ n vật phẩm thì trừ luôn (psga9 → VpO)
                {
                    int idx = (int)Num(A(1)), n = (int)Num(A(2));
                    if (_env.CountItem(idx) < n) return false;
                    _env.TakeItem(idx, n); Changed = true; return true;
                }
                case "Vpz":   // qgrw: đủ cả hai (chỉ số 0 = bỏ qua) thì trừ cả hai
                {
                    int i1 = (int)Num(A(1)), n1 = (int)Num(A(2)), i2 = (int)Num(A(3)), n2 = (int)Num(A(4));
                    bool ok1 = i1 == 0 || _env.CountItem(i1) >= n1, ok2 = i2 == 0 || _env.CountItem(i2) >= n2;
                    if (!ok1 || !ok2) return false;
                    if (i1 != 0) _env.TakeItem(i1, n1);
                    if (i2 != 0) _env.TakeItem(i2, n2);
                    Changed = true; return true;
                }
                case "zo5":   // GetRandomReal(0,100) <= m6 → rơi 1 cái
                {
                    int idx = (int)Num(A(0)); double m6 = Num(A(3));
                    if (_env.Rng.NextDouble() * 100 > m6) return null;
                    _world.Drop(idx, 1); Changed = true; return new ItemToken(idx, 1);
                }
                case "zNT":
                {
                    int idx = (int)Num(A(0)), n = Math.Max(1, (int)Num(A(3)));
                    if (idx <= 0) return null;
                    _world.Drop(idx, n); Changed = true; return new ItemToken(idx, n);
                }
                case "VN4": return new ItemToken((int)Num(A(0)), Math.Max(1, (int)Num(A(3))));
                case "zok": return new ItemToken((int)Num(A(0)), 1);
                case "z_U": return (long)TanThuRules.StarterWeapon(B2);
                case "GetRandomReal": { double lo = Num(A(0)), hi = Num(A(1)); return lo + _env.Rng.NextDouble() * (hi - lo); }
                case "GetUnitX": case "GetUnitY": case "GetRectCenterX": case "GetRectCenterY": return 0.0;
                case "GetUnitAbilityLevel": return 0L;
            }
            throw new InvalidOperationException("story: hàm lạ " + f);
        }

        private static object? Bin(string op, object? l, object? r)
        {
            if (op is "==" or "!=")
            {
                bool eq = l is null || r is null || l is string || r is string
                    ? Equals(l, r)
                    : Math.Abs(Num(l) - Num(r)) < 1e-9;
                return op == "==" ? eq : !eq;
            }
            if (op == "+" && (l is string || r is string)) return Str(l) + Str(r);
            if (op is ">" or "<" or ">=" or "<=")
            {
                double a = Num(l), b = Num(r);
                return op switch { ">" => a > b, "<" => a < b, ">=" => a >= b, _ => a <= b };
            }
            if (l is long x && r is long y)
                return op switch { "+" => x + y, "-" => x - y, "*" => x * y, "/" => y == 0 ? 0L : x / y, _ => throw new InvalidOperationException(op) };
            double p = Num(l), q = Num(r);
            return op switch { "+" => p + q, "-" => p - q, "*" => p * q, "/" => q == 0 ? 0.0 : p / q, _ => throw new InvalidOperationException(op) };
        }

        private static double Num(object? v) => v switch
        {
            long l => l,
            double d => d,
            int i => i,
            bool b => b ? 1 : 0,
            _ => 0,
        };

        private static string Str(object? v) => v switch { null => "", string s => s, double d => d.ToString("0.###"), _ => v.ToString() ?? "" };

        private static bool Truthy(object? v) => v switch { bool b => b, null => false, long l => l != 0, double d => d != 0, _ => true };
    }
}
