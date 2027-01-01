using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using VungCachLy.Audio;
using VungCachLy.Core;

namespace VungCachLy
{
    public sealed class VCLSettingsMenu : MonoBehaviour
    {
        public bool ExternalUIActive { get; set; }

        readonly string[] categories = { "LỐI CHƠI", "ĐỒ HỌA", "ÂM THANH", "ĐIỀU KHIỂN", "TRỢ NĂNG" };
        VCLSettings settings;
        GUIStyle title, heading, body, muted, button, value;
        Texture2D pixel;
        Vector2 scroll;
        int category = 1, dialog, selected = 43;
        float rowY;
        string detailTitle = "Độ phân giải", detail = "Chọn độ phân giải kết xuất phù hợp với màn hình. Cấu hình màn hình cần được xác nhận trong 15 giây.";
        Color ink = new Color(.91f, .90f, .87f);
        Color secondary = new Color(.66f, .68f, .65f);
        Rect modal = new Rect(620, 385, 680, 300);

        void Awake() { settings = GetComponent<VCLSettings>(); }

        public void Back()
        {
            if (settings.Confirming) { settings.RevertDisplay(); return; }
            if (dialog != 0) { dialog = 0; return; }
            if (settings.Dirty) dialog = 1;
            else settings.Close();
        }

        void Update()
        {
            if (ExternalUIActive || !settings.IsOpen || Keyboard.current == null) return;
            if (Keyboard.current.rKey.wasPressedThisFrame && !settings.Confirming) dialog = 2;
        }

        void Styles()
        {
            if (pixel) return;
            pixel = new Texture2D(1, 1);
            pixel.SetPixel(0, 0, Color.white);
            pixel.Apply();
            var font = Resources.Load<Font>("Fonts/BeVietnamPro-Regular") ?? Resources.Load<Font>("VCLMenuFont");
            if (!font) font = Font.CreateDynamicFontFromOSFont("Segoe UI", 24);
            body = new GUIStyle(GUI.skin.label) { font = font, fontSize = 21, wordWrap = true, alignment = TextAnchor.MiddleLeft, normal = { textColor = ink } };
            title = new GUIStyle(body) { fontSize = 66, fontStyle = FontStyle.Bold };
            heading = new GUIStyle(body) { fontSize = 28, fontStyle = FontStyle.Bold };
            muted = new GUIStyle(body) { fontSize = 17, normal = { textColor = secondary } };
            value = new GUIStyle(body) { fontSize = 19, alignment = TextAnchor.MiddleRight };
            button = new GUIStyle(body) { alignment = TextAnchor.MiddleCenter, fontSize = 20 };
        }

        void Fill(Rect rect, Color color)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, pixel);
            GUI.color = old;
        }

        bool Action(Rect rect, string text, bool primary = false)
        {
            bool hover = rect.Contains(Event.current.mousePosition);
            Fill(rect, primary ? new Color(.84f, .83f, .8f) : new Color(1, 1, 1, hover ? .1f : .025f));
            var old = button.normal.textColor;
            button.normal.textColor = primary ? new Color(.08f, .1f, .1f) : ink;
            bool clicked = GUI.Button(rect, text, button);
            button.normal.textColor = old;
            return clicked;
        }

        void OnGUI()
        {
            if (ExternalUIActive || !settings.IsOpen) return;
            Styles();
            GUI.depth = -10;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Screen.width / 1920f, Screen.height / 1080f, 1));
            if (settings.Backdrop) GUI.DrawTexture(new Rect(0, 0, 1920, 1080), settings.Backdrop, ScaleMode.ScaleAndCrop);
            Fill(new Rect(0, 0, 1920, 1080), new Color(.025f, .035f, .04f, .87f));
            GUI.Label(new Rect(106, 55, 500, 40), "VÙNG CÁCH LY", heading);
            GUI.Label(new Rect(1580, 65, 270, 32), "CẦN THƠ  /  2030", muted);
            GUI.Label(new Rect(100, 126, 400, 94), "CÀI ĐẶT", title);
            GUI.Label(new Rect(400, 168, 550, 35), "HIÊN NAM  /  CĂN 0603", muted);
            bool enabled = GUI.enabled;
            GUI.enabled = dialog == 0 && !settings.Confirming;
            for (int i = 0; i < categories.Length; i++)
            {
                var rect = new Rect(106, 286 + i * 70, 300, 64);
                if (category == i)
                {
                    Fill(rect, new Color(1, 1, 1, .075f));
                    Fill(new Rect(rect.x, rect.y, 2, 64), new Color(.77f, .71f, .59f));
                }
                if (GUI.Button(new Rect(126, rect.y, 280, 64), categories[i], heading))
                { category = i; scroll = Vector2.zero; selected = 43; }
            }
            GUI.Label(new Rect(470, 274, 780, 44), categories[category], heading);
            float contentHeight = new[] { 720, 1590, 460, 520, 520 }[category];
            scroll = GUI.BeginScrollView(new Rect(470, 335, 840, 600), scroll, new Rect(0, 0, 815, contentHeight));
            rowY = 0;
            DrawRows();
            GUI.EndScrollView();
            if (settings.Backdrop) GUI.DrawTexture(new Rect(1370, 286, 444, 230), settings.Backdrop, ScaleMode.ScaleAndCrop);
            GUI.Label(new Rect(1370, 551, 440, 34), "CHI TIẾT", muted);
            GUI.Label(new Rect(1370, 594, 440, 92), detailTitle, heading);
            GUI.Label(new Rect(1370, 694, 440, 200), detail, body);
            Fill(new Rect(106, 974, 1708, 1), new Color(1, 1, 1, .17f));
            if (Action(new Rect(106, 995, 180, 48), "ESC  Quay lại")) Back();
            if (Action(new Rect(308, 995, 180, 48), "R  Mặc định")) dialog = 2;
            GUI.Label(new Rect(670, 1000, 650, 38), settings.Dirty ? "Có thay đổi chưa lưu" : settings.Status, muted);
            if (Action(new Rect(1410, 995, 190, 48), "Hủy thay đổi")) settings.Cancel();
            if (Action(new Rect(1625, 995, 190, 48), "Áp dụng", true)) settings.Apply();
            GUI.enabled = enabled;
            if (settings.Confirming || dialog != 0) DrawDialog();
            GUI.matrix = Matrix4x4.identity;
            GUI.depth = 0;
        }

        void Section(string text)
        {
            GUI.Label(new Rect(0, rowY, 790, 39), text.ToUpperInvariant(), muted);
            rowY += 43;
        }

        Rect Row(string label, string description)
        {
            var rect = new Rect(0, rowY, 800, 54);
            int index = Mathf.RoundToInt(rowY);
            if (rect.Contains(Event.current.mousePosition) && Event.current.type == EventType.MouseDown)
            { selected = index; detailTitle = label; detail = description; }
            if (selected == index) Fill(rect, new Color(1, 1, 1, .065f));
            GUI.Label(new Rect(16, rowY + 2, 480, 50), label, body);
            Fill(new Rect(0, rowY + 53, 800, 1), new Color(1, 1, 1, .07f));
            rowY += 54;
            return new Rect(520, rect.y + 8, 260, 38);
        }

        bool Toggle(string label, bool current, string description)
        {
            var rect = Row(label, description);
            if (GUI.Button(rect, current ? "Bật   ▪" : "Tắt   ·", value)) return !current;
            return current;
        }

        float Slider(string label, float current, float min, float max, string format, string description)
        {
            var rect = Row(label, description);
            float next = GUI.HorizontalSlider(new Rect(rect.x, rect.y + 14, 170, 20), current, min, max);
            GUI.Label(new Rect(rect.x + 178, rect.y, 82, 38), next.ToString(format), value);
            return next;
        }

        int Choice(string label, int current, string[] options, string description)
        {
            var rect = Row(label, description);
            if (GUI.Button(rect, options[Mathf.Clamp(current, 0, options.Length - 1)] + "   ›", value)) return (current + 1) % options.Length;
            return current;
        }

        void DrawRows()
        {
            var d = settings.Draft;
            if (category == 0)
            {
                Section("Camera");
                d.fov = Slider("Góc nhìn thứ nhất (FOV)", d.fov, 60, 120, "F0", "Độ rộng góc nhìn khi chơi góc thứ nhất.");
                d.distance = Slider("Khoảng cách camera thứ ba", d.distance, 1, 4, "F1", "Khoảng cách tối đa từ camera đến nhân vật, có kiểm tra tường.");
                d.headBob = Toggle("Chuyển động đầu khi di chuyển", d.headBob, "Dao động nhẹ khi đi bộ. Giảm chuyển động sẽ tắt hiệu ứng này.");
                Section("Giao diện");
                d.crosshair = Toggle("Hiển thị tâm ngắm", d.crosshair, "Hiện dấu ngắm ở giữa màn hình.");
                d.hints = Toggle("Gợi ý tương tác", d.hints, "Hiện phím E và tên vật thể trong tầm tương tác.");
                d.tutorial = Toggle("Hướng dẫn điều khiển", d.tutorial, "Hiện các phím điều khiển trong HUD.");
                d.autoHide = Toggle("HUD tự động ẩn", d.autoHide, "Ẩn thông tin nhân vật khi đang khám phá.");
                Section("Di chuyển");
                d.toggleRun = Toggle("Chạy bằng phím bật / tắt", d.toggleRun, "Nhấn Shift để bắt đầu hoặc dừng chạy.");
            }
            else if (category == 1) GraphicsRows(d);
            else if (category == 2)
            {
                Section("Âm lượng 5 kênh");
                d.volume = Slider("Âm lượng tổng (Master)", d.volume, 0, 1, "P0", "Điều chỉnh âm lượng tổng của toàn bộ trò chơi.");
                d.sfxVolume = Slider("Hiệu ứng chiến đấu & bước chân (SFX)", d.sfxVolume, 0, 1, "P0", "Tiếng đánh cận chiến, ném lon bia, mở cửa, bước chân, còi xe.");
                d.musicVolume = Slider("Nhạc căng thẳng & nhịp tim (Music)", d.musicVolume, 0, 1, "P0", "Nhịp tim khi tụi nhiễm bệnh áp sát và tiếng rùng rợn.");
                d.ambienceVolume = Slider("Môi trường mưa & hầm tối (Ambience)", d.ambienceVolume, 0, 1, "P0", "Tiếng mưa đập cửa kính, sấm xa, tiếng nhỏ giọt trong hầm B1.");
                d.voiceVolume = Slider("Thoại & cảnh báo (Voice)", d.voiceVolume, 0, 1, "P0", "Tiếng gõ cửa bà Sáu, tiếng tụi nhiễm bệnh gầm, tín hiệu cảnh báo.");
                Section("Kiểm tra kênh");
                if (GUI.Button(new Rect(16, rowY + 4, 240, 38), "Thử tiếng SFX", button)) VCLAudioManager.Instance?.TestBus(VCLAudioBus.SFX);
                if (GUI.Button(new Rect(272, rowY + 4, 240, 38), "Thử tiếng Ambience", button)) VCLAudioManager.Instance?.TestBus(VCLAudioBus.Ambience);
                rowY += 54;
            }
            else if (category == 3)
            {
                Section("Chuột");
                d.sensitivity = Slider("Độ nhạy chuột", d.sensitivity, .02f, .5f, "F2", "Độ nhạy xoay camera (lưu khi bấm Áp dụng).");
                d.invertX = Toggle("Đảo chiều trục X", d.invertX, "Đảo hướng nhìn ngang.");
                d.invertY = Toggle("Đảo chiều trục Y", d.invertY, "Đảo hướng nhìn dọc.");
                d.smoothMouse = Toggle("Làm mượt chuột", d.smoothMouse, "Làm dịu chuyển động camera bằng nội suy theo thời gian.");
                Section("Bàn phím đầy đủ");
                GUI.Label(new Rect(16, rowY, 790, 170),
                    "WASD  Di chuyển    Shift  Chạy    Ctrl / C  Khom người (Stealth)\n" +
                    "E / Giữ E  Tương tác / Hút xăng / Cứu đồng đội    LMB / F  Đánh cận chiến\n" +
                    "G  Ném lon bia đánh lạc hướng    L / T  Bật/Tắt đèn pin\n" +
                    "H  Hồi máu    U  Uống nước suối    B  Thay pin dự phòng\n" +
                    "Tab  Túi đồ    J  Nhật ký    M  Sơ đồ tầng    Q / MMB  Đánh dấu    V  FPS/TPS    Esc  Tạm dừng", muted);
                rowY += 175;
            }
            else
            {
                Section("Hiển thị & Phụ đề");
                d.crosshairSize = Slider("Kích thước tâm ngắm", d.crosshairSize, .5f, 2, "F1", "Điều chỉnh kích thước tâm ngắm.");
                d.uiScale = Slider("Kích thước HUD", d.uiScale, .8f, 1.3f, "P0", "Điều chỉnh cỡ chữ thông tin và gợi ý trong game.");
                d.subtitleScale = Slider("Cỡ chữ phụ đề", d.subtitleScale, .8f, 1.4f, "P0", "Tăng cỡ chữ phụ đề thoại tiếng Việt.");
                d.showSpeakerTag = Toggle("Hiện tên người nói", d.showSpeakerTag, "Hiển thị tên nhân vật (Thiên, Mỹ, Bà Sáu...) trước câu thoại.");
                Section("Trợ năng & Kinh dị");
                d.horrorIntensity = Slider("Mức độ hiệu ứng kinh dị", d.horrorIntensity, 0, 1, "P0", "Giảm độ rung tối góc, quang sai màu và hiệu ứng áp lực.");
                d.reduceMotion = Toggle("Giảm chuyển động màn hình", d.reduceMotion, "Tắt chuyển động đầu, nhòe chuyển động và quang sai màu.");
            }
        }

        void GraphicsRows(VCLSettingsData d)
        {
            Section("Màn hình");
            var sizes = new List<Vector2Int> { new Vector2Int(Screen.width, Screen.height) };
            foreach (var resolution in Screen.resolutions)
            {
                var size = new Vector2Int(resolution.width, resolution.height);
                if (!sizes.Contains(size)) sizes.Add(size);
            }
            var active = new Vector2Int(d.width, d.height);
            if (!sizes.Contains(active)) sizes.Add(active);
            var names = sizes.ConvertAll(s => s.x + " × " + s.y).ToArray();
            int chosen = Choice("Độ phân giải", sizes.IndexOf(active), names, "Chọn độ phân giải từ màn hình hiện tại. Tự khôi phục sau 15 giây nếu chưa xác nhận.");
            d.width = sizes[chosen].x; d.height = sizes[chosen].y;
            d.windowMode = Choice("Chế độ màn hình", d.windowMode, new[] { "Toàn màn hình", "Không viền", "Cửa sổ" }, "Chọn cách hiển thị cửa sổ trò chơi.");
            int[] caps = { 30, 60, 120, -1 };
            d.fps = caps[Choice("Giới hạn FPS", Array.IndexOf(caps, d.fps), new[] { "30", "60", "120", "Không giới hạn" }, "VSync được ưu tiên khi đang bật. Tắt VSync để dùng giới hạn FPS độc lập.")];
            d.vsync = Toggle("Đồng bộ dọc (VSync)", d.vsync, "Đồng bộ khung hình theo màn hình, hạn chế xé hình.");
            Section("Chất lượng hình ảnh");
            int preset = Choice("Thiết lập đồ họa", d.quality, new[] { "Thấp", "Trung bình", "Cao", "Rất cao" }, "Đặt nhanh tỷ lệ kết xuất, bóng đổ, LOD và tầm hiển thị.");
            if (preset != d.quality)
            {
                d.quality = preset; d.renderScale = new[] { .65f, .85f, 1, 1.15f }[preset];
                d.shadows = Mathf.Min(preset, 2); d.shadowDistance = 20 + preset * 20;
                d.lod = .5f + preset * .5f; d.viewDistance = 90 + preset * 70;
            }
            d.renderScale = Slider("Tỷ lệ kết xuất", d.renderScale, .5f, 1.5f, "P0", "Điều chỉnh độ phân giải kết xuất của URP.");
            d.texture = Choice("Chất lượng bề mặt", d.texture, new[] { "Cao", "Trung bình", "Thấp" }, "Giảm mức mipmap để tiết kiệm bộ nhớ texture.");
            d.shadows = Choice("Bóng đổ", d.shadows, new[] { "Tắt", "Cứng", "Mềm" }, "Điều chỉnh bóng đổ thời gian thực.");
            d.shadowDistance = Slider("Khoảng cách bóng đổ", d.shadowDistance, 0, 100, "F0", "Giới hạn khoảng cách kết xuất bóng, tính theo mét.");
            d.aa = Choice("Khử răng cưa MSAA", d.aa, new[] { "Tắt", "2×", "4×" }, "Làm mịn đường viền vật thể trong URP.");
            d.lod = Slider("Mức chi tiết LOD", d.lod, .5f, 2, "F1", "Điều chỉnh LOD bias cho các vật thể có LODGroup.");
            d.viewDistance = Slider("Khoảng cách hiển thị", d.viewDistance, 60, 500, "F0", "Điều chỉnh mặt phẳng xa của camera.");
            Section("Hiệu ứng hậu kỳ");
            d.bloom = Toggle("Quầng sáng (Bloom)", d.bloom, "Quầng sáng nhẹ quanh nguồn sáng mạnh.");
            d.motionBlur = Toggle("Nhòe chuyển động", d.motionBlur, "Nhòe chuyển động của camera. Tắt khi dùng Giảm chuyển động.");
            d.grain = Toggle("Hạt phim", d.grain, "Lớp hạt mịn trên hình ảnh.");
            d.vignette = Toggle("Tối góc", d.vignette, "Làm tối nhẹ các góc màn hình.");
            d.aberration = Toggle("Quang sai màu", d.aberration, "Tách màu rất nhẹ ở rìa màn hình.");
            d.brightness = Slider("Độ sáng", d.brightness, -1, 1, "F1", "Điều chỉnh phơi sáng hậu kỳ trong khoảng -1 đến +1 EV.");
            Section("Hiệu năng");
            d.showFps = Toggle("Hiển thị FPS", d.showFps, "Hiện tốc độ khung hình trung bình.");
            d.showStats = Toggle("Hiển thị thông số hiệu năng", d.showStats, "Hiện FPS, thời gian khung hình và độ phân giải.");
        }

        void DrawDialog()
        {
            Fill(new Rect(0, 0, 1920, 1080), new Color(0, 0, 0, .7f));
            Fill(modal, new Color(.055f, .07f, .075f));
            string caption = settings.Confirming ? "XÁC NHẬN THAY ĐỔI" : dialog == 1 ? "THAY ĐỔI CHƯA ĐƯỢC LƯU" : "KHÔI PHỤC MẶC ĐỊNH";
            GUI.Label(new Rect(650, 415, 620, 60), caption, heading);
            GUI.Label(new Rect(650, 485, 620, 76), settings.Confirming ? "Giữ thiết lập màn hình này? Tự động khôi phục sau " + Mathf.CeilToInt(settings.ConfirmationSeconds) + " giây." : dialog == 1 ? "Áp dụng các thay đổi hoặc hủy để quay lại menu tạm dừng." : "Đưa các tùy chọn về mặc định? Chọn Áp dụng để lưu.", body);
            if (settings.Confirming)
            {
                if (Action(new Rect(650, 590, 270, 50), "Giữ thay đổi", true)) settings.Commit();
                if (Action(new Rect(945, 590, 270, 50), "Khôi phục")) settings.RevertDisplay();
            }
            else if (dialog == 1)
            {
                if (Action(new Rect(650, 590, 190, 50), "Áp dụng", true)) { settings.Apply(); dialog = 0; }
                if (Action(new Rect(850, 590, 210, 50), "Hủy thay đổi")) { settings.Cancel(); settings.Close(); dialog = 0; }
                if (Action(new Rect(1070, 590, 190, 50), "Quay lại")) dialog = 0;
            }
            else
            {
                if (Action(new Rect(650, 590, 270, 50), "Xác nhận", true)) { settings.RestoreDefaults(); dialog = 0; }
                if (Action(new Rect(945, 590, 270, 50), "Hủy")) dialog = 0;
            }
        }

        void OnDestroy() { if (pixel) Destroy(pixel); }
    }
}
