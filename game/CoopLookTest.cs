using System.IO;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT;

/// <summary>
/// Kịch bản ngoại hình hai người (<c>-- coop-ui host look</c> và <c>-- coop-ui client look</c>): mỗi bên tự chọn thú cưỡi,
/// ngoại trang, vòng sáng và hình đồng hành, rồi in ra ngoại hình của mọi người mà bên đó đang vẽ.
/// </summary>
public partial class MainController
{
    private void CoopLookScript(bool host)
    {
        string who = host ? "host" : "client";
        var tree = GetTree();
        if (host)
        {
            var wait = new Timer { WaitTime = .25, Autostart = true };
            AddChild(wait);
            wait.Timeout += () =>
            {
                if (Net.Sessions.Count < 2) return;
                wait.QueueFree();
                foreach (var s in Net.Sessions.Values)
                {
                    s.Progression.ChuyenSinh = s.Entity.ChuyenSinh = 12;
                    s.Entity.Level = 100;
                }
                CoopLookSteps(who, 7, 14, 6, 24);
            };
        }
        else tree.CreateTimer(3).Timeout += () => CoopLookSteps(who, 9, 8, 2, 26);
        tree.CreateTimer(28).Timeout += () => tree.Quit(0);
    }

    private void CoopLookSteps(string who, int mount, int outfit, int aura, int pet)
    {
        var tree = GetTree();
        void Toggle(NgoaiHinhKind kind, int id)
        {
            var r = Net.DoUiAction("ngoai_hinh", "toggle", kind.ToString(), id);
            GD.Print($"[COOP_LOOK] {who} toggle {kind} {id} ok={r.Ok} {r.Message}");
        }
        tree.CreateTimer(2).Timeout += () =>
        {
            Toggle(NgoaiHinhKind.ThuCuoi, mount);
            Toggle(NgoaiHinhKind.NgoaiTrang, outfit);
            Toggle(NgoaiHinhKind.VongSang, aura);
            Toggle(NgoaiHinhKind.DongHanh, pet);
        };
        tree.CreateTimer(8).Timeout += () =>
        {
            foreach (var (key, look) in _actorLooks.OrderBy(p => p.Key))
                GD.Print($"[COOP_LOOK] {who} sees {key} local={key == _localPeerKey} look={look} riding={_lookViews[key].Riding}");
            string dir = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "plans", "reports", "ngoaihinh"));
            Directory.CreateDirectory(dir);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(dir, $"coop-{who}.png"));
        };
        tree.CreateTimer(14).Timeout += () => Toggle(NgoaiHinhKind.ThuCuoi, mount);
        tree.CreateTimer(18).Timeout += () =>
        {
            foreach (var (key, look) in _actorLooks.OrderBy(p => p.Key))
                GD.Print($"[COOP_LOOK] {who} after dismount {key} look={look} riding={_lookViews[key].Riding}");
        };
    }
}
