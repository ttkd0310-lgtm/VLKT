namespace VLKT.Core;

/// <summary>Danh sách lệnh chat (gõ /help trong game). Khi thêm lệnh mới trong CoopNetworkManager phải thêm dòng tương ứng ở đây.</summary>
public static class ChatCommandHelp
{
    public static readonly (string Syntax, string Meaning, string Example)[] Commands =
    {
        ("/help", "Hiện danh sách lệnh này.", ""),
        ("/vip <tên> <cấp 0-11>", "Chủ phòng cấp VIP cho nhân vật (mở danh hiệu VIP 33-39, 45).", "/vip TieuLong 6"),
        ("-sm | -nc | -tp | -gc <số|max>", "Cộng điểm tiềm năng vào Sức Mạnh, Nội Công, Thân Pháp, Gân Cốt. Mỗi thuộc tính tối đa một nửa tổng điểm tiềm năng (mỗi cấp +2).", "-sm 10"),
        ("-save", "Lưu nhân vật ngay lên máy chủ.", "-save"),
        ("-phai <phái> [nhánh]", "Đổi phái nhanh (chỉ ở chế độ Test).", "-phai nga_my phat_gia"),
        ("/test <phái> [nhánh]", "Bật chế độ Test cho một phái và tạo bù nhìn tập đánh.", "/test thieu_lam tuc_gia"),
        ("/dummies", "Tạo lại các bù nhìn quanh nhân vật.", ""),
        ("/reset", "Hồi đầy máu, nội lực, xoá hồi chiêu, dọn trạng thái.", ""),
        ("/god", "Bật/tắt chế độ Thần (bất tử + 1 hit hạ quái). Chỉ khi bật Test Nhanh.", ""),
        ("/die", "Tự chết để thử màn trọng thương và hồi sinh. Chỉ khi bật Test Nhanh.", ""),
        ("/dg [mã] [ải] [hell]", "Mở bất kỳ phụ bản/ải nào không cần điều kiện (Test Nhanh). Gõ /dg <số> để nhảy ải trong phụ bản hiện tại.", "/dg tang_kiem 3 hell"),
        ("/dgclear", "Hạ ngay mọi quái phụ bản để thử qua ải (Test Nhanh).", ""),
        ("/castall [all | phái,phái]", "Tự thử mọi chiêu của phái (cần /test trước).", "/castall nga_my"),
    };
}
