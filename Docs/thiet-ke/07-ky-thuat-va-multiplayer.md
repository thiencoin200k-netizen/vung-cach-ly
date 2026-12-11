# 07 · Kỹ thuật và multiplayer

- Nền hiện có là Godot 4.7. Dùng GDScript có kiểu cho gameplay, Godot Resources cho thông số zombie, vật phẩm và nhiệm vụ. Tách session, player, encounter và save theo trách nhiệm sau khi luồng đầu tiên chạy được.
- Hai người Windows, phòng riêng. Máy host chạy mô phỏng chính. Dùng ENet để tạo hoặc vào phòng bằng địa chỉ. Thử loopback trước, sau đó thử trên hai máy khác mạng qua mạng riêng đã thiết lập. Đo kết quả thật trước khi chốt cách phát hành phòng chơi.

| Dữ liệu | Xử lý |
| --- | --- |
| Input, ngắm, FPS/TPS | Máy khách đọc input và điều khiển camera tại chỗ. Gửi input hoặc yêu cầu hành động cho host. |
| Vị trí người chơi và zombie | Host xác nhận trạng thái; máy khách nội suy hình ảnh nhân vật từ xa. Đo độ trễ trước khi mở rộng dự đoán và sửa sai chuyển động. |
| Sát thương, AI, cửa, cứu, kho đồ | Host xác nhận điều kiện hành động và phát kết quả. Vật phẩm và mục tiêu dùng mã ổn định để xử lý thao tác cùng lúc. |
| Vai và bộ điểm mạnh | Lưu mã vai Thiên/Mỹ và mã bộ riêng biệt. Host kiểm tra bộ thuộc đúng vai, đồng bộ cho cả phòng và lưu cùng checkpoint. Hiệu ứng ảnh hưởng vật tư, thể lực hoặc tương tác được host xác nhận. Tùy chọn đổi bộ theo [thiết kế năng lực](11-nhan-vat-va-nang-luc.md). |
| Chương, checkpoint và sự kiện truyện | Host lưu mã phiên bản save, mã checkpoint, cờ nhiệm vụ, kho hai người và lựa chọn truyện. Ghi bản mới qua file tạm rồi thay bản chính, giữ một bản dự phòng để xử lý save lỗi. |
| Mất kết nối | Khi khách rớt, khóa tiến trình phiên. Nếu kết nối lại thành công, cả hai trở về checkpoint gần nhất. Khi host rời, trả khách về menu với thông báo. |

**Luồng chuyển cảnh:** host xác định checkpoint hợp lệ → hai máy tải khu vực → từng máy báo sẵn sàng → host cho bắt đầu. Hủy chuyển nếu khách mất kết nối giữa chừng và áp dụng luồng nối lại. Xác minh cả trường hợp chạy trực tiếp trong editor lẫn bản Windows đóng gói.

**Công cụ:** bắt đầu bằng CLI và log. Bổ sung MCP Godot hoặc Blender khi cần quan sát editor trực tiếp. Xác nhận công cụ đọc đúng project hoặc scene thử trước khi giao thao tác sửa. Chi tiết sử dụng nằm trong [quy trình](08-quy-trinh-san-xuat.md).
