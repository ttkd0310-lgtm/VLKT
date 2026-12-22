namespace VLKT.Core;

public sealed record PotionRule(string Id, string Name, int Level, int Cs, bool Hp, int Amount, int Line);

// zzB/zzE: cooldown shared across ranks, potency captured on use, first tick after one second.
public sealed class PotionState
{
    public const double CooldownSeconds = 15;
    private sealed class Channel
    {
        public double Remaining;
        public double Amount;
        public int Ticks;
    }
    private readonly Channel _hp = new(), _mp = new();

    public double HpCooldownRemaining => _hp.Remaining;
    public double MpCooldownRemaining => _mp.Remaining;
    public double HpPendingTotal => _hp.Remaining > 0 ? _hp.Amount * Math.Max(0, 10 - _hp.Ticks) : 0;
    public double MpPendingTotal => _mp.Remaining > 0 ? _mp.Amount * Math.Max(0, 10 - _mp.Ticks) : 0;

    public string Use(CombatEntity owner, Inventory inventory, ItemInstance stack, PotionRule rule)
    {
        if (!owner.IsAlive || stack.ItemId != rule.Id || stack.Quantity <= 0 || !inventory.Bag.Contains(stack))
            return "Không thể dùng dược phẩm.";
        if (owner.Level < rule.Level || owner.ChuyenSinh < rule.Cs)
            return "Cấp độ không đủ để sử dụng dược phẩm!";
        var channel = rule.Hp ? _hp : _mp;
        if (channel.Remaining > 0) return "Dược phẩm đang trong thời gian giãn cách!";
        channel.Amount = rule.Amount * (1 + owner.GetEffectiveStats().HieuLucThuocPct);
        channel.Remaining = CooldownSeconds;
        channel.Ticks = 0;
        if (--stack.Quantity == 0) inventory.Bag.Remove(stack);
        return $"Đã dùng {rule.Name}.";
    }

    /// <summary>Phiên gương client: chỉ nhận thời gian giãn cách từ host để hiển thị, không tự hồi máu/nội lực.</summary>
    internal void MirrorCooldowns(double hpRemaining, double mpRemaining)
    {
        Mirror(_hp, hpRemaining);
        Mirror(_mp, mpRemaining);
        static void Mirror(Channel channel, double remaining)
        {
            channel.Remaining = remaining;
            channel.Amount = 0;
            channel.Ticks = 10;
        }
    }

    internal void Tick(CombatEntity owner, double dt)
    {
        if (dt <= 0 || !double.IsFinite(dt)) return;
        Advance(_hp, true);
        Advance(_mp, false);
        void Advance(Channel channel, bool hp)
        {
            if (channel.Remaining <= 0) return;
            channel.Remaining = Math.Max(0, channel.Remaining - dt);
            if (channel.Remaining < 1e-9) channel.Remaining = 0;
            if (!owner.IsAlive) channel.Ticks = 10;
            int due = Math.Min(10, (int)(CooldownSeconds - channel.Remaining + 1e-9));
            if (due <= channel.Ticks) return;
            var stats = owner.GetEffectiveStats();
            double gain = channel.Amount * (due - channel.Ticks);
            channel.Ticks = due;
            if (hp) owner.CurrentHp = Math.Min(stats.MaxHp, owner.CurrentHp + gain);
            else owner.CurrentMp = Math.Min(stats.MaxMp, owner.CurrentMp + gain);
        }
    }
}
