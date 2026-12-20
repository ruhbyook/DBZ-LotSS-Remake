namespace DbzLotss.RemakeRuntime;

public sealed record PcNativeEffectAudioPart(int Voice, string Cue, int DelaySamples,
    int PcmFrames, int? LoopStart, int? LoopEnd, string PcmSha256)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? Music6OwnershipSamples { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Music6OwnershipUntilStop { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? Music7OwnershipSamples { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Music7OwnershipUntilStop { get; init; }
}
public sealed record PcNativeEffectAudioStop(int Voice, int DelaySamples, int? RequiredCommand = null);
public sealed record PcNativeEffectAudioCommand(int Command, int AcknowledgeFrames,
    PcNativeEffectAudioStop[] Stops, PcNativeEffectAudioPart[] Parts, bool Reset = false);

// Converted PCM and routing metadata only. No driver code, machine snapshot,
// source addresses, instrument interpreter or runtime native library is retained.
public sealed class PcNativeEffectAudioData
{
    public const string CurrentFormat = "lotss-native-effect-components-1";
    public string Format { get; set; } = CurrentFormat;
    public int Bank { get; set; } = 2;
    public PcNativeEffectAudioCommand[] Commands { get; set; } = [];

    public void Validate()
    {
        if (Format != CurrentFormat || Bank is not (0 or 2) || Commands is null || Commands.Length > 255 ||
            Commands.Select(command => command?.Command).Distinct().Count() != Commands.Length)
            throw new InvalidDataException("Invalid native effect component catalogue.");
        foreach (var command in Commands)
        {
            if (command is null || command.Command is < 1 or > 255 ||
                command.AcknowledgeFrames is < 1 or > 3 || command.Stops is null || command.Parts is null ||
                command.Stops.Length > 8 || command.Parts.Length > 8 ||
                command.Stops.Select(stop => stop?.Voice).Distinct().Count() != command.Stops.Length ||
                command.Parts.Select(part => part?.Voice).Distinct().Count() != command.Parts.Length ||
                command.Reset && (command.Command != 128 || command.Stops.Length != 0 || command.Parts.Length != 0))
                throw new InvalidDataException("Invalid native component command.");
            foreach (var stop in command.Stops)
                if (stop is null || stop.Voice is < 0 or > 7 || stop.DelaySamples < 0 ||
                    stop.RequiredCommand is < 1 or > 255)
                    throw new InvalidDataException("Invalid native component interruption.");
            foreach (var part in command.Parts)
                if (part is null || part.Voice is < 0 or > 7 || string.IsNullOrWhiteSpace(part.Cue) ||
                    part.DelaySamples < 0 || part.PcmFrames is < 1 or > PcAudioBank.SampleRate * 600 ||
                    part.Music6OwnershipSamples is { } ownership &&
                        (part.Voice != 6 || ownership < 1 || ownership > PcAudioBank.SampleRate * 600) ||
                    part.Music6OwnershipUntilStop &&
                        (part.Voice != 6 || part.LoopStart is null || part.Music6OwnershipSamples.HasValue) ||
                    part.Music7OwnershipSamples is { } ownership7 &&
                        (part.Voice != 7 || ownership7 < 1 || ownership7 > PcAudioBank.SampleRate * 600) ||
                    part.Music7OwnershipUntilStop &&
                        (part.Voice != 7 || part.LoopStart is null || part.Music7OwnershipSamples.HasValue) ||
                    part.PcmSha256 is not { Length: 64 } || !part.PcmSha256.All(Uri.IsHexDigit) ||
                    (part.LoopStart is null) != (part.LoopEnd is null) ||
                    part.LoopStart is { } loop && (loop < 0 || part.LoopEnd <= loop || part.LoopEnd > part.PcmFrames) ||
                    !command.Stops.Any(stop => stop.Voice == part.Voice && stop.DelaySamples <= part.DelaySamples))
                    throw new InvalidDataException("Invalid native component PCM part.");
        }
    }

    public static bool Equal(PcNativeEffectAudioCommand left, PcNativeEffectAudioCommand right)
        => left.Command == right.Command && left.AcknowledgeFrames == right.AcknowledgeFrames &&
            left.Reset == right.Reset && left.Stops.SequenceEqual(right.Stops) && left.Parts.SequenceEqual(right.Parts);

    public static void ValidateProfiles(PcGameData data)
    {
        if (data.NativeEffectAudio is { Bank: not 2 } || data.BattleEffectAudio is { Bank: not 2 })
            throw new InvalidDataException("Invalid battle component bank.");
        ValidateFieldProfiles(data);
        if (data.BattleEffectAudioByMusic is not { } profiles) return;
        if (data.NativeEffectAudio is null || profiles.Count is < 1 or > 2 ||
            profiles.Any(pair => pair.Key is not ("music-2-06" or "music-2-07") || pair.Value is null || pair.Value.Bank != 2))
            throw new InvalidDataException("Invalid battle-score component profiles.");
        foreach (var profile in profiles.Values) profile.Validate();
    }

    public static void ValidateFieldProfiles(PcGameData data)
    {
        if (data.FieldFlightAudioByMusic is not { } profiles) return;
        if (profiles.Count is < 1 or > 4 || profiles.Any(pair =>
            pair.Key is not ("music-0-03" or "music-0-07" or "music-0-09" or "music-0-0C") ||
            pair.Value is null || pair.Value.Bank != 0))
            throw new InvalidDataException("Invalid field flight component profiles.");
        foreach (var profile in profiles.Values) profile.Validate();
    }

    public static void ValidateBank(PcGameData data, PcAudioBank bank)
    {
        ValidateProfiles(data);
        data.NativeEffectAudio?.ValidateBank(bank);
        data.BattleEffectAudio?.ValidateBank(bank);
        RequireMusic6Stem(data.BattleEffectAudio, bank, "music-2-01");
        if (data.FieldFlightAudioByMusic is { } fieldProfiles)
            foreach (var (music, profile) in fieldProfiles)
            {
                profile.ValidateBank(bank);
                RequireMusic6Stem(profile, bank, music);
                if (profile.Commands.SelectMany(command => command.Parts).Any(part =>
                    part.Music7OwnershipSamples.HasValue || part.Music7OwnershipUntilStop) &&
                    !bank.MusicChannels.Any(channel => channel.Music == music && channel.Voice == 7 && channel.Command == 0))
                    throw new InvalidDataException("Field effect requires its matching shared music channel.");
            }
        if (data.BattleEffectAudioByMusic is { } profiles)
            foreach (var (music, profile) in profiles)
            {
                profile.ValidateBank(bank);
                RequireMusic6Stem(profile, bank, music);
            }
    }

    public static void RequireMusic6Stem(PcNativeEffectAudioData? profile, PcAudioBank bank, string music)
    {
        if (profile?.Commands.SelectMany(command => command.Parts).Any(part => part.Music6OwnershipSamples.HasValue || part.Music6OwnershipUntilStop) == true &&
            !bank.MusicChannels.Any(channel => channel.Music == music && channel.Voice == 6 && channel.Command == 0))
            throw new InvalidDataException("Converted effect ownership requires its matching shared music channel.");
    }

    public void ValidateBank(PcAudioBank bank)
    {
        Validate();
        foreach (var part in Commands.SelectMany(command => command.Parts))
        {
            if (!bank.Contains(part.Cue)) throw new InvalidDataException("Missing native PCM component.");
            var clip = bank.Clip(part.Cue);
            if (clip.Frames != part.PcmFrames || clip.LoopStart != part.LoopStart || clip.LoopEnd != part.LoopEnd ||
                !bank.Checksum(part.Cue).Equals(part.PcmSha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Native PCM component metadata differs.");
        }
    }
}
