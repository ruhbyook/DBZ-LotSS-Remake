namespace DbzLotss.RemakeCore.Content.Effects;

public sealed record EffectSoundRequest(byte Sound, bool Queued, int QueueSlot, bool Reset);
public sealed record EffectPortraitRequest(int Side, int RequestedIdentity, byte LoadedIdentity,
    ushort Destination);
public sealed record EffectTextRequest(ushort VisualId, bool EffectMessage,
    ushort ScriptTable, byte ScriptBank, ushort ScriptIndex, byte RunnerFlags,
    ushort Timer, byte ActorIdentity, byte RecipientIdentity, byte Action,
    ReadOnlyMemory<byte> ResultText);

// Applies source callback writes to the supplied private visual checkpoint.
// The text consumer owns subsequent dialogue drawing, pacing and completion.
public sealed class EffectActorPresentationServices : IEffectActorAnimationCallbacks
{
    private readonly IEffectGraphicsData data;
    private readonly Action<EffectTextRequest> textRequested;
    private readonly Action<EffectSoundRequest>? soundRequested;
    private readonly Action<EffectCopyAnimationSource>? copyStaged;
    private readonly Action<EffectPortraitRequest>? portraitRefreshed;

    public EffectActorPresentationServices(IEffectGraphicsData data,
        Action<EffectTextRequest> textRequested,
        Action<EffectSoundRequest>? soundRequested = null,
        Action<EffectCopyAnimationSource>? copyStaged = null,
        Action<EffectPortraitRequest>? portraitRefreshed = null)
    {
        this.data = data ?? throw new ArgumentNullException(nameof(data));
        this.textRequested = textRequested ?? throw new ArgumentNullException(nameof(textRequested));
        this.soundRequested = soundRequested;
        this.copyStaged = copyStaged;
        this.portraitRefreshed = portraitRefreshed;
    }

    public void DispatchSound(EffectVmMemory memory, int sound)
    {
        ArgumentNullException.ThrowIfNull(memory);
        var slot = -1;
        for (var index = 0; index < 8; index++)
        {
            if (memory.ReadByte(0x1309 + index) != 0) continue;
            slot = index;
            break;
        }
        EffectSoundQueue.Enqueue(memory, sound);
        soundRequested?.Invoke(new((byte)sound, slot >= 0,
            slot < 0 ? -1 : sound == 0x80 ? 0 : slot, sound == 0x80 && slot >= 0));
    }

    public void RefreshPortrait(EffectVmMemory memory, int side, int identity)
    {
        ArgumentNullException.ThrowIfNull(memory);
        new EffectBattlePortrait(data, memory).RefreshSelected(side, identity);
        var right = side != 0;
        portraitRefreshed?.Invoke(new(side, identity,
            (byte)memory.ReadByte(right ? 0xD05 : 0xD01),
            (ushort)memory.ReadWord(0xD7A)));
    }

    public void StartMessage(EffectVmMemory memory, int message,
        Action<byte, byte> multiplicationWrite)
    {
        ArgumentNullException.ThrowIfNull(memory);
        ArgumentNullException.ThrowIfNull(multiplicationWrite);
        new EffectMessage(data, memory, multiplicationWrite).Start(message);
        RequestText(memory, message, true);
    }

    public void StartVisualScript(EffectVmMemory memory, int visual)
    {
        ArgumentNullException.ThrowIfNull(memory);
        new EffectBattleVisualScript(data, memory).StartSelected(visual);
        RequestText(memory, visual, false);
    }

    public void StageCopy(EffectVmMemory memory)
    {
        ArgumentNullException.ThrowIfNull(memory);
        var copy = new EffectBattleCopy(data, memory);
        copy.Apply();
        copyStaged?.Invoke(copy.Source!);
    }

    private void RequestText(EffectVmMemory memory, int visual, bool effectMessage)
    {
        // Result text is copied so subsequent formatting cannot change an emitted request.
        var text = memory.Bytes.Slice(0x1610, 0x20).ToArray();
        textRequested(new((ushort)visual, effectMessage,
            (ushort)memory.ReadWord(0x738), (byte)memory.ReadByte(0x73A),
            (ushort)memory.ReadWord(0x72C), (byte)memory.ReadByte(0x71B),
            (ushort)memory.ReadWord(0x726), (byte)memory.ReadByte(0x1640),
            (byte)memory.ReadByte(0x1642), (byte)memory.ReadByte(0x1644), text));
    }
}
