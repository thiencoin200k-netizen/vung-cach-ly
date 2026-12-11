# Chuyển model và animation

## Bộ file đã xác nhận

Nguồn chung là `D:/vung-cach-ly/vungcachly`.

| File | Nội dung và việc cần làm |
| --- | --- |
| source_art/Chung-cu-Hien-Nam.blend | Nguồn dựng nhà và nội thất để chỉnh sửa hoặc xuất lại. |
| source_art/IT-Survivor-Locomotion.blend | Nguồn nhân vật IT cùng rig và animation. |
| prototype/hien_nam/hien_nam.glb | Nhà khoảng 11 MB, nhóm mesh đã ghép và mesh va chạm Shell-colonly. |
| prototype/hien_nam/hall_finish.glb | Len, ốp gốm, nẹp, biển sảnh và mặt dưới cầu thang. |
| prototype/hien_nam/apartment_0603.glb | Bổ sung bàn IT và kiện hàng của Mỹ. |
| prototype/hien_nam/doors.glb | Cửa căn hộ, WC và 10 cửa thang, có pivot riêng cùng tay nắm. |
| prototype/hien_nam/it_locomotion.glb | Nhân vật tạm và clip walk/run. |

Bản export nhà đã ghép nhiều đồ vào nhóm mesh lớn. Khi cần thao tác riêng với một đồ vật đang ghép, tách phần đó từ nguồn Blender và xuất cùng pivot phù hợp.

## Thử nhập đầu tiên

Unity glTFast có thể nhập GLB trong Assets thành dữ liệu Unity dùng được. Thử trên nhà, cửa và nhân vật trước, rồi khóa package khi cả ba đạt yêu cầu. [Unity glTFast Editor import](https://github.com/Unity-Technologies/com.unity.cloud.gltfast/blob/main/Packages/com.unity.cloud.gltfast/Documentation~/ImportEditor.md)

1. Xác nhận chiều cao người, độ rộng cửa và độ cao tầng theo mét.
2. Đặt ba mốc căn hộ, cầu thang và sân để xác nhận hướng trục sau import.
3. Kiểm tra mặt trước/sau, normals, kính, độ bóng và bảng chữ tiếng Việt.
4. Kiểm clip walk/run, bone mapping và chuyển động bàn chân.
5. Dựng prefab Unity bao quanh asset nhập để gắn logic và tham chiếu.

Khi cần đổi đường xuất nhân vật sang FBX, so sánh rig và clip trên một mẫu nhỏ rồi mới chuyển cả bộ. File nguồn Blender đặt trong SourceArt. Dùng bản export để quản lý nhập asset trong Unity.

## Các phần scene phải dựng lại

Bản Godot tạo một phần chi tiết và đèn bằng script. Khi dựng Unity cần đối chiếu `interior.gd`, `environment.tscn` và `interactions.gd` để khôi phục đủ.

- Các tầng dân cư từ 2 trở lên cách nhau 3,05 m. Tầng 2 ở cao độ 4,2 m, tầng 6 ở 16,4 m. Tầng 1 ở 0 m. Dùng các giá trị này làm mốc kiểm sau đổi trục.
- Bản hall_finish có mốc tầng 6. Các bản lặp theo tầng được dựng trong runtime Godot. Unity cần một cấu hình tầng và các instance tương ứng.
- Đèn trong phòng, dãy đèn hành lang, reflection probe và vùng tương tác cần đặt lại trong scene Unity.
- Mesh tên Shell-colonly dùng làm va chạm tĩnh. Tạo MeshCollider phù hợp và tắt phần vẽ của mesh này.
- Cửa cần collider chuyển động riêng, bản lề ở mép cánh. Collider tĩnh của nhà phải chừa đúng ô cửa.
- Vân vữa, gỗ và ron gạch được tạo trong shader Godot. Kiểm tra vật liệu theo kế hoạch đồ họa.

## QA khi bàn giao asset

Chạy Blender QA theo từng module hoặc cụm lắp ráp có ý nghĩa. Ghi triangle count, UV, normals, mặt trùng, scale và các cảnh báo được chấp nhận. Các mảnh cố ý rời cần kiểm riêng trước khi lắp.

Trong Unity, kiểm thêm hình học qua Game View, collider bằng gizmo, đi lại ở FPS/TPS và reimport. Một lần đổi asset phải giữ được tham chiếu prefab, bản lề và định danh tương tác.

