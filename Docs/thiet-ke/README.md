# Vùng Cách Ly

Tài liệu thiết kế cho game zombie 3D low poly, sinh tồn kết hợp hành động. Hai người chơi online trên Windows, điều khiển Thiên và Mỹ. Mỗi người tự chọn góc nhìn thứ nhất hoặc thứ ba. Chiến dịch chia theo chương, có nơi trú và hướng tới 15–25 giờ cho lần chơi đầu.

**Phần mở đầu đã chốt:** Cần Thơ, năm 2030. Thiên và Mỹ sống cùng nhau trong phòng trọ trên lầu 6 của một khu dân cư. Sau vài ngày trú tại chỗ, họ phải lấy đồ có sẵn trong nhà để tự vệ và rời tòa nhà khi thành phố thất thủ, vật tư cạn dần. Đích đến là đồn cảnh sát cách khoảng 20 km. Xe đã hết xăng, nên họ phải xoay xở với chặng đường phía trước. Phạm vi chính xác của Chương 1 và diễn biến tiếp theo còn mở.

**Hướng chiến dịch:** từ Cần Thơ ra Bắc, qua rừng núi Tây Bắc, Sa Pa có tuyết và xuống Lào Cai trước khi tới Hà Nội. Hà Nội là nơi cuối cùng còn đứng vững. [Tuyến truyện tám chương](03-cot-truyen.md)

| Tài liệu | Mở khi cần chỉnh |
| --- | --- |
| [Gameplay](01-gameplay.md) | Điều khiển, sinh tồn, chiến đấu và phối hợp |
| [Nhân vật và năng lực](11-nhan-vat-va-nang-luc.md) | Các bộ điểm mạnh của Thiên và Mỹ, cách chọn và cân bằng |
| [Zombie và AI](02-zombie-ai.md) | Phát hiện, hành vi, tín hiệu và biến thể |
| [Cốt truyện](03-cot-truyen.md) | Nhân vật, sự kiện, bí ẩn và diễn biến theo chương |
| [Hồ sơ nhân vật](12-ho-so-nhan-vat.md) | Tính cách, mục tiêu, quan hệ và giọng thoại |
| [Kịch bản Chương 1](13-kich-ban-chuong-01.md) | Thoại từng cảnh, nhánh chơi và câu nói khi phối hợp |
| [Kịch bản chiến dịch](14-kich-ban-chien-dich.md) | Cảnh thoại trọng tâm Chương 2–8 và hai kết thúc |
| [Chương và thiết kế màn](04-chuong-va-thiet-ke-man.md) | Tuyến đường, mục tiêu, nhịp chơi và checkpoint |
| [Mỹ thuật và âm thanh](05-my-thuat-va-am-thanh.md) | Hình ảnh, ánh sáng, đạo cụ và âm thanh |
| [UI và trải nghiệm](06-ui-va-trai-nghiem.md) | Màn hình, lời nhắc, cài đặt và trạng thái phiên |
| [Kỹ thuật và multiplayer](07-ky-thuat-va-multiplayer.md) | Godot, kết nối, đồng bộ và lưu game |
| [Quy trình sản xuất](08-quy-trinh-san-xuat.md) | Blender, Codex, duyệt nội dung và quản lý asset |
| [Roadmap](09-roadmap.md) | Thứ tự sản xuất và tiêu chí hoàn thành từng mốc |
| [Kiểm thử và chất lượng](10-kiem-thu-va-chat-luong.md) | Ca kiểm thử, chơi thử và bằng chứng |

## Cách cập nhật

- **Đã chốt** là quyết định của chủ dự án. **Đề xuất** là phương án để thử và sửa. **Còn mở** là câu hỏi chưa có đáp án.
- Chỉnh ở file sở hữu quyết định trước. Dùng mã như `CH-01`, `GP-NOISE` và `AI-COMMON` khi file khác cần tham chiếu. Ví dụ, quy tắc cứu đồng đội nằm trong Gameplay; phần Kỹ thuật chỉ mô tả cách hai máy đồng bộ nó.
- Nếu đổi một mốc truyện, kiểm tra thẻ chương liên quan, trạng thái nhiệm vụ và các ca kiểm thử. Khi hoàn tất chơi thử, ghi ngày, bản build và quyết định ngay trong file liên quan.
