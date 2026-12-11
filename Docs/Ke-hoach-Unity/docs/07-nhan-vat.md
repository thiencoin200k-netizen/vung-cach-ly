# Thiên, Mỹ và animation

## Hướng tạo hình

Thiên và Mỹ là hai người Việt 22 tuổi. Thiên làm IT, Mỹ làm thương mại điện tử. Bản đầu ở nhà có trang phục đời thường, vóc dáng và nét mặt dễ phân biệt trong ánh sáng hành lang. Hướng low poly dùng tỉ lệ người hợp lý và hình khối đơn giản.

Tham khảo L4D2 ở cách đọc silhouette, animation phản hồi và nhận biết đồng đội. Thiết kế mặt, tóc, đồ mặc và phụ kiện theo nhân vật riêng của Vùng Cách Ly.

| Nhân vật | Đề xuất bộ đồ mở đầu để duyệt |
| --- | --- |
| Thiên | Tóc đen, áo thun hoặc sơ mi mỏng mở ngoài áo thun, quần dài, giày hoặc dép phù hợp cảnh sinh hoạt. Kính là lựa chọn đối chiếu avatar IT hiện có. |
| Mỹ | Tóc đen gọn, áo thun hoặc áo mặc nhà, quần dài thoải mái, trang phục và màu phân biệt với Thiên. Chi tiết nghề nghiệp thể hiện qua đồ làm việc và cử chỉ trong nhà. |

Duyệt front/side/back trước khi dựng chi tiết mặt. Balo, đồ bẩn và áo giữ ấm được bổ sung theo giai đoạn truyện. Mỗi thay đổi trang phục cần kiểm với animation và camera.

## Chuyển rig hiện có

Dùng IT-Survivor-Locomotion để kiểm import, chiều cao, xương và walk/run. Sau khi retarget thử, chọn cấu hình rig phù hợp cho clip thật. Duyệt chuyển động vai, khuỷu, cổ tay, gối và chân tại khoảng cách camera trong game.

Hai vai hiện sử dụng avatar IT tạm trong bản Godot. Bước sản xuất model Mỹ cần được tính riêng trong roadmap.

## Ngân sách để thử

Đề xuất khoảng 6.000–10.000 triangle cho mỗi nhân vật chính ở LOD gần, 2.000–4.000 cho zombie thường. Những con số này là điểm bắt đầu để đo với scene và thiết bị. Ghi mesh, material, texture và bone count khi bàn giao.

Thân đầy đủ phục vụ đồng đội và TPS. FPS cần kiểm chân/ngực có lọt camera, tay có chạm cửa hoặc vũ khí, bóng nhân vật có hợp lý. Khi làm tay FPS riêng, giữ thiết kế đồ mặc đồng nhất với thân ngoài.

## Clip theo mức ưu tiên

| Mốc | Clip |
| --- | --- |
| Chuyển engine | Idle, walk, run và chuyển trạng thái. |
| Tương tác | Dùng đồ, nhặt đồ và cử chỉ cửa nếu phù hợp góc nhìn. |
| Giao tranh đầu | Cận chiến, trúng đòn, gục và chết. |
| Co-op có cứu | Cứu, được cứu, đưa/nhận vật phẩm. |
| Cảnh truyện | Ngồi, xem điện thoại, phản ứng tiếng động và quan sát ban công. |

Bộ điểm mạnh cá nhân được chọn theo vai và dữ liệu năng lực. Thiết kế trang phục ban đầu cần thể hiện con người và hoàn cảnh của Thiên/Mỹ để mọi bộ điểm mạnh đều phù hợp truyện.

