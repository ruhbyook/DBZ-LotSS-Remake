using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal sealed class OriginalTileMapBuffer(OriginalEffectData data, EffectVmMemory memory)
{
    public void Clear()
    {
        for (var address = 0x10000; address < 0x11000; address++) memory.WriteByte(address, 0);
    }

    public void Mirror()
    {
        for (var row = 0; row < 22; row++)
        for (var x = 0; x < 16; x++)
        {
            var left = 0x10000 + row * 64 + x * 2;
            var right = 0x10000 + row * 64 + 62 - x * 2;
            var a = memory.ReadWord(left); var b = memory.ReadWord(right);
            memory.WriteWord(left, b ^ 0x4000); memory.WriteWord(right, a ^ 0x4000);
        }
    }

    // 05:EAA4: FFFE changes the destination; FFFF ends the map.
    public void LoadWords(int pointer)
    {
        var destination = data.ReadWord(pointer); pointer += 2;
        for (var consumed = 0; consumed < 0x8000; consumed += 2)
        {
            var value = data.ReadWord(pointer); pointer += 2;
            if (value == 0xFFFF) return;
            if (value == 0xFFFE) { destination = data.ReadWord(pointer); pointer += 2; }
            else { memory.WriteWord(0x10000 + destination, value); destination = (destination + 2) & 0xFFFF; }
        }
        throw new InvalidDataException("Unterminated original tile map.");
    }

    public void QueueTransfer(int destination = 0x6000, int length = 0x580)
    {
        memory.WriteWord(0x801, destination); memory.WriteWord(0x803, 0); memory.WriteWord(0x806, length);
        memory.WriteByte(0x805, 0x7F); memory.WriteByte(0x800, 0x80); memory.WriteByte(0x808, 0);
    }
}
