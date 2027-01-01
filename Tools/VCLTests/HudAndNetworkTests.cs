using System;
using System.Collections.Generic;
using VungCachLy.Core;

namespace VCLTests
{
    static class HudAndNetworkTests
    {
        public static void Run()
        {
            // 1. VCLScreenState & cursor/pause/transition rules
            Program.Assert(Enum.GetValues(typeof(VCLScreenState)).Length == 12, "VCLScreenState has 12 states");
            Program.Assert(VCLHudViewModel.ShouldLockCursor(VCLScreenState.Playing)
                && VCLHudViewModel.ShouldLockCursor(VCLScreenState.Peephole)
                && !VCLHudViewModel.ShouldLockCursor(VCLScreenState.Paused)
                && !VCLHudViewModel.ShouldLockCursor(VCLScreenState.MainMenu),
                "ShouldLockCursor matches Playing/Peephole only");
            Program.Assert(VCLHudViewModel.ShouldPauseSolo(VCLScreenState.Paused)
                && VCLHudViewModel.ShouldPauseSolo(VCLScreenState.Inventory)
                && !VCLHudViewModel.ShouldPauseSolo(VCLScreenState.Playing)
                && !VCLHudViewModel.ShouldPauseSolo(VCLScreenState.MainMenu),
                "ShouldPauseSolo matches solo modal screens");
            Program.Assert(VCLHudViewModel.CanTransition(VCLScreenState.MainMenu, VCLScreenState.Lobby)
                && VCLHudViewModel.CanTransition(VCLScreenState.Playing, VCLScreenState.Ending)
                && !VCLHudViewModel.CanTransition(VCLScreenState.MainMenu, VCLScreenState.Ending),
                "CanTransition enforces valid screen transitions");

            // 2. VCLPromptState clamping
            var prompt = VCLPromptState.Create("E", "Mở cửa", holdProgress: 1.7f, distance: -3f, isBlocked: true, blockedReason: "Cần chìa khóa");
            Program.Assert(prompt.Active && Program.Near(prompt.HoldProgress, 1f) && Program.Near(prompt.Distance, 0f) && prompt.IsBlocked,
                "VCLPromptState.Create clamps holdProgress [0,1] and distance >= 0");
            Program.Assert(!VCLPromptState.Inactive.Active, "VCLPromptState.Inactive has Active=false");

            // 3. VCLSubtitleQueue FIFO / priority interrupt / cap=12 / NaN dt
            var sq = new VCLSubtitleQueue();
            sq.Enqueue("Thiên", "Line 1", 2f, priority: 1);
            sq.Enqueue("Mỹ", "Line 2", 2f, priority: 1);
            sq.Tick(float.NaN);
            Program.Assert(sq.Current.Text == "Line 1" && sq.PendingCount == 1, "SubtitleQueue ignores NaN dt");
            sq.Enqueue("Hệ thống", "Urgent!", 3f, priority: 3);
            Program.Assert(sq.Current.Text == "Urgent!", "High-priority subtitle interrupts lower priority");
            sq.Tick(3.1f);
            Program.Assert(sq.Current.Text == "Line 2", "SubtitleQueue resumes FIFO after urgent subtitle expires");
            for (int i = 0; i < 20; i++) sq.Enqueue("A", "Msg " + i, 2f, 1);
            Program.Assert(sq.PendingCount == VCLSubtitleQueue.MaxQueueSize, "SubtitleQueue enforces MaxQueueSize = 12");
            Program.Assert(sq.GetHistory(5).Count == 5, "SubtitleQueue.GetHistory respects maxCount");
            sq.Clear();
            Program.Assert(!sq.HasActive && sq.PendingCount == 0, "SubtitleQueue.Clear empties active and pending");

            // 4. VCLPartnerHudState zero-MaxHp safety & VCLEndingStats format/rank
            var partnerZero = new VCLPartnerHudState { MaxHp = 0f, Hp = 50f, MaxStamina = 0f, Stamina = 10f };
            Program.Assert(Program.Near(partnerZero.HpRatio, 0f) && Program.Near(partnerZero.StaminaRatio, 0f),
                "VCLPartnerHudState handles zero MaxHp/MaxStamina safely");

            var statsS = new VCLEndingStats
            {
                ElapsedSeconds = 605f, GaveFlashlightToBaSau = true, OpenedGeneratorSilently = true,
                UsedMotorbikeAlarm = true, ZombiesBypassed = 3
            };
            Program.Assert(statsS.FormatElapsedTime() == "10:05" && statsS.ComputeRank() == "S",
                "VCLEndingStats formats MM:SS and computes rank S");
            var statsLong = new VCLEndingStats { ElapsedSeconds = 3665f, TimesDowned = 3, DamageTaken = 160f, SkippedRoom0405 = true };
            Program.Assert(statsLong.FormatElapsedTime() == "1:01:05" && statsLong.ComputeRank() == "C",
                "VCLEndingStats formats H:MM:SS and computes rank C");
            var statsNeg = new VCLEndingStats { ElapsedSeconds = -5f };
            Program.Assert(statsNeg.FormatElapsedTime() == "00:00", "VCLEndingStats clamps negative elapsed time");

            // 5. VCLHudLayoutValidator across 4 resolutions × 3 UI scales + synthetic failures
            var resolutions = new[] { (1280f, 720f), (1366f, 768f), (1920f, 1080f), (2560f, 1440f) };
            var scales = new[] { 0.8f, 1.0f, 1.3f };
            bool allLayoutsOk = true;
            foreach (var res in resolutions)
            {
                foreach (var sc in scales)
                {
                    var slots = VCLHudLayoutValidator.BuildDefaultPlayingHudLayout(res.Item1, res.Item2, sc);
                    if (!VCLHudLayoutValidator.Validate(slots, res.Item1, res.Item2, out _))
                        allLayoutsOk = false;
                }
            }
            Program.Assert(allLayoutsOk, "Default Playing HUD layout has 0 overlaps & 0 OOB across 1280x720..2560x1440 at scale 0.8/1.0/1.3");

            var badSlots = new List<VCLHudSlotSpec>
            {
                new VCLHudSlotSpec("a", new VCLRect(10, 10, 100, 100)),
                new VCLHudSlotSpec("b", new VCLRect(50, 50, 100, 100)),
                new VCLHudSlotSpec("oob", new VCLRect(1250, 10, 100, 50))
            };
            Program.Assert(!VCLHudLayoutValidator.Validate(badSlots, 1280f, 720f, out var layoutErrs)
                && layoutErrs.Count == 2,
                "VCLHudLayoutValidator detects synthetic overlap and out-of-bounds rect");

            // 6. VCLNetworkProtocol constants & all 14 kinds roundtrip
            Program.Assert(VCLNetworkProtocol.DefaultPort == 28760 && VCLNetworkProtocol.MaxPacketChars == 32768,
                "VCLNetworkProtocol preserves TCP port 28760 and MaxPacketChars 32768");

            var pose = VCLNetworkMessage.CreatePose("p1", -4.95f, 16.5f, 20.52f, 50f, -3f, false, "Walk");
            string poseJson = VCLNetworkProtocol.Serialize(pose);
            Program.Assert(poseJson.Length < 256, "Sparse pose packet stays compact (< 256 bytes)");

            var allPackets = new[]
            {
                VCLNetworkMessage.CreateHello("p1", 1, "Xin chào"),
                VCLNetworkMessage.CreateSpawn("p2", 2, -4.15f, 16.5f, 20.52f, 50f),
                pose,
                VCLNetworkMessage.CreateInput("p1", 0.5f, 0.5f, 50f, -2f, true, false),
                VCLNetworkMessage.CreateInteract("p1", "ApartmentDoor", true, -1f, 17f, 21f),
                VCLNetworkMessage.CreateInitial("host", "Chào mừng tới HIÊN NAM", 3),
                VCLNetworkMessage.CreateState("host", "LightSwitch", false, "Mất điện"),
                VCLNetworkMessage.CreateMessage("p2", "Cẩn thận cuối hành lang!"),
                VCLNetworkMessage.CreateCombat("p1", true, true, "ChaoGang", false, "", 36f, 0f, 0f, 1f),
                VCLNetworkMessage.CreateVitals("p1", 72f, 80f, false, 0.4f, true, 0.55f),
                VCLNetworkMessage.CreateSlice("p1", "SiphonKit", "done", "p1"),
                VCLNetworkMessage.CreateZombie("z_b1_01", "Chase", 1.2f, -3.4f, 8.5f, 90f, 49f),
                VCLNetworkMessage.CreateStory(6, "hasB1Key", 0, "Đã đưa đèn pin"),
                VCLNetworkMessage.CreatePing(2, -10.5f, -2.4f, 9.35f, "Can xăng")
            };

            bool allRoundtripOk = true;
            foreach (var pkt in allPackets)
            {
                if (!VCLNetworkProtocol.TrySerialize(pkt, out var pJson, out _)
                    || !VCLNetworkProtocol.TryDeserialize(pJson, out var pOut, out _)
                    || pOut.kind != pkt.kind)
                {
                    allRoundtripOk = false;
                }
            }
            Program.Assert(allRoundtripOk, "All 14 VCLNetworkProtocol packet kinds roundtrip cleanly");

            // Vietnamese UTF-8 & Ping data check
            VCLNetworkProtocol.TryDeserialize(VCLNetworkProtocol.Serialize(allPackets[13]), out var pingOut, out _);
            var pingData = new VCLPingData(pingOut.playerId, pingOut.x, pingOut.y, pingOut.z, pingOut.label, 12.5f);
            Program.Assert(pingData.PlayerId == 2 && pingData.Label == "Can xăng" && Program.Near(pingData.X, -10.5f),
                "VCLNetworkProtocol preserves Vietnamese UTF-8 ping data");

            // Rejections: NaN, > MaxCoordAbs, version, unknown kind, oversized
            var badCoord = VCLNetworkMessage.CreateSpawn("p1", 1, 99999f, 0f, 0f, 0f);
            Program.Assert(!VCLNetworkProtocol.TrySerialize(badCoord, out _, out _), "TrySerialize rejects coord > MaxCoordAbs");
            var badNan = VCLNetworkMessage.CreateVitals("p1", float.NaN, 100f, false, 0f, false, 1f);
            Program.Assert(!VCLNetworkProtocol.TrySerialize(badNan, out _, out _), "TrySerialize rejects NaN float");
            Program.Assert(!VCLNetworkProtocol.TryDeserialize("{\"v\":99,\"kind\":\"pose\"}", out _, out _),
                "TryDeserialize rejects unsupported version");
            Program.Assert(!VCLNetworkProtocol.TryDeserialize("{\"v\":1,\"kind\":\"hack\"}", out _, out _),
                "TryDeserialize rejects unknown packet kind");
            Program.Assert(!VCLNetworkProtocol.TryDeserialize("{\"v\":1,\"kind\":\"message\",\"message\":\"" + new string('a', 600) + "\"}", out _, out _),
                "TryDeserialize rejects message exceeding MaxMessageLength");
            Program.Assert(!VCLNetworkProtocol.TryDeserialize(new string(' ', VCLNetworkProtocol.MaxPacketChars + 1), out _, out _),
                "TryDeserialize rejects packet exceeding MaxPacketChars");

            // Clamping on deserialize (battery, reviveProgress, pitch, axis mag)
            string clampJson = "{\"v\":1,\"kind\":\"vitals\",\"battery\":2.5,\"reviveProgress\":-0.5,\"hp\":-10}";
            VCLNetworkProtocol.TryDeserialize(clampJson, out var clampedVitals, out _);
            Program.Assert(Program.Near(clampedVitals.battery, 1f) && Program.Near(clampedVitals.reviveProgress, 0f) && Program.Near(clampedVitals.hp, 0f),
                "TryDeserialize clamps battery, reviveProgress, and hp");

            string axisJson = "{\"v\":1,\"kind\":\"input\",\"axisX\":3,\"axisY\":4,\"pitch\":150}";
            VCLNetworkProtocol.TryDeserialize(axisJson, out var clampedInput, out _);
            float mag = (float)Math.Sqrt(clampedInput.axisX * clampedInput.axisX + clampedInput.axisY * clampedInput.axisY);
            Program.Assert(Program.Near(mag, 1f) && Program.Near(clampedInput.pitch, 89f),
                "TryDeserialize normalizes axis vector > 1 and clamps pitch [-89,89]");

            // Legacy VCLPacket nested position/axis/point interop
            string legacyJson = "{\"kind\":\"interact\",\"id\":\"p1\",\"target\":\"Tap\",\"enabled\":true,\"position\":{\"x\":-2.5,\"y\":16.5,\"z\":18.2},\"axis\":{\"x\":0.6,\"y\":0.8},\"point\":{\"x\":-2.4,\"y\":17.4,\"z\":18.1}}";
            Program.Assert(VCLNetworkProtocol.TryDeserialize(legacyJson, out var legacyOut, out _)
                && Program.Near(legacyOut.x, -2.5f) && Program.Near(legacyOut.axisX, 0.6f) && Program.Near(legacyOut.pointY, 17.4f),
                "TryDeserialize decodes legacy nested position/axis/point fields");
        }
    }
}
