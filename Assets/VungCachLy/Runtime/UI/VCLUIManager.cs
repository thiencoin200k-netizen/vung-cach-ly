using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using VungCachLy.Audio;
using VungCachLy.Core;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace VungCachLy.UI
{
    /// <summary>
    /// Complete dark-horror Vietnamese survival UI/UX/GUI controller on uGUI Canvas (1920x1080 scale):
    /// Main Menu (animated rainy 0603 camera), Co-op 2-Player Lobby, 5-Tab Settings handoff,
    /// Minimalist Diegetic HUD (zero overlap), Inventory (Tab), Journal/Floor Maps (J/M),
    /// Peephole Fisheye + Bà Sáu [1]/[2] Choice, Pause, Game Over, and Ending Stats.
    /// Automatically disables itself during --verify-* runs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VCLUIManager : MonoBehaviour
    {
        public static VCLUIManager Instance { get; private set; }
        public VCLScreenState CurrentScreen { get; private set; } = VCLScreenState.MainMenu;

        // Vietnamese survival horror palette (#142420 / #F1E6D0 / #CAAA70 / #C35A47 / #46B87A)
        static readonly Color ColBgDeep = new Color(0.043f, 0.071f, 0.067f, 0.92f);
        static readonly Color ColPanel = new Color(0.078f, 0.141f, 0.125f, 0.90f);
        static readonly Color ColPanelSoft = new Color(0.055f, 0.095f, 0.086f, 0.78f);
        static readonly Color ColInk = new Color(0.945f, 0.902f, 0.816f, 1f);
        static readonly Color ColMuted = new Color(0.68f, 0.70f, 0.65f, 1f);
        static readonly Color ColBrass = new Color(0.792f, 0.667f, 0.439f, 1f);
        static readonly Color ColCrimson = new Color(0.765f, 0.353f, 0.278f, 1f);
        static readonly Color ColExitGreen = new Color(0.275f, 0.722f, 0.478f, 1f);

        bool verificationMode;
        Font bodyFont;
        Font displayFont;
        Canvas rootCanvas;

        // Root screen containers
        GameObject mainMenuPanel;
        GameObject lobbyPanel;
        GameObject hudPanel;
        GameObject pausePanel;
        GameObject inventoryPanel;
        GameObject journalPanel;
        GameObject peepholePanel;
        GameObject gameOverPanel;
        GameObject endingPanel;
        GameObject controlsModal;

        // Dynamic HUD widgets
        Text objTitleText, objDetailText;
        Text partnerNameText, partnerStateText;
        Image partnerHpFill;
        Text stealthText, noiseText;
        Text promptKeyText, promptVerbText, promptBlockedText;
        Image promptHoldFill;
        GameObject promptBox;
        Image hpFill, staminaFill, batteryFill;
        Text hpText, staminaText, batteryText;
        Text weaponNameText, weaponDurText;
        Image weaponDurFill;
        Text[] quickSlotTexts = new Text[4];
        Text subtitleSpeakerText, subtitleBodyText;
        GameObject subtitleBox;
        Text toastText;
        GameObject toastBox;
        RawImage bloodVignetteImg;
        GameObject reviveBox;
        Text reviveText;
        Image reviveFill;

        // Interactive screen elements
        Button continueBtn;
        InputField ipInputField;
        Text lobbyStatusText;
        Text inventoryListText;
        Text journalNotesText;
        RawImage mapPreviewImg;
        Text mapCaptionText;
        Text peepholeChoiceTitle;
        Text peepholeOpt0Text, peepholeOpt1Text;
        Text endingSummaryText;
        Texture2D texFloor6Map, texBasementMap, texPeepholeMask, texBloodVignette;
        bool showingBasementMap;

        VCLSession session;
        VCLStoryDirector director;
        VCLChapter1VerticalSlice slice;
        VCLSettings settings;
        VCLSettingsMenu settingsMenu;
        VCLAtmosphereController atmo;
        VCLSaveManager saveMgr;

        Vector3 menuCamBasePos;
        Quaternion menuCamBaseRot;
        bool menuCamCaptured;
        bool endingShown;

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            verificationMode = args.Any(a => a.StartsWith("--verify-"));
            if (verificationMode) return;
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        void Start()
        {
            if (verificationMode) return;
            session = VCLSession.Instance ?? FindAnyObjectByType<VCLSession>();
            director = FindAnyObjectByType<VCLStoryDirector>();
            slice = FindAnyObjectByType<VCLChapter1VerticalSlice>();
            settings = VCLSettings.Instance ?? FindAnyObjectByType<VCLSettings>();
            settingsMenu = FindAnyObjectByType<VCLSettingsMenu>();
            atmo = FindAnyObjectByType<VCLAtmosphereController>();
            saveMgr = VCLSaveManager.Instance ?? FindAnyObjectByType<VCLSaveManager>();

            if (session != null)
            {
                session.ExternalUIActive = true;
                if (session.overview != null)
                {
                    menuCamBasePos = session.overview.transform.position;
                    menuCamBaseRot = session.overview.transform.rotation;
                    menuCamCaptured = true;
                }
            }
            if (director != null) director.ExternalUIActive = true;
            if (slice != null) slice.OnVerticalSliceCompleted += HandleSliceCompleted;

            LoadFontsAndTextures();
            EnsureEventSystem();
            BuildCanvasHierarchy();
            SwitchScreen(VCLScreenState.MainMenu);
            VCLAudioManager.Instance?.SetAmbienceZone("main_menu", false, 0f);
        }

        void OnDestroy()
        {
            if (slice != null) slice.OnVerticalSliceCompleted -= HandleSliceCompleted;
            if (Instance == this) Instance = null;
        }

        void LoadFontsAndTextures()
        {
            bodyFont = Resources.Load<Font>("Fonts/BeVietnamPro-Regular")
                ?? Resources.Load<Font>("VCLMenuFont")
                ?? Font.CreateDynamicFontFromOSFont("Segoe UI", 22);
            displayFont = Resources.Load<Font>("Fonts/BarlowCondensed-Bold")
                ?? Resources.Load<Font>("Fonts/BeVietnamPro-Bold")
                ?? bodyFont;
#if UNITY_EDITOR
            texFloor6Map = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/VungCachLy/Textures/UI/map_floor6.png");
            texBasementMap = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/VungCachLy/Textures/UI/map_basement_b1.png");
            texPeepholeMask = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/VungCachLy/Textures/UI/mask_peephole_fisheye.png");
            texBloodVignette = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/VungCachLy/Textures/UI/vignette_blood.png");
#endif
        }

        void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("VCL_EventSystem");
            es.AddComponent<EventSystem>();
        }

        void BuildCanvasHierarchy()
        {
            var canvasObj = new GameObject("VCL_UICanvas");
            canvasObj.transform.SetParent(transform, false);
            rootCanvas = canvasObj.AddComponent<Canvas>();
            rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            rootCanvas.sortingOrder = 20;

            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<GraphicRaycaster>();

            BuildMainMenu(canvasObj.transform);
            BuildLobby(canvasObj.transform);
            BuildHud(canvasObj.transform);
            BuildPeepholeOverlay(canvasObj.transform);
            BuildInventoryOverlay(canvasObj.transform);
            BuildJournalAndMapOverlay(canvasObj.transform);
            BuildPauseOverlay(canvasObj.transform);
            BuildGameOverOverlay(canvasObj.transform);
            BuildEndingOverlay(canvasObj.transform);
            BuildControlsModal(canvasObj.transform);
        }

        void BuildMainMenu(Transform parent)
        {
            mainMenuPanel = CreatePanel(parent, "MainMenuPanel", Vector2.zero, Vector2.one, new Color(0.02f, 0.04f, 0.04f, 0.58f));
            var leftCard = CreatePanel(mainMenuPanel.transform, "LeftRail", new Vector2(0.04f, 0.08f), new Vector2(0.36f, 0.92f), ColBgDeep);

            CreateText(leftCard.transform, "Kicker", "CẦN THƠ · NĂM 2030 · CHƯƠNG 1", displayFont, 22, ColBrass, TextAnchor.MiddleLeft,
                new Vector2(0.08f, 0.87f), new Vector2(0.92f, 0.93f));
            CreateText(leftCard.transform, "Title", "VÙNG CÁCH LY", displayFont, 76, ColInk, TextAnchor.MiddleLeft,
                new Vector2(0.08f, 0.72f), new Vector2(0.94f, 0.86f));
            CreateText(leftCard.transform, "Subtitle", "CHUNG CƯ HIÊN NAM · CĂN 0603 → HẦM ĐỖ XE B1\nSinh tồn kinh dị Co-op 2 người · Thiên & Mỹ", bodyFont, 20, ColMuted, TextAnchor.UpperLeft,
                new Vector2(0.08f, 0.60f), new Vector2(0.92f, 0.72f));

            continueBtn = CreateButton(leftCard.transform, "BtnContinue", "TIẾP TỤC CHECKPOINT", ColBrass, new Color(0.06f, 0.09f, 0.08f, 1f),
                new Vector2(0.08f, 0.49f), new Vector2(0.92f, 0.56f), () =>
                {
                    VCLAudioManager.Instance?.Play(VCLAudioCatalog.UiConfirm);
                    session?.ContinueFromSave();
                    SwitchScreen(VCLScreenState.Playing);
                });

            CreateButton(leftCard.transform, "BtnSolo", "CHƠI MỚI (SOLO + AI MỸ)", ColPanel, ColInk,
                new Vector2(0.08f, 0.40f), new Vector2(0.92f, 0.47f), () =>
                {
                    VCLAudioManager.Instance?.Play(VCLAudioCatalog.UiConfirm);
                    session?.StartSolo();
                    SwitchScreen(VCLScreenState.Playing);
                });

            CreateButton(leftCard.transform, "BtnCoop", "PHÒNG CO-OP 2 NGƯỜI (THIÊN & MỸ)", ColPanel, ColInk,
                new Vector2(0.08f, 0.31f), new Vector2(0.92f, 0.38f), () =>
                {
                    VCLAudioManager.Instance?.Play(VCLAudioCatalog.UiClick);
                    SwitchScreen(VCLScreenState.Lobby);
                });

            CreateButton(leftCard.transform, "BtnSettings", "CÀI ĐẶT (5 MỤC · ĐỒ HỌA & 5 KÊNH ÂM THANH)", ColPanelSoft, ColInk,
                new Vector2(0.08f, 0.22f), new Vector2(0.92f, 0.29f), () =>
                {
                    VCLAudioManager.Instance?.Play(VCLAudioCatalog.UiClick);
                    settings?.Open();
                });

            CreateButton(leftCard.transform, "BtnControls", "HƯỚNG DẪN ĐIỀU KHIỂN", ColPanelSoft, ColInk,
                new Vector2(0.08f, 0.13f), new Vector2(0.92f, 0.20f), () =>
                {
                    VCLAudioManager.Instance?.Play(VCLAudioCatalog.UiClick);
                    if (controlsModal) controlsModal.SetActive(!controlsModal.activeSelf);
                });

            CreateButton(leftCard.transform, "BtnQuit", "THOÁT TRÒ CHƠI", new Color(0.28f, 0.10f, 0.09f, 0.9f), ColInk,
                new Vector2(0.08f, 0.04f), new Vector2(0.92f, 0.11f), () => session?.QuitGame());
        }

        void BuildLobby(Transform parent)
        {
            lobbyPanel = CreatePanel(parent, "LobbyPanel", Vector2.zero, Vector2.one, new Color(0.02f, 0.04f, 0.04f, 0.78f));
            var card = CreatePanel(lobbyPanel.transform, "LobbyCard", new Vector2(0.26f, 0.18f), new Vector2(0.74f, 0.82f), ColBgDeep);

            CreateText(card.transform, "LobbyTitle", "PHÒNG CO-OP 2 NGƯỜI · TCP 28760", displayFont, 44, ColBrass, TextAnchor.MiddleLeft,
                new Vector2(0.06f, 0.84f), new Vector2(0.94f, 0.94f));
            CreateText(card.transform, "RoleInfo",
                "• Chủ phòng (Thiên · anh · 1m77): Sức bền cao, mở đường cận chiến che chở cho Mỹ.\n• Khách vào phòng (Mỹ · em · 1m53): Nhanh nhẹn, thính giác +45% nghe tiếng tụi nhiễm bệnh từ xa.\n• Nếu khách thoát giữa chừng, AI Mỹ tự động tiếp quản không gián đoạn.",
                bodyFont, 20, ColInk, TextAnchor.UpperLeft, new Vector2(0.06f, 0.62f), new Vector2(0.94f, 0.82f));

            CreateButton(card.transform, "BtnHost", "TẠO PHÒNG · ĐÓNG VAI THIÊN (HOST)", ColExitGreen, new Color(0.04f, 0.08f, 0.06f, 1f),
                new Vector2(0.06f, 0.48f), new Vector2(0.94f, 0.58f), () =>
                {
                    VCLAudioManager.Instance?.Play(VCLAudioCatalog.UiConfirm);
                    session?.StartHost(VCLNetwork.Port);
                    SwitchScreen(VCLScreenState.Playing);
                });

            CreateText(card.transform, "IpLabel", "Địa chỉ IP máy chủ (LAN / Radmin / ZeroTier):", bodyFont, 19, ColMuted, TextAnchor.MiddleLeft,
                new Vector2(0.06f, 0.39f), new Vector2(0.55f, 0.45f));

            var ipBg = CreatePanel(card.transform, "IpInputBg", new Vector2(0.06f, 0.30f), new Vector2(0.56f, 0.38f), ColPanel);
            var ipTxt = CreateText(ipBg.transform, "IpText", "127.0.0.1", bodyFont, 22, ColInk, TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.95f));
            ipInputField = ipBg.AddComponent<InputField>();
            ipInputField.textComponent = ipTxt;
            ipInputField.text = "127.0.0.1";

            CreateButton(card.transform, "BtnJoin", "VÀO PHÒNG · ĐÓNG VAI MỸ", ColBrass, new Color(0.06f, 0.08f, 0.07f, 1f),
                new Vector2(0.59f, 0.30f), new Vector2(0.94f, 0.38f), () =>
                {
                    VCLAudioManager.Instance?.Play(VCLAudioCatalog.UiConfirm);
                    string hostIp = ipInputField != null ? ipInputField.text : "127.0.0.1";
                    session?.StartJoin(hostIp, VCLNetwork.Port);
                });

            lobbyStatusText = CreateText(card.transform, "LobbyStatus", "Sẵn sàng tạo hoặc tham gia phòng.", bodyFont, 20, ColMuted, TextAnchor.MiddleLeft,
                new Vector2(0.06f, 0.17f), new Vector2(0.94f, 0.26f));

            CreateButton(card.transform, "BtnLobbyBack", "QUAY LẠI MENU CHÍNH", ColPanelSoft, ColInk,
                new Vector2(0.06f, 0.05f), new Vector2(0.42f, 0.14f), () =>
                {
                    VCLAudioManager.Instance?.Play(VCLAudioCatalog.UiCancel);
                    SwitchScreen(VCLScreenState.MainMenu);
                });
        }

        void BuildHud(Transform parent)
        {
            hudPanel = CreatePanel(parent, "HudPanel", Vector2.zero, Vector2.one, new Color(0f, 0f, 0f, 0f));

            // Full-screen low-HP blood vignette (raycastTarget = false)
            var vigObj = new GameObject("BloodVignette");
            vigObj.transform.SetParent(hudPanel.transform, false);
            var vigRt = vigObj.AddComponent<RectTransform>();
            vigRt.anchorMin = Vector2.zero; vigRt.anchorMax = Vector2.one;
            vigRt.offsetMin = Vector2.zero; vigRt.offsetMax = Vector2.zero;
            bloodVignetteImg = vigObj.AddComponent<RawImage>();
            bloodVignetteImg.texture = texBloodVignette;
            bloodVignetteImg.color = new Color(0.75f, 0.12f, 0.10f, 0f);
            bloodVignetteImg.raycastTarget = false;

            // 1. Top-Left Objective Pill (zero overlap)
            var objBox = CreatePanel(hudPanel.transform, "ObjectiveCard", new Vector2(0.018f, 0.86f), new Vector2(0.36f, 0.97f), ColPanelSoft);
            CreatePanel(objBox.transform, "Accent", new Vector2(0f, 0f), new Vector2(0.012f, 1f), ColExitGreen);
            objTitleText = CreateText(objBox.transform, "ObjTitle", "CHƯƠNG 1 · CHUNG CƯ HIÊN NAM", displayFont, 21, ColBrass, TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0.62f), new Vector2(0.96f, 0.94f));
            objDetailText = CreateText(objBox.transform, "ObjDetail", "", bodyFont, 18, ColInk, TextAnchor.UpperLeft,
                new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.62f));

            // 2. Top-Right Partner + Stealth Pill
            var rightBox = CreatePanel(hudPanel.transform, "PartnerCard", new Vector2(0.74f, 0.85f), new Vector2(0.982f, 0.97f), ColPanelSoft);
            partnerNameText = CreateText(rightBox.transform, "PartnerName", "Mỹ (AI đồng hành)", displayFont, 21, ColInk, TextAnchor.MiddleLeft,
                new Vector2(0.05f, 0.66f), new Vector2(0.65f, 0.94f));
            partnerStateText = CreateText(rightBox.transform, "PartnerState", "Ổn định", bodyFont, 16, ColExitGreen, TextAnchor.MiddleRight,
                new Vector2(0.65f, 0.66f), new Vector2(0.95f, 0.94f));
            partnerHpFill = CreateBar(rightBox.transform, "PartnerHp", new Vector2(0.05f, 0.50f), new Vector2(0.95f, 0.62f), ColExitGreen);
            stealthText = CreateText(rightBox.transform, "Stealth", "ẨN MÌNH", displayFont, 19, ColBrass, TextAnchor.MiddleLeft,
                new Vector2(0.05f, 0.12f), new Vector2(0.50f, 0.44f));
            noiseText = CreateText(rightBox.transform, "Noise", "Ồn: 0.0 m", bodyFont, 17, ColMuted, TextAnchor.MiddleRight,
                new Vector2(0.50f, 0.12f), new Vector2(0.95f, 0.44f));

            // 3. Center Reticle + Unified Interaction Prompt
            CreateText(hudPanel.transform, "Reticle", "·", displayFont, 34, new Color(1f, 0.96f, 0.88f, 0.85f), TextAnchor.MiddleCenter,
                new Vector2(0.49f, 0.485f), new Vector2(0.51f, 0.515f));

            promptBox = CreatePanel(hudPanel.transform, "PromptBox", new Vector2(0.35f, 0.36f), new Vector2(0.65f, 0.455f), ColBgDeep);
            promptKeyText = CreateText(promptBox.transform, "PromptKey", "[E]", displayFont, 24, ColBrass, TextAnchor.MiddleCenter,
                new Vector2(0.02f, 0.32f), new Vector2(0.20f, 0.90f));
            promptVerbText = CreateText(promptBox.transform, "PromptVerb", "", bodyFont, 20, ColInk, TextAnchor.MiddleLeft,
                new Vector2(0.22f, 0.34f), new Vector2(0.97f, 0.92f));
            promptBlockedText = CreateText(promptBox.transform, "PromptBlocked", "", bodyFont, 15, ColCrimson, TextAnchor.MiddleLeft,
                new Vector2(0.22f, 0.08f), new Vector2(0.97f, 0.34f));
            promptHoldFill = CreateBar(promptBox.transform, "PromptHold", new Vector2(0.02f, 0.02f), new Vector2(0.98f, 0.10f), ColBrass);
            promptBox.SetActive(false);

            // Revive progress banner
            reviveBox = CreatePanel(hudPanel.transform, "ReviveBox", new Vector2(0.36f, 0.54f), new Vector2(0.64f, 0.62f), ColBgDeep);
            reviveText = CreateText(reviveBox.transform, "ReviveText", "Đang cứu đồng đội...", displayFont, 22, ColCrimson, TextAnchor.MiddleCenter,
                new Vector2(0.04f, 0.35f), new Vector2(0.96f, 0.90f));
            reviveFill = CreateBar(reviveBox.transform, "ReviveFill", new Vector2(0.05f, 0.12f), new Vector2(0.95f, 0.30f), ColExitGreen);
            reviveBox.SetActive(false);

            // Upper-center Toast Banner (above subtitles, zero overlap)
            toastBox = CreatePanel(hudPanel.transform, "ToastBox", new Vector2(0.26f, 0.175f), new Vector2(0.74f, 0.235f), ColPanel);
            toastText = CreateText(toastBox.transform, "ToastText", "", bodyFont, 19, ColBrass, TextAnchor.MiddleCenter,
                new Vector2(0.03f, 0.08f), new Vector2(0.97f, 0.92f));
            toastBox.SetActive(false);

            // 4. Bottom-Left Vitals & Weapon & Quick-Slots
            var vitalsBox = CreatePanel(hudPanel.transform, "VitalsCard", new Vector2(0.018f, 0.025f), new Vector2(0.30f, 0.21f), ColBgDeep);
            hpText = CreateText(vitalsBox.transform, "HpTxt", "HP 100", bodyFont, 16, ColInk, TextAnchor.MiddleLeft, new Vector2(0.04f, 0.78f), new Vector2(0.34f, 0.94f));
            hpFill = CreateBar(vitalsBox.transform, "HpBar", new Vector2(0.34f, 0.81f), new Vector2(0.96f, 0.91f), ColCrimson);
            staminaText = CreateText(vitalsBox.transform, "StamTxt", "Thể lực 100", bodyFont, 16, ColInk, TextAnchor.MiddleLeft, new Vector2(0.04f, 0.60f), new Vector2(0.34f, 0.76f));
            staminaFill = CreateBar(vitalsBox.transform, "StamBar", new Vector2(0.34f, 0.63f), new Vector2(0.96f, 0.73f), ColBrass);
            batteryText = CreateText(vitalsBox.transform, "BatTxt", "Pin 100%", bodyFont, 16, ColInk, TextAnchor.MiddleLeft, new Vector2(0.04f, 0.42f), new Vector2(0.34f, 0.58f));
            batteryFill = CreateBar(vitalsBox.transform, "BatBar", new Vector2(0.34f, 0.45f), new Vector2(0.96f, 0.55f), new Color(0.56f, 0.82f, 0.94f, 1f));

            weaponNameText = CreateText(vitalsBox.transform, "WpnName", "Tay không", displayFont, 21, ColInk, TextAnchor.MiddleLeft, new Vector2(0.04f, 0.21f), new Vector2(0.62f, 0.39f));
            weaponDurText = CreateText(vitalsBox.transform, "WpnDur", "100%", bodyFont, 15, ColMuted, TextAnchor.MiddleRight, new Vector2(0.64f, 0.21f), new Vector2(0.96f, 0.39f));
            weaponDurFill = CreateBar(vitalsBox.transform, "WpnBar", new Vector2(0.04f, 0.14f), new Vector2(0.96f, 0.20f), ColInk);

            for (int i = 0; i < 4; i++)
            {
                float x0 = 0.04f + i * 0.232f;
                quickSlotTexts[i] = CreateText(vitalsBox.transform, "Slot" + (i + 1), "[" + (i + 1) + "]", bodyFont, 14, ColMuted, TextAnchor.MiddleCenter,
                    new Vector2(x0, 0.01f), new Vector2(x0 + 0.22f, 0.13f));
            }

            // 5. Bottom-Center Subtitles (placed right of vitals [0.32..0.88] x [0.025..0.155], zero overlap!)
            subtitleBox = CreatePanel(hudPanel.transform, "SubtitleBox", new Vector2(0.32f, 0.025f), new Vector2(0.90f, 0.155f), ColBgDeep);
            subtitleSpeakerText = CreateText(subtitleBox.transform, "SubSpeaker", "", displayFont, 21, ColBrass, TextAnchor.MiddleLeft,
                new Vector2(0.03f, 0.64f), new Vector2(0.97f, 0.94f));
            subtitleBodyText = CreateText(subtitleBox.transform, "SubBody", "", bodyFont, 20, ColInk, TextAnchor.UpperLeft,
                new Vector2(0.03f, 0.08f), new Vector2(0.97f, 0.64f));
            subtitleBox.SetActive(false);

            // Keybind shortcut hint footer bottom-right
            CreateText(hudPanel.transform, "ShortcutHint", "[Tab] Túi đồ  [J] Nhật ký  [M] Bản đồ  [Q] Đánh dấu  [Esc] Tạm dừng", bodyFont, 15, ColMuted, TextAnchor.MiddleRight,
                new Vector2(0.55f, 0.002f), new Vector2(0.985f, 0.026f));
        }

        void BuildPeepholeOverlay(Transform parent)
        {
            peepholePanel = CreatePanel(parent, "PeepholePanel", Vector2.zero, Vector2.one, new Color(0f, 0f, 0f, 0.35f));
            var maskObj = new GameObject("FisheyeMask");
            maskObj.transform.SetParent(peepholePanel.transform, false);
            var rt = maskObj.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var raw = maskObj.AddComponent<RawImage>();
            raw.texture = texPeepholeMask;
            raw.color = Color.white;
            raw.raycastTarget = false;

            var choiceCard = CreatePanel(peepholePanel.transform, "BaSauChoiceCard", new Vector2(0.24f, 0.06f), new Vector2(0.76f, 0.32f), ColBgDeep);
            peepholeChoiceTitle = CreateText(choiceCard.transform, "ChoiceTitle", "Bà Sáu (căn 0604) gõ cửa xin đèn pin", displayFont, 26, ColBrass, TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0.72f), new Vector2(0.96f, 0.94f));

            var b0 = CreateButton(choiceCard.transform, "Opt0", "[1] Đưa đèn pin dự phòng", ColPanel, ColInk,
                new Vector2(0.04f, 0.38f), new Vector2(0.96f, 0.66f), () => { director?.SelectChoice(0); SwitchScreen(VCLScreenState.Playing); });
            peepholeOpt0Text = b0.GetComponentInChildren<Text>();

            var b1 = CreateButton(choiceCard.transform, "Opt1", "[2] Giữ lại đèn pin", ColPanelSoft, ColInk,
                new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.34f), () => { director?.SelectChoice(1); SwitchScreen(VCLScreenState.Playing); });
            peepholeOpt1Text = b1.GetComponentInChildren<Text>();
        }

        void BuildInventoryOverlay(Transform parent)
        {
            inventoryPanel = CreatePanel(parent, "InventoryPanel", Vector2.zero, Vector2.one, new Color(0.01f, 0.02f, 0.02f, 0.80f));
            var card = CreatePanel(inventoryPanel.transform, "InvCard", new Vector2(0.20f, 0.14f), new Vector2(0.80f, 0.86f), ColBgDeep);
            CreateText(card.transform, "InvTitle", "TÚI ĐỒ SINH TỒN · [TAB] ĐÓNG", displayFont, 40, ColBrass, TextAnchor.MiddleLeft,
                new Vector2(0.05f, 0.86f), new Vector2(0.95f, 0.95f));
            inventoryListText = CreateText(card.transform, "InvBody", "", bodyFont, 21, ColInk, TextAnchor.UpperLeft,
                new Vector2(0.05f, 0.24f), new Vector2(0.95f, 0.84f));

            CreateButton(card.transform, "BtnUseHeal", "Dùng Hộp sơ cứu [H]", ColExitGreen, Color.black,
                new Vector2(0.05f, 0.12f), new Vector2(0.33f, 0.20f), () => LocalPlayer()?.TryUseHealing());
            CreateButton(card.transform, "BtnUseWater", "Uống Nước suối [U]", ColBrass, Color.black,
                new Vector2(0.36f, 0.12f), new Vector2(0.64f, 0.20f), () => LocalPlayer()?.TryDrinkWater());
            CreateButton(card.transform, "BtnUseBat", "Thay Pin dự phòng [B]", ColPanel, ColInk,
                new Vector2(0.67f, 0.12f), new Vector2(0.95f, 0.20f), () => LocalPlayer()?.TryUseBattery());

            CreateButton(card.transform, "BtnGiveHeal", "Đưa Sơ cứu cho đồng đội", ColPanelSoft, ColInk,
                new Vector2(0.05f, 0.03f), new Vector2(0.42f, 0.10f), () => LocalPlayer()?.TryGiveItemToPartner("HopSoCuu"));
            CreateButton(card.transform, "BtnInvClose", "QUAY LẠI TRÒ CHƠI", ColPanel, ColInk,
                new Vector2(0.62f, 0.03f), new Vector2(0.95f, 0.10f), () => SwitchScreen(VCLScreenState.Playing));
        }

        void BuildJournalAndMapOverlay(Transform parent)
        {
            journalPanel = CreatePanel(parent, "JournalPanel", Vector2.zero, Vector2.one, new Color(0.01f, 0.02f, 0.02f, 0.84f));
            var card = CreatePanel(journalPanel.transform, "JournalCard", new Vector2(0.10f, 0.10f), new Vector2(0.90f, 0.90f), ColBgDeep);

            CreateText(card.transform, "JTitle", "NHẬT KÝ & SƠ ĐỒ CHUNG CƯ HIÊN NAM", displayFont, 38, ColBrass, TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0.88f), new Vector2(0.68f, 0.96f));
            CreateButton(card.transform, "BtnMapF6", "Sơ đồ Tầng 6", ColPanel, ColInk,
                new Vector2(0.56f, 0.89f), new Vector2(0.70f, 0.95f), () => { showingBasementMap = false; RefreshJournalAndMap(); });
            CreateButton(card.transform, "BtnMapB1", "Sơ đồ Hầm B1", ColPanel, ColInk,
                new Vector2(0.72f, 0.89f), new Vector2(0.86f, 0.95f), () => { showingBasementMap = true; RefreshJournalAndMap(); });
            CreateButton(card.transform, "BtnJClose", "Đóng", ColCrimson, ColInk,
                new Vector2(0.88f, 0.89f), new Vector2(0.96f, 0.95f), () => SwitchScreen(VCLScreenState.Playing));

            journalNotesText = CreateText(card.transform, "Notes", "", bodyFont, 19, ColInk, TextAnchor.UpperLeft,
                new Vector2(0.04f, 0.06f), new Vector2(0.47f, 0.84f));

            var mapFrame = CreatePanel(card.transform, "MapFrame", new Vector2(0.50f, 0.12f), new Vector2(0.96f, 0.84f), ColPanel);
            var imgObj = new GameObject("MapRaw");
            imgObj.transform.SetParent(mapFrame.transform, false);
            var rt = imgObj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.03f, 0.03f); rt.anchorMax = new Vector2(0.97f, 0.97f);
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            mapPreviewImg = imgObj.AddComponent<RawImage>();
            mapCaptionText = CreateText(card.transform, "MapCap", "Sơ đồ Tầng 6 · Căn 0603 → Thang bộ A", bodyFont, 18, ColMuted, TextAnchor.MiddleCenter,
                new Vector2(0.50f, 0.04f), new Vector2(0.96f, 0.11f));
        }

        void BuildPauseOverlay(Transform parent)
        {
            pausePanel = CreatePanel(parent, "PausePanel", Vector2.zero, Vector2.one, new Color(0.01f, 0.02f, 0.02f, 0.72f));
            var card = CreatePanel(pausePanel.transform, "PauseCard", new Vector2(0.34f, 0.22f), new Vector2(0.66f, 0.78f), ColBgDeep);

            CreateText(card.transform, "PauseTitle", "TẠM DỪNG", displayFont, 52, ColInk, TextAnchor.MiddleCenter,
                new Vector2(0.08f, 0.80f), new Vector2(0.92f, 0.94f));
            CreateButton(card.transform, "BtnResume", "TIẾP TỤC", ColBrass, Color.black,
                new Vector2(0.10f, 0.64f), new Vector2(0.90f, 0.75f), () => { session?.SetPause(false); SwitchScreen(VCLScreenState.Playing); });
            CreateButton(card.transform, "BtnReload", "TẢI CHECKPOINT GẦN NHẤT", ColPanel, ColInk,
                new Vector2(0.10f, 0.50f), new Vector2(0.90f, 0.61f), () => { session?.RestartCheckpoint(); SwitchScreen(VCLScreenState.Playing); });
            CreateButton(card.transform, "BtnPauseSettings", "CÀI ĐẶT", ColPanel, ColInk,
                new Vector2(0.10f, 0.36f), new Vector2(0.90f, 0.47f), () => settings?.Open());
            CreateButton(card.transform, "BtnMainMenu", "VỀ MENU CHÍNH", ColPanelSoft, ColInk,
                new Vector2(0.10f, 0.22f), new Vector2(0.90f, 0.33f), () => { session?.ReturnToMainMenu(); SwitchScreen(VCLScreenState.MainMenu); });
            CreateButton(card.transform, "BtnPauseQuit", "THOÁT GAME", new Color(0.30f, 0.10f, 0.09f, 0.92f), ColInk,
                new Vector2(0.10f, 0.08f), new Vector2(0.90f, 0.19f), () => session?.QuitGame());
        }

        void BuildGameOverOverlay(Transform parent)
        {
            gameOverPanel = CreatePanel(parent, "GameOverPanel", Vector2.zero, Vector2.one, new Color(0.12f, 0.02f, 0.02f, 0.86f));
            var card = CreatePanel(gameOverPanel.transform, "GOCard", new Vector2(0.30f, 0.30f), new Vector2(0.70f, 0.70f), ColBgDeep);
            CreateText(card.transform, "GOTitle", "ĐÃ NGÃ GỤC", displayFont, 64, ColCrimson, TextAnchor.MiddleCenter,
                new Vector2(0.06f, 0.66f), new Vector2(0.94f, 0.90f));
            CreateText(card.transform, "GODesc", "Cần Thơ chìm trong màn mưa mất điện. Thử lại từ checkpoint gần nhất.", bodyFont, 21, ColInk, TextAnchor.MiddleCenter,
                new Vector2(0.08f, 0.44f), new Vector2(0.92f, 0.64f));
            CreateButton(card.transform, "BtnRetry", "TẢI LẠI CHECKPOINT", ColBrass, Color.black,
                new Vector2(0.12f, 0.24f), new Vector2(0.88f, 0.38f), () => { session?.RestartCheckpoint(); SwitchScreen(VCLScreenState.Playing); });
            CreateButton(card.transform, "BtnGOMenu", "VỀ MENU CHÍNH", ColPanelSoft, ColInk,
                new Vector2(0.12f, 0.08f), new Vector2(0.88f, 0.20f), () => { session?.ReturnToMainMenu(); SwitchScreen(VCLScreenState.MainMenu); });
        }

        void BuildEndingOverlay(Transform parent)
        {
            endingPanel = CreatePanel(parent, "EndingPanel", Vector2.zero, Vector2.one, new Color(0.02f, 0.05f, 0.045f, 0.92f));
            var card = CreatePanel(endingPanel.transform, "EndCard", new Vector2(0.22f, 0.14f), new Vector2(0.78f, 0.86f), ColBgDeep);
            CreateText(card.transform, "EndKicker", "HOÀN THÀNH VERTICAL SLICE · CHƯƠNG 1", displayFont, 26, ColExitGreen, TextAnchor.MiddleCenter,
                new Vector2(0.06f, 0.86f), new Vector2(0.94f, 0.94f));
            CreateText(card.transform, "EndTitle", "THOÁT KHỎI CHUNG CƯ HIÊN NAM", displayFont, 54, ColInk, TextAnchor.MiddleCenter,
                new Vector2(0.06f, 0.74f), new Vector2(0.94f, 0.85f));
            endingSummaryText = CreateText(card.transform, "EndStats", "", bodyFont, 22, ColInk, TextAnchor.UpperLeft,
                new Vector2(0.08f, 0.24f), new Vector2(0.92f, 0.72f));
            CreateButton(card.transform, "BtnEndMenu", "VỀ MENU CHÍNH", ColBrass, Color.black,
                new Vector2(0.24f, 0.08f), new Vector2(0.76f, 0.18f), () =>
                {
                    endingShown = false;
                    session?.ReturnToMainMenu();
                    SwitchScreen(VCLScreenState.MainMenu);
                });
        }

        void BuildControlsModal(Transform parent)
        {
            controlsModal = CreatePanel(parent, "ControlsModal", new Vector2(0.39f, 0.14f), new Vector2(0.92f, 0.86f), ColBgDeep);
            CreateText(controlsModal.transform, "CTitle", "HƯỚNG DẪN ĐIỀU KHIỂN", displayFont, 38, ColBrass, TextAnchor.MiddleLeft,
                new Vector2(0.06f, 0.86f), new Vector2(0.94f, 0.95f));
            CreateText(controlsModal.transform, "CBody",
                "• WASD: Di chuyển    |    Shift: Chạy nhanh    |    Ctrl / C: Khom người (Stealth)\n" +
                "• E / Giữ E: Tương tác, soi mắt thần, hút xăng, cạy khóa, cứu đồng đội\n" +
                "• Chuột trái / F: Đánh cận chiến (hoạt động cả góc nhìn FPS & TPS)\n" +
                "• G: Ném lon bia đánh lạc hướng tụi nhiễm bệnh (14 m)\n" +
                "• L / T: Bật / Tắt đèn pin khi mất điện\n" +
                "• H: Dùng Hộp sơ cứu (+45 HP)  |  U: Uống nước (+50 thể lực)  |  B: Thay pin (+55%)\n" +
                "• Phím 1–4: Thanh dùng nhanh  |  Tab: Túi đồ  |  J: Nhật ký  |  M: Sơ đồ tầng\n" +
                "• Q / Chuột giữa: Đánh dấu (Ping) cho đồng đội  |  V: Đổi góc nhìn FPS/TPS\n" +
                "• Esc: Tạm dừng / Quay lại",
                bodyFont, 21, ColInk, TextAnchor.UpperLeft, new Vector2(0.06f, 0.18f), new Vector2(0.94f, 0.84f));
            CreateButton(controlsModal.transform, "BtnCloseControls", "ĐÓNG", ColPanel, ColInk,
                new Vector2(0.34f, 0.05f), new Vector2(0.66f, 0.14f), () => controlsModal.SetActive(false));
            controlsModal.SetActive(false);
        }

        void HandleSliceCompleted(VCLEndingStats stats)
        {
            endingShown = true;
            if (endingSummaryText != null)
            {
                endingSummaryText.text =
                    $"Xếp hạng sinh tồn:  {stats.ComputeRank()}\n" +
                    $"Thời gian hoàn thành:  {stats.FormatElapsedTime()}\n" +
                    $"Tụi nhiễm bệnh đã hạ:  {stats.ZombiesDefeated}   ·   Lách qua:  {stats.ZombiesBypassed}\n" +
                    $"Sát thương hứng chịu:  {Mathf.RoundToInt(stats.DamageTaken)} HP   ·   Số lần gục:  {stats.TimesDowned}\n" +
                    $"Lon bia đã ném:  {stats.BeerCansThrown}   ·   Vật phẩm thu thập:  {stats.ItemsCollected}\n\n" +
                    $"• Đưa đèn pin cho bà Sáu: {(stats.GaveFlashlightToBaSau ? "Có (Nhận chìa kho B1)" : "Không (Giữ 100% pin)")}\n" +
                    $"• Mở phòng máy phát B1: {(stats.OpenedGeneratorSilently ? "Im lặng bằng chìa" : "Cạy khóa ồn 16 m")}\n" +
                    $"• Dùng còi chống trộm H07: {(stats.UsedMotorbikeAlarm ? "Có" : "Không")}\n\n" +
                    "Hành trình tiếp theo: Trạm xăng 30/4–3/2 → Cầu Cái Răng (QL1A).";
            }
            if (session != null && session.Playing) session.SetPause(true);
            SwitchScreen(VCLScreenState.Ending);
        }

        void SwitchScreen(VCLScreenState next)
        {
            CurrentScreen = next;
            bool playing = session != null && session.Playing;
            if (mainMenuPanel) mainMenuPanel.SetActive(next == VCLScreenState.MainMenu);
            if (lobbyPanel) lobbyPanel.SetActive(next == VCLScreenState.Lobby);
            if (hudPanel) hudPanel.SetActive(next == VCLScreenState.Playing);
            if (peepholePanel) peepholePanel.SetActive(next == VCLScreenState.Peephole);
            if (inventoryPanel) inventoryPanel.SetActive(next == VCLScreenState.Inventory);
            if (journalPanel) journalPanel.SetActive(next == VCLScreenState.Journal || next == VCLScreenState.Map);
            if (pausePanel) pausePanel.SetActive(next == VCLScreenState.Paused);
            if (gameOverPanel) gameOverPanel.SetActive(next == VCLScreenState.GameOver);
            if (endingPanel) endingPanel.SetActive(next == VCLScreenState.Ending);
            if (next != VCLScreenState.MainMenu && controlsModal) controlsModal.SetActive(false);

            if (continueBtn != null)
                continueBtn.gameObject.SetActive(saveMgr != null && saveMgr.HasSave());

            if (next == VCLScreenState.Inventory) RefreshInventory();
            if (next == VCLScreenState.Journal || next == VCLScreenState.Map)
            {
                showingBasementMap = next == VCLScreenState.Map && LocalPlayer() != null && LocalPlayer().transform.position.y < 0f;
                RefreshJournalAndMap();
            }

            if (playing && session != null)
            {
                bool shouldLock = VCLHudViewModel.ShouldLockCursor(next) && !(settings != null && settings.IsOpen);
                bool shouldPause = VCLHudViewModel.ShouldPauseSolo(next);
                if (next == VCLScreenState.Playing && session.Paused) session.SetPause(false);
                else if (shouldPause && !session.Paused && next != VCLScreenState.Peephole) session.SetPause(true);
                Cursor.lockState = shouldLock ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !shouldLock;
            }
        }

        void Update()
        {
            if (verificationMode || session == null) return;

            // Keep Main Menu overview camera gently breathing over rainy Apartment 0603
            if (!session.Playing && menuCamCaptured && session.overview != null && session.overview.gameObject.activeInHierarchy)
            {
                float t = Time.unscaledTime;
                session.overview.transform.position = menuCamBasePos + new Vector3(Mathf.Sin(t * 0.22f) * 0.14f, Mathf.Sin(t * 0.35f) * 0.04f, Mathf.Cos(t * 0.18f) * 0.10f);
                session.overview.transform.rotation = menuCamBaseRot * Quaternion.Euler(Mathf.Sin(t * 0.17f) * 0.8f, Mathf.Sin(t * 0.14f) * 1.8f, 0f);
            }

            if (CurrentScreen == VCLScreenState.Lobby && lobbyStatusText != null)
            {
                lobbyStatusText.text = string.IsNullOrEmpty(session.ConnectionNote) ? "Sẵn sàng kết nối qua cổng TCP 28760." : session.ConnectionNote;
                if (session.Playing) SwitchScreen(VCLScreenState.Playing);
            }

            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (settings != null && settings.IsOpen)
                {
                    settingsMenu?.Back();
                }
                else if (CurrentScreen == VCLScreenState.Inventory || CurrentScreen == VCLScreenState.Journal || CurrentScreen == VCLScreenState.Map)
                {
                    SwitchScreen(VCLScreenState.Playing);
                }
                else if (CurrentScreen == VCLScreenState.Peephole)
                {
                    if (director != null) director.PeepholeActive = false;
                    SwitchScreen(VCLScreenState.Playing);
                }
                else if (CurrentScreen == VCLScreenState.Playing)
                {
                    session.SetPause(true);
                    SwitchScreen(VCLScreenState.Paused);
                }
                else if (CurrentScreen == VCLScreenState.Paused)
                {
                    session.SetPause(false);
                    SwitchScreen(VCLScreenState.Playing);
                }
                else if (CurrentScreen == VCLScreenState.Lobby)
                {
                    if (session.IsJoining) session.ResetSession("Đã hủy kết nối.");
                    SwitchScreen(VCLScreenState.MainMenu);
                }
            }

            if (!session.Playing || endingShown) return;

            // Hotkeys for Inventory / Journal / Map
            if (kb != null && !(settings != null && settings.IsOpen) && CurrentScreen != VCLScreenState.Paused && CurrentScreen != VCLScreenState.GameOver)
            {
                if (kb.tabKey.wasPressedThisFrame)
                    SwitchScreen(CurrentScreen == VCLScreenState.Inventory ? VCLScreenState.Playing : VCLScreenState.Inventory);
                else if (kb.jKey.wasPressedThisFrame)
                    SwitchScreen(CurrentScreen == VCLScreenState.Journal ? VCLScreenState.Playing : VCLScreenState.Journal);
                else if (kb.mKey.wasPressedThisFrame)
                    SwitchScreen(CurrentScreen == VCLScreenState.Map ? VCLScreenState.Playing : VCLScreenState.Map);
            }

            // Automatic Peephole overlay handoff when StoryDirector opens Peephole0603
            if (director != null && director.PeepholeActive && CurrentScreen == VCLScreenState.Playing)
            {
                RefreshPeepholeChoices();
                SwitchScreen(VCLScreenState.Peephole);
            }
            else if (director != null && !director.PeepholeActive && CurrentScreen == VCLScreenState.Peephole)
            {
                SwitchScreen(VCLScreenState.Playing);
            }

            // Automatic GameOver when local player bleeds out completely
            var lp = LocalPlayer();
            if (lp != null && lp.IsDowned && lp.BleedoutRemaining <= 0.05f && CurrentScreen != VCLScreenState.GameOver)
            {
                session.SetPause(true);
                SwitchScreen(VCLScreenState.GameOver);
                return;
            }

            if (CurrentScreen == VCLScreenState.Playing) RefreshHud(lp);
            else if (CurrentScreen == VCLScreenState.Peephole) RefreshPeepholeChoices();
        }

        void RefreshHud(VCLPlayer p)
        {
            if (director != null)
            {
                if (objTitleText) objTitleText.text = director.ActiveObjectiveTitle;
                if (objDetailText) objDetailText.text = director.ActiveObjectiveDetail;

                bool hasSub = !string.IsNullOrEmpty(director.CurrentSubtitleText);
                if (subtitleBox) subtitleBox.SetActive(hasSub);
                if (hasSub)
                {
                    bool showTag = settings == null || settings.Current.showSpeakerTag;
                    subtitleSpeakerText.text = showTag ? director.CurrentSubtitleSpeaker : "";
                    subtitleBodyText.text = director.CurrentSubtitleText;
                }
            }

            string toast = session != null ? session.CurrentToast : "";
            if (toastBox) toastBox.SetActive(!string.IsNullOrEmpty(toast));
            if (toastText) toastText.text = toast;

            if (p != null)
            {
                float maxHp = p.CharacterSpec.MaxHp;
                float maxStam = p.CharacterSpec.MaxStamina;
                float hp01 = Mathf.Clamp01(p.hp / Mathf.Max(1f, maxHp));
                float stam01 = Mathf.Clamp01(p.stamina / Mathf.Max(1f, maxStam));
                float bat01 = Mathf.Clamp01(p.flashlightBattery / 100f);

                if (hpFill) hpFill.fillAmount = hp01;
                if (staminaFill) staminaFill.fillAmount = stam01;
                if (batteryFill) batteryFill.fillAmount = bat01;
                if (hpText) hpText.text = "HP " + Mathf.RoundToInt(p.hp);
                if (staminaText) staminaText.text = "Thể lực " + Mathf.RoundToInt(p.stamina);
                bool flashOn = atmo != null && atmo.flashlightOn;
                if (batteryText) batteryText.text = "Pin " + Mathf.RoundToInt(p.flashlightBattery) + "%" + (flashOn ? " · Bật" : "");

                if (bloodVignetteImg != null)
                {
                    float horror = settings != null ? settings.Current.horrorIntensity : 1f;
                    float alpha = hp01 < 0.5f ? Mathf.InverseLerp(0.5f, 0.08f, hp01) * 0.65f * horror : 0f;
                    bloodVignetteImg.color = new Color(0.75f, 0.12f, 0.10f, alpha);
                }

                var wSpec = VCLWeaponCatalog.GetWeapon(p.Inventory.EquippedWeapon);
                if (weaponNameText) weaponNameText.text = wSpec.DisplayName;
                if (weaponDurFill) weaponDurFill.fillAmount = p.ActiveWeaponDurability01;
                if (weaponDurText) weaponDurText.text = p.Inventory.EquippedWeapon == VCLWeaponId.TayKhong ? "Vô hạn" : Mathf.RoundToInt(p.ActiveWeaponDurability01 * 100f) + "%";

                if (quickSlotTexts[0]) quickSlotTexts[0].text = "[1] Vũ khí";
                if (quickSlotTexts[1]) quickSlotTexts[1].text = "[2] Bia ×" + p.Inventory.GetItemCount(VCLItemId.LonBia);
                if (quickSlotTexts[2]) quickSlotTexts[2].text = "[3] Sơ cứu ×" + p.Inventory.GetItemCount(VCLItemId.HopSoCuu);
                if (quickSlotTexts[3]) quickSlotTexts[3].text = "[4] Nước ×" + p.Inventory.GetItemCount(VCLItemId.NuocUong);

                if (stealthText) stealthText.text = p.crouching ? "ĐANG KHOM (STEALTH)" : (p.sprint ? "ĐANG CHẠY" : "ĐANG ĐỨNG");
                if (noiseText) noiseText.text = $"Ồn: {p.currentNoiseRadius:0.0} m";

                // Revive overlay if local or partner is downed
                var partner = session.Players.Values.FirstOrDefault(o => o && o != p);
                if (partner != null)
                {
                    if (partnerNameText) partnerNameText.text = partner.CharacterSpec.DisplayName + (partner.isCompanionAI ? " (AI)" : " (Co-op)");
                    if (partnerHpFill) partnerHpFill.fillAmount = Mathf.Clamp01(partner.hp / Mathf.Max(1f, partner.CharacterSpec.MaxHp));
                    if (partnerStateText)
                    {
                        partnerStateText.text = partner.IsDowned ? "GỤC! CỨU NGAY" : (partner.crouching ? "Đang khom" : "Ổn định");
                        partnerStateText.color = partner.IsDowned ? ColCrimson : ColExitGreen;
                    }
                }

                bool showRevive = p.IsDowned || (partner != null && partner.IsDowned && Vector3.Distance(p.transform.position, partner.transform.position) < 3.2f);
                if (reviveBox) reviveBox.SetActive(showRevive);
                if (showRevive)
                {
                    if (p.IsDowned)
                    {
                        reviveText.text = $"BẠN ĐÃ GỤC · Còn {Mathf.CeilToInt(p.BleedoutRemaining)}s (Đợi Mỹ cứu hoặc bấm [R])";
                        reviveFill.fillAmount = p.ReviveProgress;
                    }
                    else if (partner != null)
                    {
                        reviveText.text = "[Giữ E] Đỡ " + partner.CharacterSpec.DisplayName + " đứng dậy";
                        reviveFill.fillAmount = partner.ReviveProgress;
                    }
                }
            }

            // Unified prompt from either VCLChapter1VerticalSlice.ActivePrompt or VCLSession.AimedInteractable
            VCLPromptState prompt = slice != null ? slice.ActivePrompt : VCLPromptState.Inactive;
            if (!prompt.Active && session.AimedInteractable != null)
            {
                var aimed = session.AimedInteractable;
                string key = aimed.household && aimed.household.holdSeconds > 0f ? "Giữ E" : "E";
                prompt = VCLPromptState.Create(key, aimed.Prompt(), session.AimedHoldProgress, 1.5f);
            }
            if (promptBox) promptBox.SetActive(prompt.Active);
            if (prompt.Active)
            {
                if (promptKeyText) promptKeyText.text = "[" + prompt.KeyLabel + "]";
                if (promptVerbText) promptVerbText.text = prompt.VerbLabel;
                if (promptBlockedText) promptBlockedText.text = prompt.IsBlocked ? prompt.BlockedReason : "";
                if (promptHoldFill) promptHoldFill.fillAmount = prompt.HoldProgress;
            }
        }

        void RefreshPeepholeChoices()
        {
            if (director == null) return;
            if (peepholeChoiceTitle) peepholeChoiceTitle.text = string.IsNullOrEmpty(director.PendingChoiceTitle) ? "Soi mắt thần cửa 0603" : director.PendingChoiceTitle;
            var opts = director.PendingChoices;
            if (opts != null && opts.Length >= 2)
            {
                if (peepholeOpt0Text) peepholeOpt0Text.text = "[1] " + opts[0];
                if (peepholeOpt1Text) peepholeOpt1Text.text = "[2] " + opts[1];
            }
        }

        void RefreshInventory()
        {
            var p = LocalPlayer();
            if (p == null || inventoryListText == null) return;
            var w = VCLWeaponCatalog.GetWeapon(p.Inventory.EquippedWeapon);
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Nhân vật: {p.CharacterSpec.DisplayName}  |  HP: {Mathf.RoundToInt(p.hp)}/{Mathf.RoundToInt(p.CharacterSpec.MaxHp)}  |  Thể lực: {Mathf.RoundToInt(p.stamina)}");
            sb.AppendLine($"Vũ khí chính: {w.DisplayName} (Sát thương {w.Damage:0} · Tầm {w.Range:0.0}m · Ồn {w.NoiseRadius:0}m)");
            sb.AppendLine($"Giới hạn đồ tiêu hao: {p.Inventory.ConsumableCount()}/{VCLInventoryState.MaxLoadoutConsumables}\n");
            sb.AppendLine("VẬT PHẨM ĐANG MANG:");
            bool any = false;
            foreach (var kv in p.Inventory.SnapshotItemCounts())
            {
                if (kv.Value <= 0) continue;
                any = true;
                var spec = VCLWeaponCatalog.GetItem(kv.Key);
                sb.AppendLine($"  • {spec.DisplayName}  ×{kv.Value}   ({spec.Category})");
            }
            if (!any) sb.AppendLine("  (Chưa có vật phẩm nào — kiểm tra tủ lạnh, bàn ăn và các tầng)");
            inventoryListText.text = sb.ToString();
        }

        void RefreshJournalAndMap()
        {
            if (journalNotesText != null && director != null && director.Story != null)
            {
                var st = director.Story;
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("MỤC TIÊU HIỆN TẠI:");
                sb.AppendLine("  " + st.CurrentObjective + "\n");
                sb.AppendLine("TIẾN TRÌNH TÒA NHÀ HIÊN NAM:");
                sb.AppendLine($"  [{(st.CheckedFridge ? "✓" : " ")}] Căn 0603 · Trú ẩn ngày 1 (Tin tức, Nước, Tủ lạnh)");
                sb.AppendLine($"  [{(st.BaSauResolved ? "✓" : " ")}] Đêm 2 · Mất điện & soi mắt thần gặp Bà Sáu");
                sb.AppendLine($"  [{(st.CurrentBeat >= VCLChapter1Beat.C1_B01_Floor6Hallway ? "✓" : " ")}] Rời căn 0603 (đủ Chìa xe + Vũ khí)");
                sb.AppendLine($"  [{(st.MetVictim0405 ? "✓" : " ")}] Tầng 4 · Căn 0405 (Bi kịch vết cắn sâu)");
                sb.AppendLine($"  [{(st.Floor3StairBUnlocked ? "✓" : " ")}] Tầng 3 · Vòng tránh Thang A ngập tụi nhiễm bệnh → Thang B");
                sb.AppendLine($"  [{(st.RefueledHeroBike ? "✓" : " ")}] Hầm B1 · Hút xăng 2 xe máy → Đổ xăng H08\n");
                sb.AppendLine("GHI CHÚ ĐÃ THU THẬP:");
                if (st.JournalNotes.Count == 0) sb.AppendLine("  (Chưa có ghi chú nào)");
                else foreach (var n in st.JournalNotes) sb.AppendLine("  • " + n);
                journalNotesText.text = sb.ToString();
            }
            if (mapPreviewImg != null)
            {
                mapPreviewImg.texture = showingBasementMap ? texBasementMap : texFloor6Map;
                mapPreviewImg.color = mapPreviewImg.texture != null ? Color.white : ColPanelSoft;
            }
            if (mapCaptionText != null)
            {
                mapCaptionText.text = showingBasementMap
                    ? "Sơ đồ Hầm B1 · Ô H08 (xe chính), Phòng máy phát, Xe còi H07, 2 xe rút xăng, Dốc Đông"
                    : "Sơ đồ Tầng 6 · Căn 0603 → Hành lang → Thang bộ A (xuống T5, 0405, rẽ Thang B tại T3)";
            }
        }

        VCLPlayer LocalPlayer()
        {
            if (session == null) return null;
            session.Players.TryGetValue(session.localId, out var p);
            return p;
        }

        static GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = color.a > 0.05f;
            return go;
        }

        static Text CreateText(Transform parent, string name, string content, Font font, int size, Color color, TextAnchor align, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = min; rt.anchorMax = max;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var txt = go.AddComponent<Text>();
            txt.text = content;
            txt.font = font;
            txt.fontSize = size;
            txt.color = color;
            txt.alignment = align;
            txt.raycastTarget = false;
            return txt;
        }

        Button CreateButton(Transform parent, string name, string label, Color bg, Color fg, Vector2 min, Vector2 max, Action onClick)
        {
            var go = CreatePanel(parent, name, min, max, bg);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            CreateText(go.transform, "Label", label, displayFont, 21, fg, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one);
            return btn;
        }

        static Image CreateBar(Transform parent, string name, Vector2 min, Vector2 max, Color fillColor)
        {
            var bg = CreatePanel(parent, name + "_Bg", min, max, new Color(1f, 1f, 1f, 0.12f));
            var fg = new GameObject(name + "_Fill");
            fg.transform.SetParent(bg.transform, false);
            var rt = fg.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var img = fg.AddComponent<Image>();
            img.color = fillColor;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillAmount = 1f;
            img.raycastTarget = false;
            return img;
        }
    }
}
