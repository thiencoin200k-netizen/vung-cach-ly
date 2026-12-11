# 08 · Quy trình sản xuất

Bạn chốt ý tưởng và duyệt bản chơi. Codex xử lý công việc triển khai đã giao, dựng bản thử, hỗ trợ Blender và thu bằng chứng kiểm tra. Mỗi lượt giao việc nên có một thay đổi chơi được, một tiêu chí đạt và một bản build hoặc cảnh để duyệt.

## Một lượt làm việc

1. Đọc file sở hữu yêu cầu và xác định mã cơ chế hoặc chương.
2. Dựng cảnh khối thô đủ để thử, chạy trong Godot và kiểm tra trên hai máy khi có đồng bộ.
3. Gửi kết quả gồm điều khiển, ảnh hoặc clip nếu có và một điểm cần bạn đánh giá.
4. Sau khi duyệt, cập nhật đúng file liên quan rồi mới thay đồ họa chi tiết.

## Đường đi của asset

Blender `.blend` → xuất `.glb` → nhập Godot → đặt node va chạm hoặc logic trong scene Godot → kiểm tra ở FPS/TPS. Bắt đầu với bộ phòng trọ gồm tường, cửa, cầu thang và vài đạo cụ. Kiểm tra pivot, đơn vị, hướng, tỷ lệ, material, animation nếu có và va chạm. Mỗi asset ngoài dự án cần ghi nguồn, tác giả, giấy phép và yêu cầu ghi công. [Tài liệu nhập glTF của Godot](https://docs.godotengine.org/en/stable/tutorials/assets_pipeline/importing_3d_scenes/available_formats.html)

| Việc | Gợi ý model và effort |
| --- | --- |
| Gameplay, UI, công cụ và lỗi rõ | GPT-6.2 Sol, medium |
| Kiến trúc mạng, save và lỗi khó | GPT-6.2 Astra, high |
| Lỗi đã có bản tái hiện nhưng vẫn khó định vị | GPT-6.2 Astra, xhigh nếu có |
| Rà ảnh, bố cục, ánh sáng và độ rõ hình ảnh | GPT-6.1 Terra, medium |

Các lựa chọn trên tùy model hiện có trong Codex. Mốc sản xuất và tiêu chí duyệt nằm trong [roadmap](09-roadmap.md).
