using System;
using System.Collections.Generic;
using System.Globalization;

namespace VungCachLy.Core
{
    public enum VCLScreenState
    {
        MainMenu,
        Lobby,
        Playing,
        Paused,
        Settings,
        Inventory,
        Journal,
        Map,
        Peephole,
        GameOver,
        Ending,
        Loading
    }

    public enum VCLStealthIndicator
    {
        Hidden,
        Caution,
        Detected
    }

    public struct VCLPromptState
    {
        public bool Active;
        public string KeyLabel;
        public string VerbLabel;
        public float HoldProgress;
        public float Distance;
        public bool IsBlocked;
        public string BlockedReason;

        public static VCLPromptState Inactive => new VCLPromptState
        {
            Active = false,
            KeyLabel = string.Empty,
            VerbLabel = string.Empty,
            HoldProgress = 0f,
            Distance = 0f,
            IsBlocked = false,
            BlockedReason = string.Empty
        };

        public static VCLPromptState Create(
            string keyLabel,
            string verbLabel,
            float holdProgress = 0f,
            float distance = 0f,
            bool isBlocked = false,
            string blockedReason = "")
        {
            float hp = VCLMiniJson.IsFinite(holdProgress) ? Math.Max(0f, Math.Min(1f, holdProgress)) : 0f;
            float dist = VCLMiniJson.IsFinite(distance) ? Math.Max(0f, distance) : 0f;
            return new VCLPromptState
            {
                Active = true,
                KeyLabel = keyLabel ?? string.Empty,
                VerbLabel = verbLabel ?? string.Empty,
                HoldProgress = hp,
                Distance = dist,
                IsBlocked = isBlocked,
                BlockedReason = blockedReason ?? string.Empty
            };
        }
    }

    public sealed class VCLSubtitleEntry
    {
        public string Speaker { get; }
        public string Text { get; }
        public float DurationSeconds { get; }
        public float RemainingSeconds { get; set; }
        public int Priority { get; }

        public VCLSubtitleEntry(string speaker, string text, float durationSeconds, int priority)
        {
            Speaker = speaker ?? string.Empty;
            Text = text ?? string.Empty;
            DurationSeconds = durationSeconds;
            RemainingSeconds = durationSeconds;
            Priority = priority;
        }
    }

    public sealed class VCLSubtitleQueue
    {
        public const int MaxQueueSize = 12;
        const int MaxHistorySize = 40;

        readonly Queue<VCLSubtitleEntry> queue = new Queue<VCLSubtitleEntry>();
        readonly List<VCLSubtitleEntry> history = new List<VCLSubtitleEntry>();

        public VCLSubtitleEntry Current { get; private set; }
        public int PendingCount => queue.Count;
        public bool HasActive => Current != null;

        public void Enqueue(string speaker, string text, float durationSeconds = 4f, int priority = 1)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            float dur = VCLMiniJson.IsFinite(durationSeconds)
                ? Math.Max(1f, Math.Min(15f, durationSeconds))
                : 4f;
            var entry = new VCLSubtitleEntry(speaker, text, dur, priority);

            history.Add(entry);
            if (history.Count > MaxHistorySize) history.RemoveAt(0);

            if (Current == null)
            {
                Current = entry;
                return;
            }

            if (priority >= 2 && priority > Current.Priority)
            {
                Current = entry;
                return;
            }

            if (queue.Count >= MaxQueueSize)
                queue.Dequeue();
            queue.Enqueue(entry);
        }

        public void Tick(float dt)
        {
            if (!VCLMiniJson.IsFinite(dt) || dt <= 0f) return;
            if (Current == null)
            {
                if (queue.Count > 0) Current = queue.Dequeue();
                return;
            }

            Current.RemainingSeconds -= dt;
            if (Current.RemainingSeconds <= 0f)
            {
                Current = queue.Count > 0 ? queue.Dequeue() : null;
            }
        }

        public void Clear()
        {
            Current = null;
            queue.Clear();
        }

        public List<VCLSubtitleEntry> GetHistory(int maxCount = 20)
        {
            int cap = Math.Max(0, maxCount);
            var list = new List<VCLSubtitleEntry>();
            if (cap == 0 || history.Count == 0) return list;
            int start = Math.Max(0, history.Count - cap);
            for (int i = start; i < history.Count; i++) list.Add(history[i]);
            return list;
        }
    }

    public struct VCLPartnerHudState
    {
        public bool Present;
        public bool IsAI;
        public bool IsConnected;
        public int PlayerId;
        public string DisplayName;
        public float Hp;
        public float MaxHp;
        public float Stamina;
        public float MaxStamina;
        public float Battery01;
        public bool IsDowned;
        public float ReviveProgress01;
        public bool IsCrouching;
        public bool FlashlightOn;
        public string EquippedWeaponId;
        public float DistanceToLocal;

        public float HpRatio => (MaxHp > 0f && VCLMiniJson.IsFinite(Hp) && VCLMiniJson.IsFinite(MaxHp))
            ? Math.Max(0f, Math.Min(1f, Hp / MaxHp))
            : 0f;

        public float StaminaRatio => (MaxStamina > 0f && VCLMiniJson.IsFinite(Stamina) && VCLMiniJson.IsFinite(MaxStamina))
            ? Math.Max(0f, Math.Min(1f, Stamina / MaxStamina))
            : 0f;
    }

    public struct VCLEndingStats
    {
        public float ElapsedSeconds;
        public int ZombiesDefeated;
        public int ZombiesBypassed;
        public float DamageTaken;
        public int TimesDowned;
        public bool GaveFlashlightToBaSau;
        public bool OpenedGeneratorSilently;
        public bool SkippedRoom0405;
        public bool UsedMotorbikeAlarm;
        public int ItemsCollected;
        public int BeerCansThrown;
        public int LoreCollected;
        public int LoreTotal;
        public bool Floor5PowerRestored;

        public string FormatElapsedTime()
        {
            int total = (!VCLMiniJson.IsFinite(ElapsedSeconds) || ElapsedSeconds < 0f)
                ? 0
                : (int)Math.Floor(ElapsedSeconds);
            int hours = total / 3600;
            int minutes = (total % 3600) / 60;
            int seconds = total % 60;
            if (hours > 0)
            {
                return hours.ToString(CultureInfo.InvariantCulture) + ":"
                    + minutes.ToString("00", CultureInfo.InvariantCulture) + ":"
                    + seconds.ToString("00", CultureInfo.InvariantCulture);
            }
            return minutes.ToString("00", CultureInfo.InvariantCulture) + ":"
                + seconds.ToString("00", CultureInfo.InvariantCulture);
        }

        public string ComputeRank()
        {
            int score = 100;
            if (TimesDowned > 0) score -= TimesDowned * 22;
            if (DamageTaken > 0f && VCLMiniJson.IsFinite(DamageTaken)) score -= (int)Math.Min(40f, DamageTaken * 0.25f);
            if (SkippedRoom0405) score -= 8;
            if (GaveFlashlightToBaSau) score += 6;
            if (OpenedGeneratorSilently) score += 8;
            if (UsedMotorbikeAlarm) score += 5;
            if (Floor5PowerRestored) score += 6;
            if (LoreCollected > 0) score += Math.Min(12, LoreCollected * 2);
            if (ZombiesBypassed > 0) score += Math.Min(10, ZombiesBypassed * 2);
            if (VCLMiniJson.IsFinite(ElapsedSeconds) && ElapsedSeconds > 0f && ElapsedSeconds <= 900f) score += 5;

            if (score >= 105) return "S";
            if (score >= 82) return "A";
            if (score >= 58) return "B";
            return "C";
        }
    }

    public enum VCLCompanionOrder
    {
        FollowClose = 0,
        HoldStealth = 1,
        CoverAndAlert = 2
    }

    public readonly struct VCLRect
    {
        public float X { get; }
        public float Y { get; }
        public float Width { get; }
        public float Height { get; }
        public float Right => X + Width;
        public float Bottom => Y + Height;
        public bool IsValid => VCLMiniJson.IsFinite(X) && VCLMiniJson.IsFinite(Y)
            && VCLMiniJson.IsFinite(Width) && VCLMiniJson.IsFinite(Height)
            && Width > 0f && Height > 0f;

        public VCLRect(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public bool Overlaps(VCLRect other, float eps = 0.5f)
        {
            if (!IsValid || !other.IsValid) return false;
            return X < other.Right - eps && Right > other.X + eps
                && Y < other.Bottom - eps && Bottom > other.Y + eps;
        }

        public bool IsInside(VCLRect bounds, float eps = 0.5f)
        {
            if (!IsValid || !bounds.IsValid) return false;
            return X >= bounds.X - eps && Y >= bounds.Y - eps
                && Right <= bounds.Right + eps && Bottom <= bounds.Bottom + eps;
        }

        public float OverlapArea(VCLRect other)
        {
            if (!IsValid || !other.IsValid) return 0f;
            float ox = Math.Max(0f, Math.Min(Right, other.Right) - Math.Max(X, other.X));
            float oy = Math.Max(0f, Math.Min(Bottom, other.Bottom) - Math.Max(Y, other.Y));
            return ox * oy;
        }
    }

    public sealed class VCLHudSlotSpec
    {
        public string Id { get; }
        public VCLRect Rect { get; }
        public int Layer { get; }

        public VCLHudSlotSpec(string id, VCLRect rect, int layer = 0)
        {
            Id = id ?? string.Empty;
            Rect = rect;
            Layer = layer;
        }
    }

    public static class VCLHudLayoutValidator
    {
        public static List<string> FindOverlaps(IReadOnlyList<VCLHudSlotSpec> slots)
        {
            var errors = new List<string>();
            if (slots == null) return errors;
            for (int i = 0; i < slots.Count; i++)
            {
                var a = slots[i];
                if (a == null) continue;
                for (int j = i + 1; j < slots.Count; j++)
                {
                    var b = slots[j];
                    if (b == null || a.Layer != b.Layer) continue;
                    if (a.Rect.Overlaps(b.Rect))
                    {
                        errors.Add("Overlap between '" + a.Id + "' and '" + b.Id + "' (area="
                            + a.Rect.OverlapArea(b.Rect).ToString("0.0", CultureInfo.InvariantCulture) + ")");
                    }
                }
            }
            return errors;
        }

        public static List<string> FindOutOfBounds(IReadOnlyList<VCLHudSlotSpec> slots, float width, float height)
        {
            var errors = new List<string>();
            if (slots == null) return errors;
            var bounds = new VCLRect(0f, 0f, width, height);
            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                if (slot == null) continue;
                if (!slot.Rect.IsValid)
                    errors.Add("Invalid rect for '" + slot.Id + "'");
                else if (!slot.Rect.IsInside(bounds))
                    errors.Add("Out of bounds: '" + slot.Id + "'");
            }
            return errors;
        }

        public static bool Validate(IReadOnlyList<VCLHudSlotSpec> slots, float width, float height, out List<string> errors)
        {
            errors = new List<string>();
            if (!VCLMiniJson.IsFinite(width) || !VCLMiniJson.IsFinite(height) || width <= 0f || height <= 0f)
            {
                errors.Add("Invalid viewport dimensions.");
                return false;
            }
            errors.AddRange(FindOutOfBounds(slots, width, height));
            errors.AddRange(FindOverlaps(slots));
            return errors.Count == 0;
        }

        public static List<VCLHudSlotSpec> BuildDefaultPlayingHudLayout(float refWidth = 1920f, float refHeight = 1080f, float uiScale = 1f)
        {
            float w = VCLMiniJson.IsFinite(refWidth) && refWidth > 0f ? refWidth : 1920f;
            float h = VCLMiniJson.IsFinite(refHeight) && refHeight > 0f ? refHeight : 1080f;
            float clampedUiScale = VCLMiniJson.IsFinite(uiScale) ? Math.Max(0.7f, Math.Min(1.4f, uiScale)) : 1f;
            float s = Math.Min(w / 1920f, h / 1080f) * clampedUiScale;
            float margin = Math.Max(10f, Math.Min(w, h) * 0.02f);

            float partnerW = Math.Min(300f * s, w * 0.24f);
            float partnerH = Math.Min(96f * s, h * 0.14f);

            float objW = Math.Min(480f * s, w * 0.40f);
            float objH = Math.Min(64f * s, h * 0.09f);

            float mapW = Math.Min(260f * s, w * 0.22f);
            float mapH = Math.Min(96f * s, h * 0.14f);

            float crossW = Math.Min(36f * s, w * 0.04f);
            float crossH = Math.Min(36f * s, h * 0.06f);

            float promptW = Math.Min(420f * s, w * 0.36f);
            float promptH = Math.Min(64f * s, h * 0.10f);

            float subW = Math.Min(780f * s, w * 0.64f);
            float subH = Math.Min(80f * s, h * 0.12f);

            float vitalsW = Math.Min(330f * s, w * 0.28f);
            float vitalsH = Math.Min(98f * s, h * 0.13f);

            float slotsW = Math.Min(420f * s, w * 0.34f);
            float slotsH = Math.Min(78f * s, h * 0.11f);

            float stealthW = Math.Min(280f * s, w * 0.24f);
            float stealthH = Math.Min(84f * s, h * 0.12f);

            return new List<VCLHudSlotSpec>
            {
                new VCLHudSlotSpec("partner_status", new VCLRect(margin, margin, partnerW, partnerH), 0),
                new VCLHudSlotSpec("objective_pill", new VCLRect((w - objW) * 0.5f, margin, objW, objH), 0),
                new VCLHudSlotSpec("minimap_ping", new VCLRect(w - margin - mapW, margin, mapW, mapH), 0),
                new VCLHudSlotSpec("crosshair", new VCLRect((w - crossW) * 0.5f, (h - crossH) * 0.5f, crossW, crossH), 0),
                new VCLHudSlotSpec("prompt_center", new VCLRect((w - promptW) * 0.5f, h * 0.56f, promptW, promptH), 0),
                new VCLHudSlotSpec("subtitle_bar", new VCLRect((w - subW) * 0.5f, h * 0.70f, subW, subH), 0),
                new VCLHudSlotSpec("vitals_local", new VCLRect(margin, h - margin - vitalsH, vitalsW, vitalsH), 0),
                new VCLHudSlotSpec("quick_slots", new VCLRect((w - slotsW) * 0.5f, h - margin - slotsH, slotsW, slotsH), 0),
                new VCLHudSlotSpec("stealth_noise", new VCLRect(w - margin - stealthW, h - margin - stealthH, stealthW, stealthH), 0),
            };
        }
    }

    /// <summary>
    /// Pure-C# view model driving Main Menu, HUD, Pause, Inventory, Journal, Map, Peephole, GameOver, and Ending screens.
    /// </summary>
    public sealed class VCLHudViewModel
    {
        public VCLScreenState Screen { get; set; } = VCLScreenState.MainMenu;
        public VCLPromptState ActivePrompt { get; set; } = VCLPromptState.Inactive;
        public VCLSubtitleQueue Subtitles { get; } = new VCLSubtitleQueue();
        public VCLPartnerHudState Partner { get; set; }
        public VCLEndingStats Stats { get; set; }

        public float LocalHp { get; set; } = 100f;
        public float LocalMaxHp { get; set; } = 100f;
        public float LocalStamina { get; set; } = 100f;
        public float LocalMaxStamina { get; set; } = 100f;
        public float LocalBattery01 { get; set; } = 1f;
        public bool FlashlightOn { get; set; }
        public string ActiveWeaponId { get; set; } = "TayKhong";
        public float ActiveWeaponDurability01 { get; set; } = 1f;
        public int ActiveQuickSlotIndex { get; set; }
        public string ObjectiveTitle { get; set; } = string.Empty;
        public string ObjectiveDetail { get; set; } = string.Empty;
        public VCLStealthIndicator StealthIndicator { get; set; } = VCLStealthIndicator.Hidden;
        public float NoiseLevel01 { get; set; }

        public static bool ShouldLockCursor(VCLScreenState screen)
        {
            return screen == VCLScreenState.Playing || screen == VCLScreenState.Peephole;
        }

        public static bool ShouldPauseSolo(VCLScreenState screen)
        {
            return screen == VCLScreenState.Paused
                || screen == VCLScreenState.Settings
                || screen == VCLScreenState.Inventory
                || screen == VCLScreenState.Journal
                || screen == VCLScreenState.Map;
        }

        public static bool CanTransition(VCLScreenState from, VCLScreenState to)
        {
            if (from == to) return true;
            if (to == VCLScreenState.Loading) return true;

            switch (from)
            {
                case VCLScreenState.Loading:
                    return true;
                case VCLScreenState.MainMenu:
                    return to == VCLScreenState.Lobby || to == VCLScreenState.Playing || to == VCLScreenState.Settings;
                case VCLScreenState.Lobby:
                    return to == VCLScreenState.MainMenu || to == VCLScreenState.Playing || to == VCLScreenState.Settings;
                case VCLScreenState.Playing:
                    return to == VCLScreenState.Paused || to == VCLScreenState.Settings
                        || to == VCLScreenState.Inventory || to == VCLScreenState.Journal
                        || to == VCLScreenState.Map || to == VCLScreenState.Peephole
                        || to == VCLScreenState.GameOver || to == VCLScreenState.Ending
                        || to == VCLScreenState.MainMenu;
                case VCLScreenState.Paused:
                    return to == VCLScreenState.Playing || to == VCLScreenState.Settings || to == VCLScreenState.MainMenu;
                case VCLScreenState.Settings:
                    return to == VCLScreenState.MainMenu || to == VCLScreenState.Lobby
                        || to == VCLScreenState.Paused || to == VCLScreenState.Playing;
                case VCLScreenState.Inventory:
                case VCLScreenState.Journal:
                case VCLScreenState.Map:
                case VCLScreenState.Peephole:
                    return to == VCLScreenState.Playing || to == VCLScreenState.Paused || to == VCLScreenState.GameOver;
                case VCLScreenState.GameOver:
                case VCLScreenState.Ending:
                    return to == VCLScreenState.Playing || to == VCLScreenState.MainMenu || to == VCLScreenState.Lobby;
                default:
                    return false;
            }
        }
    }
}
