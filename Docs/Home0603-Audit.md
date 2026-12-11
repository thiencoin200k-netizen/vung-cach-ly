# Kiểm tra căn 0603 trước khi sửa
Scene ChapterOne, Unity 6000.6.11f1, URP PC_RPAsset. Chụp sáu ảnh trong Captures/Home0603/Before ở tầm mắt 18,04 m (sàn 16,435 m). Project có 1.486 MeshRenderer, 172 collider và 83 đèn dưới ChapterOne. Các số này bao gồm cả 10 tầng. Checkpoint Backups/Home0603-Before/ChapterOne.zip gồm cả prefab, scene, code, meta và tài nguyên căn hộ.

| Hạng mục | Bằng chứng hiện trạng | Việc cần kiểm tra sau sửa |
|---|---|---|
| Mặt đứng | Ba tấm kính dày 4 cm, cao 2,40 m. Ô giữa trống. Không tìm thấy sàn ngoài x=0, lan can hoặc ray đồng bộ. Ảnh glazing, street xác nhận nhìn ra khoảng trống và thấy mép đường cụt. | Khép ô từ sàn tới trần, lắp cánh trượt, ray, sàn, thoát nước và lan can. Test cả hai chiều. |
| Vỏ nhà | Sàn 6,50 × 7,88 m, trần dưới 19,185 m. Cao thông thủy 2,75 m. Tường trong 15–17 cm. Cửa chính 1,00 × 2,06 m, cửa WC 0,85 × 2,06 m. Có khuôn và lanh tô. | Giữ các kích thước hợp lý, kiểm tra đầu tường và xuyên sáng. |
| Công năng | Phòng khách, bếp, WC, không gian làm việc liền nhau. Không có giường, tủ quần áo hay phòng ngủ. Chủ dự án đã duyệt ngăn phòng ngủ trong mặt bằng cũ. | Bố trí lại bàn IT, giữ tuyến cửa chính → phòng khách → ban công và lối vào WC. |
| Nội thất | Mặt bàn ăn và bàn IT cao 0,73 m, bếp cao 0,89 m. Đỉnh đệm sofa cao 0,51 m. Bốn ghế ăn chiếm hai bên bàn, tủ lạnh và dãy tủ là khối đặc. Màn hình LCD và cánh tủ lạnh dùng vật liệu kính mặt tiền. | Giải phóng lối mở tủ, làm hộc thật và bản lề, phân biệt vật liệu. |
| Ánh sáng | Ba chóa trần tại (-2,1;18), (-4,4;21,1), (-5,5;22,8) theo mặt bằng x,z. Nguồn sáng căn hộ trong scene lệch khỏi vị trí chóa. WC và balcon cần nguồn riêng. | So ảnh tại cùng vị trí, kiểm tra nguồn sáng đổi theo phòng. |
| Va chạm và camera | Geometry tĩnh được gộp vào 157 MeshCollider, bao gồm cả cánh tủ, kính và ghế. CharacterController bán kính 0,23 m, camera FPS/TPS có sphere cast. | Bỏ collider cũ của cấu kiện di động khỏi mesh gộp, kiểm tra camera và người chơi. |
| Tương tác | 11 cửa, 1 vòi nước, 1 công tắc, 2 vùng đọc tin/kiện hàng. E bắn ray từ camera, kiểm lại từ mắt, mask và tầm 2,35 m viết cố định. Cửa chạy Update riêng, có kiểm tra chắn đường. | Giữ ID, prefab và input. Kiểm tra prompt, trạng thái, âm thanh, đồ nhặt và chống nhận trùng. |
| Co-op | TCP hai người, host kiểm tra tầm nhìn và gửi state kiểu bool, đồng bộ initial khi join. Chưa có quyền giữ đồ/ngồi, snapshot chủ sở hữu hoặc ý định bật/tắt tường minh. | Thử hai đầu kết nối, tranh cùng vật, tái kết nối và rời ghế. |
| Asset | Có Simple Foods, Unity Input System, glTFast, URP và Legacy Animation. Không thấy AudioMixer hoặc clip wav/ogg/mp3 dưới Assets. HUD chính bằng OnGUI. | Tận dụng vật liệu và thực phẩm có sẵn, âm thanh ngắn theo Settings. |
| Trình tự | P0 kiến trúc và collision → P1 thiết bị chính → P2 ngồi, âm thanh và đồ cá nhân → P3 nếu phù hợp. | Đo cùng góc máy trước/sau, ghi riêng kết quả đã chạy và phần còn thiếu. |
