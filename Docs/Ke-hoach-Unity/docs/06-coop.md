# Co-op và lưu trạng thái

## Kiến trúc đề xuất

Hai người, một host vừa chơi vừa mô phỏng, một client tham gia. Dùng Netcode for GameObjects và Unity Transport. Kiểm localhost, LAN rồi kết nối giữa hai mạng. Đánh giá kết nối trực tiếp hoặc Relay ở bước thử Internet theo hạ tầng thực tế. [Client-server NGO](https://github.com/Unity-Technologies/com.unity.netcode.gameobjects/blob/develop-3.x.x/com.unity.netcode.gameobjects/Documentation~/terms-concepts/client-server.md), [NetworkManager và transport](https://github.com/Unity-Technologies/com.unity.netcode.gameobjects/blob/develop-3.x.x/com.unity.netcode.gameobjects/Documentation~/components/core/networkmanager.md)

| Dữ liệu | Chủ thể xử lý |
| --- | --- |
| Input và camera | Máy sở hữu nhân vật đọc tại chỗ. Camera FPS/TPS là thiết lập cá nhân. |
| Di chuyển | Host xác nhận mô phỏng, client trình bày trạng thái và nội suy nhân vật từ xa. Đo độ trễ để quyết định mức prediction cần thiết. |
| Cửa, nước, đèn, loot | Host kiểm yêu cầu và phát trạng thái. |
| Zombie, damage, gục/cứu | Host quyết kết quả, các máy phát animation và âm thanh tương ứng. |
| Vai, bộ điểm mạnh | Host kiểm vai Thiên/Mỹ và mã bộ, lưu cùng phiên. |
| Mục tiêu, thoại cốt truyện | Host lưu cờ sự kiện và checkpoint, đồng bộ tiến trình chung. |

Mỗi vật tương tác có ID ổn định trong scene và mã runtime của phiên. Trạng thái bền như mở cửa, bật đèn hoặc vật đã lấy cần được gửi cho người vào sau. Dùng NetworkVariable hoặc bản chụp trạng thái theo phiên cho dữ liệu đó. Các yêu cầu hành động là thông điệp riêng, được xác thực khi tới host. [Đồng bộ trạng thái NGO](https://github.com/Unity-Technologies/com.unity.netcode.gameobjects/blob/develop-3.x.x/com.unity.netcode.gameobjects/Documentation~/basics/networkvariable.md)

## Ca thử phải có ngay từ cửa đầu tiên

- Hai người bấm E cùng lúc, cửa chỉ có một kết quả hợp lệ và cùng góc mở trên hai máy.
- Một người đứng ở vùng quét, người kia nhận phản hồi đúng khi dùng cửa.
- Khách vào sau khi cửa đã đóng và nước đang chảy, nhận đúng trạng thái.
- Khách mở pause rồi tiếp tục, giữ nhân vật và kết nối.
- Host mở pause cục bộ, khách vẫn di chuyển được.
- Người xa cửa hoặc ở sau tường gửi thao tác, host kiểm lại điều kiện.
- Tải lại scene, giữ một local player và một camera đúng người.

## Checkpoint và mất kết nối

Đề xuất checkpoint có phiên bản định dạng, scene, vị trí hai người, máu, kho đồ, bộ điểm mạnh, vật đã lấy, cửa quan trọng và cờ nhiệm vụ. Lưu bằng file tạm, hoàn tất rồi thay bản chính và giữ bản dự phòng.

Khi khách mất kết nối, chuyển phiên sang trạng thái chờ và dừng tiến triển nhiệm vụ. Khi nối lại, phục hồi từ checkpoint được xác nhận. Khi host rời, client về màn hình phiên cùng lý do rõ ràng. Thử các luồng này bằng bản Windows trước khi mở rộng truyện.

Đồng bộ nhiệm vụ chỉ được coi đạt khi hai máy cùng hiểu kết quả, kể cả một người đang ở menu hoặc vừa trở lại. Cảnh thoại tương tác hai người cần trạng thái sẵn sàng và cách tiếp tục sau gián đoạn.

