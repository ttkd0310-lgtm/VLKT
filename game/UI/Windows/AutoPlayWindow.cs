using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.Core.AutoPlay;

namespace VLKT.UI;

public partial class AutoPlayWindow : GameWindow
{
    private readonly MainController _main;
    private Label _headerLabel = null!;
    private HBoxContainer _tierRow = null!;
    private readonly Button[] _tierBtns = new Button[4];
    private VBoxContainer _resourceBox = null!;
    private VBoxContainer _comboBox = null!;
    private Label _status = null!;
    private bool _editBoss;
    private bool _advanced;
    private bool _showRules;
    private TabContainer _tabs = null!;
    private VBoxContainer _skillsTab = null!;
    private VBoxContainer _settingsTab = null!;
    private RichTextLabel _logText = null!;
    private VBoxContainer _dpsBox = null!;

    private double _liveTick;
    private string _lastBranchSig = "";

    public AutoPlayWindow(MainController main)
    {
        _main = main;
        WindowId = "autoplay";
        WindowTitle = "Chế Độ Auto";
        HelpText = "Chọn Chiến đấu để tự chọn mục tiêu hoặc Treo máy để tự luyện cấp. Cấu hình tự lưu theo nhân vật. Về mặc định đặt lại cả hai bộ kỹ năng.";
        SetContentSize(new Vector2(610, 535));
    }

    protected override void Build()
    {
        var root = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 6);
        Body.AddChild(root);

        // Đầu cửa sổ: tên phái/nhánh + nút Về mặc định
        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 8);
        _headerLabel = ScreenKit.Text("", VlktTheme.FontHeader, UiColors.GoldBright, true);
        _headerLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        topRow.AddChild(_headerLabel);

        var resetBtn = new Button { Text = "Đặt lại hai bộ", FocusMode = FocusModeEnum.All };
        resetBtn.AddThemeFontSizeOverride("font_size", VlktTheme.FontSmall);
        var confirm = new ConfirmationDialog { Title = "Đặt lại hai bộ kỹ năng?", DialogText = "Xóa combo và khôi phục kỹ năng mặc định của cả hai bộ.", OkButtonText = "Đặt lại", CancelButtonText = "Hủy" };
        AddChild(confirm);
        resetBtn.Pressed += () => confirm.PopupCentered();
        confirm.Confirmed += () => { _main.AutoPlay.ResetToPreset(); RebuildStaticTabs(); Refresh(); };
        topRow.AddChild(resetBtn);
        root.AddChild(topRow);

        // Chọn mức Auto
        _tierRow = new HBoxContainer();
        _tierRow.AddThemeConstantOverride("separation", 4);
        for (int i = 0; i < 4; i++)
        {
            var tier = (AutoPlayTier)i;
            var btn = new Button
            {
                Text = VLKT.AutoPlay.AutoPlayDriver.TierLabel(tier),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                FocusMode = FocusModeEnum.All
            };
            btn.AddThemeFontSizeOverride("font_size", VlktTheme.FontSmall);
            btn.Pressed += () => { _main.AutoPlay.SetTier(tier); RefreshLive(); };
            _tierBtns[i] = btn;
            _tierRow.AddChild(btn);
        }
        root.AddChild(_tierRow);

        _status = Hint("");
        root.AddChild(_status);
        _tabs = new TabContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        root.AddChild(_tabs);
        _settingsTab = WrapScroll("Cơ bản");
        _skillsTab = WrapScroll("Kỹ năng & Combo");
        var logWrap = new VBoxContainer { Name = "Thống kê", SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _resourceBox = new VBoxContainer();
        logWrap.AddChild(_resourceBox);
        var stats = new ScrollContainer { CustomMinimumSize = new Vector2(0, 112) };
        _dpsBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        stats.AddChild(_dpsBox);
        logWrap.AddChild(stats);
        logWrap.AddThemeConstantOverride("separation", 4);
        var clearLogBtn = new Button { Text = "Xoá nhật ký", SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd, FocusMode = FocusModeEnum.All };
        clearLogBtn.AddThemeFontSizeOverride("font_size", VlktTheme.FontSmall);
        clearLogBtn.Pressed += () => { _main.AutoPlay.State.Log.Clear(); RefreshLive(); };
        var logHead = new HBoxContainer();
        logHead.AddChild(Hint("Nhật ký Auto"));
        logHead.AddChild(clearLogBtn);
        logWrap.AddChild(logHead);
        _logText = new RichTextLabel
        {
            BbcodeEnabled = true,
            ScrollFollowing = true,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        _logText.AddThemeFontSizeOverride("normal_font_size", VlktTheme.FontSmall);
        logWrap.AddChild(_logText);
        _tabs.AddChild(logWrap);

        _tabs.TabChanged += _ => RefreshLive();
    }

    private VBoxContainer WrapScroll(string title)
    {
        var scroll = new ScrollContainer { Name = title, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        var box = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(box);
        _tabs.AddChild(scroll);
        return box;
    }

    public override void OnOpened()
    {
        base.OnOpened();
        _lastBranchSig = "";
        _editBoss = _main.AutoPlay.State.Sequence.BossActive || (!_main.AutoPlay.Config.AutoSwitchBoss && _main.AutoPlay.Config.UseBossManually);
        _tabs.CurrentTab = 0;
        Refresh();
        _tierBtns[Math.Clamp((int)_main.AutoPlay.Config.Tier, 0, 3)].GrabFocus();
    }

    public override void Refresh()
    {
        var s = _main.Net.LocalSession;
        if (s == null || _headerLabel == null) return;
        string sig = $"{s.Entity.SectId}/{s.Entity.Branch}:{s.Entity.SkillLevels.Values.Sum()}";
        if (sig != _lastBranchSig)
        {
            _lastBranchSig = sig;
            RebuildStaticTabs();
        }
        RefreshLive();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (!Visible || (_liveTick += delta) < 0.25) return;
        _liveTick = 0;
        RefreshLive();
    }

    private void RebuildStaticTabs()
    {
        var s = _main.Net.LocalSession;
        if (s == null) return;
        var e = s.Entity;
        var sect = _main.Content.Sects.GetValueOrDefault(e.SectId);
        var branch = sect?.Branches.FirstOrDefault(b => b.Id == e.Branch) ?? sect?.Branches.FirstOrDefault();
        var preset = _main.Content.GetAutoPreset(e.SectId, e.Branch);
        var cfg = s.AutoPlay;

        string sectName = sect?.Name ?? e.SectId;
        string branchName = branch?.Name ?? e.Branch;
        _headerLabel.Text = branchName.StartsWith(sectName, StringComparison.Ordinal) ? branchName : $"{sectName} — {branchName}";

        var branchSkills = branch == null
            ? new List<SkillDefinition>()
            : branch.SkillIds
                .Select(id => _main.Content.Skills.GetValueOrDefault(id))
                .Where(k => k != null && !k.IsPassive)
                .Select(k => k!)
                .ToList();

        ClearChildren(_skillsTab);
        var learned = branchSkills.Where(k => e.SkillLevels.GetValueOrDefault(k.Id) > 0).ToList();
        AutoSkillSet set = _editBoss ? cfg.Boss : cfg;
        BuildComboEditor(learned, e, cfg, set, preset);
        if (_showRules) RebuildSkillsTab(learned, e, set, preset);
        RebuildSettingsTab(branchSkills, cfg, preset);
    }

    private void RebuildSkillsTab(List<SkillDefinition> skills, CombatEntity e, AutoSkillSet cfg, AutoBranchPreset? preset)
    {

        // Bảo đảm thứ tự ưu tiên chứa đủ chiêu tấn công để đổi thứ tự
        var order = cfg.SkillPriorityOrder.Count > 0
            ? new List<string>(cfg.SkillPriorityOrder)
            : new List<string>(preset?.Priority ?? new List<string>());
        foreach (var sk in skills)
            if (!order.Contains(sk.Id)) order.Add(sk.Id);

        var grouped = skills
            .OrderBy(sk => order.IndexOf(sk.Id))
            .GroupBy(sk => RoleGroupLabel(AutoSkillClassifier.Classify(sk, Math.Max(1, e.SkillLevels.GetValueOrDefault(sk.Id, 1)), preset)));

        foreach (var grp in grouped)
        {
            var grpIds = grp.Select(sk => sk.Id).ToList();
            _skillsTab.AddChild(ScreenKit.Text($"— {grp.Key} —", VlktTheme.FontSmall, UiColors.GoldBright, true));
            foreach (var sk in grp)
            {
                int lv = e.SkillLevels.GetValueOrDefault(sk.Id, 0);
                var role = AutoSkillClassifier.Classify(sk, Math.Max(1, lv), preset);
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 4);

                var nameLbl = ScreenKit.Text(lv > 0 ? $"{sk.Name} (Cấp {lv})" : $"{sk.Name} (Chưa học)",
                    VlktTheme.FontSmall, lv > 0 ? UiColors.Text : UiColors.TextDim);
                nameLbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                row.AddChild(nameLbl);

                if (grpIds.Count > 1 && grp.Key == RoleGroupLabel(AutoSkillRole.SingleTarget))
                {
                    var up = ActionButton("▲", () => MoveSkillOrderInGroup(cfg, order, grpIds, sk.Id, -1));
                    var down = ActionButton("▼", () => MoveSkillOrderInGroup(cfg, order, grpIds, sk.Id, 1));
                    up.Disabled = sk.Id == grpIds[0];
                    down.Disabled = sk.Id == grpIds[^1];
                    row.AddChild(up);
                    row.AddChild(down);
                }

                // Chế độ riêng cho chiêu để dành (Auto theo luật / Chỉ gặp boss / Tự bấm)
                if (role is AutoSkillRole.ReserveBurst or AutoSkillRole.ReserveDefense)
                {
                    var opt = new OptionButton { FocusMode = FocusModeEnum.All };
                    opt.AddThemeFontSizeOverride("font_size", VlktTheme.FontTiny);
                    opt.AddItem("Tự động", (int)ReserveSkillMode.Auto);
                    opt.AddItem("Boss / Tinh Anh", (int)ReserveSkillMode.BossOnly);
                    opt.AddItem("Tự bấm", (int)ReserveSkillMode.Manual);
                    opt.Selected = (int)cfg.GetReserveMode(sk.Id);
                    opt.ItemSelected += idx =>
                    {
                        if (idx == (int)ReserveSkillMode.Manual && cfg.Combo.Contains(sk.Id))
                        {
                            NotifyInvalid("Hãy bỏ chiêu khỏi combo trước khi chuyển sang tự bấm.");
                            opt.Selected = (int)cfg.GetReserveMode(sk.Id);
                            return;
                        }
                        cfg.SetSkillDisabled(sk.Id, false);
                        cfg.ReserveModes[sk.Id] = (ReserveSkillMode)idx;
                        _main.AutoPlay.SaveConfig();
                    };
                    row.AddChild(opt);
                }
                else
                {
                    var toggle = new CheckButton { ButtonPressed = !cfg.IsSkillDisabled(sk.Id), Text = "Auto", FocusMode = FocusModeEnum.All };
                    toggle.AddThemeFontSizeOverride("font_size", VlktTheme.FontTiny);
                    toggle.Toggled += on =>
                    {
                        if (!on && cfg.Combo.Contains(sk.Id))
                        {
                            toggle.SetPressedNoSignal(true);
                            NotifyInvalid("Hãy bỏ chiêu khỏi combo trước khi tắt.");
                            return;
                        }
                        cfg.SetSkillDisabled(sk.Id, !on);
                        _main.AutoPlay.SaveConfig();
                    };
                    row.AddChild(toggle);
                }

                _skillsTab.AddChild(row);
            }
        }
    }

    private void MoveSkillOrderInGroup(AutoSkillSet cfg, List<string> currentOrder, List<string> groupIds, string skillId, int delta)
    {
        int gIdx = groupIds.IndexOf(skillId);
        int gNext = gIdx + delta;
        if (gIdx < 0 || gNext < 0 || gNext >= groupIds.Count) return;
        int idxA = currentOrder.IndexOf(groupIds[gIdx]);
        int idxB = currentOrder.IndexOf(groupIds[gNext]);
        if (idxA < 0 || idxB < 0) return;
        (currentOrder[idxA], currentOrder[idxB]) = (currentOrder[idxB], currentOrder[idxA]);
        cfg.SkillPriorityOrder = new List<string>(currentOrder);
        _main.AutoPlay.SaveConfig();
        RebuildStaticTabs();
    }

    private void RebuildSettingsTab(List<SkillDefinition> skills, AutoPlayConfig cfg, AutoBranchPreset? preset)
    {
        ClearChildren(_settingsTab);

        _settingsTab.AddChild(Hint("Sinh tồn tự hồi phục. Chiến đấu dùng chiêu lên quái bạn chọn. Treo máy tự tìm và đánh quái quanh vị trí ban đầu."));
        _settingsTab.AddChild(ScreenKit.Text("— Sinh tồn (thuốc & cứu nguy) —", VlktTheme.FontSmall, UiColors.GoldBright, true));
        AddSpinRow(_settingsTab, "Uống thuốc sinh lực khi dưới (%):", cfg.HpPotionThresholdPct, 5, 95, 5,
            v => { cfg.HpPotionThresholdPct = v; _main.AutoPlay.SaveConfig(); });
        AddSpinRow(_settingsTab, "Uống thuốc nội lực khi dưới (%):", cfg.MpPotionThresholdPct, 5, 95, 5,
            v => { cfg.MpPotionThresholdPct = v; _main.AutoPlay.SaveConfig(); });
        _settingsTab.AddChild(ScreenKit.Text("— Treo máy —", VlktTheme.FontSmall, UiColors.GoldBright, true));
        AddSpinRow(_settingsTab, "Phạm vi quanh điểm bật Auto (m)", cfg.AnchorRadiusMeters, 5, 80, 1,
            v => { cfg.AnchorRadiusMeters = v; _main.AutoPlay.SaveConfig(); });
        AddCheckRow(_settingsTab, "Né Tinh Anh / Thủ Lĩnh", cfg.AvoidElites,
            on => { cfg.AvoidElites = on; _main.AutoPlay.SaveConfig(); });
        AddCheckRow(_settingsTab, "Tự nhặt đồ trong phạm vi luyện cấp", cfg.AutoPickupLoot,
            on => { cfg.AutoPickupLoot = on; _main.AutoPlay.SaveConfig(); });
        _settingsTab.AddChild(ActionButton(_advanced ? "Thu gọn nâng cao" : "Nâng cao", () => { _advanced = !_advanced; RebuildStaticTabs(); }));
        if (!_advanced) return;
        AddSpinRow(_settingsTab, "Ngưỡng nguy hiểm dùng cứu nguy (%):", cfg.EmergencyHpThresholdPct, 5, 80, 5,
            v => { cfg.EmergencyHpThresholdPct = v; _main.AutoPlay.SaveConfig(); });

        var potRow = new HBoxContainer();
        potRow.AddChild(new Label { Text = "Kiểu chọn thuốc:", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        var potOpt = new OptionButton { FocusMode = FocusModeEnum.All };
        potOpt.AddItem("Mạnh nhất", (int)PotionPickMode.Strongest);
        potOpt.AddItem("Tiết kiệm", (int)PotionPickMode.Economical);
        potOpt.Selected = (int)cfg.PotionMode;
        potOpt.ItemSelected += idx => { cfg.PotionMode = (PotionPickMode)idx; _main.AutoPlay.SaveConfig(); };
        potRow.AddChild(potOpt);
        _settingsTab.AddChild(potRow);

        AddCheckRow(_settingsTab, "Dùng chiêu lướt / Khinh Công khi chạy xa (> 60% máu)", cfg.UseMobilityInAfk,
            on => { cfg.UseMobilityInAfk = on; _main.AutoPlay.SaveConfig(); });

        // Tùy chọn chỉ hiện khi nhánh cần
        bool hasParty = skills.Any(sk => AutoPartySupportRules.IsAllyHealSkill(sk) || AutoPartySupportRules.IsPartyBuffSkill(sk));

        if (hasParty)
        {
            AddCheckRow(_settingsTab, "Bật hỗ trợ đồng đội (hồi máu, buff, giải khống chế)", cfg.EnablePartySupport,
                on => { cfg.EnablePartySupport = on; _main.AutoPlay.SaveConfig(); });
            AddSpinRow(_settingsTab, "Hồi máu đồng đội khi dưới (%):", cfg.AllyHealThresholdPct, 15, 90, 5,
                v => { cfg.AllyHealThresholdPct = v; _main.AutoPlay.SaveConfig(); });
        }

        _settingsTab.AddChild(ScreenKit.Text("— Mật tịch giang hồ —", VlktTheme.FontSmall, UiColors.GoldBright, true));
        AddCheckRow(_settingsTab, "Dùng Lăng Ba Vi Bộ khi treo máy (400 nội lực/giây)", cfg.EnableLangBaAuto,
            on => { cfg.EnableLangBaAuto = on; _main.AutoPlay.SaveConfig(); });
    }

    private void RefreshLive()
    {
        var s = _main.Net.LocalSession;
        if (s == null || _tierBtns[0] == null) return;
        var e = s.Entity;
        var cfg = s.AutoPlay;
        var preset = _main.Content.GetAutoPreset(e.SectId, e.Branch);

        for (int i = 0; i < 4; i++)
        {
            bool active = (int)cfg.Tier == i;
            _tierBtns[i].Modulate = active ? UiColors.GoldBright : Colors.White;
        }

        string setName = _main.AutoPlay.State.Sequence.BossActive ? "Đánh Boss" : "Luyện cấp";
        _status.Text = cfg.Tier switch
        {
            AutoPlayTier.Off => $"Chọn chế độ để bắt đầu. {Keybinds.Label("auto_toggle")} bật/tắt nhanh. Thiết lập được tự lưu.",
            AutoPlayTier.Survival => "Sinh tồn · Tự uống thuốc và dùng chiêu cứu nguy.",
            AutoPlayTier.Combat => $"Chiến đấu · {setName} · Bạn chọn mục tiêu và di chuyển.",
            _ => $"Treo máy · {setName} · Tự tìm quái trong vòng {cfg.AnchorRadiusMeters:0} m."
        };
        if (_tabs.CurrentTab == 0) return;
        if (_tabs.CurrentTab == 1)
        {
            RefreshCombo(s, e, preset);
            return;
        }
        // Cập nhật thanh tài nguyên theo nhánh
        ClearChildren(_resourceBox);
        string rb = preset?.ResourceBar ?? "";
        if (rb == "nokhi")
        {
            var bar = new ProgressBar { MinValue = 0, MaxValue = Math.Max(1, e.MaxNoKhi), Value = e.NoKhi, CustomMinimumSize = new Vector2(0, 18) };
            _resourceBox.AddChild(ScreenKit.Text($"Nộ khí / Tụ khí: {e.NoKhi}/{e.MaxNoKhi}", VlktTheme.FontSmall, UiColors.GoldBright));
            _resourceBox.AddChild(bar);
        }
        else if (rb == "mount")
        {
            bool mounted = NgoaiHinhRules.IsRiding(s.Progression, e, s.Inventory.Equipped.ContainsKey(EquipSlot.Mount));
            string txt = mounted ? "Thú cưỡi: Đang cưỡi" : "Thú cưỡi: CHƯA CƯỠI (chiêu kỵ sẽ bị chặn), nhấn " + Keybinds.Label("ride") + " để lên";
            _resourceBox.AddChild(ScreenKit.Text(txt, VlktTheme.FontSmall, mounted ? UiColors.Good : UiColors.Error));
        }
        else if (rb == "dance")
        {
            string dName = e.IsDancing ? (_main.Content.Skills.GetValueOrDefault(e.DanceSkillId)?.Name ?? e.DanceSkillId) : "Chưa múa";
            _resourceBox.AddChild(ScreenKit.Text($"Vũ đạo hiện tại: {dName}", VlktTheme.FontSmall, UiColors.Accent));
        }
        else if (rb == "pet")
        {
            bool hasPet = _main.Net.IsHost && _main.Net.Combat != null
                && _main.Net.Combat.AllEntities().Any(x => x.IsAlive && x.IsSummon && x.OwnerId == e.Id);
            _resourceBox.AddChild(ScreenKit.Text(hasPet ? "Cương Thi: Đang hiện diện" : "Cương Thi: Chưa triệu hồi",
                VlktTheme.FontSmall, hasPet ? UiColors.Good : UiColors.Warn));
        }
        else if (rb == "comau" && e.CoMau != null)
        {
            string summary = string.Join(" · ", Enum.GetValues<CoKind>().Select(k => $"{k}:{e.CoMau.Count(k)}"));
            _resourceBox.AddChild(ScreenKit.Text($"Cổ Mẫu: {summary}", VlktTheme.FontTiny, UiColors.Accent));
        }
        if (preset is { ItemWarn.Count: > 0 })
        {
            var parts = preset.ItemWarn.Select(kv =>
            {
                string name = _main.Content.Items.GetValueOrDefault(kv.Key)?.Name ?? kv.Key;
                int have = s.Inventory.CountOf(kv.Key);
                return $"{name}: {have}";
            });
            _resourceBox.AddChild(ScreenKit.Text("Vật phẩm tiêu hao: " + string.Join(" · ", parts), VlktTheme.FontTiny, UiColors.TextDim));
        }

        // Nhật ký và sát thương
        var entries = _main.AutoPlay.State.Log.Entries;
        _logText.Text = entries.Count == 0
            ? "[color=#9fb5b0]Chưa có hoạt động auto nào.[/color]"
            : string.Join("\n", entries.Select(en =>
                $"[color=#9fb5b0][{en.TimeSeconds:F1}s][/color] [b]{en.Action}[/b] — {en.Reason} [color=#7fff00]({en.Result})[/color]"));

        // Tab Sát thương (DPS)
        ClearChildren(_dpsBox);
        double nowSec = Time.GetTicksMsec() / 1000.0;
        double dps10 = _main.AutoPlay.DpsMeter.Dps10s(nowSec);
        double dps60 = _main.AutoPlay.DpsMeter.Dps60s(nowSec);
        var dpsHead = new HBoxContainer();
        dpsHead.AddChild(ScreenKit.Text($"Sát thương/giây   ·   10 giây {dps10:N0}   ·   60 giây {dps60:N0}", VlktTheme.FontSmall, UiColors.GoldBright, true));
        dpsHead.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        var clrDps = new Button { Text = "Đặt lại", FocusMode = FocusModeEnum.All };
        clrDps.AddThemeFontSizeOverride("font_size", VlktTheme.FontTiny);
        clrDps.Pressed += () => { _main.AutoPlay.DpsMeter.Clear(); RefreshLive(); };
        dpsHead.AddChild(clrDps);
        _dpsBox.AddChild(dpsHead);

        var breakdown = _main.AutoPlay.DpsMeter.Breakdown(nowSec);
        if (breakdown.Count == 0)
        {
            _dpsBox.AddChild(ScreenKit.Text("Chưa có dữ liệu sát thương trong 60 giây gần nhất.", VlktTheme.FontSmall, UiColors.TextDim));
        }
        else
        {
            foreach (var row in breakdown)
            {
                string skName = row.SkillId == "basic_attack"
                    ? "Đánh thường"
                    : (_main.Content.Skills.GetValueOrDefault(row.SkillId)?.Name ?? row.SkillId);
                _dpsBox.AddChild(ScreenKit.Text($"{skName}: {row.TotalDamage:N0} ({row.SharePct:F1}%)", VlktTheme.FontSmall, UiColors.Text));
            }
        }
    }

    private void RefreshCombo(VLKT.Net.PlayerSession s, CombatEntity e, AutoBranchPreset? preset)
    {
        if (_comboBox == null || !IsInstanceValid(_comboBox)) return;
        // Cập nhật sơ đồ chuỗi chiêu (sáng lên khi cửa sổ đang mở)
        ClearChildren(_comboBox);
        if ((_editBoss ? s.AutoPlay.Boss.Combo : s.AutoPlay.Combo).Count == 0 && preset is { Combos.Count: > 0 })
        {
            double nowCombat = _main.Net.IsHost && _main.Net.Combat != null ? _main.Net.Combat.Time : Time.GetTicksMsec() / 1000.0;
            foreach (var c in preset.Combos)
            {
                var steps = c.Path.Select(id =>
                {
                    string name = _main.Content.Skills.GetValueOrDefault(id)?.Name ?? id;
                    bool open = e.ComboWindows.TryGetValue(id, out var w) && nowCombat >= w.From && nowCombat <= w.Until;
                    return open ? $"[color=#ffdb66][b]{name}[/b][/color]" : name;
                });
                var lbl = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false };
                lbl.AddThemeFontSizeOverride("normal_font_size", VlktTheme.FontTiny);
                string when = c.When switch { "single" => "Dưới 3 quái", "aoe>=3" => "Từ 3 quái", _ => "Mặc định" };
                lbl.Text = $"{when} · " + string.Join(" → ", steps);
                _comboBox.AddChild(lbl);
            }
        }

    }

    private static string RoleGroupLabel(AutoSkillRole role) => role switch
    {
        AutoSkillRole.Toggle => "Duy trì liên tục",
        AutoSkillRole.FreeBuff or AutoSkillRole.CombatBuff => "Tăng sức mạnh",
        AutoSkillRole.ReserveBurst or AutoSkillRole.ReserveDefense => "Để dành (hồi chiêu lâu)",
        AutoSkillRole.EmergencyHeal => "Cứu nguy / Hồi máu",
        AutoSkillRole.AoE or AutoSkillRole.SingleTarget or AutoSkillRole.AutoAttack => "Tấn công & Xoay vòng",
        AutoSkillRole.Mobility => "Di chuyển / Lướt",
        AutoSkillRole.Summon => "Triệu hồi",
        _ => "Khác"
    };

    private static void AddSpinRow(VBoxContainer parent, string label, double val, double min, double max, double step, Action<double> onChanged)
    {
        var row = new HBoxContainer();
        var lbl = ScreenKit.Text(label, VlktTheme.FontSmall, UiColors.Text);
        lbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(lbl);
        var spin = new SpinBox { MinValue = min, MaxValue = max, Step = step, Value = val, CustomMinimumSize = new Vector2(88, 0) };
        spin.ValueChanged += v => onChanged(v);
        row.AddChild(spin);
        parent.AddChild(row);
    }

    private static void AddCheckRow(VBoxContainer parent, string label, bool val, Action<bool> onToggled)
    {
        var cb = new CheckBox { Text = label, ButtonPressed = val, FocusMode = FocusModeEnum.All };
        cb.AddThemeFontSizeOverride("font_size", VlktTheme.FontSmall);
        cb.Toggled += on => onToggled(on);
        parent.AddChild(cb);
    }

    private static void ClearChildren(Node n)
    {
        foreach (var c in n.GetChildren()) { n.RemoveChild(c); c.QueueFree(); }
    }
}
