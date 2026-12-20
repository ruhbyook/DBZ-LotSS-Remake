using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcNativeKiTrainingChecks
{
    private static string Domain(PcSession game)
    {
        var state = JsonNode.Parse(game.Save())!.AsObject();
        state.Remove("Content");
        state.Remove("NativeEffectAudioHistory");
        if (state["Story"]?["OptionalTraining"]?["KiExercise"] is JsonObject exercise)
            exercise.Remove("Native");
        return state.ToJsonString();
    }

    public static object Run(PcContent content, PcContent parent, PcAudioBank audio, string destination)
    {
        if (Directory.Exists(destination)) throw new IOException("Choose a fresh Ki presentation proof directory.");
        Directory.CreateDirectory(destination);
        var checks = 0;
        var futures = 0;
        var pictures = 0;
        var pcmSeeks = 0;
        var cases = new List<object>();
        var captures = new List<string>();
        void Check(bool value, string message)
        {
            checks++;
            if (!value) throw new InvalidDataException(message);
        }
        PcSession At(PcContent data, int current)
        {
            // Same declared generated venue/resource preparation as the
            // retained PcKiTrainingChecks. No human training save is loaded.
            var room = data.Data.Rooms.Single(room => room.Door == 128);
            var trainer = room.Npcs.Single(npc => npc.Id is 15 or 26 or 30);
            var game = PcSession.New(data, skipOpening: true);
            game.State.TestAssisted = true;
            game.State.StoryFlags.Clear();
            game.State.Map = room.ExteriorMap;
            game.State.Party = [PcFighter.Create(data.Data, 0, 0, 29),
                PcFighter.Create(data.Data, 1, 2, 29), PcFighter.Create(data.Data, 9, 1, 29)];
            game.State.Party[2].MaxKi = 154;
            game.State.Party[2].Ki = current;
            game.State.Zeni = 77;
            var chapter = room.ExteriorMap switch { 23 => 22, 25 => 24, _ => room.ExteriorMap };
            game.State.TrainingAllowance = new() { Map = chapter, Remaining = PcOptionalTrainingRules.Allowance(chapter) };
            game.EnterRoom(128);
            game.State.X = trainer.X;
            game.State.Y = trainer.Y + 8;
            game.State.Facing = 1;
            game.Talk();
            for (var index = 0; game.State.Dialogue?.Choice is null && index < 64; index++) game.AdvanceDialogue();
            game.ChooseDialogue(0);
            game.ChooseOptionalTraining(1);
            game.ChooseKiActor(2);
            return game;
        }
        foreach (var initialKi in new[] { 76, 154 })
        {
            var game = At(content, initialKi);
            var control = At(parent, initialKi);
            var allowance = game.State.TrainingAllowance!.Remaining;
            var initialTicks = game.State.Ticks;
            var attackSeed = game.State.AttackRandom;
            var defenseSeed = game.State.DefenseRandom;
            var visuals = new HashSet<int>();
            var sounds = new HashSet<int>();
            var chargeSamples = new HashSet<int>();
            var steps = 0;
            long sourceTicks = 0;
            var expectedFrameCounter = game.FrameCounter;
            var capturedCaptionGate = false;
            var capturedCharge150 = false;
            var nonzeroPcm = false;
            byte resultMeter = 0;
            Check(Domain(game) == Domain(control) && game.CanBeginNativeKiTraining,
                "The actual assisted public trainer entry has matching gameplay before presentation.");
            game.BeginNativeKiTraining();
            Check(Domain(game) == Domain(control), "Beginning the native scene changes only optional presentation state.");
            File.WriteAllText(Path.Combine(destination, $"ki-{initialKi}-entry.pcsave.json"), game.Save());

            while (game.NativeKiTrainingActive)
            {
                Check(++steps <= 10000, "The focused native exercise reaches its source caption and return boundaries.");
                var k = game.State.Story!.OptionalTraining!.KiExercise!;
                var saved = k.Native!;
                var gate = game.NativeKiTrainingGate;
                var confirm = gate is { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation } && (steps & 1) == 0;
                var a = k.Phase == PcKiExercisePhase.Charging ? k.Ticks < 50 && (k.Ticks & 1) == 0 : confirm;
                var b = k.Phase == PcKiExercisePhase.Charging && k.Ticks < 50 && (k.Ticks & 1) != 0;
                var memory = saved.Current.Memory;
                var visual = memory[0x14E4] | memory[0x14E5] << 8;
                var held = (byte)((a ? 1 : 0) | (b ? 2 : 0));
                var edges = held & ~saved.HeldButtons;
                var sourceClockBefore = memory[0x4F] | memory[0x50] << 8;
                var current = saved.Current;
                var referenceGraphics = new EffectBattleGraphicsResidency(current.Memory,
                    current.Vram, current.Cgram, current.Oam, current.VramControl,
                    current.VramAddress, current.HdmaEnable, current.OamPorts, current.Screens, current.Tiles);
                var clockReference = content.NativeBattleGraphics!.CreateKiTraining(referenceGraphics);
                clockReference.Advance((byte)((edges & 1) != 0 ? 0x80 : 0),
                    (byte)((edges & 2) != 0 ? 0x80 : 0), render: false);
                sourceTicks += unchecked((ushort)(clockReference.Memory.ReadWord(0x4F) - sourceClockBefore));
                expectedFrameCounter = (ushort)clockReference.Memory.ReadWord(0x51);
                var freshVisual = visuals.Add(visual);
                var chargeSample = k.Phase == PcKiExercisePhase.Charging &&
                    (k.Ticks is 1 or 49 or 150 or 299) && chargeSamples.Add(k.Ticks);
                var captureCharge = initialKi == 154 && !capturedCharge150 &&
                    k.Phase == PcKiExercisePhase.Charging && k.Ticks == 150;
                var captureGate = initialKi == 154 && !capturedCaptionGate &&
                    KiInstructionVisualsForChecks().Contains(visual) &&
                    gate is { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation };
                if (freshVisual || chargeSample || captureCharge || captureGate)
                {
                    var before = game.Save();
                    var picture = game.RenderNativeKiTraining();
                    if (captureCharge || captureGate)
                    {
                        var label = captureCharge ? "charging150" : "caption-gate";
                        var prefix = Path.Combine(destination, $"ki-{initialKi}-{label}");
                        File.WriteAllText(prefix + ".active.pcsave.json", before);
                        File.WriteAllBytes(prefix + ".arena.rgba", picture.Arena);
                        File.WriteAllBytes(prefix + ".caption.rgba", picture.Caption);
                        captures.Add(prefix);
                        capturedCharge150 |= captureCharge;
                        capturedCaptionGate |= captureGate;
                    }
                    var copy = PcSession.Restore(content, before);
                    var restored = copy.RenderNativeKiTraining();
                    Check(before == game.Save() && copy.Save() == before &&
                        picture.Arena.AsSpan().SequenceEqual(restored.Arena) &&
                        picture.Caption.AsSpan().SequenceEqual(restored.Caption),
                        "Native instruction, meter and receipt pictures restore without gameplay or sound writes.");
                    var mixer = new PcAudioMixer(audio) { Volume = 1 };
                    var restoredMixer = new PcAudioMixer(audio) { Volume = 1 };
                    var playback = new PcBattleAudioPlayback(audio, mixer);
                    playback.Synchronize(game);
                    new PcBattleAudioPlayback(audio, restoredMixer).Synchronize(copy);
                    var samples = new short[128];
                    var restoredSamples = new short[128];
                    mixer.Mix(samples);
                    restoredMixer.Mix(restoredSamples);
                    Check(samples.AsSpan().SequenceEqual(restoredSamples), "Saved source Ki PCM resumes at its current queue clock.");
                    var plan = game.State.NativeEffectAudioHistory?.Plan();
                    Check(plan is null || plan.MissingCommands.Count == 0,
                        "Every observed source Ki sound request has its packaged component definition.");
                    nonzeroPcm |= samples.Any(sample => sample != 0);
                    pcmSeeks++;
                    pictures++;
                    copy.TickMotionAudioRelease();
                    copy.TickNativeKiTraining(a, b);
                    game.TickMotionAudioRelease();
                    game.TickNativeKiTraining(a, b);
                    Check(copy.Save() == game.Save(), "Native Ki input has an exact saved next-frame future.");
                    futures++;
                }
                else
                {
                    game.TickMotionAudioRelease();
                    game.TickNativeKiTraining(a, b);
                }

                var next = game.State.Story?.OptionalTraining?.KiExercise;
                var other = control.State.Story!.OptionalTraining!.KiExercise!;
                while (other.Phase == PcKiExercisePhase.Instructions &&
                    (next is null || next.Phase != PcKiExercisePhase.Instructions || other.Page < next.Page))
                    control.ConfirmKiTraining((saved.HeldButtons & 1) != 0, (saved.HeldButtons & 2) != 0,
                        (saved.HeldButtons & 4) != 0, (saved.HeldButtons & 8) != 0);
                if (next is not null && next.Ticks > other.Ticks) control.TickKiTraining(a, b);
                if (next?.Phase == PcKiExercisePhase.Cost && other.Phase == PcKiExercisePhase.Reward)
                    control.ConfirmKiTraining();
                if (next is null) control.ConfirmKiTraining();
                Check(game.State.Ticks == initialTicks + sourceTicks && game.FrameCounter == expectedFrameCounter,
                    "Native instruction, meter and result frames transport the observed source4F/51 clocks exactly.");
                // The module-absent API exercises the same resource rules.
                // Its logical300 charge ticks have no instruction renderer.
                control.State.Ticks = game.State.Ticks;
                control.State.FrameCounterOffset = game.State.FrameCounterOffset;
                Check(Domain(game) == Domain(control),
                    "Native graphics preserve existing resources, RNG and allowance after source-clock alignment.");
                if (next is not null) resultMeter = next.Meter;
                if (game.State.NativeEffectAudioHistory is { } history)
                    foreach (var cue in history.Runs.SelectMany(run => run.Cues)) sounds.Add(cue.Command);
            }
            var admitted = initialKi == 154;
            var gain = PcKiTrainingRules.Gain(resultMeter);
            var cost = PcKiTrainingRules.Cost(154, resultMeter);
            Check(game.State.Story is null && game.State.Party[2].Ki == initialKi - (admitted ? cost : 0) &&
                game.State.Party[2].MaxKi == 154 + (admitted ? gain : 0) &&
                game.State.TrainingAllowance!.Remaining == allowance - (admitted ? 1 : 0) &&
                game.State.Ticks == initialTicks + sourceTicks && game.FrameCounter == expectedFrameCounter &&
                game.State.AttackRandom == attackSeed && game.State.DefenseRandom == defenseSeed,
                "Only the existing selected Ki/maxKi/session transaction commits after the actual source receipt.");
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "The native exercise returns to a canonical field save.");
            Check(admitted ? KiInstructionVisualsForChecks().All(visuals.Contains) &&
                visuals.Contains(0xBD) && visuals.Contains(0xCA) && resultMeter >= 49 &&
                sounds.Contains(11) && sounds.Contains(139) && sounds.Contains(31) && nonzeroPcm : visuals.Contains(0xC5),
                "The real source program supplies its instructions, tiered meter, result/refusal and sound sequence.");
            Check(!admitted || capturedCaptionGate && capturedCharge150,
                "The focused route retains its fully drawn native instruction and charging150 inspection fixtures.");
            cases.Add(new { InitialKi = initialKi, Frames = steps, SourceElapsedTicks = sourceTicks, FinalFrameCounter = expectedFrameCounter, Meter = resultMeter,
                Visuals = visuals.Order().ToArray(), Sounds = sounds.Order().ToArray(), NonzeroPcm = nonzeroPcm });
        }
        return new { Passed = true, Checks = checks, SavedFutures = futures, Pictures = pictures,
            PcmSeeks = pcmSeeks, Cases = cases, DiagnosticCaptures = captures, GeneratedTestAssistance = true, ParentClocksAlignedToObservedSource = true, HumanTrainingSessionsUsed = 0,
            SourceCpuOrAudioEngineUsed = false, NewSourceFilms = 0 };
    }

    private static int[] KiInstructionVisualsForChecks() => [0xD1, 0xD3, 0xD4, 0xD5, 0xBE];
}
