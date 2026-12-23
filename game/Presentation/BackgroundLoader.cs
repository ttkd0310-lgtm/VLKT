using System;
using System.Collections.Generic;
using System.Threading;
using Godot;

namespace VLKT.Presentation;

/// <summary>
/// Một luồng nền đọc file GLB và dựng cảnh từ nó, để khung hình không đứng lại khi vào vùng mới. Kết quả chỉ là node chưa gắn vào
/// cây cảnh; luồng chính nhận về rồi mới dùng. Chỉ chạy một việc một lúc.
/// </summary>
public static class BackgroundLoader
{
    /// <summary>Bật nạp nền cả khi chạy không có màn hình (để thử).</summary>
    public const string ForceArgument = "nap-nen";
    private const int DrainTimeoutMs = 3000;

    private static readonly object Gate = new();
    private static readonly Queue<Action> Jobs = new();
    private static Thread? _thread;
    private static bool _busy;

    /// <summary>
    /// Trình vẽ giả của chế độ không màn hình không cho tạo mesh và texture từ luồng khác, nên ở đó model vẫn nạp trên luồng chính.
    /// </summary>
    public static bool CanLoadModels { get; } =
        DisplayServer.GetName() != "headless" || Array.IndexOf(OS.GetCmdlineUserArgs(), ForceArgument) >= 0;

    /// <summary>Xếp một việc vào hàng đợi. Việc tự bắt lỗi của nó và tự đưa kết quả về luồng chính.</summary>
    public static void Run(Action job)
    {
        lock (Gate)
        {
            Jobs.Enqueue(job);
            if (_thread == null)
            {
                _thread = new Thread(Loop) { IsBackground = true, Name = "VLKT model loader", Priority = ThreadPriority.BelowNormal };
                _thread.Start();
            }
            Monitor.PulseAll(Gate);
        }
    }

    /// <summary>Bỏ các việc chưa chạy và chờ việc đang chạy xong; gọi trước khi thoát game.</summary>
    public static void Drain()
    {
        lock (Gate)
        {
            Jobs.Clear();
            long deadline = System.Environment.TickCount64 + DrainTimeoutMs;
            while (_busy && deadline - System.Environment.TickCount64 is > 0 and var left)
                Monitor.Wait(Gate, (int)left);
        }
    }

    private static void Loop()
    {
        while (true)
        {
            Action job;
            lock (Gate)
            {
                while (Jobs.Count == 0) Monitor.Wait(Gate);
                job = Jobs.Dequeue();
                _busy = true;
            }
            try
            {
                job();
            }
            catch (Exception ex)
            {
                GD.PushWarning($"[BackgroundLoader] {ex}");
            }
            finally
            {
                lock (Gate)
                {
                    _busy = false;
                    Monitor.PulseAll(Gate);
                }
            }
        }
    }
}
