using System.IO;
using Godot;

namespace VLKT;

/// <summary>
/// Đường dẫn dữ liệu ngoài project Godot, tính tương đối từ res:// (thư mục game/)
/// để dự án chạy được ở bất kỳ ổ/thư mục nào sau khi clone.
/// Trên điện thoại không có thư mục repo: <see cref="UI.MobileBoot"/> giải nén dữ liệu trong bộ cài ra vùng riêng của app.
/// </summary>
public static class ProjectPaths
{
    /// <summary>Chạy từ bộ cài điện thoại; tham số "goi-test" để thử cách nạp này trên PC.</summary>
    public static readonly bool Packed = OS.HasFeature("mobile") || System.Array.IndexOf(OS.GetCmdlineUserArgs(), "goi-test") >= 0;

    /// <summary>Thư mục gốc repo (cha của game/); trên điện thoại là vùng riêng của app.</summary>
    public static string RepoRoot { get; } = Packed
        ? Path.Combine(OS.GetUserDataDir(), "vlkt")
        : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), ".."));

    /// <summary>Dữ liệu game sinh sẵn (game/Content).</summary>
    public static string ContentDir => Packed ? Path.Combine(RepoRoot, "Content") : ProjectSettings.GlobalizePath("res://Content");

    /// <summary>Dữ liệu trích từ map gốc: &lt;repo&gt;/data/raw.</summary>
    public static string RawDataDir => Path.Combine(RepoRoot, "data", "raw");

    /// <summary>Thư mục save người chơi: &lt;repo&gt;/saves.</summary>
    public static string SaveRootDir => Path.Combine(RepoRoot, "saves");
}
