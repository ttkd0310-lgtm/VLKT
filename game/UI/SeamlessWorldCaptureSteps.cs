using System;
using System.Collections.Generic;
using Godot;
using VLKT.Core;

namespace VLKT.UI;

/// <summary>
/// Chụp chỗ nối của "thế giới liền mạch" và cho nhân vật tự đi bộ hai chiều qua mọi lối nối.
/// Chạy: Godot --path game --resolution 1600x900 -- the-gioi-lien-mach ui-capture seamless [spot=di-bo|canh (mọi chỗ, không đi bộ)|toan-canh|nga-tu|di-bo-vo-dang|...]
/// </summary>
public static class SeamlessWorldCaptureSteps
{
    /// <summary>Chuyến đi bộ thử: từ ô cổng cũ tới đầu ra của nó ở vùng kia, rồi quay lại.</summary>
    private static readonly (string name, string gate)[] Walks =
    {
        ("thieu-lam", "P->D2"), ("nga-my", "w->Dg"), ("duong-mon", "N->DF"), ("giang-tan", "f->DE"),
        ("nga-my-vo-dang", "h->DA"), ("vo-dang-giang-tan", "Q->D9"),
        ("diem-thuong", "r->DL"), ("cai-bang", "u->DV"), ("tay-song-bac", "t->DO"), ("tay-song-nam", "S8->Sz"), ("dai-ly", "Y->DX"),
        ("ngu-doc", "Dy->DT"), ("quang-minh-dinh", "ln->gk"), ("con-lon", "HX->HC"),
    };
    /// <summary>Chỗ chụp trên phần đất nối (ô địa hình).</summary>
    private static readonly (string name, double tx, double ty, float zoom)[] Spots =
    {
        ("nga-my-giua", 434.8, 792.5, 52), ("thieu-lam-giua", 483.6, 795.5, 52), ("song", 414, 792.5, 52),
        ("cong-tay-bac", 380, 783, 42), ("nga-tu", 320, 793, 52), ("cong-vo-dang-nam", 277, 804, 42), ("nga-tu-bac", 320, 844, 52),
        ("duong-nui", 320, 884, 52), ("cong-duong-mon", 308, 920, 42), ("cong-giang-tan-tay", 216, 771, 42),
        ("duong-nam", 292, 722, 52), ("cong-giang-tan-nam", 231, 727, 42), ("cong-tay", 372, 724.5, 42), ("ho", 362, 754, 52),
        ("bien-kinh-diem-thuong", 515, 717, 52), ("nga-ba-tay-song", 542, 632, 52), ("cong-tay-song-nam", 532, 594, 42), ("duong-cai-bang", 428, 600, 52),
        ("cong-cai-bang", 416, 531, 42), ("cong-nam-bien-kinh", 432, 652, 42), ("nga-ba-dai-ly", 596, 702, 52), ("dai-ly-dong", 664, 678, 52),
        ("bo-nam-ngu-doc", 636, 776, 52), ("duong-ngu-doc", 596, 768, 52), ("giang-tan-phuong-tuong", 202, 802, 52), ("cong-con-lon", 165, 829, 42),
        ("duong-quang-minh", 118, 761, 52), ("cong-quang-minh", 98, 773, 42), ("ben-nga-my", 423, 842, 42), ("giua-ho", 425, 880, 52), ("ben-dao-hoa", 406, 906, 42),
        ("song-dong", 536, 760, 52), ("song-nam", 387, 648, 52),
    };
    /// <summary>Tốc độ chạy chậm nhất của nhân vật mới (m/giây), để chờ đủ lâu.</summary>
    private const double WalkSpeed = 4;

    public static void Append(List<(string name, Action setup, double wait)> steps, MainController main)
    {
        if (WorldLayout.Active is not { } layout)
        {
            GD.PushError($"[SEAMLESS] Thiếu tham số {WorldLayout.Argument}");
            return;
        }
        // Chạy với --headless thì chỉ đi bộ thử, không có hình để chụp.
        bool shots = DisplayServer.GetName() != "headless";
        steps.Add((shots ? "00-quang-truong" : "", () => main.StartHostGame("capture", "HiepKhach", "thieu_lam", "tuc_gia"), 11));
        string? only = Array.Find(OS.GetCmdlineUserArgs(), a => a.StartsWith("spot="))?[5..];

        if (shots)
        {
            foreach (var (name, tx, ty, zoom) in Spots) AddSpot(steps, main, only, name, tx, ty, zoom);
            if (only is null or "toan-canh" or "canh") AddOverview(steps, main);
        }

        var raw = MapPortals.LoadRawPoints(main.World.RawDataDir);
        foreach (var (name, gate) in Walks)
        {
            if (only != null && only != "di-bo" && only != "di-bo-" + name) continue;
            if (raw.Find(p => p.Id == gate) is not { } portal) continue;
            var (ax, az) = layout.Forward(portal.SrcX, portal.SrcZ);
            var (bx, bz) = layout.Forward(portal.DstX, portal.DstZ);
            AddWalk(steps, main, shots, name, (ax, az), (bx, bz));
            AddWalk(steps, main, shots, name + "-ve", (bx, bz), (ax, az));
        }
        // Giang Tân - Phượng Tường không có cổng trên map gốc: đi từ cổng tây Giang Tân tới cổng bắc Phượng Tường.
        AddWalkBetween("phuong-tuong", (220, 771), (187, 803));
        // Ra Đào Hoa Đảo: một lệnh đi, tự lên thuyền ở bến rồi đi tiếp trên đảo.
        AddWalkBetween("dao-hoa", (418, 838), (416, 915));

        void AddWalkBetween(string name, (double x, double y) a, (double x, double y) b)
        {
            if (only != null && only != "di-bo" && only != "di-bo-" + name) return;
            var (from, to) = ((a.x * 2 - 480, 480 - a.y * 2), (b.x * 2 - 480, 480 - b.y * 2));
            AddWalk(steps, main, shots, name, from, to);
            AddWalk(steps, main, shots, name + "-ve", to, from);
        }
    }

    private static void AddWalk(List<(string name, Action setup, double wait)> steps, MainController main, bool shots, string name,
        (double x, double z) from, (double x, double z) to)
    {
        double length = 0;
        steps.Add(("", () =>
        {
            var hero = main.Net.LocalSession!.Entity;
            (hero.X, hero.Z) = main.Net.Pathing!.SnapToWalkable(from.x, from.z, 8);
            hero.CurrentHp = 1e9;   // quái dọc đường không làm hỏng chuyến thử
            main.Wc3Cam.SnapToTarget();
            var at = (x: hero.X, z: hero.Z);
            foreach (var p in SeamlessRoads.FindPath(main.Net.Pathing!, WorldLayout.Active, hero.X, hero.Z, to.x, to.z))
            {
                length += double.Hypot(p.x - at.x, p.z - at.z);
                at = p;
            }
            main.Net.SendMoveOrder((float)to.x, (float)to.z);
        }, 4));
        steps.Add((shots ? $"di-bo-{name}" : "", () => { }, 0.3));
        // Quái ở cổng vùng cấp cao đánh chết được nhân vật thử trong lúc chờ: hồi đầy máu mỗi 2 giây.
        double wait = double.Hypot(to.x - from.x, to.z - from.z) * 1.6 / WalkSpeed + 6;
        for (double left = wait; left > 0; left -= 2)
            steps.Add((shots && Math.Abs(left - wait / 2) <= 1 ? $"di-bo-{name}-giua-duong" : "", () => main.Net.LocalSession!.Entity.CurrentHp = 1e9, 2));
        steps.Add((shots ? $"di-bo-{name}-toi-noi" : "", () =>
        {
            var hero = main.Net.LocalSession!.Entity;
            double left = double.Hypot(hero.X - to.x, hero.Z - to.z);
            GD.Print($"[SEAMLESS] walk {name}: {length:0} m, stopped {left:0.0} m from the old gate {(left < 6 ? "OK" : "FAILED")}");
        }, 0.3));
    }

    /// <summary>Nhìn từ trên cao xuống phần đất nối, ẩn giao diện.</summary>
    private static void AddOverview(List<(string name, Action setup, double wait)> steps, MainController main)
    {
        const float x = 2 * 438 - 480, z = 480 - 2 * 760;
        Camera3D? cam = null;
        steps.Add(("", () =>
        {
            main.World.UpdateStreamingAround(x, z);
            main.Wc3Cam.PanTo(x, z);
            main.Hud.NewHud!.Visible = false;
            cam = new Camera3D { Fov = 45, Far = 1500, Position = new Vector3(x, 330, z + 230) };
            main.AddChild(cam);
            cam.LookAt(new Vector3(x, 0, z));
            cam.MakeCurrent();
        }, 5));
        steps.Add(("toan-canh", () => { }, 0.3));
        steps.Add(("", () =>
        {
            cam?.QueueFree();
            main.Hud.NewHud!.Visible = true;
            main.Wc3Cam.Camera.MakeCurrent();
        }, 0.5));
    }

    private static void AddSpot(List<(string name, Action setup, double wait)> steps, MainController main, string? only,
        string name, double tx, double ty, float zoom)
    {
        if (only != null && only != "canh" && Array.IndexOf(only.Split(','), name) < 0) return;
        float x = (float)(tx * WorldLayout.TileMeters - WorldLayout.HalfExtent), z = (float)(WorldLayout.HalfExtent - ty * WorldLayout.TileMeters);
        steps.Add(("", () =>
        {
            main.World.UpdateStreamingAround(x, z);
            main.Wc3Cam.PanTo(x, z);
            main.Wc3Cam.SetZoom(zoom);
        }, 4));
        steps.Add((name, () => { }, 0.3));
    }
}
