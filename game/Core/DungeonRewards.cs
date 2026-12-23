namespace VLKT.Core;

public static class DungeonRewards
{
    // zKD counts the initial tier as 1. The runtime stores zero-based rebirths.
    public static int PartyCs(IEnumerable<int> members, int required) =>
        members.Where(cs => cs >= required).DefaultIfEmpty(required).Min();

    /// <summary>
    /// Giảm cấp phụ bản 1 hoặc 2 bậc cho lần mở kế tiếp (zKD, zK3...). Khi hạ quá mức sàn, map gốc trả về đúng
    /// số bậc giảm nếu số đó còn đạt sàn, không thì giữ nguyên cấp.
    /// </summary>
    public static int ReducedCs(int partyCs, int required, int reduction)
    {
        // Tàng Kiếm và Thái Hư đếm bậc chưa chuyển sinh là 1.
        int offset = required == 0 ? 1 : 0;
        int tier = partyCs + offset, floor = required + offset;
        if (reduction <= 0 || tier <= floor) return partyCs;
        if (tier - reduction >= floor) return tier - reduction - offset;
        return (reduction >= floor ? reduction : tier) - offset;
    }

    // Only the final required kill can roll SlG/SHL/SHi/Sie rewards. The final
    // Lương Sơn Bạc kill can be a wave mob even when the prize is on the boss table.
    public static DropRollResult RollKill(DungeonInstance run, IReadOnlyDictionary<string,DropTable> tables,
        DropTable table, bool boss, bool wave, Random rng, int players, string owner = "")
    {
        int cs = run.EffectiveChuyenSinh;
        var result = table.RollDetailed(0, rng, effectiveCs: cs, playerCount: players, dungeon: run, stageClear: false, owner: owner);
        if (run.CurrentStage is not { } stage || run.WaitingForNextStage || run.IsFailed || run.IsCompleted)
            return result;
        bool final = boss && run.RemainingBosses == 1 && run.RemainingWaveMobs == 0
            || wave && run.RemainingWaveMobs == 1 && run.RemainingBosses == 0;
        if (!final) return result;
        string source = stage.HasAnyBoss ? stage.DropTableId : stage.MobDropTableId;
        if (tables.TryGetValue(source, out var completion) && completion.Entries.Any(e => e.OnStageClear))
            result.Items.AddRange(completion.RollDetailed(0, rng, effectiveCs: cs, playerCount: players,
                dungeon: run, stageClear: true, owner: owner).Items);
        return result;
    }

    // Vpm grants these to the killer, independently of the shared ground roll.
    public static int? Manual(string unit, int playerCs, int dungeonCs)
    {
        var (tier, index) = unit switch
        {
            "n05X" => (1, 99),
            "n096" => (2, 100),
            "n090" => (3, 101),
            "n075" => (4, 102),
            "n07R" => (5, 103),
            "n081" => (6, 104),
            "n0BG" => (7, 268),
            "n0BS" => (8, 269),
            "n0DI" when dungeonCs >= 8 => (9, 399),
            "n0DT" => (10, 400),
            "n0FF" => (11, 481),
            "n0F3" => (12, 482),
            _ => (0, 0)
        };
        return playerCs < tier ? index : null;
    }

    public static void Give(Inventory inventory, string id, int quantity = 1)
    {
        inventory.PendingStageRewards[id] = checked(inventory.PendingStageRewards.GetValueOrDefault(id) + quantity);
        inventory.DeliverStageRewards();
    }

    // Vqq, lines 97724-97737. Exactly one reward per chest.
    public static string OpenNhatPhamChest(Inventory inventory, ProgressionState player, Random rng)
    {
        switch (rng.Next(1, 4))
        {
            case 1:
                int count = rng.Next(10, 16);
                Give(inventory, EquipmentEnhanceLogic.StoneThienThachId, count);
                return $"+{count} Thiên Thạch";
            case 2:
                inventory.Gold += 40;
                return "+40 Vàng";
            default:
                player.ChanKhi += 40000;
                return "+40.000 Chân Khí";
        }
    }
}
