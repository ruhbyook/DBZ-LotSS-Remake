using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// The 01:CFB2/CFB4 writer performs one message step, not a whole frame or a whole message.
public sealed class OriginalBattleMessageTiles
{
    private readonly OriginalEffectData data;
    private readonly EffectVmMemory memory;
    private readonly OriginalBattleVisualScript script;
    private readonly Action<int>? hudQueued;

    public OriginalBattleMessageTiles(OriginalEffectData data, EffectVmMemory memory, Action<int>? hudQueued = null)
    {
        script = new(data, memory); this.data = data; this.memory = memory; this.hudQueued = hudQueued;
    }

    public OriginalMessageTileStep Write(OriginalVisualTileLocation location)
    {
        var x = location.Destination & 65535; var y = location.ByteOffset & 65535; var pointer = location.Pointer;
        int Read() => script.ReadByte(pointer + y);
        void Advance() => y = (y + 1) & 65535;
        OriginalMessageTileStep Done(int token) => new(new(pointer, y, x), token);
        for (var count = 0; count < 65536; count++)
        {
            var token = Read(); Advance();
            memory.WriteByte(4, token); // 01:CFB6 retains the current text token.
            if (token == 1)
            {
                x = (x + 2) & 65535; Increment(0x71D); Increment(0x71F); continue;
            }
            if (token == 0xFF)
            {
                memory.WriteWord(0x731, 0);
                if (Read() == 0xFF) Finish(x);
                else { memory.WriteByte(0x71F, 0); Increment(0x71D); Increment(0x71E); }
            }
            else if (token == 0xFE)
            {
                memory.WriteWord(0x728, x); Increment(0x71D, 2);
                memory.WriteByte(0x1D0, memory.ReadByte(0x1D1));
                memory.WriteByte(0x71E, 0); memory.WriteByte(0x71F, 0); SetPhase(2);
            }
            else if (token == 0xFD)
            {
                memory.WriteByte(0x71B, memory.ReadByte(0x71B) | 0x10); Finish(x);
            }
            else if (token is >= 0xF6 and <= 0xFB) (pointer, y, x) = Insert(token, pointer);
            else if (token == 0xF4)
            {
                memory.WriteWord(0xD02, 0x30B0);
                memory.WriteWord(0xD7A, (memory.ReadByte(0x61) & 1) != 0 ? 0x200 : 0xE00);
                var portrait = Read(); Advance();
                if ((memory.ReadByte(0x1E7) & 1) != 0 && memory.ReadByte(0x1A0) == 0x30 && portrait == 0x74) portrait = 0x93;
                memory.WriteByte(0xD01, portrait); memory.WriteByte(0xD75, 0xA0); memory.WriteByte(0xD00, 0xA0);
                Increment(0x71D); memory.WriteWord(0x731, 0x8002); SetPhase(4);
                if (memory.ReadByte(0x733) == 1)
                {
                    Increment(0x71D); memory.WriteWord(0x731, 0); memory.WriteByte(0x7B5, 0x80);
                    var side = Read(); Advance(); memory.WriteByte(0x7B6, side);
                    OriginalHudResource.Draw(data, memory, 0x38, side >= 0x80 ? 0x5C4 : 0x5F4, 0x19);
                    QueueHud(); memory.WriteWord(0xD02, side >= 0x80 ? 0xE0C8 : 0x20C8); Increment(0x71D);
                }
                else { Increment(0x71D); Increment(0x71F); }
            }
            else
            {
                if (token == 0xFC) WriteWord(ref x, 0x2532);
                else if (token is >= 0xC8 and <= 0xCC) WriteWord(ref x, data.ReadWord(0x01D097 + (token - 0xC8) * 2));
                else if (token is >= 0xE0 and <= 0xE7) WriteCanned(ref x, token);
                else WriteGlyph(ref x, token);
                Increment(0x71D); Increment(0x71F);
            }
            return Done(token);
        }
        throw new InvalidDataException("Message stream contains an entire cursor cycle of transparent tokens.");
    }

    // 01:CEC6/CEC9. The inserted fragment's displacement and index have byte-only arithmetic.
    public OriginalVisualTileLocation WriteFragment(OriginalVisualTileLocation location)
    {
        var x = location.Destination & 65535; var index = memory.ReadWord(0x1646);
        var token = script.ReadByte(0x1600 + index);
        if (token == 0xFF) { SetPhase(1); Increment(0x71D); }
        else
        {
            WriteGlyph(ref x, token);
            if (memory.ReadByte(0x732) >= 0x80)
            {
                Increment(0x731, -2);
                if (memory.ReadByte(0x731) == 0) memory.WriteByte(0x732, 0);
            }
            else Increment(0x731, 2);
            Increment(0x1646);
        }
        return location with { Destination = x, ByteOffset = index };
    }

    private (int Pointer, int Y, int X) Insert(int token, int parentPointer)
    {
        // 01:BF44 consumes the JSR return and resolves the inline branch table.
        memory.WriteWord(0x2A, 0xD0AB); memory.WriteByte(0x2C, 1);
        memory.WriteWord(0x2D, data.ReadWord(0x01D0AC + ((token - 0xF6) & 7) * 2));
        if (token <= 0xF8)
        {
            var source = 0x1630 - (token - 0xF6) * 16;
            for (var i = 0; i < 65536; i++)
            {
                if (0x1600 + i >= 0x2000) throw new InvalidDataException("Inserted scratch fragment exceeds mirrored WRAM.");
                var value = script.ReadByte(source + i);
                memory.WriteByte(0x1600 + i, value);
                if (value == 0xFF) { StartFragment(); return (parentPointer, (i + 1) & 65535, (i + 1) & 65535); }
            }
            throw new InvalidDataException("Inserted scratch fragment has no terminator.");
        }
        var context = 0x1644 - (token - 0xF9) * 2;
        var index = (memory.ReadByte(context) * 2) & 255;
        var flags = memory.ReadByte(context + 1);
        var table = (flags & 0x80) != 0 ? 0xACE8 : (flags & 0x40) != 0 ? 0xB0D9 :
            (flags & 0x20) != 0 ? 0xAEA6 : (flags & 0x10) != 0 ? 0xB204 : 0;
        if (table == 0) return (parentPointer, index, 0);
        var pointer = 0x020000 | data.ReadWord(0x020000 + table + index);
        var length = script.ReadByte(pointer);
        var count = length is >= 1 and <= 129 ? length : 1;
        memory.WriteByte(2, 2); memory.WriteWord(0, pointer & 65535);
        for (var i = 0; i < count; i++) memory.WriteByte(0x1600 + i, script.ReadByte(pointer + i + 1));
        memory.WriteByte(0x22, length - 1 - count);
        memory.WriteByte(0x1600 + count, 0xFF); StartFragment(); return (pointer, count, count);
    }

    private void StartFragment() { SetPhase(5); memory.WriteWord(0x1646, 0); }

    private void WriteCanned(ref int x, int token)
    {
        var pointer = 0x070000 | data.ReadWord(0x07939E + (token & 15) * 2);
        for (var i = 0; i < 65536; i++)
        {
            var value = script.ReadByte(pointer + i);
            if (value == 0xFF) return;
            if (value == 0xFC) WriteWord(ref x, 0x2532); else WriteGlyph(ref x, value);
        }
        throw new InvalidDataException("Canned message fragment has no terminator.");
    }

    private void WriteGlyph(ref int x, int value)
    {
        if (value is >= 0xA0 and < 0xE8)
        {
            memory.WriteWord(0x3000 + ((x - 0x40) & 65535), value < 0xD2 ? 0x2440 : 0x2441);
            value -= value < 0xB9 ? 0x97 : value < 0xD2 ? 0x70 : value < 0xD7 ? 0xB5 : 0x7A;
        }
        memory.WriteByte(0x3000 + x, value); x = (x + 1) & 65535;
        memory.WriteByte(0x3000 + x, 0x24); x = (x + 1) & 65535;
    }

    private void WriteWord(ref int x, int value) { memory.WriteWord(0x3000 + x, value); x = (x + 2) & 65535; }
    private void Increment(int address, int count = 1) => memory.WriteByte(address, memory.ReadByte(address) + count);
    private void SetPhase(int phase) => memory.WriteByte(0x71B, (memory.ReadByte(0x71B) & 0xF0) | phase);
    private void Finish(int x)
    {
        memory.WriteWord(0x728, x); memory.WriteByte(0x1D0, memory.ReadByte(0x1D1)); SetPhase(3);
    }

    // 01:B67A appends a full HUD upload; it does not use the battle HUD's empty-queue arbitration.
    internal void QueueHud()
    {
        if (memory.ReadByte(0xD66) == 0x1D) return;
        var address = 0x800;
        while (address < 0xAF8 && memory.ReadByte(address) >= 0x80) address += 8;
        if (address >= 0xAF8) throw new InvalidDataException("Message HUD upload queue is full.");
        memory.WriteByte(address + 8, 0); memory.WriteByte(address, 0x80);
        memory.WriteWord(address + 1, 0x2C00); memory.WriteWord(address + 3, 0x3000);
        memory.WriteByte(address + 5, 0x7E); memory.WriteWord(address + 6, 0x800);
        hudQueued?.Invoke(address);
    }
}

// The cursor is retained for additional ordinary writes in the same frame. State transitions are in WRAM.
public sealed record OriginalMessageTileStep(OriginalVisualTileLocation Cursor, int Token);
