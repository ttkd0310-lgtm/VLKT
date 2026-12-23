using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.Presentation;

namespace VLKT;

/// <summary>Cương Thi, xác của chúng và xác boss phong ấn được: cỡ, dáng xác sống, vòng đời của xác.</summary>
public partial class MainController
{
    /// <summary>Xác nằm lâu hơn chừng này giây thì coi như đã ngã từ trước, không diễn lại cảnh ngã.</summary>
    private const float FreshCorpseSeconds = 1.5f;
    private readonly Dictionary<string, ulong> _bossDiedAt = new(StringComparer.Ordinal);

    private const string OwnerMeta = "pet_owner";

    /// <summary>Tay của chủ con thú này; null nếu không phải thú có chủ đang thấy.</summary>
    private Vector3? PetOwnerHand(Node3D pet) =>
        pet.HasMeta(OwnerMeta) && ActorNodeForEntity((string)pet.GetMeta(OwnerMeta)) is { } owner && IsInstanceValid(owner) ? Presentation.Vfx.SkillVfxPlayer.HandOf(owner) : null;

    /// <summary>Boss có xác phong ấn được thành Cương Thi.</summary>
    private bool IsSealBoss(string unitTypeId)
    {
        string raw = Content.Mobs.TryGetValue(unitTypeId, out var mob) && !string.IsNullOrEmpty(mob.RawUnitId) ? mob.RawUnitId! : unitTypeId;
        return CuongThiData.SealTiers.Any(t => t.Unit == raw);
    }

    private static bool IsCorpseLine(string[] f) => f.Length > 17 && f[1].StartsWith("corpse_", StringComparison.Ordinal);

    private static float CorpseRemaining(string[] f) =>
        float.TryParse(f[16], NumberStyles.Float, CultureInfo.InvariantCulture, out float left) ? left : (float)CuongThiRules.CorpseSeconds;

    /// <summary>Xác đặt ra từ Thi Phù, hoặc đã nằm từ trước khi mình tới: nằm sẵn thay vì ngã lại.</summary>
    private static void DressCorpse(string[] f, ActorAnimator animator)
    {
        if (IsCorpseLine(f) && (f[17] != "1" || CorpseRemaining(f) < CuongThiRules.CorpseSeconds - FreshCorpseSeconds)) animator.LieDown();
    }

    /// <summary>Mỗi snapshot: máu của Cương Thi, thời gian còn lại của xác, dấu phong ấn trên xác boss.</summary>
    private void UpdateUndead(Node3D node, string kind, string key, string unitTypeId, string[] f, float hp, float maxHp)
    {
        if (kind == "C")
        {
            UndeadLook.SetHealth(node, maxHp > 0 ? hp / maxHp : 1);
            if (f.Length > 12 && f[12] != "") node.SetMeta(OwnerMeta, f[12]);
            return;
        }
        if (kind != "M") return;
        if (IsCorpseLine(f))
        {
            UndeadLook.SetCorpse(node, CorpseRemaining(f), "P_" + f[15].Replace("player_", "") == _localPeerKey);
            return;
        }
        if (hp > 0) { if (_bossDiedAt.Remove(key)) UndeadLook.SetSealMark(node, false, 0); return; }
        if (!IsSealBoss(unitTypeId)) return;
        if (!_bossDiedAt.TryGetValue(key, out ulong died)) _bossDiedAt[key] = died = Time.GetTicksMsec();
        float left = (float)CuongThiRules.CorpseSeconds - (Time.GetTicksMsec() - died) / 1000f;
        bool canSeal = Net.LocalSession?.Entity is { SectId: "ngu_doc", Branch: "ta_hiep" };
        UndeadLook.SetSealMark(node, canSeal && left > 1, BuffFeedback.HeightOf(node));
        UndeadLook.Decay(node, left);
    }

    /// <summary>join-smoke watch: máy khách in hình đã thấy, gộp theo người mang (C = Cương Thi, M = quái, P = người chơi), và chụp ảnh với shots=thư mục.</summary>
    private void WatchPetVisuals(string[] args)
    {
        var seen = new SortedSet<string>(StringComparer.Ordinal);
        string? dir = args.FirstOrDefault(a => a.StartsWith("shots=", StringComparison.Ordinal))?.Substring(6);
        int tick = 0;
        var timer = new Godot.Timer { WaitTime = 0.25, Autostart = true };
        timer.Timeout += () =>
        {
            foreach (var fx in GetTree().Root.FindChildren("*", "Node3D", true, false).OfType<Presentation.Vfx.Mdx.MdxEffect>())
            {
                if (fx.Preset is not { } preset) continue;
                string wearer = "đất";
                for (Node? n = fx; n != null; n = n.GetParent())
                    if (_actorNodes.FirstOrDefault(kv => kv.Value == n).Key is { } key) { wearer = key[..1]; break; }
                if (seen.Add($"{wearer}:{preset.GetType().Name}")) GD.Print($"[JOIN_WATCH] {wearer}:{preset.GetType().Name}");
            }
            if (dir != null && ++tick % 6 == 0) GetViewport().GetTexture().GetImage().SaveJpg($"{dir}/client{tick / 6:00}.jpg");
        };
        AddChild(timer);
    }
}
