#if DEBUG
using System.Linq;
using System.Threading.Tasks;
using Godot;
using VLKT.Core;
using VLKT.Net;

namespace VLKT;

public partial class MainController
{
    private static readonly double[] HeroShotTimes = { 0.05, 0.12, 0.2 };
    /// <summary>Chờ chiêu vừa tung xong hẳn rồi mới đánh thường.</summary>
    private const double CastSettleSeconds = 1.5;

    /// <summary>
    /// Đánh thường bằng đường host thật cho từng nhánh (chỉ đổi nhánh của nhân vật, model giữ nguyên) và chụp hai nhát đầu trong trận thật.
    /// "thieu_lam:vo_tong+thieu_lam_vt_02": tung chiêu đó trước rồi mới đánh, để xem đòn đánh thường lúc đang có buff.
    /// FAIL khi đánh trúng mà không có vết trúng nào được vẽ.
    /// </summary>
    private async Task RunHeroAttackSmoke(PlayerSession s, string branches, string dir)
    {
        s.Entity.X += 15;
        s.Entity.Z -= 1.5; // ra giữa đường, khỏi mái hiên chỗ vào trận
        Wc3Cam.EnableEdgeScroll = false;
        Wc3Cam.LockOnHero = true;
        Wc3Cam.SnapToTarget();
        var wanted = branches == "all" ? Content.Sects.Values.SelectMany(x => x.Branches.Select(b => $"{x.Id}:{b.Id}")).ToArray() : branches.Split(',');
        int hits = 0;
        Net.OnCombatNetEvent += (kind, _) => { if (kind == CombatNetEvents.HeroHit) hits++; };
        bool all = true;
        foreach (string id in wanted)
        {
            string[] parts = id.Split('+')[0].Split(':'), casts = id.Split('+')[1..];
            (s.Entity.SectId, s.Entity.Branch) = (parts[0], parts[1]);
            var mob = Net.PlaceMobForSmoke(s, "n00Q", 2);
            foreach (string skill in casts) Net.CastForSmoke(s, skill, mob);
            if (casts.Length > 0) await ToSignal(GetTree().CreateTimer(CastSettleSeconds), SceneTreeTimer.SignalName.Timeout);
            s.AutoAttackTargetMobId = mob.Id;
            int drawn = _vfxDirector.MobAttacks.HeroImpacts, shown = 0;
            hits = 0;
            for (double t = 0; t < 8 && shown < 2; t += GetProcessDeltaTime())
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                s.Entity.CurrentHp = s.Entity.GetEffectiveStats().MaxHp;
                mob.CurrentHp = mob.GetEffectiveStats().MaxHp;
                if (s.AutoAttackTargetMobId == "") s.AutoAttackTargetMobId = mob.Id;
                if (hits <= shown) continue;
                shown = hits;
                double at = 0;
                foreach (double shot in HeroShotTimes)
                {
                    await ToSignal(GetTree().CreateTimer(shot - at), SceneTreeTimer.SignalName.Timeout);
                    ShotAround(new Vector3((float)mob.X, World.SampleActorHeight((float)mob.X, (float)mob.Z), (float)mob.Z)).SavePng($"{dir}/hero_{id.Replace(':', '-').Replace('+', '-')}_{shown}_{shot * 100:00}.png");
                    at = shot;
                }
            }
            int art = _vfxDirector.MobAttacks.HeroImpacts - drawn;
            bool ok = hits > 0 && art > 0;
            all &= ok;
            GD.Print($"[HeroAttackSmoke] {(ok ? "PASS" : "FAIL")} {id}: hits={hits} drawn={art} strike={HeroStrikes.For(Content, parts[0], parts[1])}");
        }
        GetTree().Quit(all ? 0 : 1);
    }
}
#endif
