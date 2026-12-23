using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class AudioSettingsTests
{
    [Fact]
    public void SoundIsOnByDefault() => Assert.False(new AudioSettingsData().Muted);

    [Fact]
    public void OldFileIsUnmutedOnceAndKeepsVolumes()
    {
        var s = AudioSettingsData.Parse("""{"MasterVolume":0.6,"MusicVolume":0.5,"Muted":true,"MusicMuted":true}""");
        Assert.False(s.Muted);
        Assert.True(s.MusicMuted);
        Assert.Equal(0.6f, s.MasterVolume);
        Assert.Equal(0.5f, s.MusicVolume);
    }

    [Fact]
    public void PlayerChoiceToMuteIsRemembered()
    {
        var s = AudioSettingsData.Parse("""{"Muted":true}""");
        s.Muted = true;
        Assert.True(AudioSettingsData.Parse(s.ToJson()).Muted);
    }
}
