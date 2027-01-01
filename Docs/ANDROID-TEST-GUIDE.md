# Hướng dẫn build & chơi thử Android — Vùng Cách Ly (Phần 1: Căn 0603 → Hầm B1)

Tài liệu này hướng dẫn build file `.apk` thử nghiệm trên điện thoại Android cho Phần 1 của **Vùng Cách Ly** (Chung cư Hiên Nam, Cần Thơ · năm 2030 · Thiên & Mỹ xưng **anh / em** · đối mặt **tụi nhiễm bệnh**).

> **Lưu ý về môi trường cloud:** Máy ảo cloud hiện không cài sẵn Unity Editor nên không xuất trực tiếp file nhị phân `.apk` tại đây. Toàn bộ cấu hình Android, giao diện cảm ứng, script tự động bake tài nguyên và pipeline CI/CD đã sẵn sàng để build chỉ với **1 cú nhấp chuột** hoặc qua **GitHub Actions**.

---

## 1. Cấu hình Android đã thiết lập sẵn
- **Package ID:** `com.vungcachly.game`
- **Tên ứng dụng:** `Vùng Cách Ly` (`HienNam`)
- **Kiến trúc:** `ARM64` (`IL2CPP`)
- **Min SDK:** Android 8.0 (`API 26`)
- **Hướng màn hình:** Chỉ xoay ngang (**Landscape Left / Right**), tự căn theo `Screen.safeArea` (tai thỏ / camera nốt ruồi)
- **Đồ họa di động:** `Mobile_RPAsset.asset` (`Render Scale = 0.8`, `SRP Batcher = ON`, `Box Projection = ON`, bóng `1024 px`), phản xạ sàn giới hạn `≤ 384×216`, mật độ mưa giảm 50% trên mobile, khóa `60 FPS` và giữ sáng màn hình khi chơi.

---

## 2. Cách 1 — Build APK trực tiếp bằng Unity 6 (1 cú nhấp)
1. Mở **Unity Hub**, cài **Unity `6000.6.11f1`** kèm module **Android Build Support** (Android SDK, NDK, OpenJDK).
2. Mở dự án repo `vung-cach-ly`.
3. Mở scene `Assets/VungCachLy/Scenes/ChapterOne.unity`.
4. Trên thanh menu Unity chọn:
   - **`Vùng Cách Ly → Android → Build APK Test (0603 → Hầm B1)`**
5. Quá trình sẽ tự động:
   - Chạy `VCLHomeVisualUpgrade.InstallAll()` (bake toàn bộ model GLB Blender mới, material PBR, 4 Reflection Probes Box-Projected, 8 kẻ nhiễm bệnh theo 4 archetype, `VCLTouchControls`, và toàn bộ `AudioClip` vào `clipBank` để không mất tiếng trên APK).
   - Khóa cấu hình Android (`com.vungcachly.game`, `ARM64`, `Landscape`).
   - Xuất file APK tại **`Builds/Android/VungCachLy-Ch1-B1.apk`**.

---

## 3. Cách 2 — Build APK tự động trên GitHub Actions (không cần máy mạnh)
File workflow đã đặt sẵn tại `.github/workflows/build-android-apk.yml`.
1. Trong GitHub repo → **Settings → Secrets and variables → Actions**, thêm 3 secret giấy phép Unity Personal/Pro miễn phí của bạn:
   - `UNITY_LICENSE`
   - `UNITY_EMAIL`
   - `UNITY_PASSWORD`
2. Vào tab **Actions → Build Android APK (Vùng Cách Ly Ch1 → Hầm B1) → Run workflow** (hoặc đẩy tag dạng `v0.1.0-android`).
3. Khi job hoàn tất, tải artifact **`VungCachLy-Ch1-B1-Android-APK`** về điện thoại.

---

## 4. Cài đặt file APK lên điện thoại Android
- **Cách đơn giản (chép trực tiếp):** Copy `VungCachLy-Ch1-B1.apk` vào máy, mở file và bật quyền *Cài đặt ứng dụng không rõ nguồn gốc*, sau đó bấm **Cài đặt**.
- **Cách dùng ADB (qua cáp USB):**
  ```bash
  adb install -r Builds/Android/VungCachLy-Ch1-B1.apk
  ```

---

## 5. Sơ đồ điều khiển cảm ứng trên Android (`VCLTouchControls`)
- **Tự động bật:** Khi chạy trên Android (`touchControlsMode = 0 · Auto`), giao diện cảm ứng tự hiện trong màn chơi và ẩn khi mở menu / tạm dừng / túi đồ.
- **Nửa trái dưới (`DI CHUYỂN`):** Cần điều khiển ảo — đẩy nhẹ để đi bộ, **kéo sát viền (>85%) để chạy nhanh**.
- **Nửa phải màn hình:** Vuốt trực tiếp để xoay góc nhìn camera (chỉnh độ nhạy qua `touchSensitivity`).
- **Cụm nút bên phải:**
  - **`ĐÁNH (Giữ = Mạnh)`:** Chạm để đánh thường / đánh lén sau lưng; **giữ ≥ 0.45 giây** rồi thả để tụ đòn đánh mạnh.
  - **`TƯƠNG TÁC (Giữ)`:** Mở cửa, soi mắt thần, nhặt đồ, bật cầu chì Tầng 5, rút xăng 2 xe máy B1, cứu Mỹ.
  - **`ĐẨY`:** Đẩy lùi kẻ nhiễm bệnh hoặc **thoát ngay khi bị tóm**.
  - **`KHOM`:** Bật/tắt tư thế khom người (ẩn nấp trong hốc tường / giảm tiếng ồn).
  - **`ĐÈN`:** Bật/tắt đèn pin khi mất điện.
  - **`180°`:** Quay nhanh 180° tránh bị áp sát sau lưng.
  - **`NHỬ`:** Ném lon bia (14 m) hoặc chai thủy tinh tự chế (18 m).
  - **`Y TẾ`:** Ưu tiên dùng **Băng gạc** nếu đang chảy máu, hoặc dùng **Hộp sơ cứu**.
- **Thanh nút nhỏ phía trên giữa:** **`Túi/Chế`** (mở túi đồ & 4 công thức chế tạo), **`Sơ đồ`** (nhật ký, 6 tài liệu, bản đồ Tầng 6 / Hầm B1), **`Lệnh Mỹ`** (Đi sát / Nấp im lặng / Yểm trợ), **`Dừng`**.
