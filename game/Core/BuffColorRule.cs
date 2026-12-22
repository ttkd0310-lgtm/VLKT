using System;
using System.Collections.Generic;
using System.Linq;

namespace VLKT.Core;

/// <summary>Màu RGB 8 bit, không phụ thuộc Godot (Presentation tự đổi sang Color).</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    public string Hex => $"{R:X2}{G:X2}{B:X2}";

    public static Rgb FromHex(string hex) => new(
        Convert.ToByte(hex.Substring(0, 2), 16), Convert.ToByte(hex.Substring(2, 2), 16), Convert.ToByte(hex.Substring(4, 2), 16));

    /// <summary>Pha từng kênh về <paramref name="to"/> theo tỉ lệ <paramref name="t"/>, làm tròn ra xa 0.</summary>
    public Rgb Lerp(Rgb to, double t) => new(Mix(R, to.R, t), Mix(G, to.G, t), Mix(B, to.B, t));

    private static byte Mix(byte a, byte b, double t) => (byte)Math.Round(a + (b - a) * t, MidpointRounding.AwayFromZero);
}

/// <summary>
/// Màu của hình buff: ngũ hành của chiêu sinh ra buff cho tông nền (ấn chân, viền thân, vật thể chính),
/// loại buff (<see cref="BuffMotif"/>) cho màu nhấn của hạt và chi tiết, pha một phần về tông nền để cùng một bộ.
/// Bảng màu theo docs/specs/vfx-buff-chu-dong.md mục 1.1.
/// </summary>
public static class BuffColorRule
{
    /// <summary>Tỉ lệ pha màu loại buff về tông nền ngũ hành (đặc tả: 30–40 %).</summary>
    public const double AccentBlendToElement = 0.35;

    /// <summary>Tông nền của ngũ hành (<c>Vfx.Element</c>); null khi không rõ ngũ hành.</summary>
    public static Rgb? ElementBase(string element) => element switch
    {
        "Kim" => Rgb.FromHex("FFD15C"),
        "Hoa" => Rgb.FromHex("FF5400"),
        "Thuy" => Rgb.FromHex("4CC9F0"),
        "Moc" => Rgb.FromHex("3CE66B"),
        "Tho" => Rgb.FromHex("E9C46A"),
        "Phong" => Rgb.FromHex("7FE3C8"),
        "Loi" => Rgb.FromHex("8338EC"),
        _ => null,
    };

    /// <summary>Màu nhấn sáng của ngũ hành (lõi lúc thành hình, mép tan); null khi không rõ ngũ hành.</summary>
    public static Rgb? ElementHighlight(string element) => element switch
    {
        "Kim" => Rgb.FromHex("FFF6D6"),
        "Hoa" => Rgb.FromHex("FFBD00"),
        "Thuy" => Rgb.FromHex("E0FBFC"),
        "Moc" => Rgb.FromHex("9D4EDD"),
        "Tho" => Rgb.FromHex("8338EC"),
        "Phong" => Rgb.FromHex("EFFFFA"),
        "Loi" => Rgb.FromHex("7FB8FF"),
        _ => null,
    };

    /// <summary>Màu gốc của từng loại buff / debuff (giữ quy ước quen mắt: hồi phục xanh lục, độc lục tím...).</summary>
    public static Rgb MotifColor(BuffMotif m) => Rgb.FromHex(m switch
    {
        BuffMotif.Power => "FF5A1F", BuffMotif.Guard => "FFC94A", BuffMotif.Swift => "3FE0C5",
        BuffMotif.Vital => "55E26A", BuffMotif.Spirit => "4A8DFF", BuffMotif.Precision => "FF4FB8",
        BuffMotif.Immune => "FFF0A0", BuffMotif.Fortune => "FFD23F", BuffMotif.Toxin => "9BD34A",
        BuffMotif.Stun => "FFE14A", BuffMotif.Root => "A5C23A", BuffMotif.Slow => "8FD3FF",
        BuffMotif.Seal => "A35CFF", BuffMotif.Confuse => "FF7AD9", BuffMotif.Wounded => "FF2A2A",
        BuffMotif.Knock => "F2F2F2", BuffMotif.Poison => "62F03A", BuffMotif.Burn => "FF7A1A",
        BuffMotif.Sunder => "FF3B30", BuffMotif.Weaken => "9A8CC8", BuffMotif.Curse => "8A3AE6",
        _ => "C8E0FF",
    });

    /// <summary>Năm màu ngũ hành theo vòng tương sinh Kim → Thủy → Mộc → Hỏa → Thổ (tông nền của từng hành).</summary>
    public static IReadOnlyList<Rgb> FiveElementRing { get; } =
        new[] { "Kim", "Thuy", "Moc", "Hoa", "Tho" }.Select(e => ElementBase(e)!.Value).ToArray();

    /// <summary>Màu nhấn: màu loại buff pha <see cref="AccentBlendToElement"/> về tông nền; không rõ ngũ hành thì giữ màu loại buff.</summary>
    public static Rgb Accent(BuffMotif motif, string element)
    {
        var m = MotifColor(motif);
        return ElementBase(element) is { } b ? m.Lerp(b, AccentBlendToElement) : m;
    }

    /// <summary>Tông nền của một buff: theo ngũ hành nếu biết, không thì theo loại buff.</summary>
    public static Rgb Base(BuffLook look) => look.BaseOverride ?? ElementBase(look.Element) ?? MotifColor(look.Motif);

    /// <summary>Màu nhấn sáng (lõi lúc thành hình, mép tan): ngoại lệ của chiêu, rồi ngũ hành, rồi màu loại buff.</summary>
    public static Rgb Highlight(BuffLook look) => look.HighlightOverride ?? ElementHighlight(look.Element) ?? MotifColor(look.Motif);

    /// <summary>Màu nhấn của một buff: màu loại buff pha về tông nền (kể cả tông nền ngoại lệ).</summary>
    public static Rgb Accent(BuffLook look)
    {
        var m = MotifColor(look.Motif);
        return look.BaseOverride is { } b ? m.Lerp(b, AccentBlendToElement) : Accent(look.Motif, look.Element);
    }

    /// <summary>Có tông nền riêng (ngũ hành hoặc ngoại lệ của chiêu), không chỉ màu loại buff.</summary>
    public static bool HasSectColour(BuffLook look) => look.BaseOverride != null || ElementBase(look.Element) != null;
}
