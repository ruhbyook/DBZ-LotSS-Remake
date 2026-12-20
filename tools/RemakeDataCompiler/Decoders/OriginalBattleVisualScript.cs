using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// Script launching and pointer/command decoding shared by the original visual-message runner.
public sealed class OriginalBattleVisualScript
{
    private readonly OriginalEffectData data;
    private readonly EffectVmMemory memory;

    public OriginalBattleVisualScript(OriginalEffectData data, EffectVmMemory memory)
    {
        this.data = data ?? throw new ArgumentNullException(nameof(data));
        this.memory = memory ?? throw new ArgumentNullException(nameof(memory));
        if (memory.Bytes.Length != 0x20000) throw new ArgumentException("Visual scripts require full WRAM.", nameof(memory));
    }

    // Selects the shared game's field-message script table.
    public void InitializeFieldTable()
    {
        // 00:8078 and 05:97B2 select the field table without resetting a pending message.
        memory.WriteWord(0x738, 0x8000); memory.WriteByte(0x73A, 7);
    }

    // 05:9391 creates a three-word script in mirrored WRAM, not a ROM patch.
    public void InitializeBattleTable()
    {
        memory.WriteWord(0x738, 0xD79E); memory.WriteByte(0x73A, 7);
        memory.WriteWord(0x14E2, 0xD001); memory.WriteWord(0x14E6, 0xFFFF);
    }

    // 00:89AC clears only the low command-cursor byte in the caller's 8-bit accumulator mode.
    public void Start(int scriptIndex)
    {
        if ((uint)scriptIndex > 65535) throw new ArgumentOutOfRangeException(nameof(scriptIndex));
        memory.WriteWord(0x72C, scriptIndex); memory.WriteByte(0x71B, 0x80); memory.WriteByte(0x72A, 0);
    }

    // 05:93A9. The message runner, not this launcher, owns subsequent drawing and completion.
    public void StartSelected(int visualId)
    {
        if ((uint)visualId > 65535) throw new ArgumentOutOfRangeException(nameof(visualId));
        if (visualId == 0x11E && memory.ReadByte(0x14D2) == 0)
            throw new InvalidDataException("The defeated-actor message requires at least one defeated actor bit.");
        memory.WriteWord(0x14E4, visualId);
        for (var row = 0; row < 6; row++)
            for (var column = 0; column < 18; column++) memory.WriteWord(0x35CE + row * 64 + column * 2, 1);
        // Both 16-bit DEC-controlled rectangle counters finish at FFFF.
        memory.WriteWord(0x10, 0xFFFF); memory.WriteWord(0x12, 0xFFFF);
        var switched = memory.ReadByte(0x15F1) == 2;
        var source = switched && memory.ReadWord(0x14C3) == memory.ReadWord(0x15F2) ? memory.ReadByte(0x15F6) : memory.ReadByte(0x1401);
        var target = switched && memory.ReadWord(0x14C5) == memory.ReadWord(0x15F4) ? memory.ReadByte(0x15F7) :
            memory.ReadByte(0x14EE) == 0 && memory.ReadByte(0x145C) == 5 ? 5 : memory.ReadByte(0x1441);
        var side = memory.ReadByte(0x14C2) & 1;
        memory.WriteByte(0x1640, side == 0 ? source : target); memory.WriteByte(0x1642, side == 0 ? target : source);
        memory.WriteByte(0x1644, memory.ReadByte((side == 0 ? 0x1400 : 0x1440) + 0x12));
        memory.WriteByte(0x1641, 0x80); memory.WriteByte(0x1643, 0x80); memory.WriteByte(0x1645, 0x20);
        if (visualId == 0x11E)
        {
            var bits = memory.ReadByte(0x14D2); var selected = Enumerable.Range(0, 8).Where(i => (bits & (1 << i)) != 0).Take(2).ToArray();
            void SetActor(int address, int index)
            {
                var identity = data.ReadByte(0x05AA0B + index); memory.WriteByte(address, identity);
                memory.WriteWord(0, 0);
                // 05:A9F4 finds the identity in seven roster entries; bit 7 is not cleared by that search.
                for (var i = 0; i < 7; i++)
                    if (data.ReadByte(0x05AA0B + i) == identity)
                    { memory.WriteByte(0, 1 << i); memory.WriteByte(0x14D2, memory.ReadByte(0x14D2) & ~(1 << i)); break; }
            }
            SetActor(0x1640, selected[0]);
            if (selected.Length == 2) SetActor(0x1642, selected[1]); else memory.WriteByte(0x1642, 0x52);
            memory.WriteByte(0x10, selected.Length == 2 ? bits >> (selected[1] + 1) : 0);
        }
        memory.WriteWord(0x726, 0x3C); Start(0);
    }

    // 01:D3C0. Both pointer-table addition and the command-word index wrap at 16 bits.
    public OriginalVisualCommandLocation ResolveCommand()
    {
        var bank = memory.ReadByte(0x73A);
        var entry = ((memory.ReadWord(0x72C) << 1) + memory.ReadWord(0x738)) & 65535;
        // 01:D3C0 retains both stages of its long-indirect lookup in DP.
        memory.WriteByte(2, bank); memory.WriteWord(0, entry);
        var pointer = ReadWord((bank << 16) | entry);
        memory.WriteWord(0, pointer);
        return new((bank << 16) | pointer, (memory.ReadWord(0x72A) << 1) & 65535);
    }

    // 01:D37A consumes one ordinary word or a Dxxx family word plus its following word.
    public OriginalVisualCommand ReadNext()
    {
        var location = ResolveCommand(); var first = ReadWord(location.Pointer + location.ByteOffset);
        memory.WriteWord(0x72A, memory.ReadWord(0x72A) + 1);
        int? second = null; var tag = first & 0xF000;
        memory.WriteWord(0x10, first); memory.WriteWord(0x12, tag);
        if (tag == 0) memory.WriteWord(0x723, first);
        else if (tag == 0xD000)
        {
            memory.WriteByte(0x733, first);
            var offset = (memory.ReadWord(0x72A) << 1) & 65535;
            second = ReadWord(location.Pointer + offset); memory.WriteWord(0x72A, memory.ReadWord(0x72A) + 1);
            tag = second.Value & 0xF000;
            memory.WriteWord(0x12, tag);
            if (tag == 0) memory.WriteWord(0x723, second.Value);
        }
        return new(first, second, tag);
    }

    // 01:CF3A resolves the tile family/frame and its signed-magnitude output offset.
    public OriginalVisualTileLocation ResolveTiles(Action<byte, byte>? multiplication = null)
    {
        var index = (memory.ReadByte(0x733) * 3) & 255;
        var table = data.ReadWord(0x078F16 + index); var bank = data.ReadByte(0x078F18 + index);
        var frameOffset = (memory.ReadWord(0x723) << 1) & 65535;
        var pointer = ReadWord((bank << 16) + table + frameOffset);
        var line = memory.ReadByte(0x71E);
        multiplication?.Invoke((byte)line, 0x80);
        memory.WriteWord(0, pointer); memory.WriteByte(2, bank); memory.WriteWord(3, line * 0x80);
        var destination = memory.ReadWord(0x721) + line * 0x80 + memory.ReadByte(0x71F) * 2;
        var offset = memory.ReadWord(0x731);
        destination += offset < 0x8000 ? offset : -(offset & 0x7FFF);
        if (offset >= 0x8000) memory.WriteWord(0x10, offset & 0x7FFF);
        memory.WriteWord(0x20, destination);
        return new((bank << 16) | pointer, memory.ReadByte(0x71D), destination & 65535);
    }

    internal int ReadByte(int address)
    {
        address &= 0xFFFFFF; var bank = address >> 16; var offset = address & 65535;
        if (bank is 0x7E or 0x7F) return memory.ReadByte((bank - 0x7E) * 65536 + offset);
        if ((bank & 0x7F) < 0x40 && offset < 0x2000) return memory.ReadByte(offset);
        return data.ReadByte(address);
    }

    private int ReadWord(int address) => ReadByte(address) | ReadByte(address + 1) << 8;
}

public sealed record OriginalVisualCommandLocation(int Pointer, int ByteOffset);
public sealed record OriginalVisualCommand(int FirstWord, int? SecondWord, int Tag);
public sealed record OriginalVisualTileLocation(int Pointer, int ByteOffset, int Destination);
