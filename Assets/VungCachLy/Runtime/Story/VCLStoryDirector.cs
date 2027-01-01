using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using VungCachLy.Audio;
using VungCachLy.Core;

namespace VungCachLy
{
    /// <summary>
    /// Connects pure C# VCLChapterOneStateMachine to Unity scene triggers, atmosphere controller,
    /// Vietnamese subtitle/choice HUD, audio cues, and checkpoints. Automatically hides during --verify-*.
    /// Yields legacy OnGUI cleanly when ExternalUIActive == true (VCLUIManager active).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VCLStoryDirector : MonoBehaviour
    {
        const string CheckpointKey = "VCL.Chapter1.Checkpoint.v1";
        public VCLChapterOneStateMachine Story { get; private set; }
        public bool ExternalUIActive { get; set; }
        public bool PeepholeActive { get; set; }
        public string ActiveObjectiveTitle => "CHƯƠNG 1 · CHUNG CƯ HIÊN NAM";
        public string ActiveObjectiveDetail => Story != null ? Story.CurrentObjective : "";
        public string CurrentSubtitleSpeaker => currentLine != null ? currentLine.Speaker : "";
        public string CurrentSubtitleText => currentLine != null ? currentLine.Text : "";
        public string[] PendingChoices => Story != null && Story.ActiveChoice != null ? Story.ActiveChoice.Options : Array.Empty<string>();
        public string PendingChoiceTitle => Story != null && Story.ActiveChoice != null ? Story.ActiveChoice.Title : "";
        public IReadOnlyList<string> JournalNotes => Story != null ? (IReadOnlyList<string>)Story.JournalNotes : Array.Empty<string>();

        VCLDialogueLine currentLine;
        float lineTimer;
        bool showObjective = true;
        bool verificationMode;
        bool blackoutApplied;
        bool fridgeLooted;
        Font vnFont;
        GUIStyle subStyle, titleStyle, boxStyle;
        VCLAtmosphereController cachedAtmo;
        VCLChapter1VerticalSlice cachedSlice;
        VCLPostFXDirector cachedPostFx;
        float nextCacheRefresh;

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            verificationMode = args.Any(a => a.StartsWith("--verify-"));
            Story = new VCLChapterOneStateMachine();
        }

        void Start()
        {
            var session = VCLSession.Instance;
            if (session) session.InteractionChanged += OnInteraction;
            vnFont = Resources.Load<Font>("Fonts/BeVietnamPro-Regular") ?? Resources.Load<Font>("VCLMenuFont");
            cachedAtmo = FindAnyObjectByType<VCLAtmosphereController>();
            cachedSlice = FindAnyObjectByType<VCLChapter1VerticalSlice>();
            cachedPostFx = FindAnyObjectByType<VCLPostFXDirector>();
        }

        void OnDestroy()
        {
            var session = VCLSession.Instance;
            if (session) session.InteractionChanged -= OnInteraction;
        }

        void OnInteraction(int playerId, string targetId, bool state)
        {
            bool wasCheckedFridge = Story.CheckedFridge;
            Story.RecordInteraction(targetId);

            if (VCLSession.Instance && VCLSession.Instance.Players.TryGetValue(playerId, out var p))
            {
                if (targetId == "Knife" && state)
                {
                    p.Inventory.SwapPrimaryWeapon(VCLWeaponId.DaoBep);
                    VCLAudioManager.Instance?.Play(VCLAudioCatalog.Pickup, p.transform.position);
                    VCLSession.Instance.ShowMessage("Đã trang bị Dao bếp (ồn 4 m · LMB/F: đánh · G: ném lon bia)");
                }
                else if (targetId == "CastIronPan" && state)
                {
                    p.Inventory.SwapPrimaryWeapon(VCLWeaponId.ChaoGang);
                    VCLAudioManager.Instance?.Play(VCLAudioCatalog.Pickup, p.transform.position);
                    VCLSession.Instance.ShowMessage("Đã trang bị Chảo gang (choáng mạnh · ồn 9 m)");
                }
                else if (targetId == "Fridge" && state && !fridgeLooted && !wasCheckedFridge)
                {
                    fridgeLooted = true;
                    p.Inventory.AddItem(VCLItemId.LonBia, 2);
                    p.Inventory.TryAddLoadoutConsumable(VCLItemId.NuocUong);
                    VCLAudioManager.Instance?.Play(VCLAudioCatalog.Pickup, p.transform.position);
                }
            }

            if (Story.RequiresBlackout && !blackoutApplied)
            {
                TriggerBlackoutCut();
            }
        }

        public void TriggerBlackoutCut()
        {
            blackoutApplied = true;
            if (cachedAtmo == null) cachedAtmo = FindAnyObjectByType<VCLAtmosphereController>();
            if (cachedAtmo != null)
            {
                cachedAtmo.ApplyMood(true);
                cachedAtmo.TriggerBreakerSpark();
            }
            VCLAudioManager.Instance?.Play(VCLAudioCatalog.BreakerPop);
            VCLAudioManager.Instance?.Play(VCLAudioCatalog.BaSauKnock);
        }

        public void NotifyZombieDefeated(string tag)
        {
            if (cachedSlice == null) cachedSlice = FindAnyObjectByType<VCLChapter1VerticalSlice>();
            cachedSlice?.RecordZombieDefeatedExternal();
            if (!string.IsNullOrEmpty(tag)) Story.RecordZombieDefeated(tag);
        }

        public bool SelectChoice(int optionIndex)
        {
            var session = VCLSession.Instance;
            if (Story == null || Story.ActiveChoice == null || !Story.ChooseOption(optionIndex)) return false;
            PeepholeActive = false;
            if (cachedPostFx != null) cachedPostFx.SetPeepholeMode(false);
            VCLAudioManager.Instance?.Play(VCLAudioCatalog.UiConfirm);
            if (session != null) ApplyBaSauRewards(session, optionIndex == 0);
            return true;
        }

        public void SaveCheckpoint()
        {
            PlayerPrefs.SetString(CheckpointKey, JsonUtility.ToJson(Story.SaveCheckpoint()));
            PlayerPrefs.Save();
        }

        public void LoadCheckpoint()
        {
            if (!PlayerPrefs.HasKey(CheckpointKey)) return;
            var data = JsonUtility.FromJson<VCLCheckpointData>(PlayerPrefs.GetString(CheckpointKey));
            Story.LoadCheckpoint(data);
            fridgeLooted = Story.CheckedFridge;
            if (Story.RequiresBlackout && !blackoutApplied) TriggerBlackoutCut();
        }

        void Update()
        {
            if (verificationMode) return;
            var session = VCLSession.Instance;
            if (!session || !session.Playing) return;

            if (cachedAtmo == null) cachedAtmo = VCLAtmosphereController.Instance;

            if (cachedPostFx != null) cachedPostFx.SetPeepholeMode(PeepholeActive);

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.jKey.wasPressedThisFrame && !ExternalUIActive) showObjective = !showObjective;
                if (Story.ActiveChoice != null)
                {
                    if (kb.digit1Key.wasPressedThisFrame) SelectChoice(0);
                    else if (kb.digit2Key.wasPressedThisFrame) SelectChoice(1);
                }
            }

            // Battery drain when flashlight is on in blackout
            if (!session.Paused && session.Players.TryGetValue(session.localId, out var p) && p)
            {
                if (cachedAtmo != null && cachedAtmo.blackout && cachedAtmo.flashlightOn)
                {
                    p.flashlightBattery = Mathf.Max(0f, p.flashlightBattery - Time.deltaTime * 0.72f);
                    if (p.flashlightBattery <= 0.1f) cachedAtmo.SetFlashlight(false);
                }
                var pos = p.transform.position;
                if (pos.y > 15.0f && pos.x < -6.7f && pos.z > 0f && pos.z < 23f) Story.EnterZone("hallway_floor6");
                if (pos.y > 15.0f && pos.z < -2.2f && pos.x < -4.2f) Story.EnterZone("stair_a");
            }

            if (currentLine != null)
            {
                lineTimer -= Time.unscaledDeltaTime;
                if (lineTimer <= 0f) currentLine = null;
            }
            if (currentLine == null && Story.PendingLines.Count > 0)
            {
                currentLine = Story.PendingLines.Dequeue();
                lineTimer = currentLine.DurationSeconds;
            }
        }

        void ApplyBaSauRewards(VCLSession session, bool gaveFlashlight)
        {
            if (!session.Players.TryGetValue(session.localId, out var p) || !p) return;
            p.flashlightBattery = Story.StartingBatteryPercent;
            if (gaveFlashlight)
            {
                p.Inventory.AddItem(VCLItemId.ChiaKhoaKhoB1, 1);
                p.Inventory.TryAddLoadoutConsumable(VCLItemId.HopSoCuu);
                session.ShowMessage("Pin còn 55% · Nhận Chìa kho B1 + Hộp sơ cứu!");
            }
            else
            {
                session.ShowMessage("Giữ đèn pin (100%) — phòng máy phát B1 sẽ phải cạy ồn!");
            }
            SaveCheckpoint();
        }

        void OnGUI()
        {
            if (verificationMode || ExternalUIActive) return;
            var session = VCLSession.Instance;
            if (!session || !session.Playing || session.Paused) return;
            if (subStyle == null)
            {
                subStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true, alignment = TextAnchor.MiddleCenter, font = vnFont };
                titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, wordWrap = true, font = vnFont };
                boxStyle = new GUIStyle(GUI.skin.box);
            }
            GUI.matrix = Matrix4x4.Scale(new Vector3(Screen.width / 1080f, Screen.height / 720f, 1));

            if (showObjective)
            {
                GUI.Box(new Rect(22, 108, 410, 62), "", boxStyle);
                GUI.Label(new Rect(32, 114, 390, 20), "CHƯƠNG 1 · MỤC TIÊU [J]", titleStyle);
                GUI.Label(new Rect(32, 134, 390, 32), Story.CurrentObjective, titleStyle);
            }

            // Bottom-left stats card [22..377] x [626..702] — non-overlapping with subtitle [390..1058] x [626..702] and Session toast [280..800] x [520..592]
            if (session.Players.TryGetValue(session.localId, out var p))
            {
                var w = VCLWeaponCatalog.GetWeapon(p.Inventory.EquippedWeapon);
                GUI.Box(new Rect(22, 626, 355, 76), "", boxStyle);
                GUI.Label(new Rect(32, 632, 335, 20),
                    $"{p.CharacterSpec.DisplayName} · HP {Mathf.RoundToInt(p.hp)} · Thể lực {Mathf.RoundToInt(p.stamina)} · Pin {Mathf.RoundToInt(p.flashlightBattery)}%", titleStyle);
                GUI.Label(new Rect(32, 653, 335, 20),
                    $"Vũ khí: {w.DisplayName} · Lon bia: {p.Inventory.GetItemCount(VCLItemId.LonBia)} · Chìa B1: {(Story.HasB1Key ? "Có" : "Không")}", titleStyle);
                GUI.Label(new Rect(32, 674, 335, 20),
                    $"Tư thế: {(p.crouching ? "Đang khom (Stealth)" : "Đứng")} · Ồn: {p.currentNoiseRadius:0.0} m · [Ctrl/C] Khom [H] Hồi máu", titleStyle);

                if (p.holdProgress > 0.01f)
                {
                    GUI.Box(new Rect(420, 412, 240, 28), "", boxStyle);
                    GUI.Label(new Rect(428, 416, 224, 20), $"Đang thao tác... {Mathf.RoundToInt(p.holdProgress * 100f)}%", titleStyle);
                }
            }

            if (Story.ActiveChoice != null)
            {
                GUI.Box(new Rect(270, 404, 540, 108), "", boxStyle);
                GUI.Label(new Rect(286, 412, 508, 26), Story.ActiveChoice.Title, titleStyle);
                for (int i = 0; i < Story.ActiveChoice.Options.Length; i++)
                    GUI.Label(new Rect(286, 442 + i * 28, 508, 26), $"[{i + 1}] {Story.ActiveChoice.Options[i]}", titleStyle);
            }

            if (currentLine != null)
            {
                GUI.Box(new Rect(390, 626, 668, 76), "", boxStyle);
                GUI.Label(new Rect(404, 632, 640, 64), $"{currentLine.Speaker}: \"{currentLine.Text}\"", subStyle);
            }
        }
    }
}
