using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.UI;

internal sealed class InventorySectionView
{
    public ItemCategory Category { get; }
    public List<ItemInstance> Items { get; } = new();
    private readonly VBoxContainer _body = new();
    private readonly Button _header = new() { Alignment = HorizontalAlignment.Left };
    private readonly GridContainer _grid = new() { Columns = TouchMode.Active ? 6 : 8 };
    private readonly List<ItemSlot> _pool = new();
    private readonly string _title;
    private int Mask => 1 << (int)Category;

    public InventorySectionView(ItemCategory category, VBoxContainer list, Action refresh)
    {
        Category = category;
        _title = category switch
        {
            ItemCategory.Equipment => "Trang bị",
            ItemCategory.Consumable => "Tiêu hao",
            ItemCategory.Material => "Nguyên liệu & Đá",
            _ => "Nhiệm vụ & Đặc biệt"
        };
        _header.AddThemeColorOverride("font_color", UiColors.GoldBright);
        _header.Pressed += () =>
        {
            UiSettings.InventoryCollapsed ^= Mask;
            UiSettings.Save();
            refresh();
        };
        _grid.AddThemeConstantOverride("h_separation", 4);
        _grid.AddThemeConstantOverride("v_separation", 4);
        list.AddChild(_body);
        _body.AddChild(_header);
        _body.AddChild(_grid);
    }

    public void Render(bool filtering, Func<ItemSlot, ItemInstance?, string, bool> bind)
    {
        _body.Visible = UiSettings.InventoryTab == 0 || UiSettings.InventoryTab == (int)Category + 1;
        if (!_body.Visible) return;
        int matches = 0;
        for (int i = 0; i <= Items.Count; i++)
        {
            if (_pool.Count == i)
            {
                var slot = new ItemSlot(TouchMode.Active ? 66 : 50);
                _pool.Add(slot);
                _grid.AddChild(slot);
            }
            _pool[i].Visible = true;
            var item = i < Items.Count ? Items[i] : null;
            if (bind(_pool[i], item, item?.InstanceId ?? Items.LastOrDefault()?.InstanceId ?? "")) matches++;
        }
        for (int i = Items.Count + 1; i < _pool.Count; i++) _pool[i].Visible = false;
        bool emptyResult = filtering && matches == 0;
        _grid.Visible = !emptyResult && (UiSettings.InventoryCollapsed & Mask) == 0;
        _header.Disabled = emptyResult;
        string count = filtering ? $"khớp {matches}/{Items.Count}" : Items.Count.ToString();
        _header.Text = $"{(_grid.Visible ? "−" : "+")}   {_title}   ({count})";
    }
}
