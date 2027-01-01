using System;
using System.Collections.Generic;
using VungCachLy.Core;

namespace VCLTests
{
    static class AudioAndKeybindTests
    {
        public static void Run()
        {
            // 1. VCLAudioCatalog: 45 canonical unique events & all 4 leaf buses populated
            Program.Assert(VCLAudioCatalog.Events.Count == 45, "VCLAudioCatalog contains exactly 45 canonical event IDs");
            Program.Assert(VCLAudioCatalog.GetByBus(VCLAudioBus.Ambience).Count == 6, "Ambience bus has 6 events");
            Program.Assert(VCLAudioCatalog.GetByBus(VCLAudioBus.Music).Count == 2, "Music bus has 2 events");
            Program.Assert(VCLAudioCatalog.GetByBus(VCLAudioBus.Voice).Count == 6, "Voice bus has 6 events");
            Program.Assert(VCLAudioCatalog.GetByBus(VCLAudioBus.SFX).Count == 31, "SFX bus has 31 events");

            bool specsValid = true;
            foreach (var kv in VCLAudioCatalog.Events)
            {
                var sp = kv.Value;
                if (sp.Id != kv.Key || sp.DefaultVolume < 0f || sp.DefaultVolume > 1f
                    || sp.CooldownSeconds < 0f || sp.MaxDistance < 0f || string.IsNullOrEmpty(sp.DefaultClipPath))
                {
                    specsValid = false;
                }
            }
            Program.Assert(specsValid, "All 45 audio specs have valid volume, cooldown, distance, and clip path");
            Program.Assert(VCLAudioCatalog.HasEvent("alarm_siren") && !VCLAudioCatalog.HasEvent("missing_event"),
                "HasEvent distinguishes known vs unknown IDs");

            // 2. Footstep surface routing (6 surfaces + VN tags + fallback)
            Program.Assert(VCLAudioCatalog.GetFootstepEventId("wood") == VCLAudioCatalog.FootstepWood
                && VCLAudioCatalog.GetFootstepEventId("Sàn gỗ") == VCLAudioCatalog.FootstepWood,
                "Footstep maps English/Vietnamese wood tags");
            Program.Assert(VCLAudioCatalog.GetFootstepEventId("Gạch bông") == VCLAudioCatalog.FootstepTile
                && VCLAudioCatalog.GetFootstepEventId("porcelain") == VCLAudioCatalog.FootstepTile,
                "Footstep maps gạch bông / porcelain tags");
            Program.Assert(VCLAudioCatalog.GetFootstepEventId("Ban công Terrazzo") == VCLAudioCatalog.FootstepTerrazzo,
                "Footstep maps terrazzo tag");
            Program.Assert(VCLAudioCatalog.GetFootstepEventId("Vũng nước B1") == VCLAudioCatalog.FootstepPuddle,
                "Footstep maps Vietnamese puddle tag");
            Program.Assert(VCLAudioCatalog.GetFootstepEventId("Cầu thang thép") == VCLAudioCatalog.FootstepMetal,
                "Footstep maps Vietnamese metal/stair tag");
            Program.Assert(VCLAudioCatalog.GetFootstepEventId("unknown_floor") == VCLAudioCatalog.FootstepConcrete,
                "Footstep falls back to concrete for unknown tags");

            // 3. Volume math & cooldown gating
            Program.Assert(Program.Near(VCLAudioCatalog.ComputeEffectiveVolume(0.8f, 0.5f, 0.5f, 1.0f), 0.2f),
                "ComputeEffectiveVolume multiplies master*bus*default*scale");
            Program.Assert(Program.Near(VCLAudioCatalog.ComputeEffectiveVolume(2f, 2f, 1f, 3f), 1.0f)
                && Program.Near(VCLAudioCatalog.ComputeEffectiveVolume(float.NaN, 1f, 1f), 0f),
                "ComputeEffectiveVolume clamps to [0,1] and returns 0 on NaN");

            var lastPlayed = new Dictionary<string, double>();
            Program.Assert(VCLAudioCatalog.TryConsumeCooldown(VCLAudioCatalog.BaSauKnock, 10.0, lastPlayed),
                "Cooldown allows initial play");
            Program.Assert(!VCLAudioCatalog.TryConsumeCooldown(VCLAudioCatalog.BaSauKnock, 10.3, lastPlayed),
                "Cooldown blocks rapid replay before 0.8s");
            Program.Assert(VCLAudioCatalog.TryConsumeCooldown(VCLAudioCatalog.BaSauKnock, 11.0, lastPlayed),
                "Cooldown allows replay after interval");
            Program.Assert(VCLAudioCatalog.TryConsumeCooldown(VCLAudioCatalog.BaSauKnock, 0.5, lastPlayed),
                "Cooldown recovers cleanly on clock reset (now < last)");

            // 4. VCLKeybinds: 26 actions, preserved defaults, 0 conflicts (context isolation)
            Program.Assert(Enum.GetValues(typeof(VCLAction)).Length == 26, "VCLAction enum has exactly 26 actions");
            var kb = VCLKeybinds.CreateDefaults();
            Program.Assert(kb.FindConflicts().Count == 0,
                "Default keybinds have zero conflicts (DialogueChoice 1/2 isolated from Gameplay Slot1/2)");
            Program.Assert(kb.Matches(VCLAction.Interact, "e")
                && kb.Matches(VCLAction.Melee, "lmb")
                && kb.Matches(VCLAction.Melee, "F")
                && kb.Matches(VCLAction.Flashlight, "L")
                && kb.Matches(VCLAction.Flashlight, "T")
                && kb.Matches(VCLAction.Crouch, "ctrl")
                && kb.Matches(VCLAction.Pause, "esc")
                && kb.Matches(VCLAction.Slot1, "digit1")
                && kb.Matches(VCLAction.Choice1, "1"),
                "Default keybinds preserve legacy controls and normalize aliases");

            // 5. Rebind conflict blocking, empty key rejection, swap, reset
            Program.Assert(!kb.TryRebind(VCLAction.Heal, "   ", false, out _), "TryRebind rejects empty/whitespace key");
            Program.Assert(!kb.TryRebind(VCLAction.Heal, "E", false, out var conflicts)
                && conflicts.Count > 0 && kb.GetPrimaryKey(VCLAction.Heal) == "H",
                "TryRebind blocks conflicting Gameplay key without mutating binding");
            Program.Assert(kb.TryRebind(VCLAction.Choice1, "3", false, out _),
                "Rebinding DialogueChoice Choice1 to 3 does not conflict with Gameplay Slot3");
            kb.ResetAction(VCLAction.Choice1);
            Program.Assert(kb.GetPrimaryKey(VCLAction.Choice1) == "1", "ResetAction restores Choice1 to 1");

            Program.Assert(kb.SwapIfConflicting(VCLAction.Heal, "E", false)
                && kb.GetPrimaryKey(VCLAction.Heal) == "E"
                && kb.GetPrimaryKey(VCLAction.Interact) == "H"
                && kb.FindConflicts().Count == 0,
                "SwapIfConflicting exchanges keys cleanly with 0 remaining conflicts");

            // 6. JSON roundtrip + partial merge + version rejection
            string kbJson = kb.ToJson();
            Program.Assert(VCLKeybinds.TryFromJson(kbJson, out var kb2, out var kbErr) && kbErr == null
                && kb2.GetPrimaryKey(VCLAction.Heal) == "E" && kb2.GetPrimaryKey(VCLAction.Interact) == "H",
                "VCLKeybinds JSON roundtrip preserves rebound keys");
            var kbMerged = VCLKeybinds.FromJson("{\"version\":1,\"bindings\":{\"Drink\":{\"primary\":\"k\"}}}");
            Program.Assert(kbMerged.GetPrimaryKey(VCLAction.Drink) == "K" && kbMerged.GetPrimaryKey(VCLAction.Interact) == "E",
                "VCLKeybinds partial JSON merges onto defaults");
            Program.Assert(!VCLKeybinds.TryFromJson("{\"version\":9}", out _, out _),
                "VCLKeybinds rejects unsupported version");
        }
    }
}
