using System;
using System.Collections.Generic;

namespace VLKT.UI;

/// <summary>
/// Kịch bản chụp kiểm tra độ dễ nhìn ("ui-capture readability"): bù nhìn quái thường cạnh một boss,
/// chụp ở zoom gần nhất / mặc định / xa nhất, rồi nâng boss lên chuyển sinh 8 để so kích thước.
/// Chạy: Godot --path game --resolution 1920x1080 -- ui-capture readability
/// </summary>
public static class ReadabilityCaptureSteps
{
    public static void Append(List<(string name, Action setup, double wait)> steps, MainController main)
    {
        void Boss(int chuyenSinh)
        {
            if (!main.Net.Mobs.TryGetValue("dummy_3", out var b)) return;
            b.entity.IsBoss = true;
            b.entity.ChuyenSinh = chuyenSinh;
            b.entity.CurrentHp = b.entity.GetEffectiveStats().MaxHp * 0.7;
        }
        // Mỗi bù nhìn một hệ để soi icon ngũ hành trước tên
        void Elements()
        {
            foreach (var (id, m) in main.Net.Mobs)
                if (id.StartsWith("dummy_") && int.TryParse(id["dummy_".Length..], out int i))
                    m.entity.BaseStats.Element = (VLKT.Core.ElementType)((i + 1) % 8);
        }
        void Hurt(string id)
        {
            if (main.Net.Mobs.TryGetValue(id, out var m)) m.entity.CurrentHp = m.entity.GetEffectiveStats().MaxHp * 0.6;
        }

        steps.Add(("", () => main.StartHostGame("capture", "HiepKhach", "thieu_lam", "tuc_gia"), 7));
        // Chuột của cửa sổ chụp có thể nằm sát mép màn: tắt kéo mép để camera không trôi khỏi nhân vật
        steps.Add(("", () => { main.Wc3Cam.EnableEdgeScroll = false; main.Net.SendChatOrCommand("/dummies"); }, 1.0));
        steps.Add(("", () => { Elements(); Boss(0); Hurt("dummy_0"); Hurt("dummy_1"); main.SelectActor("M_dummy_3"); main.Wc3Cam.SnapToTarget(); }, 1.2));
        steps.Add(("", () => ReportModelHeights(main), 0.1));
        float def = main.Wc3Cam.Distance;
        steps.Add(("", () => main.Wc3Cam.SetZoom(main.Wc3Cam.MinDistance), 0.4));
        steps.Add(("read-a-zoom-near-boss-cs0", () => { }, 0.1));
        steps.Add(("", () => main.Wc3Cam.SetZoom(def), 0.4));
        steps.Add(("read-b-zoom-default-boss-cs0", () => { }, 0.1));
        steps.Add(("", () => main.Wc3Cam.SetZoom(main.Wc3Cam.MaxDistance), 0.4));
        steps.Add(("read-c-zoom-far-boss-cs0", () => { }, 0.1));
        steps.Add(("", () => { Boss(8); main.Wc3Cam.SetZoom(def); }, 1.2));
        steps.Add(("read-d-zoom-default-boss-cs8", () => { }, 0.1));
    }

    /// <summary>
    /// In chiều cao hiển thị (mét) của mọi NPC/actor đã nạp, theo cách đo thô (AABB mesh) và cách đo theo khung xương,
    /// để tìm model bị chuẩn hoá sai thành nhỏ xíu hoặc quá to. Dòng log: [MODEL_H].
    /// </summary>
    private static void ReportModelHeights(MainController main)
    {
        int shown = 0;
        foreach (var n in main.GetTree().Root.FindChildren("*", "Node3D", true, false))
        {
            if (n is not Godot.Node3D marker) continue;
            string name = marker.Name;
            // Chỉ các gốc NPC/actor thật (có tên trên đầu), bỏ các nút con trùng tiền tố bên trong GLB
            if (marker.GetNodeOrNull(VLKT.Presentation.OverheadName.NodeName) is not VLKT.Presentation.OverheadName) continue;
            float skinned = VLKT.Presentation.ModelBounds.Measure(marker, out _, out _);
            float raw = RawAabbHeight(marker);
            string label = marker.GetNodeOrNull<VLKT.Presentation.OverheadName>(VLKT.Presentation.OverheadName.NodeName)?.Text ?? "";
            if (shown++ < 400) Godot.GD.Print($"[MODEL_H] {name} '{label}' skinned={skinned:F2} rawAabb={raw:F2}");
        }
    }

    private static float RawAabbHeight(Godot.Node3D root)
    {
        float min = float.PositiveInfinity, max = float.NegativeInfinity;
        foreach (var n in root.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (n is not Godot.MeshInstance3D mi || mi.Mesh == null) continue;
            var x = Godot.Transform3D.Identity;
            for (Godot.Node? c = mi; c != null && c != root; c = c.GetParent()) if (c is Godot.Node3D n3) x = n3.Transform * x;
            var b = x * mi.Mesh.GetAabb();
            min = System.Math.Min(min, b.Position.Y); max = System.Math.Max(max, b.End.Y);
        }
        return max > min ? max - min : 0f;
    }
}
