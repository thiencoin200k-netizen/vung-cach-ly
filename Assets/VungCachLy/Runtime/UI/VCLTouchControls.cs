using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VungCachLy.Core;

namespace VungCachLy.UI
{
    /// <summary>
    /// Full uGUI safe-area mobile touch controls for Android test builds (Landscape).
    /// Auto-disabled during --verify-* CLI runs; active on mobile or when touchControlsMode == 1.
    /// Zero FindAnyObjectByType inside Update().
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VCLTouchControls : MonoBehaviour
    {
        sealed class TouchJoystickZone : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
        {
            public RectTransform trackRect;
            public RectTransform knobRect;
            public float maxRadius = 86f;
            public Vector2 Value { get; private set; }
            public bool IsPressed { get; private set; }

            public void OnPointerDown(PointerEventData eventData)
            {
                IsPressed = true;
                UpdateFromEvent(eventData);
            }

            public void OnDrag(PointerEventData eventData)
            {
                UpdateFromEvent(eventData);
            }

            public void OnPointerUp(PointerEventData eventData)
            {
                ResetStick();
            }

            public void ResetStick()
            {
                IsPressed = false;
                Value = Vector2.zero;
                if (knobRect != null) knobRect.anchoredPosition = Vector2.zero;
            }

            void UpdateFromEvent(PointerEventData eventData)
            {
                if (trackRect == null) return;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(trackRect, eventData.position, eventData.pressEventCamera, out var local))
                {
                    Vector2 clamped = Vector2.ClampMagnitude(local, maxRadius);
                    if (knobRect != null) knobRect.anchoredPosition = clamped;
                    Value = clamped / Mathf.Max(1f, maxRadius);
                }
            }
        }

        sealed class TouchLookZone : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
        {
            public Action<Vector2> OnLookDelta;
            bool dragging;
            Vector2 lastPos;

            public void OnPointerDown(PointerEventData eventData)
            {
                dragging = true;
                lastPos = eventData.position;
            }

            public void OnDrag(PointerEventData eventData)
            {
                if (!dragging) return;
                Vector2 delta = eventData.position - lastPos;
                lastPos = eventData.position;
                OnLookDelta?.Invoke(delta);
            }

            public void OnPointerUp(PointerEventData eventData)
            {
                dragging = false;
            }
        }

        sealed class TouchHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
        {
            public Action OnDown;
            public Action OnUp;
            public Action<float> OnReleaseWithDuration;
            public bool IsHeld { get; private set; }
            float downAt;

            public void OnPointerDown(PointerEventData eventData)
            {
                IsHeld = true;
                downAt = Time.unscaledTime;
                OnDown?.Invoke();
            }

            public void OnPointerUp(PointerEventData eventData)
            {
                if (!IsHeld) return;
                IsHeld = false;
                float dur = Mathf.Max(0f, Time.unscaledTime - downAt);
                OnUp?.Invoke();
                OnReleaseWithDuration?.Invoke(dur);
            }

            public void ForceRelease()
            {
                if (!IsHeld) return;
                IsHeld = false;
                OnUp?.Invoke();
            }
        }

        static readonly Color ColTouchBg = new Color(0.055f, 0.095f, 0.086f, 0.56f);
        static readonly Color ColTouchAccent = new Color(0.792f, 0.667f, 0.439f, 0.72f);
        static readonly Color ColTouchDanger = new Color(0.765f, 0.353f, 0.278f, 0.72f);
        static readonly Color ColTouchInk = new Color(0.945f, 0.902f, 0.816f, 0.95f);

        bool verificationMode;
        bool wasActive;
        Rect lastSafeArea;
        Font uiFont;
        GameObject touchRoot;
        RectTransform safeAreaRect;
        TouchJoystickZone joystick;
        TouchHoldButton interactBtn;
        TouchHoldButton attackBtn;

        VCLSession session;
        VCLUIManager ui;
        VCLSettings settings;
        VCLChapter1VerticalSlice slice;
        VCLPlayer cachedLocal;

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            verificationMode = args.Any(a => a.StartsWith("--verify-"));
        }

        void Start()
        {
            if (verificationMode) return;
            session = VCLSession.Instance ?? FindAnyObjectByType<VCLSession>();
            ui = VCLUIManager.Instance ?? FindAnyObjectByType<VCLUIManager>();
            settings = VCLSettings.Instance ?? FindAnyObjectByType<VCLSettings>();
            slice = FindAnyObjectByType<VCLChapter1VerticalSlice>();
            uiFont = Resources.Load<Font>("Fonts/BeVietnamPro-Regular")
                ?? Resources.Load<Font>("VCLMenuFont")
                ?? Font.CreateDynamicFontFromOSFont("Segoe UI", 22);

            BuildTouchCanvas();
            ApplySafeArea();
            if (touchRoot) touchRoot.SetActive(false);
        }

        void BuildTouchCanvas()
        {
            var canvasGo = new GameObject("VCL_TouchCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 25;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            touchRoot = new GameObject("SafeAreaRoot");
            touchRoot.transform.SetParent(canvasGo.transform, false);
            safeAreaRect = touchRoot.AddComponent<RectTransform>();
            safeAreaRect.anchorMin = Vector2.zero;
            safeAreaRect.anchorMax = Vector2.one;
            safeAreaRect.offsetMin = Vector2.zero;
            safeAreaRect.offsetMax = Vector2.zero;

            // Right-side transparent drag-to-look pad (behind action buttons)
            var lookGo = CreateTouchBox(touchRoot.transform, "LookZone", new Vector2(0.42f, 0.0f), new Vector2(1.0f, 0.86f), new Color(0f, 0f, 0f, 0.001f));
            var look = lookGo.AddComponent<TouchLookZone>();
            look.OnLookDelta = delta =>
            {
                var lp = LocalPlayer();
                if (lp == null) return;
                float sens = settings != null && settings.Current != null ? settings.Current.touchSensitivity : 0.28f;
                lp.AddTouchLook(delta * sens);
            };

            // Bottom-Left virtual thumbstick (above bottom-left vitals card edge or clear left lane)
            var stickBase = CreateTouchBox(touchRoot.transform, "MoveStickBase", new Vector2(0.03f, 0.22f), new Vector2(0.18f, 0.49f), ColTouchBg);
            var trackRt = stickBase.GetComponent<RectTransform>();
            var knob = CreateTouchBox(stickBase.transform, "Knob", new Vector2(0.32f, 0.32f), new Vector2(0.68f, 0.68f), ColTouchAccent);
            var knobImg = knob.GetComponent<Image>();
            if (knobImg) knobImg.raycastTarget = false;
            CreateLabel(stickBase.transform, "Hint", "DI CHUYỂN\n(Kéo xa = Chạy)", 14, ColTouchInk, new Vector2(0f, -0.18f), new Vector2(1f, 0.0f));
            joystick = stickBase.AddComponent<TouchJoystickZone>();
            joystick.trackRect = trackRt;
            joystick.knobRect = knob.GetComponent<RectTransform>();

            // Bottom-Right primary combat/interact action cluster
            var atkGo = CreateTouchBox(touchRoot.transform, "BtnAttack", new Vector2(0.84f, 0.16f), new Vector2(0.97f, 0.35f), ColTouchDanger);
            CreateLabel(atkGo.transform, "Lbl", "ĐÁNH\n(Giữ = Mạnh)", 19, ColTouchInk, Vector2.zero, Vector2.one);
            attackBtn = atkGo.AddComponent<TouchHoldButton>();
            attackBtn.OnReleaseWithDuration = dur =>
            {
                var lp = LocalPlayer();
                if (lp == null) return;
                lp.TryMeleeAttack(dur >= 0.45f ? VCLMeleeStrikeType.Heavy : VCLMeleeStrikeType.Light);
            };

            var intGo = CreateTouchBox(touchRoot.transform, "BtnInteract", new Vector2(0.71f, 0.24f), new Vector2(0.825f, 0.39f), ColTouchAccent);
            CreateLabel(intGo.transform, "Lbl", "TƯƠNG\nTÁC (Giữ)", 18, Color.black, Vector2.zero, Vector2.one);
            interactBtn = intGo.AddComponent<TouchHoldButton>();
            interactBtn.OnDown = () =>
            {
                session?.SetTouchInteract(true, true);
                slice?.SetTouchInteractHeld(true);
            };
            interactBtn.OnUp = () =>
            {
                session?.SetTouchInteract(false, false);
                slice?.SetTouchInteractHeld(false);
            };

            AddTapButton("BtnShove", "ĐẨY", new Vector2(0.72f, 0.06f), new Vector2(0.82f, 0.21f), ColTouchBg, () => LocalPlayer()?.TryShove());
            AddTapButton("BtnCrouch", "KHOM", new Vector2(0.84f, 0.03f), new Vector2(0.93f, 0.14f), ColTouchBg, () => LocalPlayer()?.ToggleTouchCrouch());
            AddTapButton("BtnLight", "ĐÈN", new Vector2(0.61f, 0.06f), new Vector2(0.705f, 0.18f), ColTouchBg, () => ui?.ToggleFlashlight());
            AddTapButton("BtnTurn", "180°", new Vector2(0.85f, 0.38f), new Vector2(0.96f, 0.49f), ColTouchBg, () => LocalPlayer()?.TryQuickTurn180());
            AddTapButton("BtnDecoy", "NHỬ", new Vector2(0.61f, 0.22f), new Vector2(0.695f, 0.34f), ColTouchBg, () => LocalPlayer()?.TryThrowDistraction());
            AddTapButton("BtnHeal", "Y TẾ", new Vector2(0.72f, 0.42f), new Vector2(0.82f, 0.52f), new Color(0.16f, 0.46f, 0.32f, 0.78f), () =>
            {
                var lp = LocalPlayer();
                if (lp == null) return;
                if (lp.IsBleeding && lp.TryUseBandage()) return;
                if (!lp.TryUseHealing()) lp.TryUseBandage();
            });

            // Top-Center compact utility pills (clear of Top-Left Objective & Top-Right Partner cards)
            AddTapButton("PillInv", "Túi/Chế", new Vector2(0.38f, 0.91f), new Vector2(0.465f, 0.975f), ColTouchBg, () => ui?.ToggleInventory());
            AddTapButton("PillMap", "Sơ đồ", new Vector2(0.475f, 0.91f), new Vector2(0.55f, 0.975f), ColTouchBg, () => ui?.ToggleJournal());
            AddTapButton("PillOrder", "Lệnh Mỹ", new Vector2(0.56f, 0.91f), new Vector2(0.645f, 0.975f), ColTouchBg, () => ui?.CycleCompanionOrder());
            AddTapButton("PillPause", "Dừng", new Vector2(0.655f, 0.91f), new Vector2(0.72f, 0.975f), ColTouchBg, () => ui?.TogglePause());
        }

        void AddTapButton(string name, string label, Vector2 min, Vector2 max, Color bg, Action onClick)
        {
            var go = CreateTouchBox(touchRoot.transform, name, min, max, bg);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            CreateLabel(go.transform, "Lbl", label, 17, ColTouchInk, Vector2.zero, Vector2.one);
        }

        GameObject CreateTouchBox(Transform parent, string name, Vector2 min, Vector2 max, Color bg)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = bg;
            img.raycastTarget = true;
            return go;
        }

        void CreateLabel(Transform parent, string name, string text, int size, Color color, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var t = go.AddComponent<Text>();
            t.text = text;
            t.font = uiFont;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
        }

        void ApplySafeArea()
        {
            if (safeAreaRect == null) return;
            Rect sa = Screen.safeArea;
            if (sa == lastSafeArea || Screen.width <= 0 || Screen.height <= 0) return;
            lastSafeArea = sa;
            safeAreaRect.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            safeAreaRect.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            safeAreaRect.offsetMin = Vector2.zero;
            safeAreaRect.offsetMax = Vector2.zero;
        }

        VCLPlayer LocalPlayer()
        {
            if (session == null) return null;
            if (cachedLocal == null || !cachedLocal.local)
                session.Players.TryGetValue(session.localId, out cachedLocal);
            return cachedLocal;
        }

        void Update()
        {
            if (verificationMode || session == null || touchRoot == null) return;
            int mode = settings != null && settings.Current != null ? settings.Current.touchControlsMode : 0;
            bool modeAllows = mode == 1 || (mode == 0 && Application.isMobilePlatform);
            bool uiPlaying = ui == null || ui.CurrentScreen == VCLScreenState.Playing;
            bool settingsClosed = settings == null || !settings.IsOpen;
            bool active = session.Playing && !session.Paused && uiPlaying && settingsClosed && modeAllows;

            if (active != wasActive)
            {
                wasActive = active;
                touchRoot.SetActive(active);
                var lp = LocalPlayer();
                if (lp != null)
                {
                    lp.SetTouchControlsEnabled(active);
                    if (!active) lp.SetTouchMove(Vector2.zero, false);
                }
                if (!active)
                {
                    joystick?.ResetStick();
                    interactBtn?.ForceRelease();
                    attackBtn?.ForceRelease();
                    session.SetTouchInteract(false, false);
                    slice?.SetTouchInteractHeld(false);
                }
            }

            if (!active) return;
            ApplySafeArea();

            var local = LocalPlayer();
            if (local != null && joystick != null)
            {
                Vector2 mv = joystick.Value;
                bool sprinting = mv.magnitude > 0.85f;
                local.SetTouchMove(mv, sprinting);
            }
        }
    }
}
