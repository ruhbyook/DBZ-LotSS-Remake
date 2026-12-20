using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public readonly record struct OriginalFieldObjectResult(bool Blocked, bool SceneRequested = false, byte? Script = null, int? ObjectAddress = null);

/// <summary>Original field object loading and the two movement-interaction passes.</summary>
public sealed class OriginalFieldObjects(OriginalEffectData data, EffectVmMemory memory)
{
    private int B(int address) => memory.ReadByte(address);
    private int W(int address) => memory.ReadWord(address);
    private void B(int address, int value) => memory.WriteByte(address, value);
    private void W(int address, int value) => memory.WriteWord(address, value);

    // 03:91FC loads 32 six-byte map records, then applies the consumed-object story flags.
    public int LoadMapObjects()
    {
        var index = B(0x1A0);
        if (index >= 48)
            index = B(0xD87) == 4 ? 0x30 : B(0xD87) == 0x0C ? 0x32 : B(0x1BD) == 0x9E ? 0x15 : B(0x1BD) == 0x9F ? 0x14 : 0x31;
        var pointer = 0x020000 | data.ReadWord(0x02E4C8 + index * 2);
        var ids = new List<byte>();
        for (var i = 0; ; i++)
        {
            var id = data.ReadByte(pointer + i); if (id == 255) break;
            if (i == 32) throw new InvalidDataException("Too many original map objects.");
            ids.Add(id);
        }
        for (var address = 0x1000; address < 0x10C0; address += 6) B(address, 0);
        for (var i = 0; i < ids.Count; i++)
        {
            var address = 0x1000 + i * 6; var id = ids[i]; var record = 0x02E629 + id * 5;
            var flags = 0x80 | data.ReadByte(record);
            if ((flags & 31) >= 0x12) flags |= 0x40;
            B(address, flags); B(address + 1, id);
            W(address + 2, data.ReadWord(record + 1)); W(address + 4, data.ReadWord(record + 3));
            if ((flags & 31) != 15) continue;
            var consumedIndex = (id - 0xB8) & 255;
            var condition = data.ReadByte(0x0392AF + consumedIndex) & 31;
            if ((B(0x170 + (condition >> 3)) & (1 << (condition & 7))) != 0)
                B(address, consumedIndex is 0x0B or 0x0E or 0x11 or 0x14 or 0x18 ? 0 : flags + 1);
        }
        B(0x1000 + ids.Count * 6, 0);
        return ids.Count;
    }

    // 03:93FA (overworld) / 03:9336 (interior), both populate the 16 seven-byte records.
    public int LoadInteractionObjects()
    {
        var interior = B(0x1A1) >= 128;
        var index = interior ? B(0x1BD) : B(0x1A0);
        if (!interior && index >= 48) throw new InvalidDataException("Invalid overworld object map.");
        var pointer = 0x020000 | data.ReadWord((interior ? 0x02ED17 : 0x02EAAC) + index * 2);
        var ids = new List<(byte Id, bool Hidden)>();
        for (var i = 0; ; i++)
        {
            if (i == 256) throw new InvalidDataException("Unterminated field object list.");
            var id = data.ReadByte(pointer + i); if (id == 255) break;
            var condition = data.ReadByte((interior ? 0x02EF23 : 0x02ECCF) + id);
            var bit = condition & 31;
            ids.Add((id, condition != 255 && (B(0x170 + (bit >> 3)) & (1 << (bit & 7))) != 0));
        }
        if (ids.Count(item => !item.Hidden) > 16) throw new InvalidDataException("Too many original interaction objects.");
        for (var address = 0x1180; address < 0x11F0; address += 7) B(address, 0);
        var slot = 0x1180;
        foreach (var item in ids)
        {
            B(slot + 1, item.Id);
            if (item.Hidden) continue;
            B(slot, 0x80); B(slot + 6, 0); slot += 7;
        }
        B(slot, 0);
        for (var address = 0x1180; address < slot; address += 7)
        {
            var id = B(address + 1);
            if (interior)
            {
                var record = 0x02EEA2 + id * 3;
                W(address + 2, data.ReadByte(record)); W(address + 4, data.ReadByte(record + 1));
                B(address, B(address) | data.ReadByte(record + 2));
            }
            else
            {
                var record = 0x02EB67 + id * 5; var flags = data.ReadByte(record);
                B(address, B(address) | (flags & 127));
                if (flags >= 128) B(address + 6, 2);
                B(address + 1, id + 0x30);
                W(address + 2, data.ReadWord(record + 1)); W(address + 4, data.ReadWord(record + 3));
            }
        }
        return (slot - 0x1180) / 7;
    }

    // 03:D38B follows the training-triggered reload requested by OriginalFieldEncounters.
    public void RefreshTrainingPoses()
    {
        for (var address = 0x1180; address < 0x11F0; address += 7)
        {
            var type = B(address) & 31;
            if (type is >= 0x14 and < 0x18) B(address + 6, data.ReadByte(0x03D3B5 + type - 0x14));
        }
    }

    public OriginalFieldObjectResult CheckInteractionObjects()
    {
        if ((B(0x1BC) & 1) != 0) return new(false);
        var (x, y) = ProbePoint();
        for (var address = 0x1180; address < 0x11F0; address += 7)
        {
            if (B(address) < 128 || !Overlaps(address, x, y, 0x039A28)) continue;
            return new(true, Script: RequestObjectScript(address), ObjectAddress: address);
        }
        return new(false);
    }

    public OriginalFieldObjectResult CheckMapObjects()
    {
        var (x, y) = ProbePoint();
        if ((B(0x1BC) & 1) != 0) return new(false);
        for (var address = 0x1000; address < 0x10C0; address += 6)
        {
            var flags = B(address);
            if (flags < 128 || !Overlaps(address, x, y, 0x039AA8)) continue;
            var type = flags & 31;
            if ((type == 0x19 && (B(0xD59) & 1) != 0) || type == 0x1A)
            {
                B(0x1A0, type == 0x19 ? 0x15 : 0x14);
                B(0x25, 3); B(0x24, 0); B(0x716, 0xA1);
                // These branches retain carry set, so the current movement step is allowed.
                return new(false, SceneRequested: true, ObjectAddress: address);
            }
            // 03:96D8/96DF/96E8/96F1 all branch to 03:972B (CLC/RTL).
            // An overlapping non-enterable object still blocks movement.
            if (flags >= 0xC0 || B(address + 1) >= 0xA0 || (B(0x44) & 15) != 8 || type == 0x0A)
                return new(true, ObjectAddress: address);
            if (type == 5 && B(0x1A0) == 0x0B)
            {
                B(0x1D8, 0x2C); B(0x1648, 0x80);
                return new(true, Script: 0x2C, ObjectAddress: address);
            }
            B(0x1306, 0x84); B(0x1308, 0);
            B(0x1BD, B(address + 1)); B(0x24, 1); B(0x25, 3); B(0x716, 0xA1); B(0xD87, flags & 63);
            return new(true, SceneRequested: true, ObjectAddress: address);
        }
        return new(false);
    }

    private (int X, int Y) ProbePoint()
    {
        var x = W(0x1A2); var y = W(0x1A4);
        switch (B(0xD59) & 3)
        {
            case 0: y += 4; break;
            case 1: y -= 8; break;
            case 2: x -= 4; break;
            case 3: x += 4; break;
        }
        return (x & 65535, y & 65535);
    }

    private bool Overlaps(int address, int x, int y, int table)
    {
        var entry = table + (B(address) & 63) * 2;
        var halfWidth = data.ReadByte(entry); var halfHeight = data.ReadByte(entry + 1);
        return ((W(address + 2) - x + halfWidth) & 65535) < ((halfWidth * 2) & 255) &&
            ((W(address + 4) - y + halfHeight) & 65535) < ((halfHeight * 2) & 255);
    }

    private byte? RequestObjectScript(int address)
    {
        if (B(0x1A1) >= 128 || (B(0x1BC) & 1) != 0) return null;
        var entry = 0x03F0E9 + (((B(address + 1) - 0x30) * 2) & 255);
        var condition = data.ReadByte(entry);
        if (condition == 0xFE || (condition != 0xFF && (B(0x170 + (condition >> 3)) & (1 << (condition & 7))) != 0) || B(0x1648) >= 128)
            return null;
        var script = data.ReadByte(entry + 1);
        B(0x1D8, script); B(0x1648, 0x80);
        return script;
    }
}
