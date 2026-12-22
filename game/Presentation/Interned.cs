using System.Collections.Concurrent;
using Godot;

namespace VLKT.Presentation;

/// <summary>
/// Tên nút và tên tham số dùng lại cho code chạy mỗi khung hình. Truyền thẳng chuỗi vào GetNodeOrNull / SetShaderParameter / Call
/// khiến Godot tạo một NodePath hoặc StringName mới mỗi lần gọi; mỗi cái là một đối tượng có finalizer, vài trăm nghìn cái dồn lại
/// làm mỗi lần dọn bộ nhớ đứng hình hàng chục mili giây trên cả máy chủ phòng lẫn máy khách.
/// </summary>
public static class Interned
{
    private static readonly ConcurrentDictionary<string, NodePath> Paths = new();
    private static readonly ConcurrentDictionary<string, StringName> Names = new();

    public static NodePath Path(string path) => Paths.TryGetValue(path, out var p) ? p : Paths.GetOrAdd(path, static s => new NodePath(s));
    public static StringName Name(string name) => Names.TryGetValue(name, out var n) ? n : Names.GetOrAdd(name, static s => new StringName(s));
}
