using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// Appends original four-byte sprite layouts to the shared 0400/0600 OAM buffers.
public sealed class OriginalSpriteLayoutWriter(OriginalEffectData data, EffectVmMemory memory)
{
    // 00:85F5 accepts already projected byte coordinates, a tile offset and bank-bit override.
    public int AppendFieldLayout()
    {
        var pointer = memory.ReadLong(0); var cursor = memory.ReadWord(0x55); var start = cursor;
        if ((cursor & 3) != 0 || cursor > 512) throw new InvalidDataException("Invalid original OAM allocation cursor.");
        var size = (Read(pointer) & 1) << 1;
        memory.WriteByte(4, size); // 00:85F5 retains the field layout's size bit in DP $04.
        for (var offset = 1; offset < 65536; offset += 4)
        {
            if (cursor == 512 || Read(pointer + offset) == 128)
            {
                memory.WriteWord(0x55, cursor); return (cursor - start) / 4;
            }
            var y = memory.ReadByte(0x0A) + (sbyte)Read(pointer + offset);
            if (y is < 0 or >= 240) continue;
            memory.WriteByte(0x401 + cursor, y);
            memory.WriteByte(0x402 + cursor, Read(pointer + offset + 1) + memory.ReadByte(0x12));
            var flags = memory.ReadByte(3); var attribute = Read(pointer + offset + 2);
            memory.WriteByte(0x403 + cursor, ((attribute ^ flags) & 254) | (attribute & 1) | memory.ReadByte(0x10));
            var xOffset = Read(pointer + offset + 3);
            if ((flags & 64) != 0) xOffset = (byte)(248 - xOffset);
            var x = memory.ReadByte(0x0C) + (sbyte)xOffset;
            if (x >= 256) { memory.WriteByte(0x401 + cursor, 240); continue; }
            memory.WriteByte(0x400 + cursor, x);
            var packed = 0x600 + (cursor >> 4); var shift = (cursor & 12) >> 1;
            memory.WriteByte(packed, (memory.ReadByte(packed) & ~(3 << shift)) | ((size | (x < 0 ? 1 : 0)) << shift));
            cursor += 4;
        }
        throw new InvalidDataException("Unterminated original field sprite layout.");
    }

    // 05:C3FB is shared by hit markers and ground shadows.
    internal int AppendImpactLayout(int tableOffset)
    {
        memory.WriteWord(0, data.ReadWord(0x1081ED + tableOffset));
        memory.WriteByte(2, 0x10); memory.WriteByte(3, 0x20);
        memory.WriteByte(9, memory.ReadByte(0x14C2) & 1); memory.WriteByte(0x0E, 0xA8);
        return Append(cameraRelative: true);
    }

    // 00:85B9 (camera-relative) or 05:9626 (byte coordinates, no camera).
    public int Append(bool cameraRelative)
    {
        var pointer = memory.ReadLong(0);
        var cursor = memory.ReadWord(0x55);
        if ((cursor & 3) != 0 || cursor > 0x200)
            throw new InvalidDataException("Invalid original OAM allocation cursor.");
        var start = cursor;
        if (cameraRelative)
        {
            memory.WriteWord(0x12, memory.ReadWord(0x0A) - memory.ReadWord(0x35));
            memory.WriteWord(0x14, memory.ReadWord(0x0C) - memory.ReadWord(0x33));
        }
        var size = (Read(pointer) & 1) << 1;
        memory.WriteByte(4, size);
        var terminated = false;
        for (var offset = 1; offset < 0x10000; offset += 4)
        {
            if (cursor == 0x200) { terminated = true; break; }
            var y = Read(pointer + offset);
            if (y == 0x80) { terminated = true; break; }
            var flags = memory.ReadByte(3);
            if ((flags & 0x80) != 0) y = unchecked((byte)(0xF8 - y));
            int screenY;
            if (cameraRelative)
            {
                memory.WriteByte(8, y);
                if (y >= 128) memory.WriteByte(5, (-y) & 255);
                screenY = (memory.ReadWord(0x12) + (sbyte)y) & 0xFFFF;
                memory.WriteByte(0x10, screenY);
                if (screenY >= memory.ReadByte(0x0E)) continue;
            }
            else
            {
                screenY = (memory.ReadByte(0x0A) + y) & 0xFF;
                if (screenY < 0xF0 && screenY >= memory.ReadByte(0x0E)) continue;
            }
            memory.WriteByte(0x401 + cursor, screenY);
            memory.WriteByte(0x402 + cursor, Read(pointer + offset + 1));
            var attributes = Read(pointer + offset + 2);
            memory.WriteByte(0x403 + cursor, ((flags & 0xFE) ^ attributes) | memory.ReadByte(9));
            var x = Read(pointer + offset + 3);
            if ((flags & 0x40) != 0) x = unchecked((byte)(0xF8 - x));
            var screenX = cameraRelative ? (memory.ReadWord(0x14) + (sbyte)x) & 0xFFFF
                : (memory.ReadByte(0x0C) + x) & 0xFF;
            var high = 0;
            if (cameraRelative)
            {
                memory.WriteByte(6, 0);
                if (x >= 128) memory.WriteByte(5, (-x) & 255);
                memory.WriteByte(0x10, screenX);
                if (screenX >= 0x100 && screenX < 0xFF00)
                {
                    // The original leaves tile/attributes written but reuses this OAM slot.
                    memory.WriteByte(0x401 + cursor, 0xF0);
                    continue;
                }
                high = screenX >= 0xFF00 ? 1 : 0;
                memory.WriteByte(6, high);
            }
            memory.WriteByte(0x400 + cursor, screenX);
            var packedAddress = 0x600 + (cursor >> 4);
            var shift = (cursor & 12) >> 1;
            memory.WriteByte(packedAddress, (memory.ReadByte(packedAddress) & ~(3 << shift)) | ((size | high) << shift));
            cursor += 4;
        }
        if (!terminated && cursor != 0x200) throw new InvalidDataException("Unterminated original sprite layout.");
        memory.WriteWord(0x55, cursor);
        return (cursor - start) / 4;
    }

    private byte Read(int address) => (address >> 16) is 0x7E or 0x7F
        ? (byte)memory.ReadByte(address - 0x7E0000) : data.ReadByte(address);
}
