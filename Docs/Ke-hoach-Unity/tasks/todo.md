# Công việc chuyển sang Unity

Các ô bên dưới là công việc triển khai sau khi kế hoạch được duyệt. Mỗi bước có bằng chứng riêng trong Editor và Windows build khi phù hợp. Chi tiết theo chủ đề nằm trong [kế hoạch](plan.md).

## T0 — Mở project và khóa môi trường

Phụ thuộc vào Editor tải/cài xong và mở được với tài khoản Unity. Dự kiến chạm ProjectSettings, Packages và Docs.

- [ ] Tạo Universal 3D bằng bản Editor đã cài, lưu phiên bản, target Windows và các package tương thích.
- [ ] Play một scene đơn giản rồi build Windows chạy được.
- [ ] Ghi lựa chọn 9/10 tầng và quy ước số căn trước khi đặt nội dung toàn tòa.

Xác minh bằng Console sạch lỗi, log build và chạy executable. Quy mô vừa.

## T1 — Nhập nhà đúng tỉ lệ

Phụ thuộc T0. Dự kiến chạm Art, prefab nhà và scene CH01_HienNam.

- [ ] Nhập nhà, hall_finish, apartment_0603 và doors, kiểm mét, hướng trục, normals, kính và chữ.
- [ ] Đặt đủ các bản lặp chi tiết tầng, đèn và điểm tham chiếu từ runtime Godot.
- [ ] Va chạm tĩnh chừa ô cửa và cầu thang có bề mặt đi được.

Xác minh bằng gizmo collider và bốn ảnh cảnh chuẩn. Quy mô vừa. Nếu import nhân vật phát sinh nhiều xử lý, chuyển phần đó vào T8.

## T2 — Đi lại trong căn 0603

Phụ thuộc T1. Dự kiến chạm Player prefab, movement, camera và input.

- [ ] Đi/chạy được qua cửa, hành lang và hai vế thang từ tầng 6 lên tầng 7.
- [ ] V đổi FPS/TPS tại chỗ, camera tránh xuyên tường và avatar.
- [ ] Nhả Shift hoặc nhả input thì dừng chạy.

Xác minh bằng clip trọn tuyến và thử lại bằng bản build. Quy mô vừa.

## T3 — ESC giữ trạng thái phiên

Phụ thuộc T2. Dự kiến chạm pause controller, action maps và UI pause.

- [ ] ESC đứng yên mô phỏng solo, nhả chuột và mở menu.
- [ ] ESC hoặc Tiếp tục giữ nhân vật, camera và vị trí.
- [ ] Focus và alt-tab hoạt động, thao tác menu được nhận khi mô phỏng dừng.

Xác minh bằng bấm lặp và video trước/sau. Quy mô nhỏ.

## Mốc duyệt A — Nhà có thể đi lại

- [ ] Nhìn đúng căn hộ và sảnh, đi trọn tuyến T2, pause/resume đạt.
- [ ] Chụp lại bốn góc chuẩn và ghi lỗi còn tồn tại.

## T4 — Một cửa hoạt động hoàn chỉnh

Phụ thuộc T3. Dự kiến chạm tương tác, prefab cửa và nhãn E.

- [ ] Raycast chọn đúng mục tiêu trong tầm và có đường nhìn.
- [ ] E đóng/mở cửa căn hộ, cánh cùng collider quay quanh bản lề.
- [ ] Người đứng vùng quét nhận cảnh báo, cửa đóng chặn lối và mở thì đi qua.

Xác minh trong Sandbox rồi căn 0603 từ cả hai phía. Quy mô vừa.

## T5 — Hai người dùng cùng cửa

Phụ thuộc T4. Dự kiến chạm Session, Player network và Door network. Nếu phạm vi vượt một phiên tập trung, tách bước host/join và bước đồng bộ cửa.

- [ ] Hai phiên localhost có đúng hai người, camera và input thuộc đúng người.
- [ ] Host xác nhận cửa, cả hai nhận đúng trạng thái khi thao tác đồng thời hoặc khách vào sau.
- [ ] Pause cục bộ giữ kết nối và dừng input của người mở menu.

Xác minh bằng hai Windows instance, sau đó hai máy LAN. Ghi độ trễ và đường kết nối. Quy mô vừa tới lớn, cần tách khi phát sinh.

## T6 — Vật dụng và trạng thái người vào sau

Phụ thuộc T5. Dự kiến chạm prefab công tắc, vòi nước và thẻ nội dung.

- [ ] E dùng được đèn, nước, máy tính và kiện hàng.
- [ ] Người vào sau thấy đúng nước và đèn, thao tác từ xa hoặc xuyên tường được kiểm lại.
- [ ] Đèn sáng/tắt đúng cả hình ảnh lẫn dữ liệu ở hai bên.

Xác minh một người thay đổi đồ rồi người kia join. Quy mô vừa.

## Mốc duyệt B — Tính năng hiện có đã chuyển

- [ ] Solo và co-op đi được căn hộ, hành lang, cầu thang, dùng cửa và đồ.
- [ ] Hai máy khác mạng vào phòng bằng phương án kết nối đã chọn.
- [ ] Có log disconnect, reconnect và kết quả kiểm pause trên cả host/client.

## T7 — Chốt vật liệu và ánh sáng cảnh chuẩn

Phụ thuộc T1 và T6. Dự kiến chạm Materials, Lighting, probe và Volume.

- [ ] Vữa, gỗ, gạch, men và kim loại phân biệt được, bóng và phản chiếu khớp cảnh.
- [ ] Mạch tường kín ở sảnh, chiếu nghỉ có trụ, camera di chuyển qua lan can ổn định.
- [ ] Đo CPU/GPU frame time ở 1080p trên phần cứng thật.

Xác minh bằng bốn ảnh, clip đi lại và profiler capture. Chia theo từng bề mặt/khu vực khi triển khai. Quy mô vừa mỗi lượt.

## T8 — Nhân vật và locomotion

Phụ thuộc T2 và T5. Dự kiến chạm rig import, Animator và Player prefab.

- [ ] Avatar IT chạy idle/walk/run, chân và tốc độ khớp movement.
- [ ] Đồng đội nhìn đúng thân, hướng và animation ở FPS/TPS.
- [ ] Lập bản duyệt trang phục ở nhà cho Thiên/Mỹ và kiểm một model trước khi sản xuất model còn lại.

Xác minh bằng Game View và kiểm khớp trong Blender. Quy mô vừa cho chuyển rig, thiết kế hai nhân vật là các lượt riêng.

## T9 — Zombie và cận chiến đầu tiên

Phụ thuộc mốc B cùng T8. Triển khai thành các lượt nhỏ.

- [ ] Một zombie có tín hiệu phát hiện, tiếp cận, tấn công và nhận damage.
- [ ] Người chơi nhặt dao, đánh, tốn thể lực và nhận phản hồi trúng.
- [ ] Host xác nhận damage, hai máy thống nhất kết quả.

Xác minh trong Sandbox và đoạn hành lang. Thử độ trễ, người đứng sau cửa và người gục khi đang đánh.

## T10 — Loot và checkpoint

Phụ thuộc T9. Triển khai từng lượt cho inventory, giao đồ và save.

- [ ] Một vật chỉ được nhặt một lần khi hai người tranh cùng lúc.
- [ ] Dùng/đưa/thả cập nhật đúng kho hai người.
- [ ] Lưu rồi tải hoặc nối lại phục hồi được checkpoint đã xác nhận.

Xác minh thêm save lỗi, thoát lúc ghi và phiên mất kết nối.

## Mốc duyệt C — Cảnh chơi 5–10 phút

Phụ thuộc T7 tới T10.

- [ ] Sinh hoạt, đọc tin, ra hành lang, gặp zombie, chạy về đóng cửa và lấy vũ khí.
- [ ] Hai người chơi hết đoạn thử bằng Windows build, thất bại rồi thử lại checkpoint.
- [ ] Ghi vật tư dùng, điểm khó hiểu, cảm nhận chiến đấu và hiệu năng.

Dùng kết quả để ước lượng phần xuống sảnh, xe hết xăng và Chương 1. Lịch chiến dịch được cập nhật sau mốc này.

