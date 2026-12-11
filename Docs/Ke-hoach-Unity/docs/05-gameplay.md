# Gameplay và hành vi cần khôi phục

## Điều khiển của bản chuyển

| Phím | Kết quả cần đạt |
| --- | --- |
| WASD | Đi bộ theo camera trên mặt sàn và cầu thang. |
| Shift | Chạy khi giữ phím, dừng chạy khi nhả hoặc mở menu. |
| Chuột | Nhìn quanh, khóa con trỏ khi chơi. |
| V | Đổi FPS/TPS tại máy đang điều khiển. |
| E | Tương tác với mục tiêu đang nhìn trong tầm và có đường nhìn hợp lệ. |
| ESC | Mở hoặc đóng pause theo quy tắc bên dưới. |

Movement cần đứng vững ở bậc và dốc, đi qua cửa, tránh kẹt lan can và giữ khoảng cách camera với tường. Animation đi/chạy bám tốc độ thực. Kiểm thay đổi FPS/TPS trong cả solo và co-op.

## Một lượt tương tác

Máy người chơi xác định mục tiêu để hiện nhãn. Khi bấm E, gửi yêu cầu gồm người dùng, định danh vật và điểm tương tác. Host kiểm tầm với, vật cản, trạng thái vật và điều kiện sử dụng rồi cập nhật kết quả. UI và animation phản hồi từ kết quả đó.

Đề xuất giữ tầm tương tác 2,35 m của bản hiện tại làm mốc đầu. Đo từ người chơi để camera TPS có góc nhìn thuận tiện mà vẫn tuân theo khoảng cách dùng đồ.

| Vật đang có | Hành vi chuyển sang Unity |
| --- | --- |
| Cửa căn 0603, WC, thang | Đóng/mở, bản lề, collider, cản thao tác khi có người trong vùng quét. |
| Công tắc | Đổi trạng thái đèn và phản hồi lời nhắc. |
| Vòi nước | Đóng/mở dòng nước nhìn thấy được. |
| Máy tính | Đọc bản tin bằng một thẻ nội dung dễ đọc. |
| Kiện hàng | Đọc thông tin đơn hàng của Mỹ. |

Âm thanh cửa, công tắc và nước là bước tăng phản hồi sau khi tương tác được xác nhận. Cửa cần phản ánh đúng trạng thái mới nhất sau rejoin hoặc tải checkpoint.

## Pause

Solo dùng trạng thái pause để dừng mô phỏng. UI tiếp tục nhận input bằng thời gian độc lập với mô phỏng. Tiếp tục phải giữ vị trí, cửa, đồ đạc và mục tiêu hiện tại. Thử ESC nhiều lần, nút Tiếp tục, focus bàn phím và alt-tab.

Co-op kế thừa hành vi đã thử là mở menu cục bộ và dừng input của người đó, mô phỏng của phòng tiếp tục. HUD ghi “Đồng đội vẫn đang chơi”. Chính sách chờ khi một người mất kết nối nằm trong kế hoạch co-op.

## Tính năng phát triển sau mốc chuyển

1. Nhặt dao bếp bằng E, hiện vật đã lấy và trang bị vào tay.
2. Một zombie nhìn/nghe, tiếp cận, ra đòn có dấu hiệu và nhận sát thương.
3. Đòn cận chiến có nhịp, hit feedback, vùng đánh và chi phí thể lực.
4. Kho đồ, giới hạn mang, tiêu hao, đưa đồ và loot qua phòng.
5. Gục, cứu đồng đội và checkpoint.
6. Cảnh truyện đầu tiên từ sinh hoạt tới chạy về đóng cửa.

Cảm giác khan hiếm được thử bằng đường đi và lượng đồ cụ thể. Một lần chơi ghi số đòn trượt, vật tư dùng, lần phải lùi và lựa chọn phối hợp. Khối lượng bầy và thời gian nghỉ sau giao tranh được chỉnh từ chơi thử hai người.

