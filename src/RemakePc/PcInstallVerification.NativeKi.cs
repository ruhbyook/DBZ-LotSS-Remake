using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal static partial class PcInstallVerification
{
    private static void SavedNativeKi(PcContent content, PcSession game, string input,
        string digest, string report)
    {
        var initial = game.State.Story!.OptionalTraining!.KiExercise!;
        var module = initial.Native!.ModuleSha256;
        var initialPhase = initial.Phase;
        var initialChargeTicks = initial.Ticks;
        var initialMeter = initial.Meter;
        var audio = new PcAudioBank(Path.Combine(AppContext.BaseDirectory, "content", "audio.pcaudio"));
        var nativeTicks = 0;
        var audioOnlyTicks = 0;
        var futures = 0;
        var pictures = 0;
        var pcm = 0;
        byte[] arena = [];
        byte[] caption = [];

        void PicturePair(PcSession copy)
        {
            var before = game.Save();
            if (game.NativeKiTrainingActive)
            {
                var actual = game.RenderNativeKiTraining();
                var restored = copy.RenderNativeKiTraining();
                arena = actual.Arena;
                caption = actual.Caption;
                if (arena.Length != 256 * 128 * 4 || caption.Length != 144 * 48 * 4 ||
                    !arena.AsSpan().SequenceEqual(restored.Arena) ||
                    !caption.AsSpan().SequenceEqual(restored.Caption))
                    throw new InvalidDataException("Installed native Ki saved arena/caption differs.");
            }
            else
            {
                arena = PcFieldRenderer.Render(game);
                caption = [];
                if (!arena.AsSpan().SequenceEqual(PcFieldRenderer.Render(copy)))
                    throw new InvalidDataException("Installed Ki field-return picture differs.");
            }
            if (game.Save() != before || copy.Save() != before)
                throw new InvalidDataException("Installed Ki rendering changed its saved state.");
            pictures++;
        }

        void PcmPair(PcSession copy)
        {
            var mixer = new PcAudioMixer(audio) { Volume = 1 };
            var restoredMixer = new PcAudioMixer(audio) { Volume = 1 };
            var playback = new PcBattleAudioPlayback(audio, mixer);
            var restoredPlayback = new PcBattleAudioPlayback(audio, restoredMixer);
            playback.Synchronize(game);
            restoredPlayback.Synchronize(copy);
            if (playback.NativeAudioStatus != restoredPlayback.NativeAudioStatus ||
                playback.SamplePosition != restoredPlayback.SamplePosition)
                throw new InvalidDataException("Installed Ki saved audio owner/offset differs.");
            if (game.State.NativeEffectAudioHistory is { } history)
            {
                if (history.Plan().MissingCommands.Count != 0 ||
                    mixer.NativeEffectPosition != PcNativeEffectAudioPlan.SampleAt(history.Frame) ||
                    restoredMixer.NativeEffectPosition != mixer.NativeEffectPosition)
                    throw new InvalidDataException("Installed Ki component PCM lost its source queue clock.");
            }
            var actual = new short[128];
            var restored = new short[128];
            mixer.Mix(actual);
            restoredMixer.Mix(restored);
            if (!actual.AsSpan().SequenceEqual(restored))
                throw new InvalidDataException("Installed native Ki saved PCM differs.");
            pcm++;
        }

        void Tick(PcSession owner)
        {
            owner.TickMotionAudioRelease();
            if (owner.NativeKiTrainingActive) owner.TickNativeKiTraining();
        }

        // Neutral input preserves a real caption gate. A meter continues at
        // its source cadence. Any natural return leaves only its audio tail.
        for (var tick = 0; tick < 32; tick++)
        {
            var saved = game.Save();
            var copy = PcSession.Restore(content, saved);
            if (copy.Save() != saved) throw new InvalidDataException("Installed native Ki save is not canonical.");
            PicturePair(copy);
            PcmPair(copy);
            if (game.Save() != saved || copy.Save() != saved)
                throw new InvalidDataException("Installed Ki PCM synchronization changed its saved state.");
            if (game.NativeKiTrainingActive) nativeTicks++;
            else audioOnlyTicks++;
            Tick(game);
            Tick(copy);
            if (game.Save() != copy.Save())
                throw new InvalidDataException("Installed native Ki next-frame saved future differs.");
            futures++;
        }
        var finalSave = game.Save();
        var finalCopy = PcSession.Restore(content, finalSave);
        if (finalCopy.Save() != finalSave) throw new InvalidDataException("Installed native Ki final save differs.");
        PicturePair(finalCopy);
        if (Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input))) != digest)
            throw new InvalidDataException("Installed native Ki verification changed its input save.");
        var final = game.State.Story?.OptionalTraining?.KiExercise;
        File.WriteAllText(report, JsonSerializer.Serialize(new
        {
            Passed = true, Mode = "independent-pc-saved-continuation", Owner = "native-field-ki",
            InputSha256 = digest, ContentIdentity = content.Identity, NativeModuleSha256 = module,
            NativeTicks = nativeTicks, AudioOnlyTicks = audioOnlyTicks, NextTicks = 32,
            ExactSavedFutures = futures, RasterChecks = pictures, SavedPcmChecks = pcm,
            PhaseBefore = initialPhase, PhaseAfter = final?.Phase,
            ChargeTicksBefore = initialChargeTicks, ChargeTicksAfter = final?.Ticks,
            MeterBefore = initialMeter, MeterAfter = final?.Meter,
            NativeOwnerStillActive = game.NativeKiTrainingActive,
            ArenaSha256 = Convert.ToHexString(SHA256.HashData(arena)),
            CaptionSha256 = Convert.ToHexString(SHA256.HashData(caption)),
            RuntimeVersion = Version(), Assemblies = Inspect(), SourceSaveReadOnly = true,
            NoGameWindow = true, NoAudioDevice = true, NoPlayerFilesChanged = true,
            NoRomRequired = true, NoEmulatorCore = true, CampaignComplete = false
        }));
    }
}
