# Prompt Figma cho Vùng Cách Ly

Thiết kế bộ giao diện desktop cho **Vùng Cách Ly**, game sinh tồn zombie 3D low poly dành cho một người hoặc hai người co-op. Dùng tiếng Việt có dấu. Chương đầu diễn ra tại căn 0603, tầng 6, chung cư Hiên Nam ở Cần Thơ năm 2030. Thiên làm IT, Mỹ làm thương mại điện tử. Cảm giác ban đầu là một nơi có người ở, sau đó căng dần khi điện chập chờn và tài nguyên cạn. Dùng ảnh gameplay đính kèm làm nền để thử độ đọc.

## Hướng mỹ thuật

Dựa vào biển tầng men xanh, chữ kem, nẹp đồng xỉn và bảng thông báo cư dân. Dùng xanh đen `#142420` cho nền, kem `#F1E6D0` cho chữ, xanh gốm `#78958A` cho trạng thái bình thường, đồng `#CAAA70` cho tiêu điểm và đỏ gạch `#C35A47` cho cảnh báo. Ưu tiên nền tối bán trong suốt, góc vuông hoặc bo 4 px, viền mảnh và khoảng thở rộng. Dùng **Barlow Condensed** cho tiêu đề và **Be Vietnam Pro** cho nội dung, phím và phụ đề. Kiểm tra toàn bộ dấu tiếng Việt trên font đã chọn.

## Frame và luồng tương tác

1. **Menu chính và phòng chờ.** Các nút “Chơi một mình”, “Tạo phòng”, “Vào phòng” và “Cài đặt”. Phòng chờ có ô địa chỉ IP, hai vị trí Thiên và Mỹ cùng trạng thái “Đang chờ”, “Đã kết nối” và “Sẵn sàng”.
2. **HUD trong game.** Góc trên trái có “Hiên Nam · Tầng 6” và mục tiêu hiện tại, ví dụ “Kiểm tra tiếng động ngoài hành lang”. Giữa màn hình có tâm ngắm nhỏ, ngay dưới là nhãn theo vật đang ngắm như “[E] Mở cửa căn 0603”, “[E] Đóng cửa thoát hiểm”, “[E] Đọc bản tin” hoặc “[E] Mở vòi nước”. Khi vật ngoài tầm, ẩn nhãn. Khi có người chắn cửa, hiện “Lùi khỏi tầm mở cửa rồi thử lại”. Bố trí sức khỏe, thể lực và trạng thái đồng đội sát các cạnh để giữ tầm nhìn ở giữa.
3. **Xem vật dụng.** Thiết kế thẻ ngắn cho bản tin Cần Thơ và kiện hàng của Mỹ, có tiêu đề và nội dung đọc ngay được. Giữ cảnh 3D và lời nhắc điều khiển dễ nhìn. Tạo biến thể cho thông báo đã nhặt và vật đang được đồng đội dùng.
4. **Tạm dừng.** Dùng cảnh đang chơi làm nền tối nhẹ, tiêu đề “Tạm dừng” và nút chính “Tiếp tục”. Gắn ESC để mở và đóng overlay. Trong solo, thế giới đứng yên. Trong co-op, hiện “Đồng đội vẫn đang chơi” dưới tiêu đề. Nối “Tiếp tục” về chính cảnh và trạng thái đang chơi. Cho “Cài đặt” mở lớp con và quay về màn tạm dừng.
5. **Kho đồ và cài đặt.** Kho có ô đã dùng, mô tả vật và thao tác “Dùng”, “Đưa”, “Thả”. Cài đặt có độ nhạy chuột, FOV, FPS/TPS, phụ đề, âm lượng và giảm rung camera. Xem hai frame này là đề xuất cho các mốc phát triển sau.

Làm frame 1920 × 1080 và biến thể 1366 × 768. Dùng Auto Layout, khoảng cách theo bội 8 px và component variants cho mặc định, hover, focus, nhấn, khóa và cảnh báo. Giữ tương phản chữ thường tối thiểu 4.5:1 trên cả hành lang sáng lẫn cầu thang tối, hiển thị focus bàn phím rõ và đi kèm chữ hoặc biểu tượng cho mọi tín hiệu màu. Đặt tên layer và component theo chức năng để dễ chuyển sang Control nodes và Theme của Godot. Liên kết prototype từ menu vào game, tương tác bằng E, tạm dừng bằng ESC rồi trở lại đúng cảnh.
