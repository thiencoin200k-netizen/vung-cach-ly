using System;
using System.Collections.Generic;
using System.Text.Json;
using VungCachLy.Core;

namespace VungCachLy.E2E
{
    internal static class ScenariosCore
    {
        static bool Near(float a, float b, float eps = 0.001f)
        {
            return Math.Abs(a - b) <= eps;
        }

        public static void RunAll(SimCollector col)
        {
            RunPlaythrough(col, true, "sim.story_playthrough_accept");
            RunPlaythrough(col, false, "sim.story_playthrough_refuse");
            RunB1AntiSoftLock(col);
            RunExplicitSiphonKitStep(col);
            RunCheckpointRoundtrip(col);
            RunWeaponDurabilityExhaustion(col);
            RunConsumablesCapAndUsage(col);
            RunStealthVisionAndDistraction(col);
            RunZombieAlertAndDecay(col);
            RunCharacterSpecs(col);
        }

        static void RunPlaythrough(SimCollector col, bool acceptBaSau, string checkId)
        {
            var st = new VCLChapterOneStateMachine();
            var errs = new List<string>();

            // Beat 1: Day 1 prep
            st.RecordInteraction("Computer");
            st.RecordInteraction("Tap");
            st.RecordInteraction("Fridge");
            if (st.CurrentBeat != VCLChapter1Beat.C1_A02_BaSauNight2)
                errs.Add("Did not reach A02 after News/Tap/Fridge: " + st.CurrentBeat);
            if (!st.RequiresBlackout)
                errs.Add("RequiresBlackout should be true in A02");

            // Beat 2: Night 2 blackout + mandatory peephole before Bà Sáu choice
            st.RecordInteraction("ApartmentDoor");
            if (st.ActiveChoice != null)
                errs.Add("ApartmentDoor opened Bà Sáu choice before Peephole0603");
            st.RecordInteraction("Peephole0603");
            if (st.ActiveChoice == null)
                errs.Add("Peephole0603 did not present Bà Sáu choice");
            else
            {
                bool chose = st.ChooseOption(acceptBaSau ? 0 : 1);
                if (!chose) errs.Add("ChooseOption failed");
            }
            if (st.CurrentBeat != VCLChapter1Beat.C1_A03_ReadyToLeave)
                errs.Add("Did not advance to A03: " + st.CurrentBeat);
            if (acceptBaSau)
            {
                if (!st.HasB1Key || !st.GaveFlashlightToBaSau || !Near(st.StartingBatteryPercent, 55f))
                    errs.Add("Accept branch mismatch: key=" + st.HasB1Key + ", gave=" + st.GaveFlashlightToBaSau + ", bat=" + st.StartingBatteryPercent);
            }
            else
            {
                if (st.HasB1Key || st.GaveFlashlightToBaSau || !Near(st.StartingBatteryPercent, 100f))
                    errs.Add("Refuse branch mismatch: key=" + st.HasB1Key + ", gave=" + st.GaveFlashlightToBaSau + ", bat=" + st.StartingBatteryPercent);
            }

            // Beat 3: Loadout
            st.RecordInteraction("Keys");
            st.RecordInteraction(acceptBaSau ? "Knife" : "CastIronPan");
            if (!st.CanLeaveApartment)
                errs.Add("CanLeaveApartment should be true after Key+Weapon");
            st.RecordInteraction("ApartmentDoor");
            if (st.CurrentBeat != VCLChapter1Beat.C1_B01_Floor6Hallway)
                errs.Add("Did not enter B01 hallway: " + st.CurrentBeat);

            // Stairwell -> Room 0405 -> B1
            st.EnterZone("hallway_floor6");
            st.EnterZone("stair_a");
            if (st.CurrentBeat != VCLChapter1Beat.C1_C03_StairwellBlackout)
                errs.Add("Did not reach StairwellBlackout: " + st.CurrentBeat);
            st.EnterZone("room_0405");
            if (st.CurrentBeat != VCLChapter1Beat.C1_C04B_Room0405Tragedy)
                errs.Add("Did not reach Room0405Tragedy: " + st.CurrentBeat);
            st.RecordZombieDefeated("0405");
            st.EnterZone("basement_b1");
            if (st.CurrentBeat != VCLChapter1Beat.C1_D01_BasementH08)
                errs.Add("Did not reach BasementH08: " + st.CurrentBeat);

            // Basement B1 fuel sequence
            st.RecordInteraction("HeroBikeH08");
            st.RecordInteraction("GeneratorDoorB1");
            if (!st.OpenedGeneratorRoom)
                errs.Add("GeneratorDoorB1 did not open");
            if (!st.HasSiphonKit)
                st.RecordInteraction("SiphonKit");
            if (!st.HasSiphonKit)
                errs.Add("HasSiphonKit remained false even after SiphonKit interaction");

            st.RecordInteraction("SiphonBike1");
            st.RecordInteraction("SiphonBike1"); // duplicate safety
            if (st.SiphonedCount != 1)
                errs.Add("Duplicate SiphonBike1 inflated SiphonedCount=" + st.SiphonedCount);
            st.RecordInteraction("SiphonBike2");
            if (st.SiphonedCount != 2)
                errs.Add("Expected SiphonedCount=2, got " + st.SiphonedCount);

            st.RecordInteraction("HeroBikeH08");
            if (!st.RefueledHeroBike)
                errs.Add("HeroBikeH08 did not refuel after 2 siphons");

            st.RecordInteraction("BasementExitRamp");
            if (!st.EscapedBasement || st.CurrentBeat != VCLChapter1Beat.C1_D03_GasStation304)
                errs.Add("BasementExitRamp did not reach GasStation304: " + st.CurrentBeat);

            st.RecordInteraction("GasPump");
            if (st.CurrentBeat != VCLChapter1Beat.C1_D08_CaiRangBridge)
                errs.Add("GasPump did not reach CaiRangBridge: " + st.CurrentBeat);

            st.EnterZone("cai_rang_checkpoint");
            if (st.CurrentBeat != VCLChapter1Beat.Completed)
                errs.Add("cai_rang_checkpoint did not reach Completed: " + st.CurrentBeat);

            string label = acceptBaSau ? "Bà Sáu Accept" : "Bà Sáu Refuse";
            col.Check(errs.Count == 0, checkId,
                "Full Chapter 1 playthrough (" + label + ") reached Completed cleanly",
                "Playthrough (" + label + ") failed",
                string.Join("; ", errs));
        }

        static VCLChapterOneStateMachine AdvanceToRoom0405()
        {
            var st = new VCLChapterOneStateMachine();
            st.RecordInteraction("Computer");
            st.RecordInteraction("Tap");
            st.RecordInteraction("Fridge");
            st.RecordInteraction("Peephole0603");
            st.ChooseOption(0);
            st.RecordInteraction("Keys");
            st.RecordInteraction("Knife");
            st.RecordInteraction("ApartmentDoor");
            st.EnterZone("hallway_floor6");
            st.EnterZone("stair_a");
            st.EnterZone("room_0405");
            return st;
        }

        static void RunB1AntiSoftLock(SimCollector col)
        {
            var st = AdvanceToRoom0405();
            // Intentionally skip defeating zombie "0405" (MetVictim0405 == false)
            if (st.MetVictim0405)
            {
                col.Fail("sim.b1_anti_softlock", "Precondition invalid: MetVictim0405 already true");
                return;
            }
            st.EnterZone("basement_b1");
            bool ok = st.CurrentBeat == VCLChapter1Beat.C1_D01_BasementH08;
            col.Check(ok,
                "sim.b1_anti_softlock",
                "Entering basement_b1 without MetVictim0405 advances cleanly to C1_D01_BasementH08 (no soft-lock)",
                "SOFT-LOCK: entering basement_b1 without defeating zombie 0405 stuck at " + st.CurrentBeat,
                "MetVictim0405=" + st.MetVictim0405 + ", beat=" + st.CurrentBeat);
        }

        static void RunExplicitSiphonKitStep(SimCollector col)
        {
            var st = AdvanceToRoom0405();
            st.RecordZombieDefeated("0405");
            st.EnterZone("basement_b1");
            st.RecordInteraction("HeroBikeH08");
            st.RecordInteraction("GeneratorDoorB1");

            if (!st.OpenedGeneratorRoom)
            {
                col.Fail("sim.siphonkit_explicit", "GeneratorDoorB1 failed to open after HeroBikeH08");
                return;
            }
            if (st.HasSiphonKit)
            {
                col.Fail("sim.siphonkit_explicit",
                    "GeneratorDoorB1 auto-granted HasSiphonKit=true, making explicit SiphonKit interaction unreachable/dead code",
                    "OpenedGeneratorRoom=true, HasSiphonKit=true before RecordInteraction(\"SiphonKit\")");
                return;
            }
            st.RecordInteraction("SiphonKit");
            col.Check(st.HasSiphonKit,
                "sim.siphonkit_explicit",
                "SiphonKit step is reachable: GeneratorDoorB1 opens room, explicit SiphonKit sets HasSiphonKit=true",
                "SiphonKit interaction failed to set HasSiphonKit=true");
        }

        static void RunCheckpointRoundtrip(SimCollector col)
        {
            var opts = new JsonSerializerOptions { IncludeFields = true };
            var errs = new List<string>();
            var warnings = new List<string>();

            // Snapshot A01 partial
            var a01 = new VCLChapterOneStateMachine();
            a01.RecordInteraction("Computer");
            VerifyRoundtrip(a01, opts, "A01", errs);

            // Snapshot A02 choice active
            var a02 = new VCLChapterOneStateMachine();
            a02.RecordInteraction("Computer");
            a02.RecordInteraction("Tap");
            a02.RecordInteraction("Fridge");
            a02.RecordInteraction("Peephole0603");
            var a02Restored = VerifyRoundtrip(a02, opts, "A02", errs);
            // Check re-trigger dialogue edge case after reload
            while (a02Restored.PendingLines.Count > 0) a02Restored.PendingLines.Dequeue();
            a02Restored.RecordInteraction("Peephole0603");
            if (a02Restored.PendingLines.Count > 0)
                warnings.Add("A02 reload re-enqueued dialogue on repeated Peephole0603 (firedDialogue not persisted)");

            // Snapshot A03 Accept & Refuse
            var a03Acc = new VCLChapterOneStateMachine();
            a03Acc.RecordInteraction("Computer");
            a03Acc.RecordInteraction("Tap");
            a03Acc.RecordInteraction("Fridge");
            a03Acc.RecordInteraction("Peephole0603");
            a03Acc.ChooseOption(0);
            var a03AccR = VerifyRoundtrip(a03Acc, opts, "A03_Accept", errs);
            if (!Near(a03AccR.StartingBatteryPercent, 55f) || !a03AccR.HasB1Key)
                errs.Add("A03_Accept lost branch state after JSON roundtrip");

            var a03Ref = new VCLChapterOneStateMachine();
            a03Ref.RecordInteraction("Computer");
            a03Ref.RecordInteraction("Tap");
            a03Ref.RecordInteraction("Fridge");
            a03Ref.RecordInteraction("Peephole0603");
            a03Ref.ChooseOption(1);
            var a03RefR = VerifyRoundtrip(a03Ref, opts, "A03_Refuse", errs);
            if (!Near(a03RefR.StartingBatteryPercent, 100f) || a03RefR.HasB1Key)
                errs.Add("A03_Refuse lost branch state after JSON roundtrip");

            // Snapshot D01 mid-siphon
            var d01 = AdvanceToRoom0405();
            d01.RecordZombieDefeated("0405");
            d01.EnterZone("basement_b1");
            d01.RecordInteraction("HeroBikeH08");
            d01.RecordInteraction("GeneratorDoorB1");
            if (!d01.HasSiphonKit) d01.RecordInteraction("SiphonKit");
            d01.RecordInteraction("SiphonBike1");
            var d01R = VerifyRoundtrip(d01, opts, "D01_MidSiphon", errs);
            if (d01R.SiphonedCount != 1 || d01R.RefueledHeroBike)
                errs.Add("D01_MidSiphon lost SiphonedCount=1");

            // Snapshot D02 refueled
            d01.RecordInteraction("SiphonBike2");
            d01.RecordInteraction("HeroBikeH08");
            var d02R = VerifyRoundtrip(d01, opts, "D02_Refueled", errs);
            if (!d02R.RefueledHeroBike || d02R.SiphonedCount != 2)
                errs.Add("D02_Refueled lost RefueledHeroBike=true");

            if (errs.Count > 0)
                col.Fail("sim.checkpoint_roundtrip", "Checkpoint JSON roundtrip failed across story beats", string.Join("; ", errs));
            else if (warnings.Count > 0)
                col.Warn("sim.checkpoint_roundtrip", "Checkpoint JSON roundtrip preserved all fields (minor dialogue edge case)", string.Join("; ", warnings));
            else
                col.Pass("sim.checkpoint_roundtrip", "All 6 checkpoint roundtrips (A01, A02, A03×2, D01, D02) preserved exact state");
        }

        static VCLChapterOneStateMachine VerifyRoundtrip(VCLChapterOneStateMachine src, JsonSerializerOptions opts, string tag, List<string> errs)
        {
            string json = JsonSerializer.Serialize(src.SaveCheckpoint(), opts);
            var data = JsonSerializer.Deserialize<VCLCheckpointData>(json, opts);
            var dst = new VCLChapterOneStateMachine();
            dst.LoadCheckpoint(data);
            if (dst.CurrentBeat != src.CurrentBeat) errs.Add(tag + ": beat mismatch");
            if (dst.WatchedNews != src.WatchedNews) errs.Add(tag + ": WatchedNews mismatch");
            if (dst.StoredWater != src.StoredWater) errs.Add(tag + ": StoredWater mismatch");
            if (dst.CheckedFridge != src.CheckedFridge) errs.Add(tag + ": CheckedFridge mismatch");
            if (dst.CheckedPeephole != src.CheckedPeephole) errs.Add(tag + ": CheckedPeephole mismatch");
            if (dst.GaveFlashlightToBaSau != src.GaveFlashlightToBaSau) errs.Add(tag + ": GaveFlashlight mismatch");
            if (dst.HasB1Key != src.HasB1Key) errs.Add(tag + ": HasB1Key mismatch");
            if (!Near(dst.StartingBatteryPercent, src.StartingBatteryPercent)) errs.Add(tag + ": StartingBatteryPercent mismatch");
            if (dst.SiphonedCount != src.SiphonedCount) errs.Add(tag + ": SiphonedCount mismatch");
            if (dst.RefueledHeroBike != src.RefueledHeroBike) errs.Add(tag + ": RefueledHeroBike mismatch");
            return dst;
        }

        static void RunWeaponDurabilityExhaustion(SimCollector col)
        {
            var expected = new Dictionary<VCLWeaponId, int>
            {
                { VCLWeaponId.TayKhong, 0 },
                { VCLWeaponId.DaoBep, 25 },
                { VCLWeaponId.ChaoGang, 40 },
                { VCLWeaponId.CayLauNha, 18 },
                { VCLWeaponId.XaBeng, 60 },
                { VCLWeaponId.BinhPCCC, 30 },
            };
            var errs = new List<string>();
            foreach (var kv in expected)
            {
                var spec = VCLWeaponCatalog.GetWeapon(kv.Key);
                if (spec.MaxDurability != kv.Value)
                    errs.Add(kv.Key + ": MaxDurability=" + spec.MaxDurability + " != " + kv.Value);
                var inv = new VCLInventoryState();
                if (kv.Key == VCLWeaponId.TayKhong)
                {
                    if (!spec.IsUnbreakable) errs.Add("TayKhong must be unbreakable");
                    bool broke = false;
                    for (int i = 0; i < 100; i++)
                    {
                        if (inv.ConsumeWeaponDurability(1)) { broke = true; break; }
                    }
                    if (broke || inv.EquippedWeapon != VCLWeaponId.TayKhong)
                        errs.Add("TayKhong broke unexpectedly");
                }
                else
                {
                    inv.AddWeapon(kv.Key, true);
                    int hits = 0;
                    bool broke = false;
                    for (int i = 0; i < kv.Value + 5; i++)
                    {
                        hits++;
                        if (inv.ConsumeWeaponDurability(1)) { broke = true; break; }
                    }
                    if (!broke || hits != kv.Value)
                        errs.Add(kv.Key + ": broke=" + broke + " at hit " + hits + " (expected " + kv.Value + ")");
                    if (inv.EquippedWeapon != VCLWeaponId.TayKhong)
                        errs.Add(kv.Key + ": did not fall back to TayKhong after break");
                    if (inv.HasWeapon(kv.Key))
                        errs.Add(kv.Key + ": broken weapon still in inventory");
                }
            }
            // SwapPrimaryWeapon should not stack duplicate primaries
            var swapInv = new VCLInventoryState();
            swapInv.SwapPrimaryWeapon(VCLWeaponId.DaoBep);
            swapInv.SwapPrimaryWeapon(VCLWeaponId.ChaoGang);
            if (swapInv.HasWeapon(VCLWeaponId.DaoBep) || !swapInv.HasWeapon(VCLWeaponId.ChaoGang) || swapInv.EquippedWeapon != VCLWeaponId.ChaoGang)
                errs.Add("SwapPrimaryWeapon failed to replace DaoBep with ChaoGang");

            col.Check(errs.Count == 0, "sim.weapons_durability",
                "All 6 weapons matched durability specs, broke cleanly back to TayKhong, and swapped properly",
                "Weapon durability/swap defects",
                string.Join("; ", errs));
        }

        static void RunConsumablesCapAndUsage(SimCollector col)
        {
            var errs = new List<string>();
            if (VCLInventoryState.MaxLoadoutConsumables != 3)
                errs.Add("MaxLoadoutConsumables=" + VCLInventoryState.MaxLoadoutConsumables + " != 3");

            var inv = new VCLInventoryState();
            if (inv.ConsumableCount() != 0) errs.Add("Fresh inventory ConsumableCount != 0");
            if (!inv.TryAddLoadoutConsumable(VCLItemId.HopSoCuu)) errs.Add("1st consumable rejected");
            if (!inv.TryAddLoadoutConsumable(VCLItemId.NuocUong)) errs.Add("2nd consumable rejected");
            if (inv.ConsumableCount() != 2) errs.Add("Expected 2 consumables");
            if (!inv.TryAddLoadoutConsumable(VCLItemId.PinDuPhong)) errs.Add("3rd consumable rejected");
            if (inv.ConsumableCount() != 3) errs.Add("Expected 3 consumables");
            if (inv.TryAddLoadoutConsumable(VCLItemId.HopSoCuu)) errs.Add("4th consumable exceeded cap 3");
            if (inv.ConsumableCount() != 3) errs.Add("ConsumableCount exceeded 3");

            // Non-consumables bypass cap
            if (!inv.AddItem(VCLItemId.LonBia, 6)) errs.Add("LonBia (distraction) blocked by consumable cap");
            if (inv.AddItem(VCLItemId.LonBia, 1)) errs.Add("LonBia exceeded MaxStack=6");
            if (!inv.AddItem(VCLItemId.ChiaKhoaKhoB1, 1)) errs.Add("KeyItem blocked by consumable cap");

            // UseHealing BVA
            float hp = 100f;
            if (inv.UseHealing(ref hp, 100f)) errs.Add("UseHealing consumed at full HP");
            if (inv.GetItemCount(VCLItemId.HopSoCuu) != 1) errs.Add("UseHealing altered count at full HP");
            hp = 80f;
            if (!inv.UseHealing(ref hp, 100f) || !Near(hp, 100f)) errs.Add("UseHealing partial clamp failed: hp=" + hp);
            if (inv.UseHealing(ref hp, 100f)) errs.Add("UseHealing succeeded on empty HopSoCuu");
            inv.AddItem(VCLItemId.HopSoCuu, 1);
            hp = 0f;
            if (!inv.UseHealing(ref hp, 100f) || !Near(hp, 45f)) errs.Add("UseHealing from 0 failed: hp=" + hp);

            // UseWater BVA
            float stam = 110f;
            if (inv.UseWater(ref stam, 110f)) errs.Add("UseWater consumed at full stamina");
            stam = 90f;
            if (!inv.UseWater(ref stam, 110f) || !Near(stam, 110f)) errs.Add("UseWater partial clamp failed: stam=" + stam);
            if (inv.UseWater(ref stam, 110f)) errs.Add("UseWater succeeded on empty NuocUong");
            inv.AddItem(VCLItemId.NuocUong, 1);
            stam = 0f;
            if (!inv.UseWater(ref stam, 110f) || !Near(stam, 50f)) errs.Add("UseWater from 0 failed: stam=" + stam);

            col.Check(errs.Count == 0, "sim.consumables_bva",
                "Consumable cap (0/2/3/4), stack limits, UseHealing & UseWater BVA all passed",
                "Consumable/healing/water BVA failure",
                string.Join("; ", errs));
        }

        static void RunStealthVisionAndDistraction(SimCollector col)
        {
            var errs = new List<string>();
            // Speed noise BVA: 0.24 vs 0.25
            if (!Near(VCLStealthRules.GetMoveNoiseRadius(false, false, 0.24f), 0f))
                errs.Add("planarSpeed 0.24 should produce 0 noise");
            if (!Near(VCLStealthRules.GetMoveNoiseRadius(true, false, 0.25f), VCLStealthRules.CrouchNoise))
                errs.Add("crouch @0.25 mismatch");
            if (!Near(VCLStealthRules.GetMoveNoiseRadius(false, false, 0.25f), VCLStealthRules.WalkNoise))
                errs.Add("walk @0.25 mismatch");
            if (!Near(VCLStealthRules.GetMoveNoiseRadius(false, true, 0.25f), VCLStealthRules.SprintNoise))
                errs.Add("sprint @0.25 mismatch");

            if (!(VCLStealthRules.CrouchNoise < VCLStealthRules.WalkNoise
                && VCLStealthRules.WalkNoise < VCLStealthRules.SprintNoise
                && VCLStealthRules.SprintNoise < VCLStealthRules.BeerCanNoise
                && VCLStealthRules.BeerCanNoise < VCLStealthRules.LockPryNoise
                && VCLStealthRules.LockPryNoise < VCLStealthRules.MotorbikeAlarmNoise))
                errs.Add("Noise radius ordering broken");

            // Pairwise vision matrix (blackout/lit x flashlight/dark)
            if (!Near(VCLZombieBrain.ComputeVisionRange(true, true), 11.5f)) errs.Add("Vision blackout+light != 11.5");
            if (!Near(VCLZombieBrain.ComputeVisionRange(true, false), 3.2f)) errs.Add("Vision blackout+dark != 3.2");
            if (!Near(VCLZombieBrain.ComputeVisionRange(false, true), 12.5f)) errs.Add("Vision lit+light != 12.5");
            if (!Near(VCLZombieBrain.ComputeVisionRange(false, false), 8.5f)) errs.Add("Vision lit+dark != 8.5");

            // Distraction priority BVA: Chase override requires distToPlayer > 2.8; visual ignore requires > 3.2
            var z1 = new VCLZombieBrain();
            z1.OnVisualCheck(true, 4.0f); // Chase
            z1.OnHearNoise(10f, 10f, VCLStealthRules.BeerCanNoise, 5.0f, true, 2.8f);
            if (z1.State != VCLZombieState.Chase)
                errs.Add("Beer can at distToPlayer=2.8 should NOT pull zombie off Chase");
            z1.OnHearNoise(10f, 10f, VCLStealthRules.BeerCanNoise, 5.0f, true, 2.81f);
            if (z1.State != VCLZombieState.Investigate)
                errs.Add("Beer can at distToPlayer=2.81 SHOULD pull zombie to Investigate");

            // Visual check during highPriority Investigate: 3.21 stays Investigate, 3.2 snaps to Chase
            z1.OnVisualCheck(true, 3.21f);
            if (z1.State != VCLZombieState.Investigate)
                errs.Add("Distracted zombie at dist=3.21 should stay on high-priority Investigate");
            z1.OnVisualCheck(true, 3.2f);
            if (z1.State != VCLZombieState.Chase)
                errs.Add("Distracted zombie at dist=3.2 should re-acquire Chase");

            col.Check(errs.Count == 0, "sim.stealth_vision_distraction",
                "Noise BVA (0.24/0.25), 2×2 vision matrix, and LonBia distraction priority windows (2.8/3.2) passed",
                "Stealth/vision/distraction failure",
                string.Join("; ", errs));
        }

        static void RunZombieAlertAndDecay(SimCollector col)
        {
            // 1. Alert state reachability
            var za = new VCLZombieBrain();
            bool sawAlert = false;
            za.OnHearNoise(2f, 2f, 8f, 3f, false, 5f);
            if (za.State == VCLZombieState.Alert) sawAlert = true;
            for (int i = 0; i < 120; i++)
            {
                za.Tick(0.1f);
                if (za.State == VCLZombieState.Alert) sawAlert = true;
            }
            za.OnVisualCheck(true, 5f);
            if (za.State == VCLZombieState.Alert) sawAlert = true;
            for (int i = 0; i < 120; i++)
            {
                za.Tick(0.1f);
                if (za.State == VCLZombieState.Alert) sawAlert = true;
            }
            col.Check(sawAlert,
                "sim.zombie_alert_reachable",
                "VCLZombieState.Alert is reachable during zombie AI lifecycle",
                "VCLZombieState.Alert is dead/unreachable in VCLZombieBrain",
                "Tested OnHearNoise + Tick(12s) + OnVisualCheck + Tick(12s); Alert never entered");

            // 2. Chase & Attack decay via Tick(dt) ALONE without OnVisualCheck(false)
            var zc = new VCLZombieBrain();
            zc.OnVisualCheck(true, 5.0f); // Chase
            for (int i = 0; i < 150; i++) zc.Tick(0.1f); // 15s
            var chaseAfter = zc.State;

            var zatk = new VCLZombieBrain();
            zatk.OnVisualCheck(true, 1.0f); // Attack
            for (int i = 0; i < 150; i++) zatk.Tick(0.1f); // 15s
            var atkAfter = zatk.State;

            bool decayed = (chaseAfter != VCLZombieState.Chase && atkAfter != VCLZombieState.Attack);
            col.Check(decayed,
                "sim.zombie_tick_decay",
                "Chase and Attack states decay cleanly via Tick(dt) alone without OnVisualCheck(false)",
                "Chase/Attack never decay in Tick(dt) when OnVisualCheck(false) is not called",
                "After 15s Tick(0.1f): Chase->" + chaseAfter + ", Attack->" + atkAfter);
        }

        static void RunCharacterSpecs(SimCollector col)
        {
            var th = VCLCharacterSpec.Thien;
            var my = VCLCharacterSpec.My;
            var errs = new List<string>();
            if (!Near(th.StandingHeight, 1.77f) || !Near(th.StandEyeOffset, 1.65f) || !Near(th.WalkSpeed, 2.3f) || !Near(th.RunSpeed, 4.5f) || !Near(th.HearingBonus, 1.0f))
                errs.Add("Thien spec drift");
            if (!Near(my.StandingHeight, 1.53f) || !Near(my.StandEyeOffset, 1.42f) || !Near(my.VisualScale, 0.865f) || !Near(my.WalkSpeed, 2.35f) || !Near(my.RunSpeed, 4.65f) || !Near(my.HearingBonus, 1.45f))
                errs.Add("My spec drift");
            if (VCLCharacterSpec.ForPlayerId(1) != th || VCLCharacterSpec.ForPlayerId(2) != my || VCLCharacterSpec.ForPlayerId(99) != th)
                errs.Add("ForPlayerId routing mismatch");

            col.Check(errs.Count == 0, "sim.character_specs",
                "Thiên (1.77m/eye 1.65m) and Mỹ (1.53m/eye 1.42m/hearing 1.45x) specs intact",
                "CharacterSpecs invariant mismatch",
                string.Join("; ", errs));
        }
    }
}
