using System;
using Godot;
using VLKT.Core;
using VLKT.UI;

namespace VLKT.World;

/// <summary>
/// Công tắc "Mở rộng": nội dung tự thiết kế, không có trong map gốc. Hiện gồm bố cục "thế giới liền mạch".
/// Người chơi chọn lúc mở phòng; tham số <c>-- the-gioi-lien-mach</c> bật sẵn để thử tự động. Mặc định là map gốc.
/// Đổi công tắc phải nạp lại cảnh chính, vì bố cục áp vào dữ liệu map lúc nạp.
/// </summary>
public static class SeamlessWorldSwitch
{
    private static bool? _enabled;

    /// <summary>Lần nạp dữ liệu map gần nhất hoặc sắp tới có nội dung mở rộng không.</summary>
    public static bool Enabled
    {
        get => _enabled ??= InitialChoice();
        set => _enabled = value;
    }

    /// <summary>Mở game bình thường thì theo lựa chọn đã lưu, đỡ phải nạp hai lần; chạy có tham số thì chỉ theo tham số.</summary>
    private static bool InitialChoice()
    {
        var args = OS.GetCmdlineUserArgs();
        return args.Length == 0 ? UiSettings.ReadExpansion() : Array.IndexOf(args, WorldLayout.Argument) >= 0;
    }

    /// <summary>Gọi trước khi nạp dữ liệu map.</summary>
    public static void Apply()
    {
        var wanted = Enabled ? WorldLayout.Expanded : null;
        if (WorldLayout.Active == wanted) return;
        WorldLayout.Active = wanted;
        GD.Print(wanted == null ? "[VLKT] Original world layout" : $"[VLKT] Seamless world layout: {wanted.Id} ({wanted.TilesX}x{wanted.TilesY})");
    }

    public static Vector2 Map(float x, float z)
    {
        var (mx, mz) = WorldLayout.Map(x, z);
        return new Vector2((float)mx, (float)mz);
    }
}
