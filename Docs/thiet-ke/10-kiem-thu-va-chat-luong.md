# 10 · Kiểm thử và chất lượng

| Ca | Cách thử | Kết quả mong đợi |
| --- | --- | --- |
| `QA-01` Kết nối | Một người host, một người tham gia từ máy khác mạng. Đổi vai và chạy lại. | Cả hai vào đúng phòng, chọn được hai nhân vật khác nhau và thấy trạng thái của nhau. |
| `QA-02` Hai góc nhìn | Một người dùng FPS, người kia TPS. Đổi góc ở cửa, cầu thang, sát tường và trong lúc ngắm. | Camera giữ hướng, mục tiêu dễ đọc và va chạm nhất quán. |
| `QA-03` Nhặt đồ đồng thời | Hai người nhặt cùng vật phẩm; lặp khi kho một người đầy. | Vật phẩm có một chủ sở hữu hoặc còn trên sàn nếu không ai nhặt được. Không mất hoặc nhân đôi đồ. |
| `QA-04` Zombie và tiếng động | Qua cùng hành lang bằng đi chậm, đánh lạc hướng và gây ồn trực tiếp. | Người chơi phân biệt được các phản ứng của zombie và giải thích vì sao nó đổi hướng. |
| `QA-05` Gục và cứu | Cứu sát hạn, rời thao tác giữa chừng, để cả hai hết khả năng tiếp tục. | Cả hai máy hiện cùng kết quả và tải đúng điểm khi cả đội thất bại. |
| `QA-06` Nối lại và lưu | Ngắt khách khi đang chơi hoặc chuyển khu. Kết nối lại, đóng và mở lại bản host. | Tải checkpoint đúng, kho và nhiệm vụ đồng nhất. Hai máy không bị kẹt ở màn chờ. |
| `QA-07` Đọc màn và truyện | Người chưa đọc tài liệu chơi đoạn phòng trọ đến xe. | Họ hiểu vì sao phải rời phòng, đích đến là gì và vì sao kế hoạch di chuyển phải đổi. |
| `QA-08` Hiệu năng | Đo ở sảnh, cầu thang và cảnh đông nhất trên hai máy. Thử thêm mạng mô phỏng 50–150 ms và mất gói 1–3% khi có công cụ. | Ghi thời gian khung hình và lỗi mất đồng bộ có thể tái hiện. Mục tiêu ban đầu là 60 FPS ở 1080p trên hai máy thử với cấu hình phù hợp. |
| `QA-09` Áp lực bầy và khan hiếm | Chơi một lần đi vòng và một lần gây ồn ở cùng checkpoint. Ghi đồ trước, sau bầy và lúc vào chặng kế. Thử xuất phát với đạn cạn ở chặng có súng. | Cả hai nhận được tín hiệu báo nguy và hiểu vì sao bầy tới. Có khoảng nghỉ sau cao trào. Hai cách qua màn có giá khác nhau và đội vẫn có phương án khi hết đạn. |
| `QA-10` Điểm mạnh Thiên và Mỹ | Chơi đủ bốn cặp từ hai bộ mẫu mỗi người. Kiểm tra lựa chọn khi tạo phòng, gục, nối lại và tải checkpoint. | Mỗi cặp hoàn thành được mục tiêu. Mỗi bộ tạo được ít nhất một quyết định hoặc hành động phối hợp khác. Hai máy thống nhất bộ đã chọn, hiệu ứng và lượng vật tư đã dùng. |

## Nhật ký chơi thử

Mỗi lượt ghi bản build, máy host/client, cấu hình và mạng, phút hoàn thành, tuyến đã chọn, điểm phải hỏi nhau để hiểu mục tiêu, lỗi, quyết định giữ/sửa và mã tài liệu cần cập nhật. Với lỗi mạng, ghi thao tác, thời điểm và log của cả hai máy. Với lỗi hình ảnh, chụp cùng vị trí ở FPS và TPS.

Ba lượt bắt buộc cho bản mẫu gồm khám phá kỹ, đi nhanh và chủ động gây ồn. Hỏi riêng mỗi người cảnh nào họ muốn chơi lại, lúc nào họ cần đồng đội và điều gì khiến họ chọn tuyến đã đi. Đưa lỗi chặn tiến trình về mốc tương ứng trong [roadmap](09-roadmap.md).
