using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// 01:CBE0's shared field/battle seven-state message runner.
public sealed class PcCaptionMessageReference
{
    private readonly OriginalEffectData data;
    private readonly EffectVmMemory memory;
    private readonly OriginalBattleVisualScript script;
    private readonly OriginalBattleMessageTiles tiles;
    private readonly OriginalMessageWindows windows;
    private readonly Action<byte, byte>? multiplication;
    private readonly Action<byte> sound;
    // The opening caller relocates the returned queue slot, not every HUD upload in the queue.
    internal int? LastHudUpload { get; private set; }

    public PcCaptionMessageReference(OriginalEffectData data, EffectVmMemory memory, Action<byte, byte>? multiplication = null)
        : this(data, memory, multiplication, null, false) { }

    internal PcCaptionMessageReference(OriginalEffectData data, EffectVmMemory memory, Action<byte, byte>? multiplication, Action<byte>? sound,
        bool retainNativeScratch)
    {
        script = new(data, memory); tiles = new(data, memory, address => LastHudUpload = address); windows = new(data, memory);
        windows.RetainNativeScratch = retainNativeScratch;
        this.data = data; this.memory = memory;
        this.multiplication = multiplication;
        this.sound = sound ?? (id => OriginalSoundQueue.Enqueue(memory, id));
    }

    public void ExecuteTick()
    {
        LastHudUpload = null;
        if (memory.ReadByte(0x71B) < 0x80) return;
        if (memory.ReadByte(0x72E) >= 0x80)
        { throw new NotSupportedException("Opening conversion encountered a message event."); }
        switch (Phase)
        {
            case 0: StartTick(); break;
            case 1: DrawTick(); break;
            case 2:
                BlinkArrow();
                if (memory.ReadByte(0x47) < 0x80) return;
                QueueSound(2); SetBase(); windows.Redraw(); windows.RestorePortrait(); SetPhase(1); break;
            case 3:
                if ((memory.ReadByte(0x71B) & 0x60) != 0) { Finish(); return; }
                if ((memory.ReadByte(0x71B) & 0x10) != 0) { SetPhase(6); return; }
                BlinkArrow();
                if (memory.ReadByte(0x47) < 0x80 && memory.ReadByte(0x48) < 0x80) return;
                QueueSound(2); ClearForNext(); break;
            case 4:
                memory.WriteByte(0x725, 0); windows.RestorePortrait(); tiles.QueueHud(); SetPhase(1); break;
            case 5: FragmentTick(); break;
            case 6: TimerTick(); break;
            default: throw new InvalidDataException($"Unknown ordinary message phase {Phase}.");
        }
    }

    private int Phase => memory.ReadByte(0x71B) & 15;
    private void SetPhase(int phase) => memory.WriteByte(0x71B, (memory.ReadByte(0x71B) & 0xF0) | phase);
    private void Increment(int address) => memory.WriteByte(address, memory.ReadByte(address) + 1);

    private void StartTick()
    {
        if (memory.ReadByte(0x725) == 0) Precheck();
        Increment(0x725); if (memory.ReadByte(0x725) < 8) return;
        foreach (var address in new[] { 0x725, 0x71D, 0x71E, 0x71F, 0x731, 0x732, 0x734 }) memory.WriteByte(address, 0);
        Increment(0x71B); memory.WriteByte(0x1D1, memory.ReadByte(0x1D0));
        if ((memory.ReadByte(0x71B) & 0x40) != 0) memory.WriteWord(0x723, memory.ReadByte(0xD7C));
        else
        {
            var command = script.ReadNext();
            if (command.Tag == 0xE000) { memory.WriteByte(0x72E, (command.SecondWord ?? command.FirstWord) | 0x80); return; }
            if (command.Tag == 0xF000) { Finish(); return; }
        }
        SetBase();
    }

    private void SetBase()
    {
        LastHudUpload = null; // 01:CC62 replaces X with the message-family/index lookup.
        var family = memory.ReadByte(0x733);
        memory.WriteWord(0x721, family == 7 ? data.ReadWord(0x078F06 + ((memory.ReadWord(0x723) * 2) & 65535)) :
            data.ReadWord(0x01CCB4 + ((family * 2) & 255)));
        if (memory.ReadByte(0x71C) >= 0x80)
        { memory.WriteByte(0x1D1, memory.ReadByte(0x1D0)); memory.WriteByte(0x1D0, 4); }
        if ((memory.ReadByte(0x71B) & 0x60) != 0)
        { memory.WriteByte(0x1D1, memory.ReadByte(0x1D0)); memory.WriteByte(0x1D0, 5); }
    }

    private void Precheck()
    {
        var location = script.ResolveCommand(); var address = location.Pointer + location.ByteOffset;
        var word = script.ReadByte(address) | script.ReadByte(address + 1) << 8;
        memory.WriteWord(0x10, word); // 01:D3E5 retains the peeked command even when no window changes.
        var family = word & 15;
        if ((word & 0xF000) != 0xD000 || family is < 2 or > 4) return;
        memory.WriteByte(0xD66, data.ReadByte(0x01D42E + family));
        if (memory.ReadByte(0xD66) == 9 && memory.ReadByte(0x25) != 7) windows.PrepareDialogue();
        windows.Redraw(); tiles.QueueHud();
        if (memory.ReadByte(0xD66) == 9) memory.WriteByte(0xD00, 0);
    }

    private int Pacing()
    {
        if (memory.ReadByte(0x1D0) != 0 && memory.ReadByte(0x47) >= 0x80)
        { memory.WriteByte(0x1D0, 0); memory.WriteByte(0x725, 0); }
        return memory.ReadByte(0x1D0);
    }

    private bool PaceReady(int mode)
    {
        var threshold = data.ReadByte(0x01CD09 + mode - 2);
        Increment(0x725); return memory.ReadByte(0x725) >= threshold;
    }

    private void DrawTick()
    {
        var location = script.ResolveTiles(multiplication); var mode = Pacing();
        if (mode > 5) throw new InvalidDataException($"Unknown message pacing mode {mode}.");
        if (mode is 3 or 4)
        {
            if (PaceReady(mode)) { tiles.Write(location); tiles.QueueHud(); memory.WriteByte(0x725, 0); }
            return;
        }
        if (mode == 2) { tiles.Write(location); tiles.QueueHud(); return; }
        if (mode == 5)
        {
            // The immediate mode checks phase after the first write, then consumes through FF.
            var budget = 65536;
            while (budget-- > 0)
            {
                var step = tiles.Write(location);
                if (Phase is 4 or 5) return;
                var ended = false;
                while (budget-- > 0)
                {
                    step = tiles.Write(step.Cursor);
                    if (step.Token == 0xFF) { ended = true; break; }
                }
                if (!ended) throw new InvalidDataException("Immediate message has no line terminator.");
                if ((memory.ReadByte(0x71B) & 3) == 3) return;
                location = script.ResolveTiles(multiplication);
            }
            throw new InvalidDataException("Immediate message has no end marker.");
        }
        var writes = mode == 0 ? 3 : 2;
        for (var i = 0; i < writes; i++)
        {
            var step = tiles.Write(location); location = step.Cursor;
            if (i < writes - 1 && (Phase is 4 or 5 || step.Token is 0xFF or 0xFE)) return;
        }
        tiles.QueueHud();
    }

    private void FragmentTick()
    {
        var location = script.ResolveTiles(multiplication); var mode = Pacing();
        if (mode > 4) throw new InvalidDataException($"Unknown inserted-fragment pacing mode {mode}.");
        if (mode == 0)
        {
            location = tiles.WriteFragment(location);
            if (Phase == 1) return;
            tiles.WriteFragment(location); tiles.QueueHud(); return;
        }
        if (mode == 1 || PaceReady(mode))
        { tiles.WriteFragment(location); tiles.QueueHud(); memory.WriteByte(0x725, 0); }
    }

    private void TimerTick()
    {
        var timer = memory.ReadWord(0x726);
        if (timer >= 0x8000) return;
        timer = (timer - 1) & 65535; memory.WriteWord(0x726, timer);
        if (timer is > 0 and < 0x8000) return;
        if (timer == 0) { tiles.QueueHud(); windows.Redraw(); LastHudUpload = null; }
        memory.WriteWord(0x726, 0);
        // The original stays in 16-bit accumulator mode: this also clears 071C.
        memory.WriteWord(0x71B, memory.ReadWord(0x71B) & 0xF0);
    }

    private void BlinkArrow()
    {
        if ((memory.ReadByte(0x4F) & 7) != 0) return;
        var x = memory.ReadWord(0x728);
        memory.WriteByte(0x3000 + x, (memory.ReadByte(0x4F) & 8) == 0 ? 0x29 : 0x2A);
        memory.WriteByte(0x3000 + ((x + 1) & 65535), 0x29); tiles.QueueHud();
    }

    private void QueueSound(int id)
    {
        sound((byte)id);
    }

    private void ClearForNext()
    { windows.Redraw(); windows.RestorePortrait(); tiles.QueueHud(); SetPhase(0); }
    internal void ContinueAfterChoice() => ClearForNext();

    private void Finish()
    {
        memory.WriteByte(0x71B, 0); memory.WriteWord(0x72A, 0); memory.WriteByte(0x730, 0);
        if (memory.ReadByte(0x733) == 2 && memory.ReadByte(0x7B3) < 0x80) memory.WriteByte(0xD00, 0);
        memory.WriteByte(0x7B3, 0); memory.WriteByte(0x7B5, 0);
        if (memory.ReadByte(0x47) >= 0x80) memory.WriteByte(0x730, 0x80);
    }
}
