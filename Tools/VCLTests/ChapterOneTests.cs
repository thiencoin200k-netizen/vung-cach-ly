using System;
using System.Text.Json;
using VungCachLy.Core;

namespace VCLTests
{
    static class Program
    {
        static int passed = 0;
        static int failed = 0;

        internal static void Assert(bool cond, string name)
        {
            if (cond)
            {
                passed++;
                Console.WriteLine($"PASS  {name}");
            }
            else
            {
                failed++;
                Console.WriteLine($"FAIL  {name}");
            }
        }

        internal static bool Near(float a, float b, float eps = 0.001f) => Math.Abs(a - b) <= eps;

        static int Main()
        {
            // 1. Character specs (Thiên 1m77 / eye 1.65, Mỹ 1m53 / eye 1.42)
            var thien = VCLCharacterSpec.ForPlayerId(1);
            var my = VCLCharacterSpec.ForPlayerId(2);
            Assert(thien.DisplayName == "Thiên" && Near(thien.StandingHeight, 1.77f) && Near(thien.StandEyeOffset, 1.65f),
                "Character spec Thiên dimensions (1.77m, eye 1.65m)");
            Assert(my.DisplayName == "Mỹ" && Near(my.StandingHeight, 1.53f) && Near(my.StandEyeOffset, 1.42f) && my.HearingBonus > thien.HearingBonus,
                "Character spec Mỹ dimensions (1.53m, eye 1.42m, hearing bonus)");

            // 2. Inventory & Vietnamese melee weapons durability + fallback + swap
            var inv = new VCLInventoryState();
            inv.AddWeapon(VCLWeaponId.DaoBep, equipNow: true);
            Assert(inv.EquippedWeapon == VCLWeaponId.DaoBep && inv.GetDurability(VCLWeaponId.DaoBep) == 25,
                "Equip DaoBep with durability 25");
            inv.SwapPrimaryWeapon(VCLWeaponId.ChaoGang);
            Assert(inv.EquippedWeapon == VCLWeaponId.ChaoGang && !inv.HasWeapon(VCLWeaponId.DaoBep) && inv.HasPrimaryWeapon,
                "SwapPrimaryWeapon keeps exactly 1 primary melee weapon");
            inv.SwapPrimaryWeapon(VCLWeaponId.DaoBep);
            bool broke = false;
            for (int i = 0; i < 25; i++) broke = inv.ConsumeWeaponDurability(1);
            Assert(broke && inv.EquippedWeapon == VCLWeaponId.TayKhong && !inv.HasPrimaryWeapon,
                "DaoBep breaks after 25 hits and falls back to TayKhong");

            // 3. New key items & MaxLoadoutConsumables cap = 3
            Assert(VCLWeaponCatalog.GetItem(VCLItemId.ChiaKhoaKhoB1).Category == VCLItemCategory.KeyItem,
                "ChiaKhoaKhoB1 registered as KeyItem");
            Assert(VCLWeaponCatalog.GetItem(VCLItemId.OngHutXang).Category == VCLItemCategory.KeyItem,
                "OngHutXang registered as KeyItem");
            Assert(VCLWeaponCatalog.GetItem(VCLItemId.PinDuPhong).Category == VCLItemCategory.Consumable,
                "PinDuPhong registered as Consumable");
            Assert(inv.TryAddLoadoutConsumable(VCLItemId.HopSoCuu), "Loadout consumable slot 1 (HopSoCuu)");
            Assert(inv.TryAddLoadoutConsumable(VCLItemId.NuocUong), "Loadout consumable slot 2 (NuocUong)");
            Assert(inv.TryAddLoadoutConsumable(VCLItemId.PinDuPhong), "Loadout consumable slot 3 (PinDuPhong)");
            Assert(!inv.TryAddLoadoutConsumable(VCLItemId.NuocUong) && inv.ConsumableCount() == 3,
                "Loadout enforces MaxLoadoutConsumables = 3");

            // 4. Consumables healing & water restore
            float hp = 40f, stam = 30f;
            Assert(inv.UseHealing(ref hp, 100f) && Near(hp, 85f) && !inv.HasItem(VCLItemId.HopSoCuu),
                "HopSoCuu heals +45 HP and consumes item");
            Assert(inv.UseWater(ref stam, 100f) && Near(stam, 80f) && !inv.HasItem(VCLItemId.NuocUong),
                "NuocUong restores +50 stamina and consumes item");

            // 5. Stealth noise rules
            Assert(Near(VCLStealthRules.GetMoveNoiseRadius(true, false, 0.1f), 0f), "Stationary player emits 0m noise");
            Assert(Near(VCLStealthRules.GetMoveNoiseRadius(true, false, 1.5f), 1.8f), "Crouching emits 1.8m noise");
            Assert(Near(VCLStealthRules.GetMoveNoiseRadius(false, false, 2.2f), 4.5f), "Walking emits 4.5m noise");
            Assert(Near(VCLStealthRules.GetMoveNoiseRadius(false, true, 4.0f), 11.0f), "Sprinting emits 11.0m noise");
            Assert(Near(VCLStealthRules.LockPryNoise, 16.0f) && Near(VCLStealthRules.MotorbikeAlarmNoise, 22.0f),
                "LockPryNoise=16m and MotorbikeAlarmNoise=22m");
            Assert(Near(VCLStealthRules.SiphonNoise, 7.5f), "SiphonNoise=7.5m");

            // 6. Zombie noise hearing, AlertLevel, and high-priority distraction override
            var z1 = new VCLZombieBrain(maxHp: 85f, staggerThreshold: 45f);
            Assert(Near(z1.BiteDamage, 28f), "Zombie BiteDamage escalated to 28 for vertical slice challenge");
            float beerRadius = VCLWeaponCatalog.GetItem(VCLItemId.LonBia).NoiseRadius;
            Assert(Near(beerRadius, 14f), "LonBia noise radius is 14m");
            Assert(!z1.OnHearNoise(10, 0, beerRadius, 18f) && z1.State == VCLZombieState.Idle,
                "Zombie ignores noise beyond radius");
            Assert(z1.OnHearNoise(10, 0, beerRadius, 9.5f) && z1.State == VCLZombieState.Investigate && z1.AlertLevel >= 0.5f,
                "Zombie investigates LonBia noise within 14m and raises AlertLevel");
            z1.OnVisualCheck(true, 6.0f);
            Assert(z1.State == VCLZombieState.Chase && Near(z1.AlertLevel, 1.0f),
                "Visual contact switches zombie to Chase at max AlertLevel");
            Assert(z1.OnHearNoise(-4.5f, 6.2f, VCLStealthRules.MotorbikeAlarmNoise, 12f, highPriority: true, distanceToPlayer: 6.0f)
                && z1.State == VCLZombieState.Investigate && z1.IsHighPriorityTarget,
                "High-priority motorbike alarm redirects chasing zombie >2.8m away");
            z1.OnVisualCheck(true, 5.5f);
            Assert(z1.State == VCLZombieState.Investigate,
                "High-priority alarm buys stealth window against mid-range sight");
            z1.OnVisualCheck(true, 2.2f);
            Assert(z1.State == VCLZombieState.Chase,
                "Getting within 3.2m breaks distraction window and resumes Chase");

            // 7. Zombie vision scaling under blackout + flashlight
            Assert(VCLZombieBrain.ComputeVisionRange(true, false) < VCLZombieBrain.ComputeVisionRange(true, true),
                "Blackout hides player unless flashlight hits target");

            // 8. Melee combat stagger + downed + lore bite rule
            var inv2 = new VCLInventoryState();
            inv2.AddWeapon(VCLWeaponId.ChaoGang, true);
            var h1 = z1.ReceiveMeleeHit(VCLWeaponCatalog.GetWeapon(VCLWeaponId.ChaoGang), inv2);
            Assert(h1.TriggeredStagger && z1.State == VCLZombieState.Staggered && Near(z1.Hp, 49f),
                "ChaoGang hit staggers zombie and deals 36 dmg (noise 9m)");
            z1.Tick(2.0f);
            Assert(z1.State == VCLZombieState.Chase, "Zombie recovers from stagger into Chase");
            inv2.AddWeapon(VCLWeaponId.XaBeng, true);
            var h2 = z1.ReceiveMeleeHit(VCLWeaponCatalog.GetWeapon(VCLWeaponId.XaBeng), inv2);
            var h3 = z1.ReceiveMeleeHit(VCLWeaponCatalog.GetWeapon(VCLWeaponId.XaBeng), inv2);
            Assert((h2.BecameDowned || h3.BecameDowned) && z1.State == VCLZombieState.Downed,
                "XaBeng downs zombie cleanly");
            Assert(VCLZombieBrain.IsBiteFatalByLore(true) && !VCLZombieBrain.IsBiteFatalByLore(false),
                "Room 0405 lore rule: deep bite is fatal");

            // 9. Shelter Beat 1 (0603 Day 1): Balcony/PC/TV + Tap + Fridge
            var st = new VCLChapterOneStateMachine();
            Assert(st.CurrentBeat == VCLChapter1Beat.C1_A01_Home0603Day1 && !st.RequiresBlackout,
                "Chapter 1 starts at C1_A01 with power ON");
            st.RecordInteraction("BalconyLook");
            st.RecordInteraction("Tap");
            Assert(st.CurrentBeat == VCLChapter1Beat.C1_A01_Home0603Day1 && st.WatchedNews && st.StoredWater,
                "Still C1_A01 until Fridge rations checked");
            st.RecordInteraction("Fridge");
            Assert(st.CurrentBeat == VCLChapter1Beat.C1_A02_BaSauNight2 && st.RequiresBlackout && st.ActiveChoice == null,
                "Fridge completes Beat 1 -> Night 2 blackout (peephole required before choice)");

            // 10. Shelter Beat 2: Mandatory peephole inspection -> Bà Sáu [1] consequence
            st.RecordInteraction("ApartmentDoor");
            Assert(st.ActiveChoice == null && !st.CheckedPeephole,
                "Door blocked from opening Bà Sáu choice until Peephole0603 inspected");
            st.RecordInteraction("Peephole0603");
            Assert(st.CheckedPeephole && st.ActiveChoice != null,
                "Peephole0603 reveals zombie silhouette and opens [1]/[2] choice");
            Assert(st.ChooseOption(0) && st.GaveFlashlightToBaSau && st.HasB1Key
                && Near(st.StartingBatteryPercent, 55f) && st.CurrentBeat == VCLChapter1Beat.C1_A03_ReadyToLeave,
                "Option [1] trades battery (55%) for ChiaKhoaKhoB1 and unlocks Beat 3");

            // 11. Shelter Beat 3: Tactical loadout gate (Keys + Primary Weapon required)
            st.RecordInteraction("ApartmentDoor");
            Assert(st.CurrentBeat == VCLChapter1Beat.C1_A03_ReadyToLeave && !st.CanLeaveApartment,
                "Cannot leave 0603 without Keys and Primary Weapon");
            st.RecordInteraction("Keys");
            Assert(!st.CanLeaveApartment, "Still cannot leave 0603 with Keys alone");
            st.RecordInteraction("CastIronPan");
            Assert(st.CanLeaveApartment, "Keys + CastIronPan unlocks leaving 0603");

            // 12. Full progression through F6 -> Stairwell -> Room 0405 -> Logical Basement B1 Fuel Sequence
            st.RecordInteraction("ApartmentDoor");
            Assert(st.CurrentBeat == VCLChapter1Beat.C1_B01_Floor6Hallway, "Opening 0603 door enters F6 hallway");
            st.EnterZone("stair_a");
            Assert(st.CurrentBeat == VCLChapter1Beat.C1_C03_StairwellBlackout, "Entering Stair A enters blackout beat");
            st.RecordInteraction("IronStairDoor");
            Assert(st.ChoseNoisyIronDoor, "Noisy iron stair door flag recorded");
            st.EnterZone("room_0405");
            Assert(st.CurrentBeat == VCLChapter1Beat.C1_C04B_Room0405Tragedy, "Entering 0405 triggers tragedy beat");
            st.EnterZone("basement_b1");
            Assert(st.CurrentBeat == VCLChapter1Beat.C1_D01_BasementH08 && st.SkippedRoom0405Warning && st.JournalNotes.Count > 0,
                "Entering B1 without defeating 0405 zombie avoids soft-lock and logs warning");
            st.RecordZombieDefeated("0405");
            Assert(st.Room0405ZombieDown && st.MetVictim0405, "Defeating 0405 zombie (even after B1 entry) triggers victim warning");
            st.EnterZone("basement_b1");
            Assert(st.CurrentBeat == VCLChapter1Beat.C1_D01_BasementH08, "Basement B1 beat stays active after 0405 warning");

            // Logical fuel loop: cannot open generator room before checking H08
            st.RecordInteraction("GeneratorDoorB1");
            Assert(!st.OpenedGeneratorRoom, "Cannot open generator room before checking H08 empty tank");
            st.RecordInteraction("HeroBikeH08");
            Assert(st.CheckedHeroBikeH08 && !st.RefueledHeroBike, "HeroBikeH08 reveals empty tank");
            st.RecordInteraction("SiphonBike1");
            Assert(st.SiphonedCount == 0, "Cannot siphon bikes without hose & jerrycan from generator room");
            st.RecordInteraction("GeneratorDoorB1");
            Assert(st.OpenedGeneratorRoom && !st.HasSiphonKit, "Opening generator room does not auto-grant siphon kit");
            st.RecordInteraction("SiphonBike1");
            Assert(st.SiphonedCount == 0, "Cannot siphon bikes before picking up SiphonKit");
            st.RecordInteraction("SiphonKit");
            Assert(st.HasSiphonKit, "Picking up SiphonKit inside generator room grants hose & 5L jerrycan");
            st.RecordInteraction("MotorbikeAlarm");
            Assert(st.HornTriggered && st.CurrentBeat == VCLChapter1Beat.C1_D01_BasementH08,
                "Motorbike alarm distracts zombies without prematurely leaving Basement B1");
            st.RecordInteraction("SiphonBike1");
            st.RecordInteraction("SiphonBike1"); // duplicate check
            Assert(st.SiphonedCount == 1, "Siphoning same bike twice only counts once");
            st.RecordInteraction("HeroBikeH08");
            Assert(!st.RefueledHeroBike, "Cannot refuel H08 with only 1/2 bikes siphoned");
            st.RecordInteraction("SiphonBike2");
            Assert(st.SiphonedCount == 2, "Second abandoned bike fills 5L jerrycan (2/2)");
            st.RecordInteraction("BasementExitRamp");
            Assert(!st.EscapedBasement, "Cannot escape exit ramp before refueling H08");
            st.RecordInteraction("HeroBikeH08");
            Assert(st.RefueledHeroBike, "H08 refueled once 2/2 bikes siphoned");

            // 13. Checkpoint JSON roundtrip mid-Basement preserves fuel & consequence flags
            var cp = st.SaveCheckpoint();
            var json = JsonSerializer.Serialize(cp, new JsonSerializerOptions { IncludeFields = true });
            var loaded = JsonSerializer.Deserialize<VCLCheckpointData>(json, new JsonSerializerOptions { IncludeFields = true });
            var st2 = new VCLChapterOneStateMachine();
            st2.LoadCheckpoint(loaded);
            Assert(st2.CurrentBeat == VCLChapter1Beat.C1_D01_BasementH08 && st2.HasB1Key && st2.SiphonedCount == 2
                && st2.RefueledHeroBike && Near(st2.StartingBatteryPercent, 55f),
                "Checkpoint JSON roundtrip preserves Bà Sáu key, battery, siphon count, and refuel flag");

            st.RecordInteraction("BasementExitRamp");
            Assert(st.EscapedBasement && st.CurrentBeat == VCLChapter1Beat.C1_D03_GasStation304,
                "Escaping Basement B1 ramp advances to logical gas station beat (tanker/diesel gen)");
            st.RecordInteraction("GasDieselTanker");
            Assert(st.GasFilled && st.CurrentBeat == VCLChapter1Beat.C1_D08_CaiRangBridge,
                "Tanker fuel unlocks Cai Rang bridge finale");
            st.EnterZone("cai_rang_checkpoint");
            Assert(st.CurrentBeat == VCLChapter1Beat.Completed && st.BridgeCleared,
                "Clearing Cai Rang checkpoint completes Chapter 1");

            // 14. Alternate Bà Sáu branch (keep flashlight = 100% battery, no B1 key)
            var stAlt = new VCLChapterOneStateMachine();
            stAlt.RecordInteraction("Television");
            stAlt.RecordInteraction("Tap");
            stAlt.RecordInteraction("Fridge");
            stAlt.RecordInteraction("Peephole0603");
            Assert(stAlt.ChooseOption(1) && !stAlt.GaveFlashlightToBaSau && !stAlt.HasB1Key
                && Near(stAlt.StartingBatteryPercent, 100f) && stAlt.BaSauResolved,
                "Alternate branch keeps 100% flashlight battery with NO B1 key (noisy pry path)");

            // 14b. Apartment environmental dialogues + Floor 3 zombie-flooded Stair A -> Stair B detour + Floor 1 lobby
            var stDetour = new VCLChapterOneStateMachine();
            stDetour.PendingLines.Clear();
            stDetour.RecordInteraction("PhotoFrame");
            stDetour.RecordInteraction("Door0601Note");
            stDetour.RecordInteraction("Door0602Locked");
            stDetour.RecordInteraction("Floor5Breaker");
            Assert(stDetour.PendingLines.Count >= 4 && stDetour.JournalNotes.Count >= 2,
                "Apartment/F6/F5 environmental interactions queue Vietnamese dialogues and journal notes");

            stDetour.RecordInteraction("Computer");
            stDetour.RecordInteraction("Tap");
            stDetour.RecordInteraction("Fridge");
            stDetour.RecordInteraction("Peephole0603");
            stDetour.ChooseOption(0);
            stDetour.RecordInteraction("Keys");
            stDetour.RecordInteraction("DaoBep");
            stDetour.RecordInteraction("ApartmentDoor");
            stDetour.EnterZone("stair_a");
            stDetour.EnterZone("room_0405");
            stDetour.RecordZombieDefeated("0405");
            stDetour.EnterZone("floor3_blocked");
            Assert(stDetour.Floor3StairABlocked && !stDetour.Floor3StairBUnlocked
                && stDetour.CurrentObjective.Contains("Thang B"),
                "Floor 3 zombie-flooded barricade switches objective to Stair B detour");
            stDetour.RecordInteraction("Floor3FireCabinet");
            stDetour.RecordInteraction("StairBDoor03");
            Assert(stDetour.Floor3StairBUnlocked && stDetour.CurrentObjective.Contains("Thang bộ B"),
                "Unlocking StairBDoor03 updates objective to descend Stair B to B1");
            stDetour.EnterZone("floor1_lobby");
            Assert(stDetour.Floor1LobbyChecked, "Floor 1 lobby overrun zone recorded");

            var cpDetour = stDetour.SaveCheckpoint();
            var jsonDetour = JsonSerializer.Serialize(cpDetour, new JsonSerializerOptions { IncludeFields = true });
            var loadedDetour = JsonSerializer.Deserialize<VCLCheckpointData>(jsonDetour, new JsonSerializerOptions { IncludeFields = true });
            var stDetour2 = new VCLChapterOneStateMachine();
            stDetour2.LoadCheckpoint(loadedDetour);
            Assert(stDetour2.Floor3StairABlocked && stDetour2.Floor3StairBUnlocked && stDetour2.Floor1LobbyChecked,
                "Checkpoint JSON roundtrip preserves Floor 3 detour and Floor 1 lobby flags");

            // 15. Modular expanded M1 suites
            CombatAndWeaponTests.Run();
            StoryRegressionTests.Run();
            SaveAndJsonTests.Run();
            AudioAndKeybindTests.Run();
            HudAndNetworkTests.Run();
            SurvivalUpgradeTests.Run();

            Console.WriteLine($"\nTOTAL: {passed} PASSED, {failed} FAILED");
            return failed == 0 ? 0 : 1;
        }
    }
}
