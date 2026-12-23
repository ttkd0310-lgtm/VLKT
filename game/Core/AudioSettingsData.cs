using System.Text.Json;

namespace VLKT.Core;

/// <summary>Cấu hình âm thanh của người chơi, lưu trong user://vlkt_audio_settings.json.</summary>
public sealed class AudioSettingsData
{
    public const int CurrentVersion = 1;

    public float MasterVolume { get; set; } = 0.85f;
    public float MusicVolume { get; set; } = 0.45f;
    public float SfxVolume { get; set; } = 0.85f;
    public float UiVolume { get; set; } = 0.85f;
    // Bật/tắt bằng Ctrl+S hoặc ô "Tắt tiếng" trong Cài đặt (được lưu vào file cấu hình).
    public bool Muted { get; set; }
    public bool MusicMuted { get; set; }
    /// <summary>File cũ không có trường này (đọc ra 0).</summary>
    public int Version { get; set; }

    /// <summary>
    /// Đọc file đã lưu. Bản đầu tiên mặc định tắt tiếng và ghi luôn giá trị đó xuống máy, nên file chưa có phiên bản
    /// được bật tiếng lại một lần; từ đó về sau giữ đúng lựa chọn của người chơi.
    /// </summary>
    public static AudioSettingsData Parse(string json)
    {
        var loaded = JsonSerializer.Deserialize<AudioSettingsData>(json) ?? new AudioSettingsData();
        if (loaded.Version < CurrentVersion) loaded.Muted = false;
        loaded.Version = CurrentVersion;
        return loaded;
    }

    public string ToJson()
    {
        Version = CurrentVersion;
        return JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
    }
}
