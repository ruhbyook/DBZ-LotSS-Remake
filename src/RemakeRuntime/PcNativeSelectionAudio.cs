namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    public bool QueueBattleMenuSound(byte command)
    {
        if (command is not (1 or 2 or 3 or 15)) throw new ArgumentOutOfRangeException(nameof(command));
        if (Data.NativeEffectAudio?.Commands.Any(value => value.Command == command) != true) return false;
        RegisterNativeSelectionSounds([command]);
        return true;
    }

    private void RegisterNativeSelectionSounds(IReadOnlyList<byte> sounds)
    {
        if (Data.NativeEffectAudio is not { } data) return;
        foreach (var sound in sounds)
        {
            var known = sound == 0 || data.Commands.Any(command => command.Command == sound);
            // Unknown calls still participate in queue timing and remain
            // explicit in MissingCommands. They never fabricate a PCM part.
            RegisterNativeEffectAudio(1, [new(0, sound)], emitParts: known);
        }
    }
}

public sealed partial class PcBattleAudioPlayback
{
    private void SynchronizeNativeSelectionAudio(PcSession game)
    {
        ActiveCue = null;
        nativeEffectActiveStart = null;
        if (game.Data.NativeEffectAudio is null)
        {
            NativeAudioStatus = "UnavailableHeaderComponents";
            return;
        }
        if (game.State.NativeEffectAudioHistory is not { } history)
        {
            NativeAudioStatus = "Silent";
            return;
        }
        var plan = game.NativeEffectAudioPlan()!;
        nativeEffectActiveStart = 0;
        NativeAudioStatus = plan.MissingCommands.Count != 0 ? "PartialHeaderComponents" :
            mixer.NativeEffectPosition is not null ? "AvailableHeaderComponents" : "UnavailableHeaderComponentSamples";
    }
}
