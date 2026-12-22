using System;
using System.Linq;
using VLKT.Core;

namespace VLKT.Net;

/// <summary>Bách Thú Trai, ngoại trang và Kỳ Trân Các: máy chủ kiểm tra điều kiện rồi gửi hình cho cả phòng qua snapshot.</summary>
public partial class CoopNetworkManager
{
    private double _tuLuyenAccum;

    private UiActionResult ActionNgoaiHinh(PlayerSession s, string op, string kindName, int id)
    {
        string key = "ngoai_hinh." + op;
        string msg;
        if (op == "clear") return new UiActionResult(NgoaiHinhRules.ClearOutfits(s.Progression, out msg), key, msg);
        if (op == "ride")
        {
            bool done = NgoaiHinhRules.ToggleRide(s.Progression, s.Entity, s.Inventory.Equipped.ContainsKey(EquipSlot.Mount), out msg);
            if (done) RefreshEntityModifiers(s);
            s.LookTokens = null;
            return new UiActionResult(done, key, msg);
        }
        if (!Enum.TryParse(kindName, out NgoaiHinhKind kind)) return new UiActionResult(false, key, "Không có loại ngoại hình này.");
        bool ok;
        if (op == "buy") ok = NgoaiHinhRules.Buy(s.Progression, kind, id, out msg);
        else
        {
            ok = NgoaiHinhRules.Toggle(s.Progression, s.Entity, kind, id, out msg);
            if (ok && kind == NgoaiHinhKind.ThuCuoi) RefreshEntityModifiers(s);
            if (ok && kind == NgoaiHinhKind.DongHanh && s.Companion == null && s.Progression.NgoaiHinh.Pet > 0)
                msg += " Hình này hiện khi đồng hành xuất chiến.";
        }
        s.LookTokens = null;
        return new UiActionResult(ok, key, msg);
    }

    private UiActionResult ActionKyTranCac(PlayerSession s, int id)
    {
        var res = KyTranCacRules.Buy(BuildRepeatableEnv(s), id, DateTimeOffset.UtcNow);
        if (res.Ok) OnAudioEvent?.Invoke("gold");
        return new UiActionResult(res.Ok, "ky_tran_cac", res.Message);
    }

    /// <summary>Thú của Trại Ngựa thay tốc chạy của thú đang trang bị (mỗi lúc chỉ cưỡi một con); đang xuống thú thì bỏ cả hai.</summary>
    private static void ApplyStableMount(PlayerSession s)
    {
        var mount = NgoaiHinhRules.ActiveMount(s.Progression, s.Entity);
        if (mount == null && !s.Progression.NgoaiHinh.Dismounted) return;
        if (s.Inventory.Equipped.TryGetValue(EquipSlot.Mount, out var worn))
            s.Entity.ExternalModifiers.RemoveAll(m => m.Stat == StatKey.TocChay && m.Source == $"equip:{worn.ItemId}");
        s.Entity.BaseStats.IsMounted = mount != null;
        if (mount != null) s.Entity.ExternalModifiers.Add(new StatModifier("mount", StatKey.TocChay, NgoaiHinhRules.RideSpeed(s.Entity, mount)));
    }

    /// <summary>
    /// Trường ngoại hình của dòng P và C trong snapshot. Snapshot chạy nhiều lần mỗi giây nên chỉ tính lại
    /// mỗi nửa giây (hoặc ngay sau khi đổi món).
    /// </summary>
    private static (string Player, string Pet) LookTokens(PlayerSession s)
    {
        ulong now = Godot.Time.GetTicksMsec();
        if (s.LookTokens is { } cached && now < s.LookExpiresAt) return cached;
        string? worn = s.Inventory.Equipped.TryGetValue(EquipSlot.Mount, out var mount) ? mount.ItemId : null;
        int pet = NgoaiHinhRules.PetOf(s.Progression);
        var fresh = (NgoaiHinhRules.LookOf(s.Progression, s.Entity, worn).Encode(), pet > 0 ? NgoaiHinhRules.PetUnitPrefix + pet : "");
        s.LookTokens = fresh;
        s.LookExpiresAt = now + 500;
        return fresh;
    }

    /// <summary>S7o: Tu Luyện Đơn chỉ trôi khi đang chơi.</summary>
    private void TickTuLuyen(double delta)
    {
        if ((_tuLuyenAccum += delta) < KyTranCacRules.TuLuyenTick) return;
        _tuLuyenAccum -= KyTranCacRules.TuLuyenTick;
        foreach (var s in Sessions.Values)
            if (KyTranCacRules.TickTuLuyen(s.Progression, KyTranCacRules.TuLuyenTick))
                SendSystemMsgToPeer(s.PeerId, "Tu Luyện Đơn đã hết hiệu lực.");
    }
}
