using System.Text.Json;
using VungCachLy.Core;

namespace VCLTests
{
    static class StoryRegressionTests
    {
        static VCLChapterOneStateMachine AdvanceToStairwell(bool giveFlashlight)
        {
            var s = new VCLChapterOneStateMachine();
            s.RecordInteraction("Computer");
            s.RecordInteraction("Tap");
            s.RecordInteraction("Fridge");
            s.RecordInteraction("Peephole0603");
            s.ChooseOption(giveFlashlight ? 0 : 1);
            s.RecordInteraction("Keys");
            s.RecordInteraction("DaoBep");
            s.RecordInteraction("ApartmentDoor");
            s.EnterZone("stair_a");
            return s;
        }

        public static void Run()
        {
            // 1. 0603 lockout preserved (cannot jump directly to B1 from A01..B01)
            var s0 = new VCLChapterOneStateMachine();
            s0.EnterZone("basement_b1");
            Program.Assert(s0.CurrentBeat == VCLChapter1Beat.C1_A01_Home0603Day1,
                "Cannot jump straight to Basement B1 from Day 1 in 0603");
            Program.Assert(!s0.ChooseOption(0), "ChooseOption returns false when no active choice");

            // 2. Skip room_0405 straight from C1_C03_StairwellBlackout -> B1 warning + journal note
            var sSkip = AdvanceToStairwell(giveFlashlight: true);
            Program.Assert(sSkip.CurrentBeat == VCLChapter1Beat.C1_C03_StairwellBlackout,
                "Setup reaches C1_C03_StairwellBlackout");
            sSkip.EnterZone("basement_b1");
            Program.Assert(sSkip.CurrentBeat == VCLChapter1Beat.C1_D01_BasementH08
                && sSkip.SkippedRoom0405Warning && !sSkip.MetVictim0405 && sSkip.JournalNotes.Count == 1,
                "Skipping Room 0405 from stairwell enters B1 with SkippedRoom0405Warning and journal note");

            // 3. Backtrack kill 0405 after skipping still logs lore journal note
            sSkip.RecordZombieDefeated("0405");
            Program.Assert(sSkip.Room0405ZombieDown && sSkip.MetVictim0405 && sSkip.JournalNotes.Count == 2,
                "Backtracking to defeat 0405 zombie after B1 entry records lore journal note");

            // 4. Silent GeneratorDoorB1 leaves HasSiphonKit == false and exposes all 6 B1 objectives
            Program.Assert(sSkip.CurrentObjective.Contains("H08"), "B1 objective stage 1 references H08");
            sSkip.RecordInteraction("SiphonKit");
            Program.Assert(!sSkip.HasSiphonKit, "SiphonKit blocked before GeneratorDoorB1 is opened");
            sSkip.RecordInteraction("HeroBikeH08");
            Program.Assert(sSkip.CurrentObjective.Contains("im lặng"), "B1 objective stage 2 reflects silent B1 key");
            sSkip.RecordInteraction("GeneratorDoorB1");
            Program.Assert(sSkip.OpenedGeneratorRoom && !sSkip.HasSiphonKit,
                "Silent GeneratorDoorB1 leaves HasSiphonKit false until picked up");
            Program.Assert(sSkip.CurrentObjective.Contains("ống hút xăng"), "B1 objective stage 3 asks to pick up siphon kit");
            sSkip.RecordInteraction("SiphonKit");
            sSkip.RecordInteraction("SiphonKit"); // idempotent
            Program.Assert(sSkip.HasSiphonKit && sSkip.JournalNotes.Count == 4,
                "SiphonKit pickup is idempotent and records single journal note");
            Program.Assert(sSkip.CurrentObjective.Contains("0/2"), "B1 objective stage 4 shows 0/2 siphoned bikes");
            sSkip.RecordInteraction("SiphonBike1");
            sSkip.RecordInteraction("SiphonBike2");
            Program.Assert(sSkip.CurrentObjective.Contains("đổ xăng"), "B1 objective stage 5 prompts refueling H08");
            sSkip.RecordInteraction("HeroBikeH08");
            Program.Assert(sSkip.CurrentObjective.Contains("LỐI RA XE"), "B1 objective stage 6 prompts Exit Ramp");

            // 5. Loud GeneratorDoorB1 (no B1 key) also leaves HasSiphonKit == false and logs loud note
            var sLoud = AdvanceToStairwell(giveFlashlight: false);
            sLoud.EnterZone("room_0405");
            sLoud.EnterZone("basement_b1");
            sLoud.RecordInteraction("HeroBikeH08");
            Program.Assert(sLoud.CurrentObjective.Contains("16 m"), "Loud path B1 objective warns about 16m pry noise");
            sLoud.RecordInteraction("GeneratorDoorB1");
            Program.Assert(sLoud.OpenedGeneratorRoom && !sLoud.HasSiphonKit
                && sLoud.JournalNotes.Exists(n => n.Contains("16 m")),
                "Loud GeneratorDoorB1 leaves HasSiphonKit false and logs 16m noise journal note");

            // 6. Checkpoint JSON roundtrip preserves skippedRoom0405Warning + journalNotes
            var cp = sSkip.SaveCheckpoint();
            var opts = new JsonSerializerOptions { IncludeFields = true };
            var roundtrip = JsonSerializer.Deserialize<VCLCheckpointData>(JsonSerializer.Serialize(cp, opts), opts);
            var sLoaded = new VCLChapterOneStateMachine();
            sLoaded.LoadCheckpoint(roundtrip);
            Program.Assert(sLoaded.SkippedRoom0405Warning && sLoaded.JournalNotes.Count == sSkip.JournalNotes.Count,
                "Checkpoint roundtrip preserves skippedRoom0405Warning and journalNotes");

            // 7. LoadCheckpoint(null) & beat clamping & null journalNotes backward compatibility
            sLoaded.LoadCheckpoint(null);
            Program.Assert(sLoaded.CurrentBeat == VCLChapter1Beat.C1_D01_BasementH08, "LoadCheckpoint(null) is a safe no-op");
            sLoaded.LoadCheckpoint(new VCLCheckpointData { beat = 999, journalNotes = null, startingBatteryPercent = float.NaN });
            Program.Assert(sLoaded.CurrentBeat == VCLChapter1Beat.Completed
                && sLoaded.JournalNotes.Count == 0 && Program.Near(sLoaded.StartingBatteryPercent, 100f),
                "LoadCheckpoint clamps beat, handles null journalNotes, and guards NaN battery");
        }
    }
}
