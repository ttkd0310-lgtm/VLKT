# Giai đoạn 7: Dọn mô tả, chú thích và tài liệu

## Các bước

1. Tìm script sinh `game/Content/npc-catalog.json` và `sandbox.json` (`tools/extract/src/import-sandbox-dump.mjs` là điểm bắt đầu; script sinh `npc-catalog.json` chưa xác định được). Sửa chữ tại script hoặc file override, không sửa tay JSON đã sinh.
   - Bỏ hai dòng "Giới hạn 40 lần di chuyển mỗi trận" và "VIP có thể tăng thêm giới hạn…" của Xa Phu. Hai dòng này còn nằm trong danh sách nguyên liệu (`reqMaterials`) của slot 567–576.
   - Đổi "Vô Hạn Hồi Thành Phù (VIP)" thành "Hồi Thành Lịch Duyệt".
2. So sánh JSON trước và sau, bảo đảm chỉ các chuỗi trên thay đổi.
3. `RepeatableQuests.cs`: sửa chú thích `Kz[bang hội]`. Ghi rõ bản gốc dùng cấp VIP, Godot cố ý dùng cấp bang. Không đổi hành vi.
4. `GatherNodes.cs`: sửa chú thích "phần thưởng VIP (Sz7/Sz8/SzV)" thành vật phẩm Thần Nông chưa port.
5. Thêm `docs/specs/lich-duyet.md` với bảng điểm, mốc, quyền lợi và dòng JASS. Cập nhật dòng Danh Hiệu trong `docs/content-inventory.md`.

## Kiểm tra

- Tìm `\bVIP\b` theo tiêu chí nghiệm thu ở [plan.md](plan.md).
- Mở Xa Phu trong game, xem mô tả và thử một chuyến đi.
- Toàn bộ `dotnet test game/Core.Tests` đạt.
