using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;
using VLKT.Core;

namespace VLKT.Presentation;

/// <summary>
/// Hệ thống âm thanh đầy đủ bám sát VLKT gốc (VLKT v2.396.w3x + VLKT23_Data_Pack + WC3 CASC):
/// - Nhạc nền BGM (VLKTMusic.mp3) phát lặp vô hạn giống PlayMusic("VLKT_Data\\VLKTMusic.mp3")
/// - 115 âm thanh kỹ năng MP3 gốc:
///   + 3D gắn vào vị trí thi triển / trúng đích với suy hao khoảng cách chuẩn hàm V5Z (min 600/64≈9.4m, cutoff 3000/64≈47m)
///   + Hỗ trợ kỹ năng 2 pha (CastSound *1.mp3 + ImpactSound *2.mp3)
///   + Hỗ trợ 14 kỹ năng cầm khúc / vận công 2D có thể ngắt theo caster (StopSound)
/// - Âm thanh UI & đánh thường chuẩn WC3 (InterfaceError, PickUpItem, ReceiveGold, QuestCompleted, MetalSlice/WoodBash)
/// - Audio buses (Master / Music / SFX / UI) + lưu cấu hình người dùng.
/// </summary>
public partial class AudioManager : Node
{
    public const string BusMaster = "Master";
    public const string BusMusic = "Music";
    public const string BusSfx = "SFX";
    public const string BusUi = "UI";

    // Chuẩn JASS V5Z: SetSoundDistances(F6, 600, 10000), SetSoundDistanceCutoff(F6, 3000), tỷ lệ 64 WC3 unit = 1m Godot
    private const float Wc3MinDistMeters = 600f / 64f;     // ~9.375m
    private const float Wc3CutoffMeters = 3000f / 64f;     // ~46.875m
    private const int Sfx3DPoolSize = 24;
    private const int UiPoolSize = 6;
    private const string SettingsUserPath = "user://vlkt_audio_settings.json";

    private static readonly string[] MeleeMetalFiles =
    {
        "combat/metal_slice_1.wav",
        "combat/metal_slice_2.wav",
        "combat/metal_slice_3.wav",
        "combat/metal_med_1.wav",
        "combat/metal_med_2.wav"
    };

    private static readonly string[] MeleeWoodFiles =
    {
        "combat/wood_bash_1.wav",
        "combat/wood_bash_2.wav"
    };

    private static readonly string[] MeleeBashFiles =
    {
        "combat/metal_bash_1.wav",
        "combat/rock_bash_1.wav"
    };

    private readonly Dictionary<string, AudioStream?> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<AudioStreamPlayer3D> _sfx3DPool = new();
    private readonly List<AudioStreamPlayer> _uiPool = new();
    private readonly Dictionary<string, AudioStreamPlayer> _channelPlayers = new();
    private readonly HashSet<int> _impactPlayedCastIds = new();
    private readonly Random _rng = new();

    private AudioStreamPlayer _bgmPlayer = null!;
    private string _audioRootDir = "";
    private Dictionary<string, SkillDefinition> _skills = new();
    private Func<float, float, float> _sampleHeight = (_, _) => 0f;
    private int _sfx3DCursor;
    private int _uiCursor;
    private bool _isHeadless;
    private bool _bgmStarted;

    public AudioSettingsData Settings { get; private set; } = new();
    /// <summary>Báo trạng thái tắt tiếng vừa đổi, để bảng Cài đặt khớp với phím tắt Ctrl+S.</summary>
    public event Action<bool>? MutedChanged;
    public int CachedStreamCount => _cache.Count;

    public override void _Ready()
    {
        _isHeadless = DisplayServer.GetName().Equals("headless", StringComparison.OrdinalIgnoreCase);
        EnsureBuses();
        LoadSettings();
        ApplyBusVolumes();

        _bgmPlayer = new AudioStreamPlayer
        {
            Name = "BgmPlayer",
            Bus = BusMusic,
            VolumeDb = -6f
        };
        AddChild(_bgmPlayer);

        for (int i = 0; i < Sfx3DPoolSize; i++)
        {
            var p = new AudioStreamPlayer3D
            {
                Name = $"Sfx3D_{i}",
                Bus = BusSfx,
                UnitSize = Wc3MinDistMeters,
                MaxDistance = Wc3CutoffMeters,
                AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance,
                MaxDb = 0f
            };
            AddChild(p);
            _sfx3DPool.Add(p);
        }

        for (int i = 0; i < UiPoolSize; i++)
        {
            var p = new AudioStreamPlayer
            {
                Name = $"UiSfx_{i}",
                Bus = BusUi
            };
            AddChild(p);
            _uiPool.Add(p);
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey key && key.Pressed && !key.Echo && key.CtrlPressed)
        {
            if (key.Keycode == Key.M)
            {
                ToggleMusicMute();
                GetViewport().SetInputAsHandled();
            }
            else if (key.Keycode == Key.S)
            {
                SetMuted(!IsMuted);
                GetViewport().SetInputAsHandled();
            }
        }
    }

    /// <summary>Khởi tạo đường dẫn data/raw/audio, bảng kỹ năng và hàm lấy độ cao địa hình.</summary>
    public void Setup(string rawDataDir, Dictionary<string, SkillDefinition> skills, Func<float, float, float> sampleHeight)
    {
        _audioRootDir = Path.Combine(rawDataDir, "audio");
        _skills = skills;
        _sampleHeight = sampleHeight;
        StartBgm();
    }

    public void StartBgm(string relPath = "music/VLKTMusic.mp3")
    {
        if (_isHeadless || _bgmStarted || string.IsNullOrEmpty(_audioRootDir)) return;
        var stream = LoadStream(relPath, loop: true);
        if (stream == null) return;
        _bgmPlayer.Stream = stream;
        _bgmPlayer.VolumeDb = -36f;
        _bgmPlayer.Play();
        _bgmStarted = true;

        var tw = CreateTween();
        tw.TweenProperty(_bgmPlayer, "volume_db", -4f, 1.6f);
    }

    public void StopBgm()
    {
        if (_bgmPlayer != null && _bgmPlayer.Playing) _bgmPlayer.Stop();
        _bgmStarted = false;
    }

    /// <summary>Nhận sự kiện chiến đấu chi tiết (cast/hit/buff/trap/summon) để phát đúng âm thanh MP3 gốc.</summary>
    public void OnCombatEvent(string kind, string json)
    {
        if (_isHeadless || string.IsNullOrEmpty(_audioRootDir)) return;
        try
        {
            switch (kind)
            {
                case CombatNetEvents.Cast:
                {
                    var dto = CombatNetEvents.Deserialize<CastEventDto>(json);
                    if (dto != null) HandleSkillCast(dto);
                    break;
                }
                case CombatNetEvents.Hit:
                {
                    var dto = CombatNetEvents.Deserialize<HitEventDto>(json);
                    if (dto != null && !dto.GroundWarning) HandleSkillHit(dto);
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[AudioManager] OnCombatEvent({kind}) error: {ex.Message}");
        }
    }

    private void HandleSkillCast(CastEventDto dto)
    {
        if (!_skills.TryGetValue(dto.SkillId, out var skill)) return;
        var audio = skill.Audio;
        float volDb = LinearToDbClamped((float)(audio.Volume <= 0 ? 1.0 : audio.Volume));

        if (!string.IsNullOrEmpty(audio.CastSound))
        {
            if (audio.IsChannel2D)
            {
                PlayChannel2D(dto.CasterId, audio.CastSound, volDb);
            }
            else
            {
                Play3D(audio.CastSound, (float)dto.Ox, (float)dto.Oz, volDb, pitchScale: 1.0f);
            }
        }
        else if (string.IsNullOrEmpty(audio.ImpactSound))
        {
            // Kỹ năng không có file MP3 riêng trong map gốc -> phát âm thanh WC3 phù hợp theo loại chiêu
            string fallback = PickFallbackSkillSound(skill);
            Play3D(fallback, (float)dto.Ox, (float)dto.Oz, volDb - 4f, pitchScale: 0.95f + (float)_rng.NextDouble() * 0.1f);
        }

        // Dọn bộ nhớ CastId cũ
        if (_impactPlayedCastIds.Count > 256) _impactPlayedCastIds.Clear();
    }

    private void HandleSkillHit(HitEventDto dto)
    {
        if (!_skills.TryGetValue(dto.SkillId, out var skill)) return;
        var audio = skill.Audio;
        if (string.IsNullOrEmpty(audio.ImpactSound)) return;

        // Kỹ năng 2 pha (*1.mp3 lúc xuất chiêu, *2.mp3 lúc phát nổ/trúng đợt đầu)
        if (_impactPlayedCastIds.Add(dto.CastId))
        {
            float volDb = LinearToDbClamped((float)(audio.Volume <= 0 ? 1.0 : audio.Volume));
            Play3D(audio.ImpactSound, (float)dto.X, (float)dto.Z, volDb, pitchScale: 1.0f);
        }
    }

    /// <summary>Phát âm thanh 2D có thể ngắt theo caster (đúng với 14 kỹ năng cầm khúc / vận công trong JASS).</summary>
    public void PlayChannel2D(string casterId, string relPath, float volumeDb = 0f)
    {
        if (_isHeadless) return;
        StopChannel(casterId);
        var stream = LoadStream(relPath, loop: false);
        if (stream == null) return;

        var player = new AudioStreamPlayer
        {
            Name = $"Chan_{casterId}",
            Bus = BusSfx,
            Stream = stream,
            VolumeDb = volumeDb
        };
        AddChild(player);
        _channelPlayers[casterId] = player;
        player.Finished += () =>
        {
            if (_channelPlayers.TryGetValue(casterId, out var cur) && cur == player)
                _channelPlayers.Remove(casterId);
            if (GodotObject.IsInstanceValid(player)) player.QueueFree();
        };
        player.Play();
    }

    /// <summary>Ngắt âm thanh cầm khúc / vận công 2D của một caster (tương đương StopSound trong JASS).</summary>
    public void StopChannel(string casterId)
    {
        if (_channelPlayers.TryGetValue(casterId, out var existing))
        {
            _channelPlayers.Remove(casterId);
            if (GodotObject.IsInstanceValid(existing))
            {
                existing.Stop();
                existing.QueueFree();
            }
        }
    }

    /// <summary>Phát âm thanh 3D tại tọa độ thế giới (x, z), suy hao khoảng cách theo chuẩn V5Z của WC3.</summary>
    public void Play3D(string relPath, float x, float z, float volumeDb = 0f, float pitchScale = 1.0f)
    {
        if (_isHeadless || _sfx3DPool.Count == 0) return;
        var stream = LoadStream(relPath, loop: false);
        if (stream == null) return;

        var player = _sfx3DPool[_sfx3DCursor];
        _sfx3DCursor = (_sfx3DCursor + 1) % _sfx3DPool.Count;

        float y = _sampleHeight(x, z) + 1.2f;
        player.GlobalPosition = new Vector3(x, y, z);
        player.Stream = stream;
        player.VolumeDb = volumeDb;
        player.PitchScale = pitchScale;
        player.Play();
    }

    /// <summary>Phát âm thanh 2D UI (không suy hao khoảng cách).</summary>
    public void PlayUi(string relPath, float volumeDb = -2f, float pitchScale = 1.0f)
    {
        if (_isHeadless || _uiPool.Count == 0) return;
        var stream = LoadStream(relPath, loop: false);
        if (stream == null) return;

        var player = _uiPool[_uiCursor];
        _uiCursor = (_uiCursor + 1) % _uiPool.Count;

        player.Stream = stream;
        player.VolumeDb = volumeDb;
        player.PitchScale = pitchScale;
        player.Play();
    }

    /// <summary>Phát âm thanh đánh thường 3D tại vị trí mục tiêu (tương ứng combat hit sound của WC3).</summary>
    public void PlayAttack3D(float x, float z, string weaponStyle = "metal")
    {
        if (_isHeadless) return;
        string[] list = weaponStyle switch
        {
            "wood" => MeleeWoodFiles,
            "bash" => MeleeBashFiles,
            _ => MeleeMetalFiles
        };
        string file = list[_rng.Next(list.Length)];
        float pitch = 0.94f + (float)_rng.NextDouble() * 0.12f;
        Play3D(file, x, z, volumeDb: -4f, pitchScale: pitch);
    }

    /// <summary>Phát cue ngắn theo tên (tương thích với CoopNetworkManager.OnAudioEvent và UI).</summary>
    public void PlayCue(string cue)
    {
        if (_isHeadless) return;
        switch (cue)
        {
            case "error":
                PlayUi("ui/error.wav", volumeDb: -2f);
                break;
            case "click":
                PlayUi("ui/click.wav", volumeDb: -6f);
                break;
            case "button":
                PlayUi("ui/button.wav", volumeDb: -5f);
                break;
            case "loot":
            case "pickup":
                PlayUi("ui/pickup.wav", volumeDb: -3f);
                break;
            case "gold":
                PlayUi("ui/gold.wav", volumeDb: -3f);
                break;
            case "levelup":
                PlayUi("ui/levelup.wav", volumeDb: -1f);
                break;
            case "quest_complete":
                PlayUi("ui/quest_complete.wav", volumeDb: -1f);
                break;
            case "quest_new":
                PlayUi("ui/quest_new.wav", volumeDb: -2f);
                break;
            case "hint":
                PlayUi("ui/hint.wav", volumeDb: -3f);
                break;
            case "attack":
                PlayUi(MeleeMetalFiles[_rng.Next(MeleeMetalFiles.Length)], volumeDb: -6f, pitchScale: 0.95f + (float)_rng.NextDouble() * 0.1f);
                break;
            case "skill":
                // Kỹ năng thật đã phát MP3 qua OnCombatEvent; bỏ qua cue generic cũ để không bị chồng tiếng
                break;
            default:
                PlayUi("ui/click.wav", volumeDb: -8f);
                break;
        }
    }

    public void SetMasterVolume(float linear)
    {
        Settings.MasterVolume = Math.Clamp(linear, 0f, 1f);
        ApplyBusVolumes();
        SaveSettings();
    }

    public void SetMusicVolume(float linear)
    {
        Settings.MusicVolume = Math.Clamp(linear, 0f, 1f);
        ApplyBusVolumes();
        SaveSettings();
    }

    public void SetSfxVolume(float linear)
    {
        Settings.SfxVolume = Math.Clamp(linear, 0f, 1f);
        ApplyBusVolumes();
        SaveSettings();
    }

    /// <summary>Âm lượng riêng của âm thanh giao diện (độc lập với hiệu ứng chiến đấu).</summary>
    public void SetUiVolume(float linear)
    {
        Settings.UiVolume = Math.Clamp(linear, 0f, 1f);
        ApplyBusVolumes();
        SaveSettings();
    }

    /// <summary>
    /// Chạy từ mã nguồn (Godot editor, run-vlkt.bat, các lệnh thử) thì vào game im lặng. Bản đóng gói luôn theo cài đặt của người chơi.
    /// Bật lại bằng Ctrl+S hoặc ô "Tắt tiếng", chỉ cho lần chạy đó và không ghi vào file cài đặt.
    /// </summary>
    private static readonly bool FromSource = OS.HasFeature("editor");
    private bool _sourceMuted = FromSource;

    /// <summary>Tiếng đang tắt hay không, gồm cả lúc tự tắt khi chạy thử từ mã nguồn.</summary>
    public bool IsMuted => FromSource ? _sourceMuted : Settings.Muted;

    public void SetMuted(bool muted)
    {
        if (FromSource) _sourceMuted = muted;
        else Settings.Muted = muted;
        ApplyBusVolumes();
        if (!FromSource) SaveSettings();
        MutedChanged?.Invoke(muted);
    }

    public void ToggleMusicMute()
    {
        Settings.MusicMuted = !Settings.MusicMuted;
        ApplyBusVolumes();
        SaveSettings();
    }

    private string PickFallbackSkillSound(SkillDefinition skill)
    {
        string arch = skill.Vfx?.Archetype ?? "";
        if (arch is "AuraBuff") return "ui/hint.wav";
        if (arch is "Trap") return "combat/wood_bash_1.wav";
        if (arch is "DashTrail") return "combat/metal_med_1.wav";
        if (skill.SectId is "cai_bang" or "thieu_lam") return MeleeWoodFiles[_rng.Next(MeleeWoodFiles.Length)];
        return MeleeMetalFiles[_rng.Next(MeleeMetalFiles.Length)];
    }

    private AudioStream? LoadStream(string relPath, bool loop)
    {
        string key = $"{relPath}|{(loop ? 1 : 0)}";
        if (_cache.TryGetValue(key, out var cached)) return cached;

        if (string.IsNullOrEmpty(_audioRootDir)) return null;
        string fullPath = Path.Combine(_audioRootDir, relPath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(fullPath))
        {
            _cache[key] = null;
            return null;
        }

        AudioStream? stream = null;
        string ext = Path.GetExtension(fullPath).ToLowerInvariant();
        try
        {
            if (ext == ".mp3")
            {
                var mp3 = new AudioStreamMP3
                {
                    Data = File.ReadAllBytes(fullPath),
                    Loop = loop
                };
                stream = mp3;
            }
            else if (ext == ".wav")
            {
                var wav = AudioStreamWav.LoadFromFile(fullPath);
                if (wav != null && loop) wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
                stream = wav;
            }
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[AudioManager] Failed to load {fullPath}: {ex.Message}");
        }

        _cache[key] = stream;
        return stream;
    }

    private static void EnsureBuses()
    {
        EnsureBus(BusMusic, BusMaster);
        EnsureBus(BusSfx, BusMaster);
        EnsureBus(BusUi, BusMaster);
    }

    private static void EnsureBus(string name, string sendTo)
    {
        if (AudioServer.GetBusIndex(name) >= 0) return;
        int idx = AudioServer.BusCount;
        AudioServer.AddBus(idx);
        AudioServer.SetBusName(idx, name);
        AudioServer.SetBusSend(idx, sendTo);
    }

    private void ApplyBusVolumes()
    {
        ApplyBus(BusMaster, Settings.MasterVolume, IsMuted);
        ApplyBus(BusMusic, Settings.MusicVolume, IsMuted || Settings.MusicMuted);
        ApplyBus(BusSfx, Settings.SfxVolume, IsMuted);
        ApplyBus(BusUi, Settings.UiVolume, IsMuted);
    }

    private static void ApplyBus(string busName, float linear, bool muted)
    {
        int idx = AudioServer.GetBusIndex(busName);
        if (idx < 0) return;
        AudioServer.SetBusMute(idx, muted || linear <= 0.001f);
        AudioServer.SetBusVolumeDb(idx, LinearToDbClamped(linear));
    }

    private static float LinearToDbClamped(float linear)
    {
        if (linear <= 0.001f) return -80f;
        return Mathf.LinearToDb(Math.Clamp(linear, 0.001f, 2.0f));
    }

    private void LoadSettings()
    {
        try
        {
            string path = ProjectSettings.GlobalizePath(SettingsUserPath);
            if (File.Exists(path))
            {
                Settings = AudioSettingsData.Parse(File.ReadAllText(path));
            }
        }
        catch { /* dùng mặc định */ }
    }

    private void SaveSettings()
    {
        try
        {
            string path = ProjectSettings.GlobalizePath(SettingsUserPath);
            File.WriteAllText(path, Settings.ToJson());
        }
        catch { /* bỏ qua trong headless/readonly */ }
    }
}
