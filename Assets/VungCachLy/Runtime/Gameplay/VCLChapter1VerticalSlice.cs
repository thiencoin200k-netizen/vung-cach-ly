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
    /// Coordinates the complete Chapter 1 apartment-building vertical slice in Unity:
    /// Apartment 0603 (3 shelter beats) -> Floor 6 Hallway -> Stairwell Blackout (Floor 5 breaker) ->
    /// Room 0405 (Floor 4) -> Floor 3 Zombie-Flooded Stair A Barricade (detour via Floor 3 hallway -> Stair B) ->
    /// Floor 1 Overrun Lobby -> Basement B1 (Y=-3.40: H08, Generator Room, SiphonKit, Siphon 2 bikes, H07 Alarm, Exit Ramp).
    /// Automatically disables itself during --verify-* automated test runs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VCLChapter1VerticalSlice : MonoBehaviour
    {
        [Serializable]
        public struct SliceInteractable
        {
            public string id;
            public string prompt;
            public Vector3 position;
            public float radius;
            public float holdSeconds;
        }

        public Transform basementRoot;
        public GameObject baSauNpc;
        public List<SliceInteractable> interactables = new List<SliceInteractable>();
        public List<VCLZombieController> zombies = new List<VCLZombieController>();

        public VCLPromptState ActivePrompt { get; private set; } = VCLPromptState.Inactive;
        public bool SliceCompleted { get; private set; }
        public float ElapsedSeconds { get; private set; }
        public int ZombiesDefeatedCount { get; private set; }
        public int ItemsCollectedCount { get; private set; }
        public event Action<VCLEndingStats> OnVerticalSliceCompleted;

        bool verificationMode;
        bool touchInteractHeld;
        string activeHoldId = "";
        float holdElapsed;
        Vector3 lastCheckpointPos = new Vector3(-4.95f, 16.5f, 20.52f);
        float alarmCooldown;
        float siphonNoiseCooldown;
        readonly HashSet<string> collectedPickups = new HashSet<string>(StringComparer.Ordinal);
        VCLStoryDirector cachedDirector;
        VCLAtmosphereController cachedAtmo;
        VCLPostFXDirector cachedPostFx;
        VCLSaveManager cachedSave;

        public void SetTouchInteractHeld(bool held) { touchInteractHeld = held; }

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            verificationMode = args.Any(a => a.StartsWith("--verify-"));
            if (interactables.Count == 0) PopulateDefaults();
        }

        void Start()
        {
            cachedDirector = FindAnyObjectByType<VCLStoryDirector>();
            cachedAtmo = FindAnyObjectByType<VCLAtmosphereController>();
            cachedPostFx = FindAnyObjectByType<VCLPostFXDirector>();
            cachedSave = FindAnyObjectByType<VCLSaveManager>();
            if (baSauNpc == null)
            {
                var found = GameObject.Find("BaSau_Silhouette");
                if (found != null) baSauNpc = found;
            }
        }

        void PopulateDefaults()
        {
            interactables = new List<SliceInteractable>
            {
                // Apartment 0603 (Floor 6, Y ≈ 16.43)
                new SliceInteractable { id = "BalconyLook", prompt = "Quan sát đường Nguyễn Việt Hồng", position = new Vector3(0.7f, 17.5f, 20.0f), radius = 1.9f },
                new SliceInteractable { id = "Fridge", prompt = "Kiểm tra tủ lạnh dự trữ", position = new Vector3(-0.75f, 17.4f, 22.85f), radius = 1.7f },
                new SliceInteractable { id = "PhotoFrame", prompt = "Xem khung ảnh kỷ niệm Ninh Kiều", position = new Vector3(-3.8f, 17.5f, 20.6f), radius = 1.5f },
                new SliceInteractable { id = "Peephole0603", prompt = "Soi mắt thần cửa chính", position = new Vector3(-6.45f, 17.95f, 21.25f), radius = 1.6f },
                new SliceInteractable { id = "CastIronPan", prompt = "Lấy Chảo gang (choáng mạnh · ồn 9 m)", position = new Vector3(-2.85f, 17.35f, 23.4f), radius = 1.6f },
                new SliceInteractable { id = "Lore_0603Notice", prompt = "Đọc Thông báo BQL Hiên Nam", position = new Vector3(-5.2f, 17.4f, 22.4f), radius = 1.5f },
                new SliceInteractable { id = "Apt0603Supplies", prompt = "Gom vải sạch, cồn y tế & chai rỗng chế tạo", position = new Vector3(-1.8f, 17.3f, 23.5f), radius = 1.6f },

                // Floor 6 Hallway storytelling props
                new SliceInteractable { id = "Door0601Note", prompt = "Đọc giấy dán cửa căn 0601", position = new Vector3(-7.2f, 17.5f, 12.2f), radius = 1.6f },
                new SliceInteractable { id = "Lore_0601Msg", prompt = "Nhặt giấy nhắn cửa 0601", position = new Vector3(-7.6f, 17.4f, 11.4f), radius = 1.5f },
                new SliceInteractable { id = "Door0602Locked", prompt = "Kiểm tra cửa căn 0602", position = new Vector3(-7.2f, 17.5f, 16.8f), radius = 1.6f },
                new SliceInteractable { id = "HallwaySuitcase", prompt = "Kiểm tra vali bỏ lại sảnh thang máy", position = new Vector3(-6.8f, 17.0f, 7.6f), radius = 1.7f },

                // Floor 5 Stairwell Breaker + Spare Fuse Puzzle + Crowbar & AA Battery
                new SliceInteractable { id = "Floor5SpareFuse", prompt = "Tìm Cầu chì 30A & Sổ trực bảo vệ T5", position = new Vector3(-7.8f, 13.7f, -4.4f), radius = 1.9f },
                new SliceInteractable { id = "Floor5Breaker", prompt = "Kiểm tra tủ điện tầng 5 / Lắp cầu chì 30A", position = new Vector3(-6.2f, 13.8f, -1.8f), radius = 2.0f },

                // Floor 4 Room 0405 (Y ≈ 10.30)
                new SliceInteractable { id = "Mop0405", prompt = "Nhặt Cây lau nhà inox (tầm xa 2.0 m)", position = new Vector3(-0.8f, 11.0f, 1.4f), radius = 1.8f },
                new SliceInteractable { id = "Medkit0405", prompt = "Nhặt Hộp sơ cứu & Nước suối trên bàn 0405", position = new Vector3(0.5f, 11.1f, 2.2f), radius = 1.8f },
                new SliceInteractable { id = "Lore_0405Diary", prompt = "Đọc ghi chú nạn nhân căn 0405", position = new Vector3(-2.1f, 11.0f, 2.6f), radius = 1.7f },

                // Floor 3 Zombie-Flooded Stair A Barricade -> Detour across Floor 3 Hallway -> Stair B (Y ≈ 7.25)
                new SliceInteractable { id = "Floor3Barricade", prompt = "Kiểm tra rào chắn Thang A (ngập tụi nhiễm bệnh bên dưới)", position = new Vector3(-6.2f, 7.9f, -1.6f), radius = 2.4f },
                new SliceInteractable { id = "Lore_F3Order", prompt = "Đọc biên bản chốt chặn Tầng 3", position = new Vector3(-8.2f, 7.8f, 1.8f), radius = 1.8f },
                new SliceInteractable { id = "F3MaintenanceKit", prompt = "Lục thùng đồ bảo trì T3 (băng keo & sắt vụn)", position = new Vector3(-10.8f, 7.7f, 8.2f), radius = 1.9f },
                new SliceInteractable { id = "Floor3FireCabinet", prompt = "Mở tủ PCCC tầng 3 lấy Bình chữa cháy", position = new Vector3(-9.4f, 8.0f, 5.2f), radius = 1.9f, holdSeconds = 0.8f },
                new SliceInteractable { id = "StairBDoor03", prompt = "Mở chốt cửa Thang bộ B (vòng tránh Tầng 3)", position = new Vector3(-12.6f, 7.9f, 12.0f), radius = 2.2f, holdSeconds = 1.6f },

                // Floor 1 Overrun Lobby & Stair-to-Basement steel entry link (Y ≈ 1.0)
                new SliceInteractable { id = "Floor1LobbyOverrun", prompt = "Quan sát đại sảnh tầng 1 qua cửa kính", position = new Vector3(-7.5f, 1.8f, 3.5f), radius = 2.2f },
                new SliceInteractable { id = "B1_StairEntry", prompt = "Mở cửa thép xuống Hầm đỗ xe B1", position = new Vector3(-7.6f, 1.5f, -1.2f), radius = 2.2f, holdSeconds = 0.8f },

                // Basement B1 (Y = -3.40)
                new SliceInteractable { id = "HeroBikeH08", prompt = "Kiểm tra / đổ xăng xe ô H08", position = new Vector3(3.2f, -2.5f, 2.5f), radius = 2.2f, holdSeconds = 1.5f },
                new SliceInteractable { id = "GeneratorDoorB1", prompt = "Mở / cạy cửa phòng máy phát B1", position = new Vector3(-8.8f, -2.3f, 7.3f), radius = 2.0f, holdSeconds = 2.2f },
                new SliceInteractable { id = "SiphonKit", prompt = "Nhặt Ống hút xăng & Can nhựa 5L trên kệ", position = new Vector3(-10.5f, -2.5f, 9.4f), radius = 2.0f },
                new SliceInteractable { id = "Lore_B1Card", prompt = "Nhặt Thẻ bảo trì Hầm B1", position = new Vector3(-9.8f, -2.5f, 8.6f), radius = 1.8f },
                new SliceInteractable { id = "B1ToolBench", prompt = "Nhặt băng keo, sắt vụn & chai rỗng B1", position = new Vector3(-11.2f, -2.5f, 6.4f), radius = 1.9f },
                new SliceInteractable { id = "SiphonBike1", prompt = "Hút xăng xe máy đỏ (3.5s)", position = new Vector3(8.5f, -2.5f, -3.2f), radius = 2.1f, holdSeconds = 3.5f },
                new SliceInteractable { id = "SiphonBike2", prompt = "Hút xăng xe máy trắng (3.5s)", position = new Vector3(-1.2f, -2.5f, 10.0f), radius = 2.1f, holdSeconds = 3.5f },
                new SliceInteractable { id = "MotorbikeAlarm", prompt = "Kích hoạt còi chống trộm H07 (22 m)", position = new Vector3(-4.5f, -2.5f, 6.2f), radius = 2.0f },
                new SliceInteractable { id = "BasementExitRamp", prompt = "Chạy lên dốc thoát Hầm B1", position = new Vector3(15.2f, -2.5f, -5.8f), radius = 2.8f },
            };
        }

        public void RecordZombieDefeatedExternal() { ZombiesDefeatedCount++; }

        public bool IsPickupCollected(string id) => collectedPickups.Contains(id);

        public void RestoreCollectedPickups(Dictionary<string, bool> saved)
        {
            collectedPickups.Clear();
            if (saved == null) return;
            foreach (var kv in saved)
                if (kv.Value) collectedPickups.Add(kv.Key);
        }

        public Dictionary<string, bool> ExportCollectedPickups()
        {
            var map = new Dictionary<string, bool>(StringComparer.Ordinal);
            foreach (var k in collectedPickups) map[k] = true;
            return map;
        }

        public VCLEndingStats GetEndingStats()
        {
            var session = VCLSession.Instance;
            VCLPlayer localPlayer = null;
            if (session != null) session.Players.TryGetValue(session.localId, out localPlayer);
            var story = cachedDirector != null ? cachedDirector.Story : null;
            int aliveZombies = 0;
            var allZ = VCLZombieController.AllActive;
            for (int i = 0; i < allZ.Count; i++)
            {
                if (allZ[i] && allZ[i].Brain != null && allZ[i].Brain.State != VCLZombieState.Downed)
                    aliveZombies++;
            }
            return new VCLEndingStats
            {
                ElapsedSeconds = ElapsedSeconds,
                ZombiesDefeated = ZombiesDefeatedCount,
                ZombiesBypassed = aliveZombies,
                DamageTaken = localPlayer != null ? localPlayer.TotalDamageTaken : 0f,
                TimesDowned = localPlayer != null ? localPlayer.TimesDowned : 0,
                GaveFlashlightToBaSau = story != null && story.GaveFlashlightToBaSau,
                OpenedGeneratorSilently = story != null && story.OpenedGeneratorRoom && story.HasB1Key,
                SkippedRoom0405 = story != null && story.SkippedRoom0405Warning,
                UsedMotorbikeAlarm = story != null && story.HornTriggered,
                ItemsCollected = ItemsCollectedCount,
                BeerCansThrown = localPlayer != null ? localPlayer.BeerCansThrown : 0,
                LoreCollected = story != null ? story.CollectedLore.Count : 0,
                LoreTotal = VCLChapterOneStateMachine.TotalLoreCount,
                Floor5PowerRestored = story != null && story.Floor5PowerRestored
            };
        }

        void Update()
        {
            if (verificationMode) return;
            var session = VCLSession.Instance;
            if (!session || !session.Playing || session.Paused || cachedDirector == null)
            {
                ActivePrompt = VCLPromptState.Inactive;
                return;
            }
            if (!session.Players.TryGetValue(session.localId, out var p) || !p)
            {
                ActivePrompt = VCLPromptState.Inactive;
                return;
            }

            float dt = Time.deltaTime;
            if (!SliceCompleted) ElapsedSeconds += dt;
            if (alarmCooldown > 0f) alarmCooldown -= dt;
            if (siphonNoiseCooldown > 0f) siphonNoiseCooldown -= dt;

            var pos = p.transform.position;
            var story = cachedDirector.Story;

            // Stage Bà Sáu silhouette outside Door 0603 during Beat 2
            if (baSauNpc != null)
            {
                bool showBaSau = story.CurrentBeat == VCLChapter1Beat.C1_A02_BaSauNight2 && !story.BaSauResolved;
                if (baSauNpc.activeSelf != showBaSau) baSauNpc.SetActive(showBaSau);
            }

            // Multi-floor story zone progression & dynamic ambience zone
            string ambienceZone = "home_0603";
            if (pos.y > 15.0f && pos.x < -6.7f && pos.z > 0f && pos.z < 23f)
            {
                story.EnterZone("hallway_floor6");
                lastCheckpointPos = new Vector3(-7.4f, 16.5f, 20.5f);
                ambienceZone = "hallway_floor6";
            }
            if (pos.y > 15.0f && pos.z < -2.2f && pos.x < -4.2f)
            {
                story.EnterZone("stair_a");
                ambienceZone = "stairwell";
            }
            if (pos.y > 9.0f && pos.y < 13.5f && pos.z > -0.5f && pos.x > -3.5f && pos.x < 2.8f)
            {
                story.EnterZone("room_0405");
                lastCheckpointPos = new Vector3(-1.8f, 10.4f, -0.5f);
                ambienceZone = "room_0405";
            }
            if (pos.y > 6.2f && pos.y < 9.0f && pos.z < 0.8f && pos.x < -4.0f)
            {
                story.EnterZone("floor3_blocked");
                lastCheckpointPos = new Vector3(-6.8f, 7.35f, 0.2f);
                ambienceZone = "stairwell";
            }
            if (pos.y > 0.2f && pos.y < 3.6f && pos.z > 1.5f)
            {
                story.EnterZone("floor1_lobby");
                ambienceZone = "hallway_floor6";
            }
            if (pos.y < -1.0f)
            {
                story.EnterZone("basement_b1");
                lastCheckpointPos = new Vector3(-11.4f, -3.35f, -4.6f);
                ambienceZone = "basement_b1";
            }

            // Hiding alcoves: crouching behind Room 0405 partition, Floor 3 west alcove, or B1 pillar shadows
            p.IsHiddenInCover = p.crouching && (
                (pos.y > 9.0f && pos.y < 12.5f && pos.x < -1.5f && pos.z > 1.8f) ||
                (pos.y > 6.2f && pos.y < 9.0f && pos.x < -9.0f && pos.z > 2.5f && pos.z < 9.5f) ||
                (pos.y < -1.0f && (Mathf.Abs(pos.x - 1.5f) < 1.6f && Mathf.Abs(pos.z - 5.2f) < 1.8f || pos.x < -6.5f && pos.z < -1.5f)));

            // Compute danger tension for audio & post-FX directors
            float danger01 = ComputeDanger01(pos);
            VCLAudioManager.Instance?.SetAmbienceZone(ambienceZone, cachedAtmo != null && cachedAtmo.blackout, danger01);
            if (cachedPostFx != null)
            {
                cachedPostFx.SetDangerLevel(danger01);
                cachedPostFx.SetHealthRatio(p.CharacterSpec.MaxHp > 0f ? p.hp / p.CharacterSpec.MaxHp : 1f);
            }

            // Respawn at last checkpoint if player is downed and presses R
            var kb = Keyboard.current;
            if ((p.hp <= 0f || p.IsDowned) && kb != null && kb.rKey.wasPressedThisFrame)
            {
                if (cachedSave != null && cachedSave.HasSave())
                {
                    cachedSave.LoadLatest();
                }
                else
                {
                    p.ClearDownedAndRestore(p.CharacterSpec.MaxHp, p.CharacterSpec.MaxStamina);
                    p.Teleport(lastCheckpointPos);
                    cachedDirector.LoadCheckpoint();
                }
                session.ShowMessage("Đã hồi sinh tại checkpoint gần nhất.");
                return;
            }

            // Nearest interactable using horizontal XZ distance + floor vertical band
            SliceInteractable? nearest = null;
            float best = float.MaxValue;
            Vector2 posXZ = new Vector2(pos.x, pos.z);
            for (int i = 0; i < interactables.Count; i++)
            {
                var it = interactables[i];
                if (Mathf.Abs(pos.y - it.position.y) > 2.25f) continue;
                float dXZ = Vector2.Distance(posXZ, new Vector2(it.position.x, it.position.z));
                if (dXZ <= it.radius && dXZ < best)
                {
                    best = dXZ;
                    nearest = it;
                }
            }

            if (!nearest.HasValue)
            {
                activeHoldId = "";
                holdElapsed = 0f;
                p.holdProgress = 0f;
                ActivePrompt = VCLPromptState.Inactive;
                return;
            }

            var item = nearest.Value;
            float required = ResolveHoldSeconds(item, story);
            bool isBlocked;
            string blockedReason;
            EvaluateAvailability(item.id, story, out isBlocked, out blockedReason);
            string keyLabel = required > 0.05f ? "Giữ E" : "E";
            string verbLabel = ResolveDynamicPrompt(item, story);

            bool interactHeld = (kb != null && kb.eKey.isPressed) || touchInteractHeld;
            if (interactHeld && !p.IsDowned)
            {
                if (activeHoldId != item.id) { activeHoldId = item.id; holdElapsed = 0f; }
                holdElapsed += dt;
                float prog = required > 0.05f ? Mathf.Clamp01(holdElapsed / required) : 1f;
                p.holdProgress = prog;
                ActivePrompt = VCLPromptState.Create(keyLabel, verbLabel, prog, best, isBlocked, blockedReason);

                // Throttled siphon noise & audio loop pulse (never every-frame spam!)
                if (item.id == "SiphonBike1" || item.id == "SiphonBike2")
                {
                    if (story.HasSiphonKit && siphonNoiseCooldown <= 0f)
                    {
                        siphonNoiseCooldown = 1.25f;
                        VCLZombieController.EmitNoise(item.position, VCLStealthRules.SiphonNoise, false);
                        VCLAudioManager.Instance?.Play(VCLAudioCatalog.SiphonGlug, item.position);
                    }
                }

                if (holdElapsed >= required)
                {
                    activeHoldId = "";
                    holdElapsed = 0f;
                    p.holdProgress = 0f;
                    TriggerSliceInteraction(item.id, p, cachedDirector, session);
                }
            }
            else
            {
                activeHoldId = "";
                holdElapsed = 0f;
                p.holdProgress = 0f;
                ActivePrompt = VCLPromptState.Create(keyLabel, verbLabel, 0f, best, isBlocked, blockedReason);
            }
        }

        float ComputeDanger01(Vector3 playerPos)
        {
            float danger = 0f;
            var allZ = VCLZombieController.AllActive;
            for (int i = 0; i < allZ.Count; i++)
            {
                var z = allZ[i];
                if (!z || z.Brain == null || z.Brain.State == VCLZombieState.Downed) continue;
                if (Mathf.Abs(z.transform.position.y - playerPos.y) > 2.4f) continue;
                float d = Vector3.Distance(z.transform.position, playerPos);
                if (z.Brain.State == VCLZombieState.Chase || z.Brain.State == VCLZombieState.Attack)
                    danger = Mathf.Max(danger, Mathf.Clamp01(1.1f - d / 14f));
                else if (d < 10f)
                    danger = Mathf.Max(danger, Mathf.Clamp01((10f - d) / 14f) * 0.65f);
            }
            return danger;
        }

        static float ResolveHoldSeconds(SliceInteractable item, VCLChapterOneStateMachine story)
        {
            float required = item.holdSeconds;
            if (item.id == "GeneratorDoorB1" && story.HasB1Key) required = 0.25f;
            if (item.id == "HeroBikeH08" && !story.CheckedHeroBikeH08) required = 0.1f;
            return required;
        }

        static string ResolveDynamicPrompt(SliceInteractable item, VCLChapterOneStateMachine story)
        {
            switch (item.id)
            {
                case "GeneratorDoorB1":
                    if (story.OpenedGeneratorRoom) return "Phòng máy phát B1 (đã mở)";
                    return story.HasB1Key ? "Mở khóa phòng máy phát B1 (im lặng)" : "Cạy cửa phòng máy phát B1 (ồn 16 m!)";
                case "HeroBikeH08":
                    if (!story.CheckedHeroBikeH08) return "Kiểm tra bình xăng xe ô H08";
                    if (story.RefueledHeroBike) return "Xe H08 đã đủ xăng — chạy ra dốc Đông!";
                    return story.SiphonedCount >= 2 ? "Đổ xăng 5L vào xe H08" : $"Xe H08 cạn xăng ({story.SiphonedCount}/2 xe đã hút)";
                case "SiphonBike1":
                    return story.SiphonedBike1 ? "Xe máy đỏ (đã hút cạn)" : "Hút xăng xe máy đỏ (3.5s)";
                case "SiphonBike2":
                    return story.SiphonedBike2 ? "Xe máy trắng (đã hút cạn)" : "Hút xăng xe máy trắng (3.5s)";
                case "StairBDoor03":
                    return story.Floor3StairBUnlocked ? "Đi qua Thang bộ B xuống Tầng 1" : item.prompt;
                default:
                    return item.prompt;
            }
        }

        void EvaluateAvailability(string id, VCLChapterOneStateMachine story, out bool blocked, out string reason)
        {
            blocked = false;
            reason = "";
            if (id == "GeneratorDoorB1" && !story.CheckedHeroBikeH08)
            {
                blocked = true;
                reason = "Kiểm tra xe ô H08 trước.";
            }
            else if (id == "SiphonKit" && !story.OpenedGeneratorRoom)
            {
                blocked = true;
                reason = "Mở cửa phòng máy phát B1 trước.";
            }
            else if ((id == "SiphonBike1" || id == "SiphonBike2") && !story.HasSiphonKit)
            {
                blocked = true;
                reason = "Cần Ống hút xăng & Can 5L trong phòng máy phát.";
            }
            else if (id == "BasementExitRamp" && !story.RefueledHeroBike)
            {
                blocked = true;
                reason = "Chưa đổ đủ xăng cho xe ô H08.";
            }
        }

        void TriggerSliceInteraction(string id, VCLPlayer p, VCLStoryDirector director, VCLSession session)
        {
            var story = director.Story;
            bool wasOpenedGen = story.OpenedGeneratorRoom;
            bool wasHasKit = story.HasSiphonKit;
            int prevSiphoned = story.SiphonedCount;
            bool wasRefueled = story.RefueledHeroBike;

            story.RecordInteraction(id);

            switch (id)
            {
                case "Peephole0603":
                    VCLAudioManager.Instance?.Play(VCLAudioCatalog.PeepholeLatch, p.transform.position);
                    director.PeepholeActive = true;
                    break;
                case "CastIronPan":
                    p.Inventory.SwapPrimaryWeapon(VCLWeaponId.ChaoGang);
                    if (collectedPickups.Add(id)) ItemsCollectedCount++;
                    VCLAudioManager.Instance?.Play(VCLAudioCatalog.Pickup, p.transform.position);
                    session.ShowMessage("Đã chọn Chảo gang (choáng mạnh · tiếng ồn 9 m).");
                    break;
                case "Apt0603Supplies":
                    if (collectedPickups.Add(id))
                    {
                        ItemsCollectedCount++;
                        p.Inventory.AddItem(VCLItemId.VaiSach, 2);
                        p.Inventory.AddItem(VCLItemId.ConYTe, 2);
                        p.Inventory.AddItem(VCLItemId.ChaiRong, 1);
                        VCLAudioManager.Instance?.Play(VCLAudioCatalog.Pickup, p.transform.position);
                        session.ShowMessage("Nhặt nguyên liệu chế tạo: 2 Vải sạch, 2 Cồn y tế, 1 Chai rỗng! (Bấm [Tab] để chế tạo)");
                    }
                    break;
                case "Floor5SpareFuse":
                    if (collectedPickups.Add(id)) ItemsCollectedCount++;
                    VCLAudioManager.Instance?.Play(VCLAudioCatalog.Pickup, p.transform.position);
                    session.ShowMessage("Đã nhặt Cầu chì 30A & Sổ trực bảo vệ T5 (" + story.CollectedLore.Count + "/" + VCLChapterOneStateMachine.TotalLoreCount + " tài liệu)!");
                    SaveFullCheckpoint(director);
                    break;
                case "Floor5Breaker":
                    if (story.Floor5PowerRestored && collectedPickups.Add("Floor5FuseBonus"))
                    {
                        ItemsCollectedCount++;
                        p.Inventory.AddItem(VCLItemId.BangGac, 1);
                        p.Inventory.AddItem(VCLItemId.VaiSach, 1);
                        p.Inventory.AddItem(VCLItemId.PinDuPhong, 1);
                        VCLAudioManager.Instance?.Play(VCLAudioCatalog.BreakerPop, p.transform.position);
                        session.ShowMessage("Khôi phục đèn sự cố tầng 5! Nhận thưởng: 1 Băng gạc, 1 Vải sạch, 1 Pin AA.");
                        SaveFullCheckpoint(director);
                    }
                    else if (collectedPickups.Add(id))
                    {
                        ItemsCollectedCount++;
                        p.Inventory.SwapPrimaryWeapon(VCLWeaponId.XaBeng);
                        p.Inventory.TryAddLoadoutConsumable(VCLItemId.PinDuPhong);
                        VCLAudioManager.Instance?.Play(VCLAudioCatalog.Pickup, p.transform.position);
                        session.ShowMessage("Nhặt Xà beng & Pin AA (+55%) cạnh tủ điện tầng 5!");
                        SaveFullCheckpoint(director);
                    }
                    break;
                case "F3MaintenanceKit":
                    if (collectedPickups.Add(id))
                    {
                        ItemsCollectedCount++;
                        p.Inventory.AddItem(VCLItemId.BangKeo, 2);
                        p.Inventory.AddItem(VCLItemId.SatVun, 2);
                        VCLAudioManager.Instance?.Play(VCLAudioCatalog.Pickup, p.transform.position);
                        session.ShowMessage("Nhặt đồ bảo trì T3: 2 Băng keo điện, 2 Sắt vụn (chế tạo sửa vũ khí / pin ghép)!");
                    }
                    break;
                case "B1ToolBench":
                    if (collectedPickups.Add(id))
                    {
                        ItemsCollectedCount++;
                        p.Inventory.AddItem(VCLItemId.BangKeo, 1);
                        p.Inventory.AddItem(VCLItemId.SatVun, 1);
                        p.Inventory.AddItem(VCLItemId.ChaiRong, 2);
                        p.Inventory.AddItem(VCLItemId.VaiSach, 1);
                        VCLAudioManager.Instance?.Play(VCLAudioCatalog.Pickup, p.transform.position);
                        session.ShowMessage("Nhặt đồ nghề Hầm B1: Băng keo, Sắt vụn, 2 Chai rỗng, Vải sạch!");
                    }
                    break;
                case "Lore_0603Notice":
                case "Lore_0601Msg":
                case "Lore_0405Diary":
                case "Lore_F3Order":
                case "Lore_B1Card":
                    if (collectedPickups.Add(id))
                    {
                        VCLAudioManager.Instance?.Play(VCLAudioCatalog.Pickup, p.transform.position);
                        session.ShowMessage("Đã lưu tài liệu vào Nhật ký [J] (" + story.CollectedLore.Count + "/" + VCLChapterOneStateMachine.TotalLoreCount + ").");
                    }
                    break;
                case "Mop0405":
                    if (collectedPickups.Add(id)) ItemsCollectedCount++;
                    p.Inventory.SwapPrimaryWeapon(VCLWeaponId.CayLauNha);
                    VCLAudioManager.Instance?.Play(VCLAudioCatalog.Pickup, p.transform.position);
                    session.ShowMessage("Đã trang bị Cây lau nhà inox (tầm xa 2.0 m · đẩy lùi tốt).");
                    break;
                case "Medkit0405":
                    if (collectedPickups.Add(id))
                    {
                        ItemsCollectedCount++;
                        p.Inventory.AddItem(VCLItemId.HopSoCuu, 1);
                        p.Inventory.AddItem(VCLItemId.NuocUong, 1);
                        VCLAudioManager.Instance?.Play(VCLAudioCatalog.Pickup, p.transform.position);
                        session.ShowMessage("Đã nhặt Hộp sơ cứu (+45 HP) & Nước suối (+50 thể lực)!");
                        SaveFullCheckpoint(director);
                    }
                    break;
                case "Floor3Barricade":
                    VCLAudioManager.Instance?.Play(VCLAudioCatalog.ZombieGroan, new Vector3(-6.2f, 5.2f, -1.6f));
                    session.ShowMessage("Thang A ngập tụi nhiễm bệnh bên dưới! Vòng hành lang Tầng 3 sang Thang B phía Tây.");
                    SaveFullCheckpoint(director);
                    break;
                case "Floor3FireCabinet":
                    if (collectedPickups.Add(id)) ItemsCollectedCount++;
                    p.Inventory.SwapPrimaryWeapon(VCLWeaponId.BinhPCCC);
                    VCLAudioManager.Instance?.Play(VCLAudioCatalog.Pickup, p.transform.position);
                    session.ShowMessage("Đã lấy Bình chữa cháy PCCC (choáng mạnh · ồn 11 m)!");
                    break;
                case "StairBDoor03":
                    VCLAudioManager.Instance?.Play(VCLAudioCatalog.DoorIronCreak, p.transform.position);
                    session.ShowMessage("Đã mở Thang bộ B! Xuống Tầng 1 vào cửa thép Hầm B1.");
                    SaveFullCheckpoint(director);
                    break;
                case "Floor1LobbyOverrun":
                    VCLAudioManager.Instance?.Play(VCLAudioCatalog.ZombieAlert, new Vector3(-7.5f, 1.5f, 8.0f));
                    break;
                case "B1_StairEntry":
                    VCLAudioManager.Instance?.Play(VCLAudioCatalog.DoorIronCreak, p.transform.position);
                    p.Teleport(new Vector3(-11.4f, -3.35f, -4.6f));
                    foreach (var other in session.Players.Values)
                        if (other && other != p) other.Teleport(new Vector3(-10.6f, -3.35f, -4.6f));
                    story.EnterZone("basement_b1");
                    SaveFullCheckpoint(director);
                    session.ShowMessage("Đã xuống Hầm đỗ xe B1 (ô H08 ở phía trước).");
                    break;
                case "GeneratorDoorB1":
                    if (!story.OpenedGeneratorRoom)
                    {
                        session.ShowMessage("Cần kiểm tra bình xăng xe ô H08 trước!");
                    }
                    else if (!wasOpenedGen)
                    {
                        if (!story.HasB1Key)
                        {
                            VCLAudioManager.Instance?.Play(VCLAudioCatalog.PadlockPry, p.transform.position);
                            VCLZombieController.EmitNoise(p.transform.position, VCLStealthRules.LockPryNoise, true);
                            session.ShowMessage("Cạy cửa gây ồn 16 m! Tụi nhiễm bệnh đang kéo tới — vào lấy Ống hút & Can 5L!");
                        }
                        else
                        {
                            VCLAudioManager.Instance?.Play(VCLAudioCatalog.DoorIronCreak, p.transform.position);
                            session.ShowMessage("Đã mở im lặng bằng chìa cô Sáu! Vào kệ lấy Ống hút xăng & Can 5L.");
                        }
                        SaveFullCheckpoint(director);
                    }
                    break;
                case "SiphonKit":
                    if (!story.HasSiphonKit)
                    {
                        session.ShowMessage("Cần mở cửa phòng máy phát B1 trước.");
                    }
                    else if (!wasHasKit)
                    {
                        if (collectedPickups.Add(id)) ItemsCollectedCount++;
                        p.Inventory.AddItem(VCLItemId.OngHutXang, 1);
                        p.Inventory.AddItem(VCLItemId.CanXangRong, 1);
                        VCLAudioManager.Instance?.Play(VCLAudioCatalog.Pickup, p.transform.position);
                        session.ShowMessage("Đã nhặt Ống hút xăng & Can nhựa 5L! Rút xăng 2 xe máy bỏ lại.");
                        SaveFullCheckpoint(director);
                    }
                    break;
                case "MotorbikeAlarm":
                    if (alarmCooldown <= 0f)
                    {
                        alarmCooldown = 14f;
                        VCLAudioManager.Instance?.Play(VCLAudioCatalog.AlarmSiren, new Vector3(-4.5f, -3.4f, 6.2f));
                        VCLZombieController.EmitNoise(new Vector3(-4.5f, -3.4f, 6.2f), VCLStealthRules.MotorbikeAlarmNoise, true);
                        session.ShowMessage("Còi xe H07 đang hú (22 m)! Dụ tụi nhiễm bệnh ra xa rồi hành động!");
                    }
                    break;
                case "SiphonBike1":
                case "SiphonBike2":
                    if (!story.HasSiphonKit)
                    {
                        session.ShowMessage("Chưa có ống hút & can 5L! Vào phòng máy phát B1 lấy trước.");
                    }
                    else if (story.SiphonedCount == 1 && prevSiphoned == 0)
                    {
                        VCLAudioManager.Instance?.Play(VCLAudioCatalog.SiphonGlug, p.transform.position);
                        session.ShowMessage("Đã hút 1/2 xe! Còn cần thêm 1 xe máy nữa mới đầy can 5L.");
                        SaveFullCheckpoint(director);
                    }
                    else if (story.SiphonedCount >= 2 && prevSiphoned < 2)
                    {
                        p.Inventory.ConsumeItem(VCLItemId.CanXangRong, 1);
                        p.Inventory.AddItem(VCLItemId.CanXangDay, 1);
                        VCLAudioManager.Instance?.Play(VCLAudioCatalog.Pickup, p.transform.position);
                        session.ShowMessage("Đầy can 5L (2/2)! Quay về ô H08 đổ xăng cho xe.");
                        SaveFullCheckpoint(director);
                    }
                    else
                    {
                        session.ShowMessage("Xe này đã hút cạn xăng rồi.");
                    }
                    break;
                case "HeroBikeH08":
                    if (!story.RefueledHeroBike)
                    {
                        VCLAudioManager.Instance?.Play(VCLAudioCatalog.H08Sputter, p.transform.position);
                        if (story.SiphonedCount == 1)
                            session.ShowMessage("Mới có nửa can (1/2) — cần rút thêm 1 xe máy nữa!");
                        else if (story.SiphonedCount == 0)
                            session.ShowMessage("Xe H08 cạn xăng! Vào phòng máy phát B1 lấy ống hút & can 5L.");
                    }
                    else if (!wasRefueled)
                    {
                        p.Inventory.ConsumeItem(VCLItemId.CanXangDay, 1);
                        VCLAudioManager.Instance?.Play(VCLAudioCatalog.H08Start, p.transform.position);
                        session.ShowMessage("Đã đổ xăng nổ máy H08! Chạy ra dốc LỐI RA XE → phía Đông!");
                        SaveFullCheckpoint(director);
                    }
                    break;
                case "BasementExitRamp":
                    if (story.EscapedBasement && !SliceCompleted)
                    {
                        SliceCompleted = true;
                        SaveFullCheckpoint(director);
                        VCLAudioManager.Instance?.Play(VCLAudioCatalog.UiObjective);
                        var stats = GetEndingStats();
                        OnVerticalSliceCompleted?.Invoke(stats);
                        session.ShowMessage("HOÀN THÀNH VERTICAL SLICE: Thoát Hầm B1 hướng ra 30/4–3/2 Cần Thơ!");
                    }
                    else if (!story.RefueledHeroBike)
                    {
                        session.ShowMessage("Chưa đổ đủ xăng cho xe ô H08 — không thể thoát dốc!");
                    }
                    break;
            }
        }

        void SaveFullCheckpoint(VCLStoryDirector director)
        {
            director.SaveCheckpoint();
            if (cachedSave == null) cachedSave = FindAnyObjectByType<VCLSaveManager>();
            cachedSave?.SaveCurrent("checkpoint_" + director.Story.CurrentBeat.ToString());
        }
    }
}
