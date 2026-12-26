using System;
using System.IO;
using System.Threading.Tasks;
using Godot;
using VLKT.Core;
using FileAccess = Godot.FileAccess;

namespace VLKT.UI;

/// <summary>
/// Màn mở đầu trên điện thoại. Game đọc dữ liệu bằng đường dẫn file thường, còn trong APK mọi thứ nằm trong bộ cài,
/// nên lần đầu (và mỗi khi cài bản có dữ liệu mới) phải chép ra vùng riêng của app rồi mới vào Main.tscn.
/// </summary>
public partial class MobileBoot : Control
{
    /// <summary>
    /// Là file zip của data/raw. Mang đuôi .cfb vì Godot nén lại mọi file trong APK trừ vài đuôi đã nén sẵn,
    /// mà file bị nén thì Android phải giải cả gói vào bộ nhớ mới đọc được.
    /// </summary>
    private const string RawPack = "res://goi/data-raw.cfb";

    private readonly Label _text = new() { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
    private readonly ProgressBar _bar = new() { MaxValue = 1, CustomMinimumSize = new Vector2(700, 36) };
    private volatile float _progress;

    public override async void _Ready()
    {
        var bg = new ColorRect { Color = new Color(0.03f, 0.07f, 0.08f) };
        AddChild(bg);
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer();
        AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 24);
        _text.AddThemeFontSizeOverride("font_size", 34);
        _text.CustomMinimumSize = new Vector2(1200, 0);
        _bar.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        col.AddChild(_text);
        col.AddChild(_bar);
        center.AddChild(col);
        _text.Text = "Đang chuẩn bị dữ liệu.\nLần đầu mở game mất vài phút, các lần sau vào ngay.";

        try
        {
            await Task.Run(InstallAll);
            GetTree().ChangeSceneToFile("res://Main.tscn");
        }
        catch (Exception e)
        {
            GD.PushError($"[MobileBoot] {e}");
            _bar.Visible = false;
            _text.Text = e is IOException
                ? $"Không chép được dữ liệu, có thể máy hết chỗ trống. Hãy dọn bớt bộ nhớ rồi mở lại game.\n{e.Message}"
                : $"Không chuẩn bị được dữ liệu: {e.Message}";
        }
    }

    public override void _Process(double delta) => _bar.Value = _progress;

    private void InstallAll()
    {
        CopyDir("res://Content", ProjectPaths.ContentDir);
        // Bản iPhone: gói được chép thêm vào thư mục .app sau khi build nên không nằm trong res://.
        string pack = FileAccess.FileExists(RawPack) ? RawPack
            : Path.Combine(OS.GetExecutablePath().GetBaseDir(), RawPack["res://".Length..]);
        if (!FileAccess.FileExists(pack))
        {
            GD.PushWarning($"[MobileBoot] Bộ cài không kèm {RawPack}: chạy không có địa hình và model.");
            return;
        }
        using var zip = new BufferedStream(new GodotFileStream(pack), 1 << 20);
        string stamp = DataPack.Stamp(zip);
        if (DataPack.IsInstalled(ProjectPaths.RawDataDir, stamp)) return;
        DataPack.Install(zip, ProjectPaths.RawDataDir, stamp, p => _progress = p);
    }

    /// <summary>Content nhỏ (khoảng 7 MB) nên chép lại mỗi lần mở, khỏi lo còn sót bản cũ.</summary>
    private static void CopyDir(string from, string to)
    {
        if (Directory.Exists(to)) Directory.Delete(to, true);
        Directory.CreateDirectory(to);
        foreach (string name in DirAccess.GetFilesAt(from))
            if (name.EndsWith(".json")) File.WriteAllBytes(Path.Combine(to, name), FileAccess.GetFileAsBytes($"{from}/{name}"));
        foreach (string name in DirAccess.GetDirectoriesAt(from)) CopyDir($"{from}/{name}", Path.Combine(to, name));
    }

    /// <summary>Đọc file trong bộ cài như một luồng .NET để giải nén dần, không nạp cả gói vào bộ nhớ.</summary>
    private sealed class GodotFileStream(string path) : Stream
    {
        private readonly FileAccess _file = FileAccess.Open(path, FileAccess.ModeFlags.Read)
            ?? throw new IOException($"Không mở được {path}: {FileAccess.GetOpenError()}");

        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override long Length => (long)_file.GetLength();
        public override long Position { get => (long)_file.GetPosition(); set => _file.Seek((ulong)value); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            long n = Math.Min(count, Length - Position);
            if (n <= 0) return 0;
            byte[] data = _file.GetBuffer(n);
            data.CopyTo(buffer, offset);
            return data.Length;
        }

        public override long Seek(long offset, SeekOrigin origin) =>
            Position = origin switch { SeekOrigin.Begin => offset, SeekOrigin.Current => Position + offset, _ => Length + offset };

        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing) { if (disposing) _file.Dispose(); base.Dispose(disposing); }
    }
}
