using System.Collections.Generic;
using Godot;
using VLKT.Core;
using VLKT.Presentation;
using VLKT.UI;

namespace VLKT;

/// <summary>Ngoại hình nhân vật theo snapshot: thú cưỡi, ngoại trang, vòng sáng, vũ khí và hình đồng hành.</summary>
public partial class MainController
{
    private readonly Dictionary<string, NgoaiHinhView> _lookViews = new();
    /// <summary>Chuỗi ngoại hình đã vẽ của từng nhân vật, để chỉ dựng lại khi đổi.</summary>
    private readonly Dictionary<string, string> _actorLooks = new();

    private void RegisterLookView(string key, string sectKey, Node3D modelRoot, Node3D hero, string glbRel)
    {
        var parts = sectKey.Split(':', 2);
        int b2 = KinhMachCatalog.ResolveWc3SectIndex(parts[0], parts.Length > 1 ? parts[1] : "");
        _lookViews[key] = new NgoaiHinhView(modelRoot, hero, glbRel, b2, World.RawDataDir);
        _actorLooks.Remove(key);
    }

    private void ApplyPlayerLook(string key, Node3D actor, string text)
    {
        if (!_lookViews.TryGetValue(key, out var view)) return;
        // Thú cưỡi luôn hiện vì cho biết người đó chạy nhanh; đồ trang trí của người khác thì tắt được.
        bool plain = key != _localPeerKey && !UiSettings.ShowOthersLook;
        string wanted = plain ? "~" + text : text;
        if (_actorLooks.TryGetValue(key, out var shown) && shown == wanted) return;
        var look = NgoaiHinhLook.Parse(text);
        if (plain) look = NgoaiHinhLook.None with { Mount = look.Mount };
        if (!World.StreamImmediately && !view.Ready(look)) return; // snapshot sau thử lại, tới lúc đó vẫn giữ hình cũ
        _actorLooks[key] = wanted;
        float before = view.Lift;
        view.Apply(look);
        // Tên và thanh máu đi theo người đang ngồi trên lưng thú.
        var rise = new Vector3(0, view.Lift - before, 0);
        foreach (var child in actor.GetChildren())
            if (child is OverheadHpBar or OverheadName) ((Node3D)child).Position += rise;
    }

    private string? PetLookModel(string unitTypeId) =>
        unitTypeId.StartsWith(NgoaiHinhRules.PetUnitPrefix) && int.TryParse(unitTypeId[NgoaiHinhRules.PetUnitPrefix.Length..], out int id)
            ? NgoaiHinhCatalog.Get(World.RawDataDir).Pets.GetValueOrDefault(id)?.Model : null;
}
