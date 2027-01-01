using System;
using System.Collections.Generic;
using System.Text;
using VungCachLy.Core;

namespace VCLTests
{
    static class SaveAndJsonTests
    {
        public static void Run()
        {
            // 1. VCLMiniJson primitives, escapes, Vietnamese UTF-8, surrogate pair
            string raw = "{\"vn\":\"Vùng Cách Ly · HIÊN NAM · Cần Thơ\",\"esc\":\"a\\nb\\t\\\"c\\\"\\\\d\",\"emoji\":\"\\uD83D\\uDD26\",\"num\":-12.5,\"ok\":true,\"nil\":null}";
            Program.Assert(VCLMiniJson.TryParseObject(raw, out var obj, out var err) && err == null,
                "VCLMiniJson parses Vietnamese UTF-8, escapes, and surrogate pairs");
            Program.Assert(VCLMiniJson.GetString(obj, "vn") == "Vùng Cách Ly · HIÊN NAM · Cần Thơ"
                && VCLMiniJson.GetString(obj, "esc") == "a\nb\t\"c\"\\d"
                && VCLMiniJson.GetString(obj, "emoji") == "\U0001F526"
                && Program.Near(VCLMiniJson.GetFloat(obj, "num"), -12.5f)
                && VCLMiniJson.GetBool(obj, "ok")
                && obj["nil"] == null,
                "VCLMiniJson typed getters return exact decoded values");

            // 2. Reject malformed, trailing garbage, bare NaN/Infinity, leading zero, control char, depth > 32, oversized
            Program.Assert(!VCLMiniJson.TryParseObject("{\"a\":1} trailing", out _, out _), "VCLMiniJson rejects trailing garbage");
            Program.Assert(!VCLMiniJson.TryParseObject("{\"a\":NaN}", out _, out _)
                && !VCLMiniJson.TryParseObject("{\"a\":Infinity}", out _, out _),
                "VCLMiniJson rejects bare NaN/Infinity");
            Program.Assert(!VCLMiniJson.TryParseObject("{\"a\":01}", out _, out _), "VCLMiniJson rejects leading zeros");
            Program.Assert(!VCLMiniJson.TryParseObject("{\"a\":\"bad\nline\"}", out _, out _), "VCLMiniJson rejects unescaped control chars");
            Program.Assert(!VCLMiniJson.TryParseObject("[1,2,3]", out _, out _), "VCLMiniJson.TryParseObject rejects non-object root");

            var deepSb = new StringBuilder();
            for (int i = 0; i < VCLMiniJson.MaxDepth + 4; i++) deepSb.Append('[');
            for (int i = 0; i < VCLMiniJson.MaxDepth + 4; i++) deepSb.Append(']');
            bool deepFailed = false;
            try { VCLMiniJson.Parse(deepSb.ToString()); } catch (FormatException) { deepFailed = true; }
            Program.Assert(deepFailed, "VCLMiniJson rejects nesting depth > MaxDepth (32)");

            string huge = "{\"s\":\"" + new string('x', VCLMiniJson.MaxPayloadLength) + "\"}";
            Program.Assert(!VCLMiniJson.TryParseObject(huge, out _, out _), "VCLMiniJson rejects oversized payloads");

            // 3. Full VCLSaveState roundtrip
            var inv = new VCLInventoryState();
            inv.AddWeapon(VCLWeaponId.ChaoGang, true);
            inv.ConsumeWeaponDurability(7);
            inv.AddItem(VCLItemId.HopSoCuu, 2);
            inv.AddItem(VCLItemId.ChiaKhoaKhoB1, 1);

            var save = new VCLSaveState
            {
                savedAtUnixSeconds = 1798765432L,
                checkpointId = "b1_h08_check",
                activeZone = "basement_b1",
                story = new VCLCheckpointData
                {
                    beat = (int)VCLChapter1Beat.C1_D01_BasementH08,
                    hasB1Key = true,
                    skippedRoom0405Warning = true,
                    startingBatteryPercent = 55f,
                    siphonedBike1 = true,
                    siphonedCount = 1,
                    journalNotes = new List<string> { "Cảnh báo căn 0405", "Đã lấy can 5L" }
                },
                player = new VCLPlayerSaveData
                {
                    playerId = 1, posX = -4.2f, posY = -3.4f, posZ = 6.5f,
                    yaw = 122.5f, pitch = -4.5f, hp = 78f, stamina = 64f, battery = 0.55f,
                    flashlightOn = true, crouching = true
                },
                companion = new VCLCompanionSaveData
                {
                    active = true, isFollowing = true, posX = -3.8f, posY = -3.4f, posZ = 7.1f,
                    hp = 90f, battery = 0.8f, equippedWeapon = "DaoBep"
                },
                doorStates = new Dictionary<string, bool> { ["ApartmentDoor"] = true, ["GeneratorDoorB1"] = true },
                lightStates = new Dictionary<string, bool> { ["HallLight_6"] = false },
                interactableStates = new Dictionary<string, bool> { ["Peephole0603"] = true },
                pickupCollected = new Dictionary<string, bool> { ["SiphonKit"] = true },
                zombies = new List<VCLZombieSaveData>
                {
                    new VCLZombieSaveData { id = "z_b1_1", storyTag = "b1", state = "Alert", posX = 2.5f, posY = -3.4f, posZ = 9.0f, hp = 49f, alertLevel = 0.72f, hasNoiseTarget = true, lastHeardX = -4.5f, lastHeardZ = 6.2f }
                },
                elapsedSeconds = 425.5f,
                zombiesDefeated = 2,
                zombiesBypassed = 3,
                damageTaken = 28f,
                blackoutActive = true,
            };
            save.player.CaptureFromInventory(inv);

            string json = save.ToJson();
            Program.Assert(VCLSaveState.TryFromJson(json, out var loaded, out var loadErr) && loadErr == null,
                "VCLSaveState roundtrip serializes and deserializes cleanly");
            Program.Assert(loaded.checkpointId == "b1_h08_check"
                && loaded.story.skippedRoom0405Warning
                && loaded.story.journalNotes.Count == 2
                && loaded.player.equippedWeapon == "ChaoGang"
                && loaded.player.weaponDurabilities["ChaoGang"] == 33
                && loaded.player.inventoryCounts["HopSoCuu"] == 2
                && loaded.companion.active && loaded.companion.equippedWeapon == "DaoBep"
                && loaded.doorStates["GeneratorDoorB1"] && !loaded.lightStates["HallLight_6"]
                && loaded.zombies.Count == 1 && loaded.zombies[0].state == "Alert"
                && Program.Near(loaded.zombies[0].alertLevel, 0.72f)
                && loaded.blackoutActive && loaded.zombiesBypassed == 3,
                "VCLSaveState preserves all story, player, companion, world, zombie, and stat fields");

            var invRestored = new VCLInventoryState();
            loaded.player.ApplyToInventory(invRestored);
            Program.Assert(invRestored.EquippedWeapon == VCLWeaponId.ChaoGang
                && invRestored.GetDurability(VCLWeaponId.ChaoGang) == 33
                && invRestored.HasItem(VCLItemId.ChiaKhoaKhoB1),
                "VCLPlayerSaveData.ApplyToInventory restores equipped weapon, durability, and items");

            // 4. Version rejections (0, 99) and partial legacy save defaults
            Program.Assert(!VCLSaveState.TryFromJson("{\"version\":0}", out _, out _)
                && !VCLSaveState.TryFromJson("{\"version\":99}", out _, out _),
                "VCLSaveState rejects unsupported versions (0 and 99)");
            var partial = VCLSaveState.FromJson("{\"version\":1,\"activeZone\":\"stair_a\"}");
            Program.Assert(partial.activeZone == "stair_a" && Program.Near(partial.player.posX, -4.95f)
                && Program.Near(partial.player.posY, 16.5f) && partial.story != null && partial.zombies != null,
                "VCLSaveState populates Sacred Invariant spawn defaults on partial save JSON");

            // 5. Clamping corrupted values
            string corrupt = "{\"version\":1,\"story\":{\"beat\":42,\"siphonedBike1\":true,\"siphonedBike2\":true},\"player\":{\"hp\":999,\"battery\":-2,\"pitch\":-120,\"equippedWeapon\":\"FakeGun\"},\"elapsedSeconds\":-10,\"zombies\":[{\"id\":\"z1\",\"state\":\"BogusState\",\"hp\":-5}]}";
            var clamped = VCLSaveState.FromJson(corrupt);
            Program.Assert(clamped.story.beat == (int)VCLChapter1Beat.Completed
                && clamped.story.siphonedCount == 2
                && Program.Near(clamped.player.hp, 100f)
                && Program.Near(clamped.player.battery, 0f)
                && Program.Near(clamped.player.pitch, -89f)
                && clamped.player.equippedWeapon == "TayKhong"
                && Program.Near(clamped.elapsedSeconds, 0f)
                && clamped.zombies[0].state == "Idle"
                && Program.Near(clamped.zombies[0].hp, 0f),
                "VCLSaveState clamps out-of-range fields and resets bogus enums");

            // 6. Non-finite serialize rejection
            var nanSave = new VCLSaveState();
            nanSave.player.posX = float.NaN;
            bool threw = false;
            try { nanSave.ToJson(); } catch (ArgumentException) { threw = true; }
            Program.Assert(threw, "VCLSaveState.ToJson rejects non-finite NaN float");
        }
    }
}
