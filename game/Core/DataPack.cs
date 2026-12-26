using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

namespace VLKT.Core;

/// <summary>Gói dữ liệu .zip kèm trong bộ cài điện thoại: nhận biết bản mới và giải nén ra thư mục thường để game đọc.</summary>
public static class DataPack
{
    private const int TailBytes = 4 << 20;

    /// <summary>Dấu nhận biết nội dung: độ dài và mã băm phần đuôi, nơi zip ghi mục lục kèm CRC của từng file.</summary>
    public static string Stamp(Stream zip)
    {
        zip.Seek(-Math.Min(TailBytes, zip.Length), SeekOrigin.End);
        string stamp = $"{zip.Length}-{Convert.ToHexString(SHA256.HashData(zip))}";
        zip.Seek(0, SeekOrigin.Begin);
        return stamp;
    }

    public static bool IsInstalled(string targetDir, string stamp) =>
        File.Exists(StampFile(targetDir)) && File.ReadAllText(StampFile(targetDir)) == stamp;

    /// <summary>
    /// Thay toàn bộ <paramref name="targetDir"/> bằng nội dung gói. Dấu ghi sau cùng,
    /// nên tắt app giữa chừng thì lần sau làm lại từ đầu.
    /// </summary>
    public static void Install(Stream zip, string targetDir, string stamp, Action<float>? progress = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(targetDir))!);
        File.Delete(StampFile(targetDir));
        if (Directory.Exists(targetDir)) Directory.Delete(targetDir, true);
        string root = Path.GetFullPath(targetDir) + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(root);
        using var archive = new ZipArchive(zip, ZipArchiveMode.Read, leaveOpen: true);
        int done = 0;
        foreach (var entry in archive.Entries)
        {
            string path = Path.GetFullPath(Path.Combine(root, entry.FullName));
            if (!path.StartsWith(root, StringComparison.Ordinal)) throw new InvalidDataException($"Đường dẫn lạ trong gói: {entry.FullName}");
            if (entry.FullName.EndsWith('/')) Directory.CreateDirectory(path);
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                entry.ExtractToFile(path, overwrite: true);
            }
            progress?.Invoke(++done / (float)archive.Entries.Count);
        }
        File.WriteAllText(StampFile(targetDir), stamp);
    }

    private static string StampFile(string targetDir) => targetDir.TrimEnd('/', '\\') + ".stamp";
}
