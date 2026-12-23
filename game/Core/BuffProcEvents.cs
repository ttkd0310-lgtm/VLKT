namespace VLKT.Core;

/// <summary>Cách một buff vừa phát huy tác dụng; chỉ dùng để vẽ nhịp "kích hoạt", không ảnh hưởng số liệu chiến đấu.</summary>
public enum BuffProcKind
{
    /// <summary>Bị đánh thường thì phản sát thương về kẻ đánh (AttackedReflectGanCotScale).</summary>
    Reflect,
    /// <summary>Hoá giải toàn bộ sát thương nhận vào (DamageNegateChancePct).</summary>
    Negate,
    /// <summary>Giảm một nửa sát thương nhận vào (DamageHalveChancePct).</summary>
    Halve,
    /// <summary>Triệt tiêu một lần khống chế (NegateControls theo xác suất, hoặc ControlCharges trừ một lần).</summary>
    ControlNegated,
    /// <summary>Giải khống chế đang dính theo nhịp (CleanseControls).</summary>
    Cleanse,
    /// <summary>Khống chế ngược kẻ đánh thường (AttackerStunChance).</summary>
    AttackerControlled,
    /// <summary>Chiêu đánh thêm một đợt nhờ buff (SecondStrikeBuff).</summary>
    ExtraHit,
    /// <summary>Rút máu thú của mình để hồi cho người mang (DrainPetPct); OtherEntityId = con thú.</summary>
    PetDrain,
}

/// <summary>
/// Buff <paramref name="BuffId"/> trên <paramref name="EntityId"/> vừa phát huy tác dụng. <paramref name="OtherEntityId"/>: kẻ bị
/// phản đòn / bị khống chế ngược (rỗng nếu không có). <paramref name="ChargesLeft"/>: số lần triệt tiêu còn lại (ControlCharges).
/// </summary>
public sealed record BuffProcRecord(string EntityId, string BuffId, BuffProcKind Kind, string OtherEntityId, int ChargesLeft);

/// <summary>Bản gửi qua mạng của <see cref="BuffProcRecord"/>.</summary>
public sealed record BuffProcEventDto(string EntityId, string BuffId, BuffProcKind Kind, string OtherEntityId, int ChargesLeft);
