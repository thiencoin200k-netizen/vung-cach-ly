# 01 · Gameplay

**Đã chốt:** sinh tồn kết hợp hành động, hai người online, đổi FPS/TPS theo sở thích từng người. Giao tranh với bầy zombie tạo áp lực phối hợp. Giữa các đợt, người chơi cần cân nhắc lượng đạn, đồ hồi phục và đường thoát. Thiên và Mỹ có các bộ điểm mạnh để người chơi chọn. Các luật và con số dưới đây là đề xuất cho bản thử, trừ khi ghi khác.

## Vòng lặp

Nơi trú → xem mục tiêu và chia vật tư → chọn tuyến → vượt nguy hiểm hoặc đánh để mở đường → thu hồi đồ và tiến đến điểm an toàn → tiếp tục câu chuyện. Đoạn mở đầu dùng chính phòng trọ làm nơi trú. Mỗi chuyến đi cần một quyết định về đường đi, vật tư hoặc mức rủi ro.

## `GP-PACING` · Nhịp căng thẳng và giao tranh

Hướng tham khảo là áp lực co-op và những đợt giao tranh đổi nhịp trong *Left 4 Dead 2*, kết hợp lựa chọn tiết kiệm đạn, bỏ qua kẻ địch hoặc mở đường thoát trong *Resident Evil 2*. [Valve](https://store.steampowered.com/app/550/Left_4_Dead_2/) · [Capcom](https://news.capcomusa.com/lets/browse/the-resident-evil-2-1-shot-demo-is-out-january-11)

| Nhịp | Người chơi làm gì | Cách tạo áp lực |
| --- | --- | --- |
| Thăm dò | Nghe qua cửa, quan sát góc khuất, chia đồ và thống nhất hướng đi. | Thông tin chưa đầy đủ. Dùng âm thanh và tầm nhìn để báo nguy trước khi giao tranh. |
| Bầy áp sát | Một người mở lối hoặc giúp đồng đội, người kia giữ khoảng trống. Cả hai có thể đổi vai và rút sớm. | Sức ép đến từ hướng tiến, địa hình và thời gian cần để thoát. Đợt bầy có dấu hiệu báo trước. |
| Hạ nhiệt | Đóng cửa, kiểm lại đồ, hồi phục nếu cần và chọn đi tiếp hay ghé tìm vật tư. | Khoảng lặng cho thấy cái giá của lần giao tranh trước. Đạn, đồ hồi phục và các vật tư đã dùng tiếp tục ảnh hưởng đến chặng sau. |

Bản mẫu dùng ba nhịp được bố trí thủ công. Đi chậm có thể tránh được một cuộc chạm trán hoặc giảm số zombie phải đối mặt; cao trào có mục tiêu cụ thể như đưa cả hai qua một lối thoát. Chỉ thử điều phối bầy thích nghi sau khi nhịp cố định đã vui và dễ hiểu. Quy tắc bầy nằm trong [Zombie và AI](02-zombie-ai.md).

| Mã | Cơ chế bản thử | Tiêu chí chơi thử |
| --- | --- | --- |
| `GP-MOVE` | Đi, chạy, ngồi, tương tác cửa và vượt vật cản thấp tại chỗ được bố trí. Chạy hao thể lực; dừng hoặc đi bộ hồi dần. | Người chơi hiểu vì sao không thể chạy tiếp và đổi được sang cách thoát khác. |
| `GP-CAMERA` | Đổi FPS/TPS trong lúc chơi; giữ hướng nhìn, mục tiêu tương tác và trạng thái nhân vật. Camera TPS thu gần khi gặp tường. | Hai chế độ đều qua được cầu thang và góc hẹp; góc nhìn không thay đổi luật đánh trúng. |
| `GP-COMBAT` | Khởi đầu với một món đồ gia dụng có thể dùng để tự vệ trong game. Đòn có nhịp chuẩn bị, va chạm và hồi thế. Thử một súng ở sân thử riêng hoặc nơi phù hợp với truyện. | Người chơi nhận ra đòn trúng, đòn hụt và lúc có thể hành động tiếp. |
| `GP-NOISE` | Cửa sắt, bước chạy, vật ném và tiếng súng tạo tiếng động có vị trí trong game. Người chơi có thể chủ động gây tiếng động để đổi hướng di chuyển của zombie. | Có một tình huống mà gây ồn giúp thoát và một tình huống mà nó làm đường đi nguy hiểm hơn. |
| `GP-SUPPLY` | Kho cá nhân theo ô, giới hạn vật tư; cho hoặc thả đồ để đồng đội nhặt. Bản mẫu dùng đồ hồi phục, vật đánh lạc hướng và vật tư nhiệm vụ. | Hai người tự phân công ai giữ món nào. Một món chỉ có một chủ sở hữu tại một thời điểm. |
| `GP-REVIVE` | Khi gục, đồng đội có khoảng **45 giây** để cứu, đây là số thử nghiệm. Hết thời gian thì theo dõi đồng đội và trở lại ở điểm an toàn kế tiếp. Nếu cả hai hết khả năng tiếp tục, tải checkpoint. | Người cứu hiểu tiến độ và lý do bị gián đoạn; cả hai máy hiển thị cùng kết quả. |

### Cân bằng vật tư theo chặng

- **Đạn mua thời gian.** Trong màn đã có súng, người chơi có thể dùng đạn để tạo khoảng thoát hoặc cứu bạn. Cận chiến và đổi đường giữ được đạn nhưng đổi lấy thể lực, thời gian hoặc nguy cơ bị áp sát. Phòng trọ mở đầu thử cùng nguyên tắc qua đồ tự vệ, đồ hồi phục và vật đánh lạc hướng.
- **Vật tư phụ có đánh đổi.** Chặng có một tuyến đi tiếp rõ ràng và một nhánh kiếm đồ có dấu hiệu nhận biết. Nhánh phụ trả bằng thời gian, tiếng động hoặc rủi ro. Vật bắt buộc cho nhiệm vụ có chỗ ổn định và cơ chế lấy lại nếu bị bỏ quên.
- **Khoảng nghỉ để ra quyết định.** Cả hai xem lại đồ ở điểm trú. Có thể tiếp tục nếu dùng hết đạn, thông qua lối thoát và công cụ cơ bản của cả hai. Checkpoint khôi phục cùng trạng thái đồ của đội và vật phẩm trong màn để lần thử lại nhất quán.
- **Đo cả hai lối chơi.** Ghi đồ trước và sau chặng, số lần cả hai tự chọn tránh giao tranh, lý do phải dùng vật tư và chỗ đội hết phương án. Sau bản mẫu mới chốt lượng đạn, đồ hồi phục và sức ép bầy theo từng chương.

## Nhịp phối hợp

- Trong phòng, cả hai cùng chọn đồ và nghe tin. Khi xuống cầu thang, một người có thể kiểm tra chiếu nghỉ, người kia quan sát phía sau hoặc giữ cửa. Vai trò đổi được ngay trong cùng một lượt chơi.
- Dùng đồ gia dụng, vật ném, cửa và đường vòng để tạo lựa chọn ngay trước lần giao tranh đầu. Cho người chơi thấy hoặc nghe hậu quả trước khi đưa vào tình huống đông hơn.
- Chế tạo nhanh và nâng cấp tại nơi trú thuộc các mốc sau. Thử trạng thái khan hiếm qua lượng đồ và lựa chọn sử dụng. Thanh đói, khát và hệ chế tạo lớn để sau bản mẫu.

Liên quan: [Zombie và AI](02-zombie-ai.md), [Màn mở đầu](04-chuong-va-thiet-ke-man.md), [Kiểm thử](10-kiem-thu-va-chat-luong.md).
