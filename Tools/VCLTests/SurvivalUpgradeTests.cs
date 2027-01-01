using System;
using VungCachLy.Core;

namespace VCLTests
{
    static class SurvivalUpgradeTests
    {
        public static void Run()
        {
            // 1. VCLCraftingSystem (all 4 recipes success + insufficient ingredients)
            var inv = new VCLInventoryState();
            inv.AddItem(VCLItemId.VaiSach, 1);
            inv.AddItem(VCLItemId.ConYTe, 1);
            Program.Assert(VCLCraftingSystem.CanCraft(VCLCraftRecipeId.BangGac, inv),
                "Crafting allows BangGac with 1 VaiSach + 1 ConYTe");
            Program.Assert(VCLCraftingSystem.TryCraft(VCLCraftRecipeId.BangGac, inv, out string fb1)
                && inv.GetItemCount(VCLItemId.BangGac) == 1 && inv.GetItemCount(VCLItemId.VaiSach) == 0 && !string.IsNullOrEmpty(fb1),
                "Crafting BangGac consumes ingredients and yields 1 BangGac");
            Program.Assert(!VCLCraftingSystem.CanCraft(VCLCraftRecipeId.BangGac, inv)
                && !VCLCraftingSystem.TryCraft(VCLCraftRecipeId.BangGac, inv, out _),
                "Crafting BangGac rejects when ingredients are missing");

            inv.AddItem(VCLItemId.ChaiRong, 1);
            inv.AddItem(VCLItemId.VaiSach, 1);
            Program.Assert(VCLCraftingSystem.TryCraft(VCLCraftRecipeId.ChaiThuyTinh, inv, out _)
                && inv.GetItemCount(VCLItemId.ChaiThuyTinh) == 1,
                "Crafting ChaiThuyTinh succeeds");

            inv.AddItem(VCLItemId.SatVun, 2);
            inv.AddItem(VCLItemId.BangKeo, 1);
            Program.Assert(VCLCraftingSystem.TryCraft(VCLCraftRecipeId.SuaVuKhi, inv, out _)
                && inv.GetItemCount(VCLItemId.SuaVuKhi) == 1,
                "Crafting SuaVuKhi succeeds");

            inv.AddItem(VCLItemId.SatVun, 1);
            inv.AddItem(VCLItemId.ConYTe, 1);
            inv.AddItem(VCLItemId.BangKeo, 1);
            Program.Assert(VCLCraftingSystem.TryCraft(VCLCraftRecipeId.PinGhep, inv, out _)
                && inv.GetItemCount(VCLItemId.PinGhep) == 1,
                "Crafting PinGhep succeeds");

            // 2. VCLInfectedProfile archetypes, VCLStealthRules constants & VCLZombieBrain melee strike types
            var walker = VCLInfectedProfile.ForArchetype(VCLInfectedArchetype.Walker);
            var runner = VCLInfectedProfile.ForArchetype(VCLInfectedArchetype.Runner);
            var brute = VCLInfectedProfile.ForArchetype(VCLInfectedArchetype.WorkerBrute);
            var stalker = VCLInfectedProfile.ForArchetype(VCLInfectedArchetype.Stalker);
            Program.Assert(walker.MaxHp > 0f && runner.ChaseSpeedMult > walker.ChaseSpeedMult && brute.MaxHp > walker.MaxHp && stalker.VisionMult > walker.VisionMult,
                "Infected archetypes have distinct speed/HP/vision profiles");
            Program.Assert(Program.Near(VCLStealthRules.GlassBottleNoise, 18f),
                "GlassBottleNoise equals 18m");
            Program.Assert(Program.Near(VCLStealthRules.CoverVisionMultiplier, 0.40f),
                "CoverVisionMultiplier equals 0.40");

            var knife = VCLWeaponCatalog.GetWeapon(VCLWeaponId.DaoBep);
            var attackerInv = new VCLInventoryState();
            attackerInv.AddWeapon(VCLWeaponId.DaoBep, equipNow: true);
            var lightHit = new VCLZombieBrain().ReceiveMeleeHit(knife, attackerInv, VCLMeleeStrikeType.Light);
            var heavyHit = new VCLZombieBrain().ReceiveMeleeHit(knife, attackerInv, VCLMeleeStrikeType.Heavy);
            var shoveHit = new VCLZombieBrain().ReceiveMeleeHit(knife, attackerInv, VCLMeleeStrikeType.Shove);
            var stealthHit = new VCLZombieBrain().ReceiveMeleeHit(knife, attackerInv, VCLMeleeStrikeType.StealthBackstab);
            Program.Assert(stealthHit.DamageApplied > heavyHit.DamageApplied
                && heavyHit.DamageApplied > lightHit.DamageApplied
                && lightHit.DamageApplied > shoveHit.DamageApplied,
                "Melee strike types scale damage properly (StealthBackstab > Heavy > Light > Shove)");

            // 3. Story Floor 5 fuse puzzle & 6 lore collectibles + checkpoint roundtrip
            var st = new VCLChapterOneStateMachine();
            st.RecordInteraction("Floor5SpareFuse");
            Program.Assert(st.HasFloor5Fuse && !st.Floor5PowerRestored,
                "Floor 5 spare fuse pickup sets HasFloor5Fuse");
            st.RecordInteraction("Floor5Breaker");
            Program.Assert(st.Floor5PowerRestored,
                "Floor 5 breaker restores Floor 5 emergency power");
            Program.Assert(VCLChapterOneStateMachine.TotalLoreCount == 6,
                "Story defines TotalLoreCount == 6");
            st.RecordInteraction("Lore_0603Notice");
            st.RecordInteraction("Lore_0601Msg");
            st.RecordInteraction("Lore_0405Diary");
            st.RecordInteraction("Lore_F3Order");
            st.RecordInteraction("Lore_B1Card");
            st.RecordInteraction("Lore_0603Notice");
            Program.Assert(st.CollectedLore.Count == 6,
                "RecordInteraction deduplicates and stores all 6 lore entries");

            var cp = st.SaveCheckpoint();
            var st2 = new VCLChapterOneStateMachine();
            st2.LoadCheckpoint(cp);
            Program.Assert(st2.HasFloor5Fuse && st2.Floor5PowerRestored && st2.CollectedLore.Count == 6,
                "Checkpoint preserves Floor 5 fuse/power and 6 lore entries");

            // 4. VCLSaveState roundtrip & clamping for new fields
            var save = new VCLSaveState
            {
                player = new VCLPlayerSaveData { isBleeding = true },
                companion = new VCLCompanionSaveData { active = true, companionOrder = 2 },
                story = cp
            };
            string json = save.ToJson();
            bool parsed = VCLSaveState.TryFromJson(json, out var loaded, out string err);
            Program.Assert(parsed && string.IsNullOrEmpty(err)
                && loaded.player.isBleeding
                && loaded.companion.companionOrder == 2
                && loaded.story.hasFloor5Fuse
                && loaded.story.floor5PowerRestored
                && loaded.story.collectedLore.Count == 6,
                "VCLSaveState JSON roundtrip preserves bleeding, companionOrder, Floor 5 fuse, and lore");

            loaded.companion.companionOrder = 99;
            loaded.ValidateAndClamp();
            Program.Assert(loaded.companion.companionOrder == 0,
                "VCLSaveState ValidateAndClamp clamps invalid companionOrder to 0");

            // 5. Companion order enum & Ending Rank bonus with lore + Floor 5 power
            Program.Assert(Enum.IsDefined(typeof(VCLCompanionOrder), VCLCompanionOrder.FollowClose)
                && Enum.IsDefined(typeof(VCLCompanionOrder), VCLCompanionOrder.HoldStealth)
                && Enum.IsDefined(typeof(VCLCompanionOrder), VCLCompanionOrder.CoverAndAlert),
                "VCLCompanionOrder defines FollowClose, HoldStealth, CoverAndAlert");

            var baseStats = new VCLEndingStats
            {
                ElapsedSeconds = 720f,
                DamageTaken = 65f,
                TimesDowned = 0,
                ZombiesBypassed = 3,
                LoreCollected = 0,
                LoreTotal = 6,
                Floor5PowerRestored = false
            };
            var bonusStats = new VCLEndingStats
            {
                ElapsedSeconds = 720f,
                DamageTaken = 65f,
                TimesDowned = 0,
                ZombiesBypassed = 3,
                LoreCollected = 6,
                LoreTotal = 6,
                Floor5PowerRestored = true
            };
            string[] rankOrder = { "C", "B", "A", "S" };
            int baseIdx = Array.IndexOf(rankOrder, baseStats.ComputeRank());
            int bonusIdx = Array.IndexOf(rankOrder, bonusStats.ComputeRank());
            Program.Assert(baseIdx >= 0 && bonusIdx > baseIdx,
                "Ending stats rank improves from " + baseStats.ComputeRank() + " to " + bonusStats.ComputeRank() + " with 6/6 lore + Floor 5 power bonus");
        }
    }
}
