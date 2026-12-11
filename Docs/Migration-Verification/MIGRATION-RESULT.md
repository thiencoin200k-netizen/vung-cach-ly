# Kết quả chuyển Unity — 30/11/2026

Project: D:/UnityProject/My project
Unity: 6000.6.11f1, URP, Input System 1.20.1, glTFast 6.21.0.
Scene: Assets/VungCachLy/Scenes/ChapterOne.unity
Windows: Builds/Windows/VungCachLy.exe

Đã chuyển chung cư 10 tầng, nội thất 0603, cửa tương tác, đèn, nước, máy tính, kiện hàng, nhân vật IT và clip đi/chạy. Controller C# hỗ trợ FPS/TPS, WASD, Shift, V, E, Esc. Co-op hai người dùng TCP cổng 28760 thay ENet.

Kiểm chứng:
- Unity Editor: kiểm tra solo PASS, ảnh Captures/migration-home-1.png.
- Windows build cuối: succeeded, 181.31 MB, 0 errors, 0 warnings, job build-32ee688dc8.
- Windows headless solo: PASS 12 cửa + 4 đồ tương tác, đứng trên sàn, clip đi/chạy, pause/resume, cửa/đèn/nước, máy tính, toàn tuyến lên tầng 7.
- Windows host/client: PASS hai nhân vật, trạng thái đèn/nước khi vào sau, vị trí từ host và pause cục bộ. Xem verify-solo.log, verify-host.log, verify-client.log.
- SHA256 của 5 GLB và 3 file Blender trong Unity khớp bản nguồn trước khi xoá.
- GUID .meta: không phát hiện trùng/malformed.

Phạm vi kiểm thử: co-op localhost; LAN/Internet và hiệu năng đồ hoạ trên máy khác chưa kiểm tra. Shader chuyển sang URP, cần đánh giá hình ảnh trực tiếp theo phong cách mong muốn. UI túi đồ/Cài đặt và scooter kit thuộc gói thử nghiệm riêng, không có trong bản nguồn chuyển lần này.

Đã xoá:
C:/Users/Hoang Hung/Downloads/VungCachLy-ToanBo-2026-11-30/VungCachLy-2026-11-30/Game-Godot
C:/Users/Hoang Hung/Downloads/VungCachLy-ToanBo-2026-11-30/VungCachLy-2026-11-30/Kiem-thu
D:/PROJECT/Where the Living Go/.verification/vungcachly-2026-11-30
Manifest của gói Godot cũ đã bỏ và file đọc trước đã đổi sang chỉ dẫn Unity. Không gỡ ứng dụng Godot khỏi máy.

Giữ model ở Assets/VungCachLy/Art, Blender gốc ở SourceArt, tài liệu thiết kế ở Docs. Chuyển máy: nén Assets, Packages, ProjectSettings, SourceArt, Docs và README-UNITY.md; không cần Library/Temp/Logs/obj. Nếu chỉ chơi game thì gửi nguyên Builds/Windows.
