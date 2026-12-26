using System;
using System.IO;
using System.IO.Compression;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class DataPackTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "vlkt-pack-" + Guid.NewGuid().ToString("N"));
    private string Target => Path.Combine(_dir, "raw");

    public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

    private static MemoryStream Zip(params (string name, string text)[] files)
    {
        var ms = new MemoryStream();
        using (var z = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (name, text) in files)
                using (var w = new StreamWriter(z.CreateEntry(name).Open())) w.Write(text);
        return ms;
    }

    [Fact]
    public void Install_WritesFilesAndRemembersPack()
    {
        var zip = Zip(("terrain.json", "{}"), ("models/a/b.glb", "glb"));
        string stamp = DataPack.Stamp(zip);
        Assert.False(DataPack.IsInstalled(Target, stamp));
        float last = 0;
        DataPack.Install(zip, Target, stamp, p => last = p);
        Assert.Equal("glb", File.ReadAllText(Path.Combine(Target, "models", "a", "b.glb")));
        Assert.Equal(1f, last);
        Assert.True(DataPack.IsInstalled(Target, stamp));
    }

    [Fact]
    public void Install_NewPackReplacesOldFiles()
    {
        var first = Zip(("old.json", "1"));
        DataPack.Install(first, Target, DataPack.Stamp(first));
        var second = Zip(("new.json", "2"));
        string stamp = DataPack.Stamp(second);
        Assert.False(DataPack.IsInstalled(Target, stamp));
        DataPack.Install(second, Target, stamp);
        Assert.False(File.Exists(Path.Combine(Target, "old.json")));
        Assert.True(File.Exists(Path.Combine(Target, "new.json")));
    }

    [Fact]
    public void Install_RejectsPathOutsideTarget_AndStaysUninstalled()
    {
        var zip = Zip(("../evil.txt", "x"));
        string stamp = DataPack.Stamp(zip);
        Assert.Throws<InvalidDataException>(() => DataPack.Install(zip, Target, stamp));
        Assert.False(File.Exists(Path.Combine(_dir, "evil.txt")));
        Assert.False(DataPack.IsInstalled(Target, stamp));
    }
}
