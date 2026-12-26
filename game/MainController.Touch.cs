using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.UI;

namespace VLKT;

/// <summary>Lệnh từ giao diện cảm ứng (<see cref="TouchHud"/>): joystick, đánh thường, ra chiêu có ngắm, chạm vào thế giới.</summary>
public partial class MainController
{
    /// <summary>Tầm tự tìm mục tiêu khi bấm đánh thường hoặc chạm nhanh vào chiêu.</summary>
    private const float TouchAcquireMeters = 16f;
    private const float TouchLootMeters = 6f;
    /// <summary>Chiêu không ghi tầm trong dữ liệu thì ngắm trong khoảng này.</summary>
    private const float DefaultAimMeters = 10f;

    /// <summary>Điểm đang ngắm bằng ngón tay, thay cho con trỏ chuột khi chọn mục tiêu của chiêu.</summary>
    private Vector3? _touchPointer;
    private Vector2 _touchMoveDir;

    public Vector3? LocalActorPos => LocalActor is { } n ? n.GlobalPosition : null;

    /// <summary>Đi theo hướng joystick (x sang phải, y xuống dưới màn hình). Camera không xoay nên trùng trục X/Z.</summary>
    public void TouchMove(Vector2 dir)
    {
        if (LocalActorPos is not { } pos) return;
        _touchMoveDir = dir;
        AutoPlay.NotifyManualInput();
        // Đang bay thì không vướng địa hình.
        var goal = JoystickSteer.Goal(LocalFlying ? null : Net.Pathing, pos.X, pos.Z, dir.X, dir.Y);
        if (goal is { } g && _holdMoveThrottle.ShouldSend(g.x, g.z)) Net.SendMoveOrder((float)g.x, (float)g.z);
    }

    /// <summary>Nhả joystick: dừng tại chỗ.</summary>
    public void TouchStop()
    {
        _touchMoveDir = Vector2.Zero;
        if (LocalFlying || LocalActorPos is not { } pos) return;
        _holdMoveThrottle.Force(pos.X, pos.Z);
        Net.SendMoveOrder(pos.X, pos.Z);
    }

    /// <summary>Đánh mục tiêu đang chọn, không có thì quái gần nhất; quanh đó hết quái thì nhặt đồ gần nhất.</summary>
    public bool TouchAttack()
    {
        AutoPlay.NotifyManualInput();
        string mob = TouchTargetMob();
        if (mob.Length > 0)
        {
            SelectActor(mob);
            Net.SendAttackMob(mob[2..]);
            return true;
        }
        string loot = NearestActor("L_", TouchLootMeters);
        if (loot.Length == 0) return false;
        Net.SendPickupLoot(loot[2..]);
        return true;
    }

    public float TouchAimRange(SkillDefinition skill) =>
        skill.Cast is { Targeting: SkillTargeting.Point, PointRange: > 0 } c ? (float)c.PointRange
        : skill.Range > 0 ? (float)skill.Range : DefaultAimMeters;

    /// <summary>
    /// Ra chiêu ở ô <paramref name="slot"/>. <paramref name="aim"/> = độ lệch (m) từ nhân vật tới điểm ngắm;
    /// null = chạm nhanh, tự nhắm mục tiêu gần nhất. Trả true nếu phải thôi đi để giữ gồng.
    /// </summary>
    public bool TouchCast(string slot, SkillDefinition skill, Vector2? aim)
    {
        if (LocalActorPos is not { } pos) return false;
        string targeting = skill.Cast?.Targeting ?? SkillTargeting.Unit;
        if (aim is { } a) _touchPointer = pos + new Vector3(a.X, 0, a.Y);
        else if (slot == "C")
            _touchPointer = pos + TouchForward() * TouchAimRange(skill);   // khinh công lướt theo hướng đang đi, không lao vào quái
        else if (targeting is SkillTargeting.Self or SkillTargeting.Ally) _touchPointer = null;
        else
        {
            string mob = TouchTargetMob();
            if (mob.Length > 0) SelectActor(mob);
            _touchPointer = _actorNodes.TryGetValue(mob, out var node) ? node.GlobalPosition : pos + TouchForward() * TouchAimRange(skill);
        }
        CastHotkeySkill(slot, skill.Cast == null && aim != null ? _touchPointer : null);
        _touchPointer = null;
        return skill.Cast is { } spec && (spec.HoldFromPulses || spec.ChannelSeconds > 0);
    }

    /// <summary>Chạm vào thế giới: nói chuyện với NPC, nhặt đồ, đánh quái, chọn người chơi. Chạm đất không làm gì.</summary>
    public void TouchTapWorld(Vector2 screen)
    {
        if (LocalFlying || LocalActorPos is not { } me) return;
        if (Wc3Cam.RaycastGround(screen, me.Y, World.Terrain) is not { } hit) return;
        if (World.FindNearestNpc(hit, 3.0f) is { } npc)
        {
            Net.SendMoveOrder(npc.pos.X, npc.pos.Z + 1.8f);
            Hud.OpenNpcDialog(npc.npcId, npc.name, npc.rawUnitId);
            return;
        }
        string key = FindNearestActorKey(hit, 3.0f, includePlayer: true);
        if (key.Length == 0 || key == _localPeerKey) return;
        AutoPlay.NotifyManualInput();
        if (key.StartsWith("L_")) { Net.SendPickupLoot(key[2..]); return; }
        SelectActor(key);
        if (key.StartsWith("M_")) Net.SendAttackMob(key[2..]);
    }

    /// <summary>Nút Back của Android: đóng cửa sổ trên cùng, không có cửa sổ thì mở menu tạm nghỉ; ngoài game thì thoát.</summary>
    private void TouchBack()
    {
        if (Net == null || !IsInsideTree()) return;
        if (Net.LocalSession == null) { GetTree().Quit(); return; }
        if (!Ui.Windows.CloseTop()) Ui.Windows.Open("pause");
    }

    /// <summary>Chuyển sang app khác: hệ điều hành có thể tắt game bất cứ lúc nào nên ghi nhân vật xuống đĩa ngay.</summary>
    private void TouchSuspend()
    {
        if (Net is not { IsHost: true }) return;
        Net.SaveAllPlayers();
        Net.FlushSaves();
    }

    private Vector3 TouchForward()
    {
        if (_touchMoveDir.LengthSquared() > 0.01f) return new Vector3(_touchMoveDir.X, 0, _touchMoveDir.Y).Normalized();
        // Cùng quy ước FacingDeg với host: 0 = +X, 90 = -Z.
        double rad = _actorStates.TryGetValue(_localPeerKey, out var me) ? me.TargetYaw : 0;
        return new Vector3((float)System.Math.Cos(rad), 0, -(float)System.Math.Sin(rad));
    }

    private string TouchTargetMob()
    {
        if (_selectedEntityId.StartsWith("M_") && ActorInfos.Get(_selectedEntityId) is { Hp: > 0 }
            && _actorNodes.TryGetValue(_selectedEntityId, out var node) && LocalActorPos is { } me
            && new Vector2(node.GlobalPosition.X - me.X, node.GlobalPosition.Z - me.Z).Length() <= TouchAcquireMeters) return _selectedEntityId;
        return NearestActor("M_", TouchAcquireMeters);
    }

    private string NearestActor(string prefix, float maxMeters)
    {
        if (LocalActorPos is not { } me) return "";
        return _actorNodes.Where(p => p.Key.StartsWith(prefix) && (prefix != "M_" || ActorInfos.Get(p.Key) is { Hp: > 0 }))
            .Select(p => (p.Key, d: new Vector2(p.Value.GlobalPosition.X - me.X, p.Value.GlobalPosition.Z - me.Z).Length()))
            .Where(p => p.d <= maxMeters).OrderBy(p => p.d).Select(p => p.Key).FirstOrDefault() ?? "";
    }
}
