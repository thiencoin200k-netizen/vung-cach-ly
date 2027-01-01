using System.Collections.Generic;
using VungCachLy.Core;

namespace VCLTests
{
    static class CombatAndWeaponTests
    {
        public static void Run()
        {
            // CharacterSpec fallback
            var fallback = VCLCharacterSpec.ForPlayerId(99);
            Program.Assert(fallback == VCLCharacterSpec.Thien, "CharacterSpec.ForPlayerId unknown defaults to Thiên");
            Program.Assert(VCLCharacterSpec.My.MaxHp == 95f && VCLCharacterSpec.My.MaxStamina == 110f, "Mỹ stats preserved (95 HP, 110 stamina)");

            // Catalog counts preserved (Chapter 1 melee-only contract)
            Program.Assert(VCLWeaponCatalog.Weapons.Count == 6, "Weapons catalog keeps exactly 6 melee weapons");
            Program.Assert(VCLWeaponCatalog.Items.Count == 20, "Items catalog keeps 20 items (11 core + 5 crafting mats + 4 crafted)");
            Program.Assert(VCLWeaponCatalog.GetItem(VCLItemId.PinDuPhong).DisplayName.Contains("+55%"),
                "PinDuPhong display label updated to (+55%)");

            // Firearm spec optional & gated OFF in Chapter 1
            Program.Assert(!VCLFirearmSpec.ChapterOneFirearmsEnabled, "ChapterOneFirearmsEnabled constant is false");
            Program.Assert(!VCLWeaponCatalog.TryGetFirearm(VCLFirearmId.Pistol9mm, false, out var gatedPistol) && gatedPistol == null,
                "TryGetFirearm blocks Pistol9mm in Chapter 1 when allowChapterOneDisabled=false");
            Program.Assert(!VCLWeaponCatalog.TryGetFirearm(VCLFirearmId.Shotgun12G, false, out var gatedShotgun) && gatedShotgun == null,
                "TryGetFirearm blocks Shotgun12G in Chapter 1 when allowChapterOneDisabled=false");
            Program.Assert(VCLWeaponCatalog.TryGetFirearm(VCLFirearmId.Pistol9mm, true, out var extPistol)
                && extPistol != null && !extPistol.IsEnabledInChapterOne && extPistol.MagazineSize == 12,
                "TryGetFirearm exposes Pistol9mm metadata when explicitly allowed");

            // AddItem / ConsumeItem / MaxStack
            var inv = new VCLInventoryState();
            Program.Assert(!inv.AddItem(VCLItemId.LonBia, 0) && !inv.AddItem(VCLItemId.LonBia, -2),
                "AddItem rejects zero/negative amounts");
            Program.Assert(inv.AddItem(VCLItemId.LonBia, 10) && inv.GetItemCount(VCLItemId.LonBia) == 6,
                "AddItem clamps LonBia to MaxStack=6");
            Program.Assert(!inv.AddItem(VCLItemId.LonBia, 1), "AddItem returns false when already at MaxStack");
            Program.Assert(!inv.ConsumeItem(VCLItemId.LonBia, 7) && inv.GetItemCount(VCLItemId.LonBia) == 6,
                "ConsumeItem rejects amount exceeding count without mutating");
            Program.Assert(inv.ConsumeItem(VCLItemId.LonBia, 6) && !inv.HasItem(VCLItemId.LonBia),
                "ConsumeItem removes key when reaching zero");

            // Full-bar UseHealing / UseWater no-op
            inv.AddItem(VCLItemId.HopSoCuu, 1);
            inv.AddItem(VCLItemId.NuocUong, 1);
            float fullHp = 100f, fullStam = 100f;
            Program.Assert(!inv.UseHealing(ref fullHp, 100f) && inv.GetItemCount(VCLItemId.HopSoCuu) == 1,
                "UseHealing does not consume HopSoCuu when HP is full");
            Program.Assert(!inv.UseWater(ref fullStam, 100f) && inv.GetItemCount(VCLItemId.NuocUong) == 1,
                "UseWater does not consume NuocUong when stamina is full");

            // UseBattery priority (PinDuPhong -> DenPinDuPhong), clamping [0,1], no-op at full/NaN/negative
            var batInv = new VCLInventoryState();
            batInv.AddItem(VCLItemId.PinDuPhong, 1);
            batInv.AddItem(VCLItemId.DenPinDuPhong, 1);
            float b = 1.0f;
            Program.Assert(!batInv.UseBattery(ref b) && batInv.GetItemCount(VCLItemId.PinDuPhong) == 1,
                "UseBattery does not consume when battery >= 1.0");
            float bNan = float.NaN;
            Program.Assert(!batInv.UseBattery(ref bNan) && batInv.GetItemCount(VCLItemId.PinDuPhong) == 1,
                "UseBattery rejects NaN battery without consuming");
            float bHalf = 0.2f;
            Program.Assert(!batInv.UseBattery(ref bHalf, -0.3f) && !batInv.UseBattery(ref bHalf, 0f)
                && batInv.GetItemCount(VCLItemId.PinDuPhong) == 1,
                "UseBattery rejects zero/negative restore without consuming");
            Program.Assert(batInv.UseBattery(ref bHalf) && Program.Near(bHalf, 0.75f)
                && !batInv.HasItem(VCLItemId.PinDuPhong) && batInv.HasItem(VCLItemId.DenPinDuPhong),
                "UseBattery consumes PinDuPhong before DenPinDuPhong and adds 0.55");
            float bHigh = 0.8f;
            Program.Assert(batInv.UseBattery(ref bHigh) && Program.Near(bHigh, 1.0f)
                && !batInv.HasItem(VCLItemId.DenPinDuPhong),
                "UseBattery falls back to DenPinDuPhong and clamps to 1.0");
            batInv.AddItem(VCLItemId.PinDuPhong, 1);
            float bNeg = -0.25f;
            Program.Assert(batInv.UseBattery(ref bNeg) && Program.Near(bNeg, 0.55f),
                "UseBattery treats negative battery as 0.0 before restoring");
            Program.Assert(!batInv.UseBattery(ref bNeg), "UseBattery returns false when no battery items remain");

            // Inventory snapshot roundtrip & clamping
            var snapInv = new VCLInventoryState();
            snapInv.AddWeapon(VCLWeaponId.XaBeng, true);
            snapInv.ConsumeWeaponDurability(12);
            snapInv.AddItem(VCLItemId.HopSoCuu, 2);
            snapInv.AddItem(VCLItemId.ChiaKhoaKhoB1, 1);
            var wSnap = snapInv.SnapshotWeaponDurabilities();
            var iSnap = snapInv.SnapshotItemCounts();
            snapInv.ConsumeWeaponDurability(10); // mutate original after snapshot
            var restoredInv = new VCLInventoryState();
            restoredInv.RestoreSnapshot(VCLWeaponId.XaBeng, wSnap, iSnap);
            Program.Assert(restoredInv.EquippedWeapon == VCLWeaponId.XaBeng
                && restoredInv.GetDurability(VCLWeaponId.XaBeng) == 48
                && restoredInv.GetItemCount(VCLItemId.HopSoCuu) == 2
                && restoredInv.HasItem(VCLItemId.ChiaKhoaKhoB1),
                "Inventory snapshot roundtrip isolates copies and restores state");
            restoredInv.RestoreSnapshot(VCLWeaponId.BinhPCCC,
                new Dictionary<VCLWeaponId, int> { [VCLWeaponId.DaoBep] = 999 },
                new Dictionary<VCLItemId, int> { [VCLItemId.LonBia] = 999 });
            Program.Assert(restoredInv.EquippedWeapon == VCLWeaponId.TayKhong
                && restoredInv.GetDurability(VCLWeaponId.DaoBep) == 25
                && restoredInv.GetItemCount(VCLItemId.LonBia) == 6,
                "Inventory RestoreSnapshot clamps durabilities/stacks and falls back unowned equipped weapon");

            // Zombie Chase/Attack -> Alert -> Investigate/Idle decay without OnVisualCheck(false)
            var z = new VCLZombieBrain(maxHp: 100f, staggerThreshold: 50f);
            z.OnVisualCheck(true, 4.0f);
            Program.Assert(z.State == VCLZombieState.Chase && Program.Near(z.StateTimer, VCLZombieBrain.ChaseLossDuration),
                "Visual contact enters Chase with ChaseLossDuration");
            z.Tick(VCLZombieBrain.ChaseLossDuration + 0.1f);
            Program.Assert(z.State == VCLZombieState.Alert && Program.Near(z.StateTimer, VCLZombieBrain.AlertDuration),
                "Chase timer expiry transitions to Alert automatically in Tick");
            z.Tick(VCLZombieBrain.AlertDuration + 0.1f);
            Program.Assert(z.State == VCLZombieState.Idle,
                "Alert without noise target decays cleanly to Idle");

            // Attack -> Alert -> Investigate when noise target exists
            var zNoise = new VCLZombieBrain();
            zNoise.OnHearNoise(3f, 5f, 14f, 6f);
            zNoise.OnVisualCheck(true, 1.0f);
            Program.Assert(zNoise.State == VCLZombieState.Attack, "Close sight enters Attack");
            zNoise.Tick(VCLZombieBrain.ChaseLossDuration + 0.1f);
            Program.Assert(zNoise.State == VCLZombieState.Alert, "Attack loss transitions to Alert");
            zNoise.Tick(VCLZombieBrain.AlertDuration + 0.1f);
            Program.Assert(zNoise.State == VCLZombieState.Investigate && Program.Near(zNoise.StateTimer, VCLZombieBrain.PostAlertInvestigateDuration),
                "Alert with noise target transitions to Investigate");
            zNoise.Tick(VCLZombieBrain.PostAlertInvestigateDuration + 0.1f);
            Program.Assert(zNoise.State == VCLZombieState.Idle && !zNoise.HasNoiseTarget,
                "Post-alert Investigate decays to Idle and clears noise target");

            // Alert escalation & noise redirect & TriggerAlert
            var zAlert = new VCLZombieBrain();
            zAlert.TriggerAlert(2.0f, 0.8f);
            Program.Assert(zAlert.State == VCLZombieState.Alert && zAlert.AlertLevel >= 0.8f, "TriggerAlert enters Alert state");
            Program.Assert(zAlert.OnHearNoise(1f, 2f, 10f, 4f) && zAlert.State == VCLZombieState.Investigate,
                "Alert zombie redirects to Investigate on hearing noise");
            zAlert.TriggerAlert(2.0f, 0.7f);
            zAlert.OnVisualCheck(true, 5.0f);
            Program.Assert(zAlert.State == VCLZombieState.Chase, "Alert zombie escalates to Chase on visual contact");
            zAlert.TriggerAlert(2.0f, 0.5f); // should be no-op while chasing
            Program.Assert(zAlert.State == VCLZombieState.Chase, "TriggerAlert is ignored while zombie is chasing");

            // OnVisualCheck(false) when Chase timer expired triggers Alert
            var zVis = new VCLZombieBrain();
            zVis.OnVisualCheck(true, 5.0f);
            zVis.Tick(4.9f);
            zVis.OnVisualCheck(false, 8.0f);
            Program.Assert(zVis.State == VCLZombieState.Chase, "OnVisualCheck(false) keeps Chase before timer expiry");
            zVis.Tick(0.2f);
            Program.Assert(zVis.State == VCLZombieState.Alert, "OnVisualCheck(false)/Tick at expiry enters Alert");

            // StaggerAccum idle decay (even while Idle with AlertLevel > 0)
            var zStag = new VCLZombieBrain(maxHp: 200f, staggerThreshold: 50f);
            zStag.ReceiveMeleeHit(VCLWeaponCatalog.GetWeapon(VCLWeaponId.DaoBep), null); // +18 stagger
            Program.Assert(zStag.StaggerAccum > 0f && zStag.AlertLevel == 1f && !zStag.IsHighPriorityTarget,
                "Non-stagger melee hit raises StaggerAccum, sets AlertLevel=1, clears IsHighPriorityTarget");
            zStag.Tick(6.0f); // Chase -> Alert (and -60? wait clamped to 0)
            Program.Assert(Program.Near(zStag.StaggerAccum, 0f), "StaggerAccum decays outside Staggered state");
            zStag.RestoreSnapshot(VCLZombieState.Idle, 100f, alertLevel: 0.8f, staggerAccum: 25f);
            zStag.Tick(1.0f);
            Program.Assert(zStag.AlertLevel < 0.8f && Program.Near(zStag.StaggerAccum, 15f),
                "StaggerAccum decays simultaneously with Idle AlertLevel decay");

            // NaN / Infinity / negative guards
            Program.Assert(!VCLZombieBrain.EvaluateNoiseHeard(10f, -1f), "EvaluateNoiseHeard rejects negative distance");
            Program.Assert(!VCLZombieBrain.EvaluateNoiseHeard(float.NaN, 1f) && !VCLZombieBrain.EvaluateNoiseHeard(10f, float.PositiveInfinity),
                "EvaluateNoiseHeard rejects NaN and Infinity");
            float timerBefore = zStag.StateTimer;
            zStag.Tick(float.NaN);
            zStag.Tick(float.PositiveInfinity);
            zStag.Tick(-5f);
            Program.Assert(Program.Near(zStag.StateTimer, timerBefore) && zStag.State == VCLZombieState.Idle,
                "Tick ignores NaN, Infinity, and negative dt");

            // RestoreSnapshot clamping
            zStag.RestoreSnapshot(VCLZombieState.Chase, 999f, alertLevel: 5f, stateTimer: -3f, hasNoiseTarget: true, lastHeardX: float.NaN, lastHeardZ: 4f);
            Program.Assert(Program.Near(zStag.Hp, 200f) && Program.Near(zStag.AlertLevel, 1f)
                && Program.Near(zStag.StateTimer, 0f) && Program.Near(zStag.LastHeardX, 0f),
                "Zombie RestoreSnapshot clamps hp/alert/timers and resets non-finite coordinates");
            zStag.RestoreSnapshot(VCLZombieState.Chase, 0f, alertLevel: 1f);
            Program.Assert(zStag.State == VCLZombieState.Downed && !zStag.HasNoiseTarget,
                "Zombie RestoreSnapshot forces Downed when hp <= 0");
        }
    }
}
