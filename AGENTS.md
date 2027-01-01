---
description: Quy chuẩn Environment Art, Model Art (Blender 4.0.2) và Graphics/PBR (Unity 6 URP) cho dự án Vùng Cách Ly
---

# Vùng Cách Ly — Quy chuẩn Art, Model & Graphics (Unity 6 URP + Blender 4.0.2)

Mọi tác vụ dựng/tối ưu model 3D, tạo texture/material, viết shader hoặc thiết lập ánh sáng trong repo này PHẢI tuân thủ các quy tắc dưới đây. Xem bảng số liệu đầy đủ và quy trình từng bước tại skill `unity-game-art-pipeline` (`.agents/skills/unity-game-art-pipeline/SKILL.md`).

## 1. Công cụ & ưu tiên pipeline model
- **Nhân vật & hero asset BẮT BUỘC dựng mới hoàn toàn bằng Blender 4.0.2 headless (`bpy`)** (KHÔNG dùng primitive Three.js, KHÔNG kế thừa `SourceArt/IT-Survivor-Locomotion.blend`). Lưu file `.blend` sạch trong `SourceArt/` rồi export `.glb` (glTF 2.0) vào `Assets/VungCachLy/Art/`.
- **Hợp đồng tương thích Rig & Animation với Unity:** Dù dựng mới 100%, mọi model nhân vật phải giữ đúng hướng mặt Unity `+Z`, chuẩn tỷ lệ (`Thiên 1.77 m`, `Mỹ 1.53 m`), tên xương bắt buộc (`Hips`, `Thigh.L/R`, `Shin.L/R` + xương bàn chân, `UpperArm.L/R`, `Forearm.L/R`, `Hand.L/R`), đủ clip (`Idle`, `Walk`, `Run`, `Jump` + `Crouch`/`Action` cho toàn thân; `FP_Idle`, `FP_Walk`, `FP_Run`, `FP_Hold`, `FP_Push` cho FPS arms; `Idle`, `Shamble`, `Chase`, `Attack`, `Stagger`, `Down` cho tụi nhiễm bệnh), và tên renderer chuẩn cho chân (`trousers`/`boot`/`sole`) cùng mặt/kính của Thiên (`SM_Face`, `Glasses • bridge`) để không phá vỡ `VCLPlayer.cs`, `VCLMotion.cs` và bộ kiểm thử.
- Các file `Tools/generate_unity_*.mjs` chỉ dùng cho kiến trúc module/prop phụ trợ khi chưa có file `.blend`; khi nâng cấp chất lượng hero prop hoặc nhân vật, xuất nguồn `.blend` trong `SourceArt/` rồi export `.glb` (glTF 2.0) vào `Assets/VungCachLy/Art/`.
- Tuyệt đối không đưa `node_modules/` vào repo Unity và không làm hỏng 10 Sacred Verification Invariants trong `PROJECT.md`.

## 2. Chuẩn Model Art, Topology, Normal & UV
- **Tỷ lệ thực:** `1 unit = 1 meter` (Thiên `1.77 m` / mắt `1.65 m`, Mỹ `1.53 m` / mắt `1.42 m`, cửa `2.06 m`, bếp `0.89 m`, lối đi tối thiểu `>= 1.2 m`, hẹp chủ đích `>= 0.9 m`).
- **Quy tắc `45°` & Hard Edges:** Mọi cạnh gập `> 45°` phải đặt hard edge / tách normal VÀ **tách UV seam tại cạnh đó** để tránh gradient đen khi bake tangent-space normal.
- **Bevel & Face-Weighted Normals (Mid-Poly):** Hero asset và hard-surface nhìn gần dùng bevel 1–2 segment (nới lớn hơn thực tế một chút để bắt specular highlight ở tầm xa) kết hợp **Face-Weighted Normals** để mặt phẳng giữ shading phẳng sạch. Tránh bevel mỏng quá mức gây tam giác kim dài (quad overdraw).
- **Bake chuẩn sạch:** Triangulate mesh trước khi bake (mirror diagonal đối xứng); không xóa nửa mesh đối xứng trước khi bake (giữ full mesh, offset UV nửa mirror đúng `+1.0 U`); màu nền normal map trung tính bắt buộc là `(128, 128, 255)`, không dùng `(127, 127, 255)`.
- **Texel Density đồng nhất:** FPS vũ khí / tay / prop kiểm tra gần `10.24 px/cm` (`1024 px/m`), nội thất & prop trung cảnh `5.12 px/cm` (`512 px/m`), kiến trúc xa / ngoại cảnh `2.56 px/cm` (`256 px/m`). Mọi UV đảo phải đảm bảo **Edge Padding** (`8 px` @ 1K, `16 px` @ 2K; gutter = `2×` padding).

## 3. Chuẩn Vật lý PBR (Khronos glTF 2.0 + Adobe PBR Guide)
- **Dielectric Albedo (Base Color):** Giới hạn `30–50 sRGB` tối (tuyệt đối không đen bệt `#000`) đến `240 sRGB` sáng (không trắng cháy `#FFF`). Không bake ánh sáng hay macro AO vào Base Color.
- **Metallic nhị phân:** `0.0` cho vật liệu phi kim (gỗ, vữa, vải, nhựa, sơn, **rỉ sét/oxy hóa**); `1.0` (`235–255 sRGB`) cho kim loại thô. Base Color của kim loại thô nằm trong `180–255 sRGB` (`0.70–1.00` F0). Nếu có bụi/sơn phủ một phần, hạ cả Metallic lẫn reflectance Base Color để tránh viền trắng *white edge*.
- **Roughness / Smoothness Breakup:** Không bao giờ dùng roughness phẳng 1 giá trị. Kết hợp macro variation + vết trầy/tiếp xúc + **tương phản ướt/bóng (dầu mỡ, vũng nước) vs nhám (bụi, rỉ sét, vữa)** đồng bộ với Normal/Height.
- **AO & Height:** AO chỉ nhân vào diffuse/ambient (không che specular). Với shader thời gian thực, làm mờ nhẹ Height map cho form lớn và để Normal map gánh chi tiết tần số cao.

## 4. Chuẩn Environment Art Cohesion & Unity 6 URP
- **Luật Thời Gian Bào Mòn (Timeline Decay):** Chapter 1 (Ngày 1–2, năm 2030) chung cư Hiên Nam **mới và sạch** — không rỉ sét/rêu mốc 20 năm bỏ hoang. Kinh dị đến từ tương phản không gian hiện đại bị cắt điện + dấu vết hỗn loạn mới xảy ra.
- **URP Channel Packing:** Texture đóng gói `R = Metallic`, `G = Occlusion`, `B = unused`, `A = Smoothness (1 − Roughness)` và **bắt buộc tắt `sRGB (Color Texture)`** trong Texture Importer. Tắt các tính năng URP Lit không dùng để giữ SRP Batcher batching.
- **Reflection Probes nội thất:** Bật **Box Projection** ở cả URP Asset lẫn từng Reflection Probe; `Box Size` khớp từng phòng/hành lang; giữ `Blend Distance <= 0.5 × bề rộng hộp` (để đạt 100% weight trong phòng).
- **Ánh sáng Chiaroscuro & ACES:** Giữ 60–70% khung hình trong vùng tối có sắc độ (không đen bệt), 30% là đảo sáng có nguồn hợp lý (`LỐI THOÁT / EXIT` xanh, đèn huỳnh quang chớp, đèn pin hình nón mềm, phản chiếu sàn/vũng nước).
