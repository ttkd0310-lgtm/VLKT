using System;
using Godot;
using VLKT.Core;
using VLKT.Net;

namespace VLKT.UI;

/// <summary>Bảng nhiệm vụ Sư Môn ở Chưởng Môn: chọn 1 trong 3, trả và nhận tiếp trong một lần bấm, đi thẳng tới bãi quái.</summary>
public partial class NpcDialogWindow
{
    private const int SuMonMenuOption = 50, SuMonTalkSlot = 123, SuMonCancelSlot = 124, SuMonMilestoneSlot = 125;

    /// <summary>Mở bảng Sư Môn; chưa có gì để chọn thì xin danh sách nhiệm vụ luôn.</summary>
    public void OpenSuMon(PlayerSession s)
    {
        _mode = ViewMode.SuMon;
        _gridTitle = "Nhiệm Vụ Sư Môn";
        var st = s.Progression.Repeatable;
        if (!st.SuMonActive && st.SuMonOffers.Count == 0) SuMonSlot(SuMonTalkSlot);
        ScheduleRefresh();
    }

    private void SuMonSlot(int slot)
    {
        _main.Net.DoUiAction("shop_slot", slot.ToString());
        ScheduleRefresh();
    }

    private void BuildSuMonView(PlayerSession s)
    {
        var st = s.Progression.Repeatable;
        var env = _main.Net.BuildRepeatableEnv(s);
        SetContentSize(new Vector2(400, 420));
        _content.AddChild(SuMonLine($"Tích lũy nhiệm vụ {st.SuMonPoints:N0} · Bậc {SuMonRules.TierFor(st.SuMonPoints)}", UiColors.GoldBright));

        if (st.SuMonActive) BuildSuMonTask(st, env);
        else if (st.SuMonOffers.Count == 0) _content.AddChild(SuMonLine("Đang chờ Chưởng Môn giao nhiệm vụ...", UiColors.TextDim));
        else
        {
            _content.AddChild(SuMonLine("Chọn một nhiệm vụ:", UiColors.Text));
            for (int i = 0; i < st.SuMonOffers.Count; i++)
            {
                int index = i;
                var o = st.SuMonOffers[i];
                var (exp, diem, danhVong) = SuMonRules.RewardPreview(env, o.Tier, o.Kind == SuMonKind.Boss);
                var btn = CreateMenuOptionButton(SuMonRules.OfferTitle(o, env.UnitName),
                    $"{UiTextFormatter.Number(exp)} kinh nghiệm, {diem} cống hiến, {danhVong} danh vọng");
                btn.Pressed += () => { _main.Net.DoUiAction("su_mon_pick", "", "", index); ScheduleRefresh(); };
                _content.AddChild(btn);
            }
        }

        _content.AddChild(new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill });
        int ready = st.SuMonPoints / 10 - st.SuMonMilestone;
        var nav = new HBoxContainer();
        nav.AddThemeConstantOverride("separation", 8);
        nav.AddChild(ScreenKit.Small("← Quay lại", () => { _mode = ViewMode.Menu; _gridTitle = ""; ScheduleRefresh(); }, 105));
        var milestone = ScreenKit.Small(ready > 0 ? $"Nhận thưởng mốc {(st.SuMonMilestone + 1) * 10}"
            : $"Mốc {(st.SuMonMilestone + 1) * 10}: còn {SuMonRules.QuestsUntil(st, (st.SuMonMilestone + 1) * 10)} nhiệm vụ", () => SuMonSlot(SuMonMilestoneSlot), 220);
        milestone.Disabled = ready <= 0;
        nav.AddChild(milestone);
        _content.AddChild(nav);
    }

    private void BuildSuMonTask(RepeatableQuestState st, RepeatableQuestEnv env)
    {
        bool done = st.SuMonRemaining <= 0;
        _content.AddChild(SuMonLine(SuMonRules.TaskText(env), done ? UiColors.Good : UiColors.Text));
        if (!done && !st.SuMonEliteHunt && st.SuMonBoss == "" && !st.SuMonEliteDone && st.SuMonTotal > 0)
            _content.AddChild(SuMonLine($"Diệt được một nửa, một Tinh Anh sẽ xuất hiện. Hạ nó được tính bằng {SuMonRules.EliteKillWorth} con.", UiColors.TextDim));
        if (done)
        {
            _content.AddChild(ScreenKit.Small("Trả nhiệm vụ và nhận tiếp", () => SuMonSlot(SuMonTalkSlot), 260));
            return;
        }
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        row.AddChild(ScreenKit.Small("Tới bãi quái", () => { _main.Net.DoUiAction("su_mon_go", "target"); Manager?.Close(WindowId); }, 150));
        row.AddChild(ScreenKit.Small("Hủy nhiệm vụ", () => SuMonSlot(SuMonCancelSlot), 150));
        _content.AddChild(row);
    }

    private static Label SuMonLine(string text, Color color)
    {
        var l = ScreenKit.Text(text, VlktTheme.FontSmall, color);
        l.CustomMinimumSize = new Vector2(360, 0);   // có bề rộng trước thì chữ tự xuống dòng mới không kéo cao cửa sổ
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return l;
    }
}
