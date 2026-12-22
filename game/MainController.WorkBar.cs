namespace VLKT;

/// <summary>
/// Thanh tiến độ cho việc không phải chiêu thức (thu thập kỹ năng sống, mở Rương Tài Nguyên):
/// đọc <see cref="VLKT.Net.CoopNetworkManager.LocalWork"/> mỗi khung hình và dùng chung thanh thi triển.
/// </summary>
public partial class MainController
{
    private string _workBarLabel = "";
    private double _workBarRemaining;

    private void UpdateWorkBar()
    {
        var bar = Hud.NewHud?.Cast;
        if (bar == null) return;
        if (Net.LocalWork is { } work)
        {
            // Việc mới, hoặc cùng việc nhưng thời gian còn lại tăng lên (vừa xong lại bắt đầu lần kế).
            bool restarted = work.Label != _workBarLabel || work.Remaining > _workBarRemaining + 0.25;
            _workBarRemaining = work.Remaining;
            if (!restarted) return;
            _workBarLabel = work.Label;
            bar.Begin(work.Label, work.Total, work.Total - work.Remaining);
            return;
        }
        if (_workBarLabel == "") return;
        // Bị ngắt giữa chừng: tắt thanh nếu nó vẫn là thanh của việc này (không đụng thanh chiêu thức).
        if (bar.CurrentLabel == _workBarLabel) bar.Cancel();
        _workBarLabel = "";
        _workBarRemaining = 0;
    }
}
