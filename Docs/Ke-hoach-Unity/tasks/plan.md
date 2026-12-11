# Kế hoạch chuyển Vùng Cách Ly sang Unity

Ngày lập 29/11/2026. Trạng thái là kế hoạch để duyệt và triển khai. Các lựa chọn kỹ thuật bên dưới là đề xuất. Bản cài Unity 6.6 (6000.6.11f1) xuất hiện trong ảnh người dùng đang ở bước tải.

## Đích đến

Bản chơi Windows cho một hoặc hai người, low poly, chuyển FPS/TPS theo từng máy. Mốc chuyển engine đạt khi hai người vào cùng căn 0603, đi ra hành lang, mở cửa, dùng đồ đạc và bấm ESC rồi tiếp tục đúng trạng thái. Sau đó phát triển cảnh gặp zombie đầu tiên.

## Đọc và chỉnh từng đề mục

| Đề mục | File |
| --- | --- |
| Cốt truyện, bối cảnh và các điểm còn lệch | [01-cot-truyen](../docs/01-cot-truyen.md) |
| Unity, công cụ và cấu trúc project | [02-ky-thuat](../docs/02-ky-thuat.md) |
| Model và đường chuyển asset | [03-asset](../docs/03-asset.md) |
| Vật liệu, ánh sáng và hiệu năng | [04-do-hoa](../docs/04-do-hoa.md) |
| Điều khiển, tương tác và giao tranh | [05-gameplay](../docs/05-gameplay.md) |
| Co-op và lưu tiến trình | [06-coop](../docs/06-coop.md) |
| Thiên, Mỹ và animation | [07-nhan-vat](../docs/07-nhan-vat.md) |
| UI và prompt Figma | [08-ui](../docs/08-ui.md) |
| Công việc theo thứ tự và nghiệm thu | [todo](todo.md) |

## Phần đã có để chuyển

Project nguồn ở `D:/vung-cach-ly/vungcachly`. Đã có model chung cư Hiên Nam, nội thất căn 0603, nhân vật IT tạm cùng walk/run, điều khiển FPS/TPS, tương tác cửa/đèn/nước/máy tính/kiện hàng và co-op Godot. Bằng chứng trước khi lập kế hoạch gồm bài thử di chuyển căn 0603 tới tầng 7, ESC solo và hai phiên localhost.

Những kết quả đó là mốc đối chiếu cho Unity. Phiên bản Unity cần có bằng chứng chơi và build riêng.

## Thứ tự chuyển

```text
Kiểm tra Editor và package
    → Nhập chung cư, xác nhận trục và kích thước
    → Đi lại và ESC trong căn 0603
    → Cửa hoạt động ở solo
    → Hai người cùng dùng một cửa
    → Đồ đạc và trạng thái người vào sau
    → Vật liệu, ánh sáng, animation và bản Windows
    → Zombie, cận chiến, loot và cảnh chơi đầu
```

Mỗi bước giao một cảnh chơi được. Danh sách công việc, phụ thuộc và phép thử nằm trong `tasks/todo.md`. Ước lượng lịch sẽ dựa trên tốc độ nhập asset và kết quả mốc co-op đầu tiên.

## Cơ sở lập kế hoạch

- Lịch sử hiện tại và tài liệu trong `D:/vung-cach-ly/vungcachly/docs/thiet-ke/`.
- Chat “Tạo ảnh mẫu căn hộ” trả về 5 lượt gần nhất, gồm nhân vật, UI và thứ tự phát triển. Công cụ báo hết trang tại đó. Phần ý tưởng ban đầu được đối chiếu với tài liệu trên máy và cuộc trò chuyện đang làm.
- Mốc tuổi dùng lời người dùng và hồ sơ project là 22. Câu trả lời cũ trong chat liên kết ghi 25.
- Dữ liệu thiết kế cũ có tên phòng 602, còn map hiện dùng 0603. Mô hình đang có 10 tầng, ý tưởng trước có 9 tầng. Xử lý các điểm này theo file cốt truyện.

## Điều kiện để triển khai

Unity Editor tải xong và mở được một project. Đề xuất tạo `D:/vung-cach-ly/VungCachLy-Unity` bằng Universal 3D để dùng URP. Kiểm tra vị trí cài, dung lượng cache và công cụ C++ trước lần build IL2CPP. Khóa phiên bản package tương thích với Editor sau lần nhập thành công.

Bộ tài liệu này nằm trong thư mục làm việc của Codex. Khi triển khai, đưa nó vào thư mục `Docs` của project Unity để theo dõi cùng mã nguồn.

