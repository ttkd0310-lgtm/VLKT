#if DEBUG
using System.Threading.Tasks;
using Godot;
using VLKT.Core;
using VLKT.Net;

namespace VLKT;

public partial class MainController
{
    private static readonly double[] PetShotTimes = { 0.1, 0.2, 0.32, 0.45 };

    /// <summary>
    /// Cho từng loại thú triệu hồi đánh một con quái bằng AI và đường phát sự kiện thật của host, trong khung hình trận thật
    /// (có số sát thương, nhãn, vòng chân và mọi hiệu ứng khác chồng lên). Chụp hai đợt đòn đầu; FAIL khi thú không đánh trúng.
    /// </summary>
    private async Task RunPetAttackSmoke(PlayerSession s, string pets, string dir)
    {
        // Chuột của người dùng ở mép màn hình không được kéo máy quay đi; độ xa giữ như trong trận.
        Wc3Cam.EnableEdgeScroll = false;
        Wc3Cam.LockOnHero = true;
        Wc3Cam.SnapToTarget();
        string petId = "";
        int hits = 0;
        Net.OnCombatNetEvent += (kind, json) =>
        {
            if (kind == CombatNetEvents.Hit && CombatNetEvents.Deserialize<HitEventDto>(json)! is { Hits.Count: > 0 } h && h.PetId == petId) hits++;
        };
        bool all = true;
        foreach (string unit in pets.Split(','))
        {
            var (mob, pet) = Net.PlacePetForSmoke(s, unit);
            (petId, hits) = (pet.Id, 0);
            int shown = 0;
            for (double t = 0; t < 8 && shown < 2; t += GetProcessDeltaTime())
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                s.Entity.CurrentHp = s.Entity.GetEffectiveStats().MaxHp;
                mob.CurrentHp = mob.GetEffectiveStats().MaxHp;
                if (hits <= shown) continue;
                shown = hits;
                double at = 0;
                foreach (double shot in PetShotTimes)
                {
                    await ToSignal(GetTree().CreateTimer(shot - at), SceneTreeTimer.SignalName.Timeout);
                    ShotAround(new Vector3((float)mob.X, World.SampleActorHeight((float)mob.X, (float)mob.Z), (float)mob.Z)).SavePng($"{dir}/pet_{unit}_{shown}_{shot * 100:00}.png");
                    at = shot;
                }
            }
            bool ok = hits > 0;
            all &= ok;
            GD.Print($"[PetAttackSmoke] {(ok ? "PASS" : "FAIL")} {unit} {pet.Name}: hits={hits}");
            Net.RemovePetForSmoke(pet);
        }
        GetTree().Quit(all ? 0 : 1);
    }

    /// <summary>Khung hình hiện tại, cắt 640×440 quanh một điểm trong thế giới.</summary>
    private Image ShotAround(Vector3 at)
    {
        var img = GetViewport().GetTexture().GetImage();
        var size = new Vector2I(640, 440);
        // Toạ độ chiếu tính theo khung thiết kế 1920×1080, ảnh theo cỡ cửa sổ thật.
        var corner = (Vector2I)(Wc3Cam.Camera.UnprojectPosition(at) * (img.GetSize().X / GetViewport().GetVisibleRect().Size.X)) - size / 2;
        return img.GetRegion(new Rect2I(corner.Clamp(Vector2I.Zero, img.GetSize() - size), size));
    }
}
#endif