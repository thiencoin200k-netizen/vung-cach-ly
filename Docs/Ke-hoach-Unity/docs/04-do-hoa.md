# Vật liệu, ánh sáng và hiệu năng

## Cảnh chuẩn để duyệt

Dùng bốn vị trí là bàn IT, bếp, cửa căn 0603 và chiếu nghỉ. Chụp cùng chiều cao mắt, FOV và hướng nhìn giữa các lần chỉnh. Có thêm clip đi từ căn hộ ra cầu thang để thấy răng cưa, bóng nhấp nháy và camera xuyên tường.

Đích hình ảnh là low poly có tỉ lệ hợp lý, vật liệu đọc được và ánh sáng tạo chiều sâu. Giữ dấu hiệu Việt Nam qua biển tầng, đồ nhà bếp, cửa và cách sắp đồ sinh hoạt.

## Vật liệu URP

| Bề mặt | Việc dựng |
| --- | --- |
| Vữa tường | Màu kem, hạt nhẹ và roughness cao. Kiểm để vân vẫn êm khi camera di chuyển. |
| Gạch sàn | Mạch gạch đúng tỉ lệ, độ bóng vừa đủ và thay đổi nhẹ giữa viên. |
| Gốm ốp tường | Lớp men có phản xạ, mạch và mép nẹp rõ ở khoảng cách chơi. |
| Gỗ | Vân theo chiều tấm, đọc được mép tủ và đồ rời. |
| Kim loại | Phân biệt thép sơn với nẹp đồng bằng màu, metallic và smoothness. |
| Kính | Kiểm transparency, thứ tự vẽ và mặt sau từ cả trong lẫn ngoài phòng. |

Dựng lại shader hiện có bằng Shader Graph hoặc vật liệu URP có texture. Đo trước khi chọn chi tiết tạo trong shader hay texture. Dùng mặt tường, ô cửa và bảng tầng để kiểm độ rõ thay vì chỉ nhìn vật liệu dưới ánh sáng studio.

## Ánh sáng

1. Đặt nguồn sáng theo đèn và cửa sổ trong model.
2. Với khu vực tĩnh, thử baked lighting cùng probe cho nhân vật chuyển động.
3. Những đèn có công tắc cần trạng thái sáng/tắt đúng ở cả hai máy. Thử realtime cho phần ánh sáng trực tiếp của đèn đó. Kiểm tra ánh sáng gián tiếp để phòng vẫn phản ánh đúng trạng thái mất điện.
4. Dùng reflection probe trong vùng cần phản chiếu, kiểm độ sáng và khớp ranh giới giữa sảnh với hành lang.
5. Thêm ambient occlusion và Volume khi hình học, normals và bóng cơ bản đã đạt.

Probe đã bake cần được cập nhật khi thay đổi phần cảnh được ghi vào phản chiếu. [Reflection probes](https://docs.unity.com/en-us/engine/6000.6/manual/lighting-overview/reflections/reflection-probes-set-gameobjects)

## Kiểm răng cưa và tải máy

Thử cấu hình AA được URP của project hỗ trợ, so sánh thanh lan can, mép cửa và chữ khi đứng yên lẫn di chuyển. Chốt bằng chất lượng ảnh, độ nét và frame time đo được.

Mục tiêu thử là 1080p, 60 FPS trên RTX 3050 Laptop đang dùng. Ghi resolution, render scale, chất lượng bóng, số đèn và số zombie khi đo. Đây là mục tiêu nghiệm thu để điều chỉnh sau profiling.

Dựng scene theo khu vực để đo culling và chi phí mesh ghép. Khi stress test zombie, tăng từng mức 10, 25 rồi 50, ghi CPU/GPU frame time và memory. Xử lý nguyên nhân đo được trước khi tăng mật độ màn chơi.

