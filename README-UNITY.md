# Vùng Cách Ly — bản Unity
Ngày chuyển 30/11/2026.

## Mở và chạy

Project Unity nằm tại `D:/UnityProject/My project`, dùng Unity `6000.6.11f1`.
Mở `Assets/VungCachLy/Scenes/ChapterOne.unity` và nhấn Play.
Tên sản phẩm trong build là Vùng Cách Ly.

- Chọn **Chơi thử một mình**, hoặc **Tạo phòng · Thiên**.
- Máy khách nhập địa chỉ IP của host rồi chọn **Vào phòng · Mỹ**.
- WASD đi bộ, Shift chạy, V đổi FPS/TPS, E tương tác, Esc tạm dừng/tiếp tục.
- Solo dừng mô phỏng khi pause. Co-op mở menu cục bộ và đồng đội tiếp tục chơi.

## Nội dung chuyển

`Assets/VungCachLy/Art` chứa chung cư, nội thất căn 0603, cửa, chi tiết hành lang và rig IT.
`Assets/VungCachLy/Runtime` chứa controller C#, tương tác, phiên chơi và mạng.
`Assets/VungCachLy/Editor/VCLMigration.cs` dựng scene và prefab, có thể chạy qua menu **Vùng Cách Ly / Dựng Chương 1**.
`SourceArt` chứa file Blender nguồn và bản dự phòng.
`Docs/thiet-ke` cùng `Docs/Ke-hoach-Unity` giữ tài liệu thiết kế nguồn để đối chiếu.

Bản nguồn dùng để chuyển là gói VungCachLy-2026-11-30. Nó có cửa, đèn, nước, máy tính, kiện hàng và co-op hai người.
Các thử nghiệm UI túi đồ/Cài đặt và scooter_kit từ workspace Hiên Nam cũ là các gói riêng.

## Quy ước kỹ thuật

- Giữ Unity 6.6 và Input System 1.20.1 của project đích.
- GLB được nhập bằng Unity glTFast 6.21.0. Trục X đổi dấu khi nhập glTF, nên vị trí player và đồ tương tác đã được chuyển tương ứng.
- Animation đi/chạy giữ rig generic và clip legacy được glTFast tạo, dùng component Animation.
- Co-op dùng TCP hai người trên cổng 28760. Host điều khiển physics và xác nhận tương tác. Khách gửi input, nhận vị trí và trạng thái đồ. Đây là phần C# thay thế phiên ENet của Godot.
- Vật liệu dùng shader Unity/URP. Hiệu ứng shader và post-process cần đánh giá trực quan trong Unity.
- Chỉ có kết quả localhost mới xác nhận được trên một máy. Hai máy LAN hoặc khác mạng cần thử riêng và cấu hình firewall/router khi cần.

## Kiểm tra

`VCLVerification` có các chế độ `--verify-solo`, `--verify-host`, `--verify-client` cho bản Windows.
Solo kiểm rig, đứng trên sàn, pause/resume, cửa/đèn/nước và tuyến căn 0603 tới tầng 7.
Network kiểm hai người, trạng thái đồ khi vào sau, vị trí authoritative và pause cục bộ.
