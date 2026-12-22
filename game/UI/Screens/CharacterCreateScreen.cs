using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;

namespace VLKT.UI;

/// <summary>
/// Tạo nhân vật: bên trái danh sách nhánh phái nhóm theo môn phái, bên phải model 3D xoay + mô tả,
/// ô tên có kiểm tra tức thời, khung Công cụ test.
/// </summary>
public partial class CharacterCreateScreen : UiScreen
{
    public ContentDatabase Content { get; set; } = null!;
    public string SaveRoot { get; set; } = "";
    public string RawDir { get; set; } = "";
    public bool TestQuick { get; set; }
    private CheckBox _test = null!;
    public string ConfirmText { get; set; } = "Tạo nhân vật và vào game";
    public Action<CharacterChoice, bool>? OnCreated;

    private string _sect = "", _branch = "";
    private LineEdit _name = null!;
    private Label _nameErr = null!, _desc = null!, _branchTitle = null!;
    private Button _create = null!;
    private SectModelPreview _preview = null!;
    private readonly ButtonGroup _group = new();
    private readonly Dictionary<string, Button> _buttons = new();

    protected override void Build()
    {
        var card = ScreenKit.Card(new Vector2(1180, 640), 18);
        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 10);
        root.AddChild(ScreenKit.Text("TẠO NHÂN VẬT", VlktTheme.FontTitle, UiColors.Accent, true));

        var cols = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        cols.AddThemeConstantOverride("separation", 16);

        // Cột trái: nhánh phái theo môn phái
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(330, 0), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 4);
        foreach (var sect in Content.Sects.Values)
        {
            var seenSkillSets = new HashSet<string>(StringComparer.Ordinal);
            int hiddenBranches = 0;
            var h = ScreenKit.Text($"{sect.Name} · hệ {UiTextFormatter.Element(sect.Element)}", VlktTheme.FontSmall, UiColors.JadeLight);
            h.AddThemeConstantOverride("line_spacing", 0);
            var branchButtons = new List<(SectBranchDef Branch, Button Button)>();
            foreach (var br in sect.Branches)
            {
                string skillSet = string.Join("|", br.SkillIds);
                if (!seenSkillSets.Add(skillSet))
                {
                    hiddenBranches++;
                    continue;
                }
                var b = new Button { ToggleMode = true, ButtonGroup = _group, Text = br.Name, Alignment = HorizontalAlignment.Left, CustomMinimumSize = new Vector2(0, 32) };
                string sid = sect.Id, bid = br.Id;
                b.Pressed += () => Select(sid, bid);
                branchButtons.Add((br, b));
                _buttons[sid + "/" + bid] = b;
            }
            if (branchButtons.Count == 0) continue;
            list.AddChild(h);
            foreach (var (_, button) in branchButtons) list.AddChild(button);
            if (hiddenBranches > 0)
                GD.Print($"[CHAR_CREATE] {sect.Name}: ẩn {hiddenBranches} nhánh trùng toàn bộ bộ kỹ năng");
        }
        scroll.AddChild(list);
        cols.AddChild(scroll);

        // Giữa: model 3D
        _preview = new SectModelPreview(RawDir);
        cols.AddChild(_preview);

        // Phải: mô tả, tên, test, nút
        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        right.AddThemeConstantOverride("separation", 8);
        _branchTitle = ScreenKit.Text("", VlktTheme.FontHeader, UiColors.Accent, true);
        right.AddChild(_branchTitle);
        _desc = ScreenKit.Dim("", VlktTheme.FontSmall);
        _desc.CustomMinimumSize = new Vector2(280, 0);
        right.AddChild(_desc);
        right.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });

        right.AddChild(ScreenKit.Text("Tên nhân vật", VlktTheme.FontSmall, UiColors.TextDim));
        _name = new LineEdit { PlaceholderText = "2–16 ký tự", MaxLength = 24, CustomMinimumSize = new Vector2(0, 40) };
        _name.TextChanged += _ => ValidateName(false);
        _name.TextSubmitted += _ => OnConfirm();
        var names = new HBoxContainer();
        _name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        names.AddChild(_name);
        names.AddChild(ScreenKit.Small("Đổi tên gợi ý", SuggestName, 128));
        right.AddChild(names);
        _nameErr = ScreenKit.Text("", VlktTheme.FontSmall, UiColors.Error);
        right.AddChild(_nameErr);

        var (tools, check) = ScreenKit.TestToolsBox(TestQuick);
        _test = check;
        check.Toggled += on => TestQuick = on;
        right.AddChild(tools);
        cols.AddChild(right);
        root.AddChild(cols);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        row.AddChild(ScreenKit.Small("Quay lại (Esc)", () => OnBack?.Invoke(), 150));
        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _create = ScreenKit.Big(ConfirmText, OnConfirm, 320, true);
        row.AddChild(_create);
        root.AddChild(row);
        card.AddChild(root);
        AddChild(ScreenKit.Centered(card));

        var first = Content.Sects.Values.First();
        Select(first.Id, first.Branches[0].Id);
        ValidateName(false);
    }

    private void Select(string sectId, string branchId)
    {
        _sect = sectId; _branch = branchId;
        if (_buttons.TryGetValue(sectId + "/" + branchId, out var b)) b.SetPressedNoSignal(true);
        var sect = Content.Sects[sectId];
        var br = sect.Branches.First(x => x.Id == branchId);
        _branchTitle.Text = br.Name;
        string kind = br.PrimaryDamageKind switch { DamageKind.Internal => "Nội công", DamageKind.Poison => "Độc sát", _ => "Ngoại công" };
        _desc.Text = $"Môn phái: {sect.Name}\nNgũ hành: {UiTextFormatter.Element(sect.Element)}\nVũ khí: {br.WeaponType}\nSát thương: {kind}\nKhu khởi đầu: {UiTextFormatter.Zone(sect.HomeZoneId)}";
        _preview.ShowSect($"{sectId}:{branchId}");
    }

    private void SuggestName()
    {
        string suggestion = CharacterNameValidator.Suggest(_name.Text, id => SaveSlotCatalog.Exists(SaveRoot, id));
        if (suggestion.Length > 0) _name.Text = suggestion;
        ValidateName(false);
        _name.GrabFocus();
        _name.SelectAll();
    }

    private bool ValidateName(bool showEmpty)
    {
        string? err = CharacterNameValidator.Validate(_name.Text);
        if (err == null && (_name.Text.Trim().StartsWith("_deleted_", StringComparison.OrdinalIgnoreCase) ||
            !CharacterNameValidator.AvailableForJoin(CharacterNameValidator.ToPlayerId(_name.Text), Array.Empty<string>())))
            err = "Tên này được hệ thống dành riêng.";
        if (err == null && SaveSlotCatalog.Exists(SaveRoot, CharacterNameValidator.ToPlayerId(_name.Text)))
            err = "Đã có nhân vật tên này. Hãy chọn tên khác.";
        bool empty = string.IsNullOrWhiteSpace(_name.Text);
        _nameErr.Text = err != null && (showEmpty || !empty) ? err : "";
        _create.Disabled = err != null;
        return err == null;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationVisibilityChanged && Visible && _name != null)
        {
            _test.ButtonPressed = TestQuick;
            _create.Text = ConfirmText;
            SuggestName();
        }
    }

    protected override void OnConfirm()
    {
        if (!ValidateName(true)) return;
        string n = _name.Text.Trim().Normalize();
        OnCreated?.Invoke(new CharacterChoice(CharacterNameValidator.ToPlayerId(n), n, _sect, _branch, true), TestQuick);
    }
}
