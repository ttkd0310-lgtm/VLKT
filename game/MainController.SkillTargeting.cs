using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.UI;

namespace VLKT;

/// <summary>Chọn điểm/mục tiêu khi bấm phím kỹ năng theo kiểu của map gốc (<see cref="SkillCastSpec.Targeting"/>).</summary>
public partial class MainController
{
    /// <summary>Điểm mặt đất dưới con trỏ chuột, null nếu không trỏ vào đất.</summary>
    private Vector3? MouseGround()
    {
        if (TouchMode.Active) return _touchPointer;
        float y = _actorNodes.TryGetValue(_localPeerKey, out var hero) ? hero.GlobalPosition.Y : 0f;
        return Wc3Cam.RaycastGround(GetViewport().GetMousePosition(), y, World.Terrain);
    }

    /// <summary>
    /// Điểm và mục tiêu gửi lên host. point/facing: vị trí chuột (host tự kéo về bán kính tối đa);
    /// self: chính nhân vật; unit: quái gần chuột nhất, không có thì quái đang chọn.
    /// Trả false nếu kỹ năng không dùng kiểu chọn mới (giữ cách cũ: mục tiêu đang chọn).
    /// </summary>
    private bool ResolveSkillTarget(SkillDefinition skill, Vector3 heroPos, out Vector3 point, out string mobId)
    {
        point = heroPos; mobId = "";
        var spec = skill.Cast;
        if (spec == null) return false;
        var mouse = MouseGround();
        switch (spec.Targeting)
        {
            case SkillTargeting.Self:
                return true;
            case SkillTargeting.Unit:
                string near = mouse.HasValue ? FindNearestActorKey(mouse.Value, 3.5f, includePlayer: false) : "";
                bool petTarget = skill.TargetRequirements.Any(r => r.OwnPetKind.Length > 0) || skill.Effects.Any(e => e.PetDetonate != null);
                string key = near.StartsWith("M_") || (petTarget && near.StartsWith("C_")) ? near : _selectedEntityId;
                if (key.StartsWith("M_") || (petTarget && key.StartsWith("C_"))) mobId = key[2..];
                if (_actorNodes.TryGetValue(key, out var node)) point = node.GlobalPosition;
                return true;
            case SkillTargeting.Ally:
            {
                // Đồng đội gần chuột nhất, rồi đồng đội đang chọn; không có thì thi triển lên chính mình.
                string ally = mouse.HasValue ? FindNearestPlayerKey(mouse.Value, 3.5f) : "";
                if (ally.Length == 0 && _selectedEntityId.StartsWith("P_")) ally = _selectedEntityId;
                if (ally.Length > 0 && ally != _localPeerKey && _actorNodes.TryGetValue(ally, out var an))
                {
                    mobId = "player_" + ally[2..];
                    point = an.GlobalPosition;
                }
                return true;
            }
            default:
                if (mouse.HasValue) point = mouse.Value;
                // Lệnh cho thú (Dẫn Hồn Tà Chú): trỏ vào quái thì chỉ định mục tiêu, ra khoảng trống thì đi tới điểm.
                if (skill.CommandsPet.Length > 0 && mouse.HasValue && FindNearestActorKey(mouse.Value, 1.5f, includePlayer: false) is { } hk && hk.StartsWith("M_"))
                    mobId = hk[2..];
                return true;
        }
    }

    private string FindNearestPlayerKey(Vector3 pos, float maxDist)
    {
        string best = "";
        float bestD = maxDist;
        foreach (var (k, node) in _actorNodes)
        {
            if (!k.StartsWith("P_")) continue;
            float d = new Vector2(node.GlobalPosition.X - pos.X, node.GlobalPosition.Z - pos.Z).Length();
            if (d < bestD) { bestD = d; best = k; }
        }
        return best;
    }
}
