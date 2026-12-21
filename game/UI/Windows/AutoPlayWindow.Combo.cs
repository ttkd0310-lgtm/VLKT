using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.Core.AutoPlay;

namespace VLKT.UI;

public partial class AutoPlayWindow
{
    private Label _errorHint = null!;

    private void NotifyInvalid(string reason)
    {
        _errorHint.Text = reason;
        ToastService.Show(reason, ToastKind.Warn);
    }

    private static Label Hint(string text)
    {
        var label = ScreenKit.Text(text, VlktTheme.FontSmall, UiColors.Text);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return label;
    }

    private static Button ActionButton(string text, Action action)
    {
        var button = new Button { Text = text };
        button.AddThemeFontSizeOverride("font_size", VlktTheme.FontSmall);
        button.Pressed += action;
        return button;
    }

    private void BuildComboEditor(List<SkillDefinition> learned, CombatEntity hero, AutoPlayConfig cfg,
        AutoSkillSet set, AutoBranchPreset? preset)
    {
        void Save()
        {
            _main.AutoPlay.SaveConfig();
            RebuildStaticTabs();
            RefreshLive();
        }
        var profiles = new HBoxContainer();
        foreach (bool boss in new[] { false, true })
        {
            var button = ActionButton(boss ? "Đánh Boss" : "Luyện cấp", () =>
            {
                _editBoss = boss;
                RebuildStaticTabs();
                RefreshLive();
            });
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.ToggleMode = true;
            button.ButtonPressed = boss == _editBoss;
            if (boss == _editBoss) button.Modulate = UiColors.GoldBright;
            profiles.AddChild(button);
        }
        _skillsTab.AddChild(profiles);
        AddCheckRow(_skillsTab, "Tự chuyển sang bộ Đánh Boss khi mục tiêu là Boss", cfg.AutoSwitchBoss,
            on => { cfg.AutoSwitchBoss = on; if (!on) cfg.UseBossManually = _editBoss; Save(); });
        if (!cfg.AutoSwitchBoss)
        {
            bool active = cfg.UseBossManually == _editBoss;
            var use = ActionButton(active ? "Đang dùng bộ này" : "Dùng bộ này cho mọi mục tiêu",
                () => { cfg.UseBossManually = _editBoss; Save(); });
            use.Disabled = active;
            _skillsTab.AddChild(use);
        }

        string Validate(List<string> ids) => AutoSequence.Validate(ids, learned, hero.SkillLevels,
            set, preset, hero.MaxNoKhi, out _);
        void Apply(List<string> ids)
        {
            string error = Validate(ids);
            if (error.Length > 0) { NotifyInvalid(error); return; }
            set.Combo = ids;
            Save();
        }
        var header = new HBoxContainer();
        var title = ScreenKit.Text(set.Combo.Count == 0 ? "Combo mặc định của nhánh" : "Combo tự chọn",
            VlktTheme.FontSmall, UiColors.GoldBright, true);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(title);
        if (set.Combo.Count > 0) header.AddChild(ActionButton("Dùng mặc định", () => Apply(new())));
        _skillsTab.AddChild(header);
        _comboBox = new VBoxContainer();
        _skillsTab.AddChild(_comboBox);
        _skillsTab.AddChild(Hint(set.Combo.Count == 0
            ? "Auto chọn chiêu theo tình huống. Thêm chiêu để tạo chuỗi riêng, bắt đầu từ chiêu đầu tiên."
            : "Auto lặp từ trên xuống, ưu tiên cứu nguy. Đổi mục tiêu sẽ bắt đầu lại."));
        for (int i = 0; i < set.Combo.Count; i++)
        {
            int index = i;
            var row = new HBoxContainer();
            string name = learned.FirstOrDefault(k => k.Id == set.Combo[index])?.Name ?? "Chiêu không còn khả dụng";
            row.AddChild(Hint($"{index + 1}.  {name}"));
            void Move(int to)
            {
                var ids = new List<string>(set.Combo);
                (ids[index], ids[to]) = (ids[to], ids[index]);
                Apply(ids);
            }
            var up = ActionButton("▲", () => Move(index - 1));
            up.Disabled = index == 0;
            var down = ActionButton("▼", () => Move(index + 1));
            down.Disabled = index == set.Combo.Count - 1;
            row.AddChild(up);
            row.AddChild(down);
            row.AddChild(ActionButton("Bỏ", () =>
            {
                var ids = new List<string>(set.Combo);
                ids.RemoveAt(index);
                Apply(ids);
            }));
            _skillsTab.AddChild(row);
        }
        var choices = learned.Where(k => !set.Combo.Contains(k.Id)
            && AutoSequence.Eligible(k, hero.SkillLevels[k.Id], preset)).ToList();
        if (choices.Count > 0)
        {
            var row = new HBoxContainer();
            var select = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, FitToLongestItem = false };
            foreach (var skill in choices)
            {
                select.AddItem(skill.Name);
                string error = Validate(new(set.Combo) { skill.Id });
                select.GetPopup().SetItemTooltip(select.ItemCount - 1, error.Length > 0 ? error : "Có thể thêm vào cuối chuỗi");
            }
            select.Selected = 0;
            row.AddChild(select);
            row.AddChild(ActionButton("+ Thêm chiêu", () => Apply(new(set.Combo) { choices[select.Selected].Id })));
            _skillsTab.AddChild(row);
        }
        else if (set.Combo.Count == 0)
            _skillsTab.AddChild(Hint("Học chiêu tấn công để tạo combo riêng."));
        _errorHint = Hint(Validate(set.Combo));
        _errorHint.Modulate = UiColors.Error;
        _skillsTab.AddChild(_errorHint);
        AddCheckRow(_skillsTab, "Đánh thường khi chờ hồi chiêu trong Treo máy", set.BasicWhileWaiting,
            on => { set.BasicWhileWaiting = on; _main.AutoPlay.SaveConfig(); });
        if (preset?.HoldResource is { } hold)
        {
            string name = _main.Content.Skills.GetValueOrDefault(hold.Skill)?.Name ?? hold.Skill;
            AddCheckRow(_skillsTab, $"Giữ nộ cho {name} khi dùng combo mặc định", set.HoldNoKhiForBoss,
                on => { set.HoldNoKhiForBoss = on; _main.AutoPlay.SaveConfig(); });
        }
        if (preset is { Combos.Count: > 0 } || learned.Any(k => k.NoKhiCost > 0))
            AddSpinRow(_skillsTab, "Nộ để mở chuỗi (0 = tự tính)", set.ComboMinNoKhi, 0, Math.Max(1, hero.MaxNoKhi), 1,
                v => { set.ComboMinNoKhi = (int)v; _main.AutoPlay.SaveConfig(); });
        _skillsTab.AddChild(ActionButton(_showRules ? "Thu gọn danh sách chiêu" : "Bật, tắt và ưu tiên chiêu",
            () => { _showRules = !_showRules; RebuildStaticTabs(); RefreshLive(); }));
        if (_showRules)
            _skillsTab.AddChild(Hint("Mũi tên thay đổi ưu tiên khi dùng combo mặc định. Chiêu để dành có thể tự dùng, chỉ dùng với Boss hoặc Tinh Anh, hoặc để bạn tự bấm."));
    }
}
