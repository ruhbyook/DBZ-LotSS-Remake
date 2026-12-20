using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

/// <summary>03:B203's field-script/first-map player construction, distinct from level-up accumulation.</summary>
internal sealed class OriginalPlayerConstruction(OriginalEffectData data, EffectVmMemory memory)
{
    internal static bool Supports(int identity, int level) => identity is >= 0 and < 12 && level >= 1 && level <= (identity == 11 ? 3 : 48);

    internal void Construct(int slot, int identity, int level)
    {
        if ((uint)slot >= 9 || !Supports(identity, level)) throw new ArgumentOutOfRangeException(nameof(slot), "Unsupported original player construction.");
        var a = 0xB00 + slot * 32;
        memory.WriteByte(0x10, identity); memory.WriteByte(0x11, level);
        memory.WriteByte(a + 28, identity); memory.WriteByte(a, 0xC0);
        level = identity == 7 ? Math.Max(level, 17) : level; memory.WriteByte(a + 2, level);
        var pointer = data.ReadWord(0x02C13B + identity * 2); var row = 0x020000 + pointer + (level - 1) * 11;
        memory.WriteWord(0, pointer); memory.WriteByte(2, 2);
        memory.WriteWord(a + 7, data.ReadWord(row)); memory.WriteByte(a + 9, data.ReadByte(row + 2));
        memory.WriteWord(a + 15, data.ReadWord(row + 3)); memory.WriteByte(a + 17, data.ReadByte(row + 5));
        memory.WriteWord(a + 10, data.ReadWord(row + 6)); memory.WriteWord(a + 12, data.ReadWord(row + 8));
        memory.WriteByte(a + 14, data.ReadByte(row + 10));
        if (identity is >= 8 and <= 10)
        {
            var fixedRow = 0x02B214 + (identity + 0x1A) * 14;
            memory.WriteWord(a + 10, data.ReadWord(fixedRow + 2)); memory.WriteWord(a + 12, data.ReadWord(fixedRow + 7));
            memory.WriteWord(a + 7, data.ReadWord(fixedRow + 4)); memory.WriteByte(a + 9, data.ReadByte(fixedRow + 6));
            memory.WriteByte(a + 14, data.ReadByte(fixedRow + 10)); memory.WriteByte(a + 2, data.ReadByte(fixedRow + 1));
        }
        var battler = data.ReadByte(0x008AE5 + identity); memory.WriteByte(a + 1, battler);
        memory.WriteByte(a + 27, data.ReadByte(0x02B214 + battler * 14));
        memory.WriteWord(a + 3, memory.ReadWord(a + 10)); memory.WriteWord(a + 5, memory.ReadWord(a + 12));
        memory.WriteByte(a + 23, data.ReadByte(0x02B21D + battler * 14));
    }

    // 03:EA95, called by scene six's first-map party setup. Other reset/cinematic owners are separate.
    internal void ConstructFirstMapParty()
    { Construct(0, 0, 1); Construct(1, 2, 1); memory.WriteByte(0x1BB, 2); }
}
