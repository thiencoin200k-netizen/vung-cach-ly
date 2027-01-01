# Vùng Cách Ly — Kế Hoạch Tổng Thể Đồ Họa, Level Design & Lộ Trình Build (2027)

Tài liệu thống nhất toàn bộ định hướng mới từ `Zombie_Survival_Vietnam_GDD_Event_Specification`, bộ chuẩn nâng hình `nhu-that` (100 prompt), bộ ảnh tham khảo Cần Thơ, mặt bằng căn hộ 0603 mới và quy tắc **hài hòa cấu trúc 3–4 chi tiết liền kề**.

---

## 1. Bản sắc cốt lõi đã chốt

| Hạng mục | Quy chuẩn thống nhất |
| :--- | :--- |
| **Tên game & bối cảnh** | **Vùng Cách Ly** — khởi đầu tại **đường Nguyễn Việt Hồng, P. Ninh Kiều, TP. Cần Thơ (năm 2030)**, căn hộ **0603** (tầng 6, chung cư 13 tầng nổi + 2 tầng hầm). |
| **Nhân vật chính** | **Thiên** (22 tuổi, IT, cao **1,77 m**, tầm mắt đứng `1,65 m`) và **Mỹ** (22 tuổi, TMĐT, cao **1,53 m**, tầm mắt đứng `1,42 m`) — **người yêu sống chung tại căn 0603, xưng hô anh / em** (Thiên gọi Mỹ là "em", tự xưng "anh"; Mỹ gọi Thiên là "anh", tự xưng "em"). |
| **Chế độ chơi** | **Hybrid Solo AI / Co-op 2 người:** Chơi 1 mình thì Mỹ là **AI Companion** chạy trên Host; chơi 2 người thì Client tiếp quản trực tiếp thực thể Mỹ (giữ nguyên vị trí, máu, kho đồ). Chuyển tự do **FPS/TPS** theo từng máy. |
| **Phong cách đồ họa** | **Semi-Realistic / Grounded Mid-Poly PBR** trên **Unity 6 (URP)** — đủ đẹp, không lỗi thời, tối ưu **60 FPS** (không dưới 30 FPS trên máy tầm trung). |
| **Chiến đấu & sinh tồn VN** | Cận chiến từ đồ gia dụng/nông cụ/vũ khí dân gian VN (dao bếp, chảo gang, cây lau nhà, xà beng, ống tuýp, dao rựa/dao Mèo, ná cao su, nỏ gỗ vùng cao), đánh lạc hướng bằng lon bia/còi chống trộm xe máy; súng cực hiếm. |
| **Tiến trình dịch (4 giai đoạn)** | **0–6h (Mở màn):** ổ dịch nhỏ ở chợ/hẻm/bệnh viện → **12–24h (Vỡ trận):** ngã tư, vòng xoay, cầu lớn kẹt xe hóa ổ zombie → **Ngày 3–5 (Ngập phố):** xuyên nhà ống, nhảy mái tôn, lội kênh rạch, đi đêm → **Hậu tận thế (vài tuần–vài tháng cuối chiến dịch):** đô thị hoang phế, dây leo, xe gỉ sét, biến thể thích nghi không gian hẹp. |

---

## 2. Environmental Art & Tinh chỉnh đồ họa "Bầu không khí thật — Đủ đẹp — Không lag"

> **Triết lý đồ họa số 1 của Vùng Cách Ly:** Ưu tiên **Environmental Art và bầu không khí thật sự** (ánh sáng có cảm xúc, không khí có độ ẩm/chiều sâu, môi trường kể chuyện, chuyển động vi mô) thay vì chạy đua độ sắc nét hay số lượng đa giác nặng máy. Bầu không khí tốt vừa tạo cảm giác rùng rợn thật hơn, vừa nhẹ GPU hơn nhiều so với spam chi tiết thừa.

### 2.0 Năm trụ cột tạo bầu không khí (Atmosphere First)
1. **Không khí có độ ẩm & chiều sâu (`nhu-that` #9, #48, #70):** Luôn có bụi mịn trong luồng đèn pin/nắng cửa sổ, sương ẩm thấp ở hầm xe/chiếu nghỉ, và lớp sương sông nước miền Tây làm các dãy nhà/bờ sông xa mờ dần tan vào màu trời.
2. **Tương phản sáng–tối dẫn cảm xúc (Chiaroscuro — #1, #5, #8, #57):** Giữ 60–70% khung hình trong vùng tối có sắc độ (không tối đen bệt `#000`), chỉ dùng 30% làm các "đảo sáng" có lý do (nắng xiên, đèn `LỐI THOÁT / EXIT` xanh lá (pin dự phòng PCCC VN), đèn huỳnh quang nhấp nháy, luồng đèn pin rọi sát sàn). Với zombie, ưu tiên **bóng ngược sáng thấy chưa rõ** thay vì rọi thẳng mặt.
3. **Môi trường "sống" dù vắng người (Micro-Motion — #50, #85):** Khi người chơi đứng im, luôn có 4–5 chuyển động rất chậm và lệch nhịp: rèm ban công lay gió, bóng đèn huỳnh quang chớp, nước rỉ ống trần tạo gợn trên vũng dầu, bạt trạm xăng phập phồng, dây điện võng rung nhẹ, ghe thuyền sông Cái Răng bập bềnh.
4. **Dấu vết "vừa mới có người ở đây" (Luật 3–4 chi tiết liền kề — #36, #87–#90):** Không dựng cảnh sạch sẽ kiểu sa bàn; mọi góc đều có dấu sinh hoạt bị cắt ngang (nồi cơm tắt đèn, dép chiếc úp chiếc ngửa, ly cà phê đá tan văng trên vỉa hè, xi-nhan xe máy trong hầm chớp yếu dần).
5. **Color Script chuyển tâm lý xuyên suốt Chapter 1:**
   - *C1A (Căn 0603, 17:15 sau mưa):* Nắng chiều `18°` ấm `3600K` chiếu qua ban công ↔ bóng râm trong nhà ngả xanh mát `7500K` (đời thường chuyển sang bất an).
   - *C1B–C1C (Cầu thang mất điện & Hầm B1–B2):* Xanh-xám tường sơn sạch trong bóng tối ↔ điểm nhấn **xanh lá đèn `LỐI THOÁT / EXIT`** (pin dự phòng PCCC VN) và chùm đèn pin vàng ấm rọi sát sàn (ngột ngạt, cảnh giác).
   - *C1D (Phố Nguyễn Việt Hồng → Trạm xăng):* Trời chạng vạng mù ẩm sau mưa ↔ phản chiếu đèn giao thông đỏ & mái trạm xăng xanh-cam trên vũng nước (nặng nề, trống trải).
   - *C1E (Cầu Cái Răng thoát thành phố):* Sương ẩm sông nước rộng mở, trời xám hồng nhạt ↔ đèn pha xe bỏ lại cắt xuyên màn sương trên mặt cầu (cô độc nhưng giải thoát).

### 2.1 Luật Thời Gian Bào Mòn (Timeline Decay Rule — Cấm nhầm lẫn mốc thời gian)
> **Bắt buộc phân biệt độ mới/cũ của môi trường theo đúng số ngày dịch bùng phát:**
- **Chapter 1 — Ngày 1–2 (0–48 giờ: Căn `0603`, `0405`, Cầu thang, Hầm B1, Phố Nguyễn Việt Hồng):** Chung cư năm 2030 **VẪN CÒN MỚI VÀ SẠCH** — tường sơn kem/trắng phẳng, gạch hành lang sạch, cửa gỗ công nghiệp & khóa từ hiện đại, cửa chống cháy sơn tĩnh điện nguyên vẹn, không rỉ sét, không bong tróc vữa hay rêu mốc kiểu 20 năm bỏ hoang. **Bầu không khí kinh dị đến từ sự tương phản giữa không gian hiện đại quen thuộc đột ngột bị cắt điện và dấu vết hỗn loạn vừa xảy ra** (vali đổ, túi đồ siêu thị văng, ghế ngã, vết quệt mới trên tường sạch, ánh sáng từ đèn `EXIT` / điện thoại / đèn pin).
- **Chapter 2–3 — Ngày 3–5 (Ngập phố):** Rác thải sinh hoạt ùn ứ, vũng nước mưa bẩn, xe cháy đen, kính vỡ — vẫn chưa gỉ sét sâu hay mọc dây leo.
- **Chapter 4–5+ — Nhiều tuần / tháng cuối chiến dịch (Hậu tận thế):** Mới bắt đầu xuất hiện ẩm mốc nặng, tường loang ố, xe gỉ sét và dây leo/cỏ dại lấn mặt đường.

Áp dụng chọn lọc **28 kỹ thuật hiệu quả cao nhất / chi phí thấp nhất** từ bộ `nhu-that` vào **Unity 6 URP** (`PC_RPAsset`, `PC_Renderer`, `VCLSettings`):

### 2.2 Bộ tinh chỉnh URP (Đẹp ngay mà nhẹ máy)

| Nhóm `nhu-that` | Kỹ thuật áp dụng trong Unity 6 URP | Tác động hình ảnh / Hiệu năng |
| :--- | :--- | :--- |
| **Ánh sáng & Màu** (#1, #2, #4, #6, #8, #74, #76, #77) | Bật **HDR Color Grading + ACES Tonemapping**; **Split Toning** (bóng lạnh xanh-xám, sáng ấm nhẹ); **Bloom** ngưỡng cao (`1.1`, cường độ `0.10`); **Vignette** nhẹ (`0.16`); **Film Grain** mịn (`0.08`); **SSAO nửa độ phân giải** (`Downsample = 1`, `DirectLightingStrength = 0.08`, `Radius = 0.42`). | Loại bỏ cảm giác "nhựa/cháy trắng" ngay lập tức; SSAO nửa độ phân giải tiết kiệm ~35–45% thời gian GPU so với full-res. |
| **Vật liệu PBR** (#11, #12, #14, #15, #18, #20) | Bỏ màu phẳng: mọi bề mặt lớn dùng PBR (Albedo + Normal + Mask/Roughness 1K–2K). Dùng **độ nhám loang lổ (roughness variation `±0.2`)** cho sàn, tường, đường nhựa; kính có Fresnel + bụi mờ; vệt ố chân tường 30 cm ở hành lang/hầm. | Tăng cảm giác "thật" mạnh nhất với chi phí GPU gần như bằng 0. |
| **Hình khối & Tỷ lệ** (#28, #31, #34, #36, #39) | Bo vát cạnh (`bevel` 2 mm – 3 cm) cho tường, bàn, trụ cầu; chuẩn kích thước mét thật (cửa `2,06 m`, bếp `0,89 m`, Thiên `1,77 m`, Mỹ `1,53 m`); thêm dây điện võng, ống PCCC đỏ trên trần hầm, ổ điện nổi. | Mắt người đọc ra ánh sáng bắt cạnh vát và tỷ lệ thật ngay lập tức. |
| **Nét Việt Nam** (#87–#90) | Gạch bông khu bếp, dù cà phê cóc xanh, ghế nhựa đỏ-xanh, biển phân làn + đèn đếm ngược, dây điện giăng ngang, trạm xăng mái xanh-cam, ghe thuyền sông phù sa đục ở Cầu Cái Răng (đổi tên thương hiệu thật sang tên hư cấu). | Tạo bản sắc thị giác Cần Thơ không trộn lẫn. |
| **Nhẹ máy & Giới hạn** (#91–#95) | Mục tiêu **< 300 draw calls** / khung hình; GPU Instancing cho cây/xe/ghế; LOD 3 cấp cho nhân vật & xe; Reflection Probe baked cho từng khu vực; Shadow Distance `40–50 m`; 3 preset **Đẹp / Vừa / Nhẹ** + Render Scale `0.7–1.0`. | Giữ ổn định **60 FPS** trên GTX 1660 / RTX 2060, **≥ 30 FPS** trên máy yếu. |

### 2.3 Ngân sách tài nguyên chuẩn (Asset Budgets)
- **Nhân vật chính (Thiên / Mỹ):** `20.000 – 30.000 tris` (LOD0), `10.000` (LOD1), texture 2K PBR, hair cards.
- **Zombie thường:** `8.000 – 14.000 tris` (LOD0), `3.500` (LOD1), dùng chung atlas quần áo biến thể màu.
- **Xe ô tô / xe máy tĩnh trên đường:** `4.000 – 8.000 tris` (ô tô), `1.500 – 3.000 tris` (xe máy), gộp static batching + LOD.
- **Prop vỉa hè & nội thất:** `100 – 1.200 tris`, chia sẻ 2–3 trim sheet / atlas chung để giảm draw call.

---

## 3. Luật cấu trúc Level Design: "Hài hòa 3–4 chi tiết liền kề"

> **Nguyên tắc bắt buộc khi đặt bất kỳ chi tiết nào vào map:** Không bao giờ đặt một đồ vật, bức tường, nguồn sáng hay vật cản đứng cô lập. Mỗi chi tiết mới phải vượt qua **4 câu kiểm tra với 3–4 chi tiết ngay cạnh nó**:

1. **Hợp lý công năng & kiến trúc:** Thứ này có lý do thật để nằm cạnh tường/cửa/trần/đường đó không? *(Ví dụ: có vệt sáng trên sàn → phải có bóng đèn/cửa sổ phía trên; có máy lạnh cục nóng ngoài ban công → phải có ống đồng dẫn xuyên tường vào phòng ngủ; có tủ lạnh → phải gần ổ điện và khu bếp, không chắn cánh cửa mở).*
2. **Liên kết vật liệu & dấu vết sử dụng:** Bề mặt, độ bẩn và độ ẩm của nó có ăn nhập với 3–4 vật quanh nó không? *(Ví dụ: cột hầm có vạch sọc vàng-đen trầy xước ở độ cao cản xe → sàn quanh chân cột có vệt lốp và bụi dầu; bàn cà phê vỉa hè bị lật → cạnh đó phải có ghế nhựa ngã, ly đá đổ và vết nước loang trên gạch vỉa hè).*
3. **Thông thoáng lối đi cho cặp đôi (`1,77 m` & `1,53 m`):** Mọi hành lang, kẽ xe, cửa phòng giữ khoảng thông thủy **≥ 1,2 m** (tối thiểu `0,9 m` ở khe hẹp chủ đích) để AI Mỹ hoặc Co-op 2 người không kẹt khi chạy né zombie.
4. **Hỗ trợ nhịp gameplay & tầm nhìn (Sightline):** Cụm 3–4 chi tiết gần nhau phải vừa kể chuyện vừa phục vụ ít nhất 1 vai trò gameplay: *dẫn hướng mắt nhìn (leading line)*, *chỗ nấp cho Mỹ/Thiên*, *vật gây tiếng động (đánh lạc hướng)*, hoặc *cảnh báo nguy cơ trước encounter*.

---

## 4. Phân tích cấu trúc 5 khu vực Chapter 1 (Nguyễn Việt Hồng → Cầu Cái Răng)

### Khu 1 — Căn hộ 0603 & Cấu trúc tổng thể Tầng 6 (Chuẩn chung cư 13 tầng Nguyễn Việt Hồng)

#### 1.1 Mặt bằng cả tầng 6 — Bố trí đối xứng, đánh số theo thứ tự & chuẩn trục kỹ thuật VN
Mọi tầng căn hộ (`02–12`) dùng chung **1 hệ trục cột chịu lực, hộp gen nước và lõi giao thông đứng**, mỗi tầng có đúng **6 căn hộ** đánh số liên tục theo quy luật **Lẻ ở mặt tiền đường Nguyễn Việt Hồng (`0601`, `0603`, `0605`) — Chẵn ở mặt sau hướng hẻm (`0602`, `0604`, `0606`)**:

```text
           MẶT TIỀN ĐƯỜNG NGUYỄN VIỆT HỒNG (Ban công & Cửa sổ hướng phố)
  ┌─────────────────┬─────────────────┬─────────────────┐
  │    CĂN 0601     │    CĂN 0603     │    CĂN 0605     │
  │  (2PN lật gương │  (NHÀ THIÊN–MỸ  │  (Căn góc 2PN,  │
  │   ghép hộp gen  │   6,50×7,88 m)  │   cửa sổ 2 mặt) │
  │   WC với 0603)  │                 │                 │
  └──────🚪─────────┴──────────🚪─────┴────────🚪───────┘
  [Thang B]══[Hộp PCCC]═══ HÀNH LANG 2,0 m ═══[EXIT 🟢]══[Thang A]
  (Thoát hiểm)                                          (Thang chính)
  ┌──────🚪─────┬─────────────────────────┬────🚪───────┐
  │  CĂN 0602   │ [Sảnh Thang Máy A & B]  │  CĂN 0606   │
  │ (So le cửa  │ [Tủ Điện] · [Phòng Rác] │ (So le cửa  │
  │  với 0601)  │     CĂN 0604 (gần lõi)  │  với 0605)  │
  └─────────────┴─────────────────────────┴─────────────┘
                 MẶT SAU HẺM DÂN CƯ (Cửa sổ thông gió sau)
```

- **5 quy tắc kiến trúc bắt buộc để cả tầng nhìn thật & hợp lý:**
  1. **Đánh số rõ ràng, không nhảy cóc:** Đi từ Tây sang Đông theo trục hành lang `2,0 m` có biển số đồng bộ `0601 → 0603 → 0605` (trái) và `0602 → 0604 → 0606` (phải); tầng dưới đổi tiền tố đúng thứ tự (`0501–0506`, `0401–0406`...).
  2. **Ghép chung hộp kỹ thuật (MEP Shaft) theo cặp:** `0601` lật gương ngang với `0603` để 2 khu WC/bếp ốp lưng vào cùng trục ống cấp–thoát nước; tương tự cho `0602–0604` và `0605–0606`.
  3. **Cửa chính 2 dãy đặt so le:** Không để 2 cửa căn hộ đối thẳng tâm nhau (đúng thói quen kiến trúc & phong thủy chung cư VN), đồng thời không cửa nào mở thẳng vào buồng thang máy hay phòng rác.
  4. **Lõi kỹ thuật tập trung cạnh sảnh thang máy:** 2 buồng thang máy + **phòng tủ điện tầng** (nguồn phát ra tiếng nổ tách khi mất điện `C1-C03`) + **phòng thu rác 2 lớp cửa** + **tủ chữa cháy vách tường đỏ & bảng thông báo BQL** gom chung 1 cụm.
  5. **Hai buồng cầu thang bộ ở 2 đầu hành lang (chuẩn PCCC):** Thang A (phía Đông, gần sảnh thang máy — lối đi chính) và Thang B (phía Tây, cuối hành lang — lối vòng chiến thuật ở các tầng giữa để né zombie hoặc lấy loot).

#### 1.2 Vai trò kể chuyện của từng căn quanh căn 0603 (không để cửa rỗng vô nghĩa)
| Căn hộ | Vị trí | Trạng thái & chi tiết 3–4 vật liền kề ngoài cửa / bên trong |
| :--- | :--- | :--- |
| **`0601`** | Đầu Tây, mặt tiền | Gia đình có con nhỏ sơ tán sớm: cửa khép hờ, tờ giấy nhắn dán trên cửa, vali rơi dở (phòng loot phụ tùy chọn: nước uống, băng gạc). |
| **`0602`** | Đầu Tây, mặt sau | Nhà người lớn tuổi cố thủ: cửa khóa nhiều lớp, dép thu hết vào trong, mảnh giấy dán *"Nhà có người, đừng phá"*. |
| **`0603`** | **Giữa mặt tiền** | **Nhà Thiên & Mỹ (`6,50 × 7,88 m`):** 5 khu vực theo mặt bằng mới (Phòng IT/TMĐT + Ban công, Phòng ngủ chính, WC, Bếp gạch bông chữ L + bàn tròn 2 ghế, Phòng khách tường kín hành lang). |
| **`0604`** | Cạnh sảnh thang máy | Căn hộ khóa kín nhưng có tiếng tivi/radio rè nhỏ hoặc tiếng cào cửa lúc mất điện — tạo áp lực âm thanh khi đi ngang sảnh. |
| **`0605`** | Đầu Đông, mặt tiền | Dấu hiệu xô xát ngay cửa dẫn về phía buồng Thang A: dép rơi, túi đồ rách, vệt kéo lê → báo trước encounter zombie đầu tiên. |
| **`0606`** | Đầu Đông, mặt sau | Kệ giày ngoài hành lang bị hất đổ, cửa đóng vội còn dính móc khóa — dấu vết cư dân chạy nháo nhào ra thang máy. |

#### 1.3 Nội thất chi tiết trong căn hộ 0603 (vòng lặp kín, lối đi giữa `~1,3 m`)
- *Góc làm việc (trên-trái):* Bàn PC Thiên (đọc tin dịch) ↔ thùng carton & băng keo đóng hàng của Mỹ ↔ dây ổ cắm kéo gọn dọc chân tường ↔ cửa kính trượt có rèm ra ban công (có cục nóng máy lạnh ngoài tường) nhìn thẳng xuống ngã tư.
- *Góc bếp (dưới-phải):* Sàn gạch bông phân vùng ↔ bếp từ & chảo gang ↔ giá dao thớt (dao bếp tự vệ) ↔ tủ lạnh gần cạn đồ ăn + giấy ghi chú của Mỹ + bàn ăn tròn 2 ghế.
- *Vùng cửa chính (giữa-dưới):* Cửa gỗ khóa chốt ↔ vách ngăn lửng tách bếp ↔ tủ giày, bình lọc nước 20L, dép lê để lệch & bình chữa cháy mini đỏ ↔ công tắc đèn tổng ngay cạnh khuôn cửa.

### Khu 2 — Hành lang tầng 6 & Cầu thang bộ (Chia 4 beat + Event bi kịch Căn 0405)
- **Beat 1 (Sảnh thang máy giữa tầng 6):** Thang máy tắt màn hình + bảng thông báo lỗi + vali rơi dở + hộp PCCC đỏ → dẫn mắt nhìn về cửa chống cháy Thang A (phía Đông).
- **Beat 2 (Chiếu nghỉ tầng 5–4 — Mất điện `C1-C03`):** Tủ điện tầng nổ tách một tiếng → đèn huỳnh quang tắt phụt → chỉ còn biển `LỐI THOÁT / EXIT` xanh lá (pin dự phòng) + luồng đèn pin → tiếng vật lộn & kêu cứu vọng ra từ tầng 4 (`C1-C04`).
- **Beat 3 (Tầng 4 — Event `C1-C04B`: Bi kịch Căn hộ `0405` — Ngay sát cửa Thang bộ A):**
  - **Hợp lý cấu trúc:** Theo quy tắc đánh số chung cư, `0405` là căn đầu Đông mặt tiền nằm ngay cạnh cửa chống cháy **Thang bộ A tầng 4** — người chơi bước ra chiếu nghỉ tầng 4 là nghe tiếng kêu cứu và thấy khe sáng điện thoại rơi trên sàn hắt ra hành lang tối.
  - **Cụm 3–4 chi tiết liền kề kể chuyện:** Biển số **`0405`** cạnh cửa gỗ hé mở chèn bởi túi đồ ↔ ghế phòng khách đổ, ly nước vỡ, khung ảnh gia đình rơi trên sàn gạch ↔ điện thoại màn hình vỡ đang sáng hắt ngược bóng lên tường ↔ cây lau nhà gãy cạnh nạn nhân.
  - **Diễn biến & tương tác:** Vào phòng thấy một người dân đang bị chính **người thân đã biến đổi** tấn công. Thiên & Mỹ lao vào hạ/đẩy gục con zombie (lần giao tranh cận chiến có ý nghĩa đầu tiên). Tuy nhiên **không thể cứu được nạn nhân** vì họ đã bị cắn sâu trước khi hai người kịp tới.
  - **Giá trị cốt truyện & gameplay (không phải lựa chọn giả):** Nạn nhân tỉnh táo vài giây cuối, đẩy Thiên & Mỹ lùi ra (tránh lây), cảnh báo *"Dưới sảnh chính đông lắm, đừng ra đó — xuống thẳng tầng hầm!"* rồi nhờ khép cửa lại. Cảnh này dạy người chơi **quy luật lây nhiễm (bị cắn = vô phương cứu)** bằng trải nghiệm trực tiếp, đồng thời mở hướng dẫn tự nhiên xuống hầm B1 (có thể nhặt thêm 1 hộp sơ cứu/đèn pin dự phòng nạn nhân đánh rơi).
- **Beat 4 (Tầng 3–1 → Cửa xuống hầm B1):** Qua đoạn cầu thang tối còn lại (có thể rẽ ngang hành lang tầng 3 sang **Thang B** làm lối vòng nếu muốn né thêm zombie), tới tầng 1 thấy sảnh chính bị kính vỡ + bóng đám đông bên ngoài ép buộc phải vòng xuống cửa thép tầng hầm B1.

### Khu 3 — Tầng hầm B1–B2 (Lấy xăng hợp lý khi mất điện `C1-D01`–`C1-D02`)
- **Logic nhiên liệu khi mất điện:** Không chạy bộ tới trụ bơm xăng điện tử vô dụng. Khi xuống hầm B1, xe của Thiên & Mỹ tại ô **`H08`** báo vạch đỏ (không đủ vượt qua ngã tư/cầu). Hai người phải **mở khóa phòng máy phát điện / kỹ thuật B1** để lấy **ống hút xăng (`OngHutXang`) + can rỗng 5L (`CanXangRong`)**, sau đó **rút xăng từ 2 xe máy bỏ lại** (`SiphonBike1`, `SiphonBike2`) ngay giữa 4 zombie tuần tra.
- **Nhân quả từ căn `0603`:** Nếu đã **đưa đèn pin dự phòng cho Bà Sáu** ở nhịp 2 (`C1-A02`), người chơi giữ **`ChiaKhoaKhoB1`** → mở cửa lưới phòng máy phát điện **im lặng**. Nếu giữ đèn pin (100% pin), bắt buộc **cạy cửa ồn (`16 m` bán kính âm thanh)** dụ zombie kéo tới.
- **Cấu trúc lưới cột định hướng:** Lưới cột vuông đánh mã lớn (`H07`, `H08`, `I07`, `I08`, `G08`) sọc vàng-đen + ống PCCC đỏ chạy trần dẫn thẳng tới biển treo `HẦM B1 · LỐI RA XE →`.
- **Cụm 3–4 chi tiết hài hòa:** Ô đậu `H08` (xe Thiên & Mỹ) ↔ xe máy dựng nghiêng kế cột `H07` (`MotorbikeAlarm` kích hoạt còi chống trộm `22 m` dụ zombie) ↔ bình chữa cháy đỏ & biển *"Cấm hút thuốc"* ↔ vũng nước/dầu rỉ từ ống trần phản chiếu ánh đèn pin và xi-nhan cam.

### Khu 4 — Phố Nguyễn Việt Hồng → Ngã tư Đại lộ Hòa Bình (Sense City) → Trạm xăng 30/4–3/2 (`C1-D03`–`C1-D07`)
- **Bố cục tuyến nén (Condensed City Slice ~280–350 m gameplay):**
  - *Mặt tiền chính* bị kẹt cứng bởi xe máy/ô tô bỏ lại ngay ngã tư đèn đếm ngược (nhìn thấy tòa **TTTM lấy dáng Sense City** làm landmark định hướng) → ổ zombie giai đoạn *Vỡ trận (12–24h)*.
  - *Tuyến stealth bên hông:* Luồn qua dãy quán cà phê vỉa hè (dù xanh đổ, ghế nhựa đỏ-xanh, xe đẩy, nắp cống) + một con hẻm nhà ống 4 m để vòng tới trạm xăng.
  - *Trạm xăng khi mất điện (`C1-D03`):* Trụ bơm điện tử đã ngừng hoạt động. Muốn lấy lượng xăng lớn để vượt Cầu Cái Răng, nhóm phải chọn cách **rút từ bồn/xe bồn chưa khóa** hoặc **giật nổ máy phát diesel dự phòng** (ồn cực lớn, kích hoạt đợt zombie vây quanh mái bạt xanh-trắng) trong lúc AI Mỹ / Player 2 cảnh giới.

### Khu 5 — Thoát thành phố qua Cầu Cái Răng (`C1-D08`)
- **Cấu trúc cao trào:** Rời hầm bằng xe theo trục `30/4 → 3/2` (hướng Cầu Quang Trung bị chắn hoàn toàn) → lên **Cầu Cái Răng** bị xe bỏ lại tạo lối slalom hẹp → hai bên là sông phù sa nâu đục và ghe thuyền **Chợ nổi Cái Răng** trôi dạt → vượt qua chốt cuối cầu nhập QL1A hướng Cầu Cần Thơ kết thúc Chapter 1.

---

## 5. Mục tiêu & Kế hoạch Build Game (Gửi ảnh nghiệm thu sau mỗi mốc)

### Giai đoạn Cloud (01/01 → 09/01 — Không cần laptop, gửi ảnh sau từng mốc)

| Mốc | Sản phẩm bàn giao (Code / Docs / Art) | Ảnh nghiệm thu gửi duyệt |
| :--- | :--- | :--- |
| **M1 — Nền tảng Đồ họa & Blueprint** *(Đang giao ngay)* | Khóa `VungCachLy-Master-Plan.md`; tinh chỉnh sẵn **Unity 6 URP** (`PC_RPAsset` HDR Grading, `PC_Renderer` SSAO half-res, `VCLSettings` ACES + SplitToning + Bloom chuẩn + FOV 68). | 1) Sơ đồ mặt bằng Level Design căn 0603 mới (luật 3–4 chi tiết); 2) Ảnh Lookdev mục tiêu phố Nguyễn Việt Hồng 17:15 sau mưa. |
| **M2 — Bộ Concept Nhân vật & Vũ khí VN** | Bảng dữ liệu `CharacterProfile` (Thiên `1,77 m` / Mỹ `1,53 m`) + `WeaponData` vũ khí VN; cập nhật `VCLPlayer.cs` hỗ trợ tách chiều cao/tầm mắt theo nhân vật. | 1) Bảng tỷ lệ toàn thân Thiên `1,77 m` đứng cạnh Mỹ `1,53 m` (đồ ở nhà + đồ sinh tồn); 2) Concept bộ vũ khí sinh tồn VN Chapter 1. |
| **M3 — Kiến trúc Event, Quest & Solo AI Mỹ / Co-op** | Hệ `EventManager` / `QuestManager` ScriptableObject cho chuỗi `C1-A01` → `C1-D08`; khung `CompanionAI` + chuyển quyền Co-op Takeover; unit test logic C# chạy bằng `dotnet`. | 1) Sơ đồ tuyến tương tác Chapter 1 (Nguyễn Việt Hồng → Cầu Cái Răng) kèm vị trí từng Event & Checkpoint; 2) Concept cầu thang mất điện & tầng hầm B1. |
| **M4 — Kịch bản thoại & Môi trường Trạm xăng / Cầu Cái Răng** | Hoàn thiện bảng thoại Thiên–Mỹ–Tuất Chapter 1 (giọng Nam Bộ), bảng loot & cân bằng tài nguyên, spec tối ưu LOD/Occlusion cho build 60 FPS. | 1) Concept Trạm xăng trục 30/4–3/2 lúc cao trào; 2) Concept Cầu Cái Răng (Chợ nổi) đoạn thoát thành phố. |

### Giai đoạn Laptop Unity Editor (Từ 09/01 trở đi — Playtest & Soi ảnh 3 vòng theo `nhu-that`)
- **M5 (Tuần 1 sau 09/01):** `git pull`, dựng lại khối **Căn hộ 0603 mới + Cầu thang 4 beat + Tầng hầm B1**, nhập model nhân vật Mid-poly PBR (Thiên `1,77 m`, Mỹ `1,53 m`), test đi lại FPS/TPS + Solo AI Mỹ + Co-op 2 người. Chụp ảnh trước/sau và soi lỗi 3 vòng (Prompt #96–#100).
- **M6 (Tuần 2–3 sau 09/01):** Hoàn thiện vòng lặp **Zombie AI + Cận chiến vũ khí VN + Đèn pin mất điện + Trạm xăng + Xe thoát qua Cầu Cái Răng**, đo FPS thực tế trên cấu hình mục tiêu và đóng gói bản chơi thử **Chapter 1 Vertical Slice (Windows)**.
