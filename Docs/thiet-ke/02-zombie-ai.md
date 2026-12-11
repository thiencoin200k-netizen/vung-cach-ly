# 02 · Zombie và AI

**Đề xuất cho bản mẫu:** một loại zombie thường, đủ để thử quan sát, đi vòng, đánh lạc hướng và cứu nhau. Nguồn gốc dịch và tên riêng của zombie thuộc [Cốt truyện](03-cot-truyen.md).

## `AI-COMMON` · Zombie thường

| Trạng thái | Hành vi | Dấu hiệu cho người chơi |
| --- | --- | --- |
| Lang thang hoặc đứng yên | Đi trong vùng đã đặt, thỉnh thoảng dừng | Dáng khom và tiếng chân có vị trí |
| Điều tra | Đổi hướng và tới vị trí tiếng động gần nhất mà nó chú ý | Quay đầu, đổi nhịp chân hoặc phát tiếng ngắn |
| Truy đuổi | Bám người đã phát hiện; thử áp sát qua đường đi hợp lệ | Tiếng xác nhận dễ nhận ra, thân hướng về mục tiêu |
| Tìm kiếm | Mất dấu thì kiểm tra vị trí thấy cuối cùng, rồi trở về trạng thái thường | Di chuyển chậm dần, có khoảng để lách qua |

- Tiếng động theo `GP-NOISE`. Tường và cửa có thể giảm khả năng nghe nếu kết quả thử cho thấy người chơi đọc được quy tắc. Khoảng nghe, thời gian tìm kiếm và tốc độ được chỉnh qua dữ liệu sau khi chạy thử cầu thang.
- Ánh sáng là biến thử nghiệm. Nếu bật đèn làm tăng nguy cơ bị nhìn thấy, tín hiệu đổi trạng thái phải đủ rõ và đường đi không bật đèn vẫn đọc được.
- Đòn tấn công có tư thế báo trước, vùng va chạm và nhịp hồi. Nếu mất đường đến người chơi, zombie đổi hướng hoặc tìm kiếm thay vì lặp va vào một chỗ.

## `AI-HORDE` · Bầy zombie cho hai người

- Bản mẫu dùng cùng loại zombie thường từ vài hướng đã bố trí. Cảnh báo bằng âm thanh có hướng hoặc dấu hiệu nhìn thấy được. Địch tăng viện vào từ đường có thể giải thích trong cảnh, ngoài tầm nhìn trực tiếp của cả hai nếu cần xuất hiện thêm.
- Mỗi bầy có điều kiện khởi phát và kết thúc do màn định nghĩa. Ví dụ, tiếng cửa ở cầu thang gọi bầy từ tầng dưới; đợt truy đuổi giảm khi cả hai qua sảnh và cắt được đường đuổi. Giới hạn số zombie áp sát cùng lúc để hai người đọc được đòn và tìm đường thoát.
- Sau cao trào có khoảng nghỉ để đọc mục tiêu, kiểm đồ và giúp nhau. Với bản mẫu, phạm vi, đường đi và giới hạn bầy lấy từ thiết kế màn. Khi thử biến thể thích nghi, ưu tiên thay thời điểm hoặc hướng áp sát theo mức căng thẳng, giữ nguyên luật nhìn và nghe đã dạy người chơi.

## Biến thể để xem xét sau bản mẫu

| Biến thể | Quyết định tạo ra |
| --- | --- |
| Chạy nhanh | Giữ lối thoát hay quay lại hỗ trợ người tụt phía sau. |
| Gọi bầy | Ngăn hành động báo động hoặc rút lui trước khi khu vực đông lên. |
| Bọc giáp | Đi vòng, đổi vũ khí trong game hoặc dồn sức xử lý cùng nhau. |
| Khống chế | Đồng đội phải chọn thời điểm can thiệp và vị trí đứng an toàn. |

Kiểm tra bằng cùng một cảnh cầu thang qua ba lượt: đi chậm, gây tiếng động, mất dấu sau cửa. Bản mẫu đạt khi người chơi có thể chỉ ra vì sao AI đổi hướng và chủ động dùng quy tắc đó ở lượt kế tiếp. Xem [kiểm thử](10-kiem-thu-va-chat-luong.md).
