using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// The ordinary scene-four entry tail at 05:80C9..816B, after the battle
// roster/action helpers. The earlier 05:8098 calls remain a separate boundary.
internal sealed class OriginalKingKaiSceneFourEntryTail(OriginalEffectData data, EffectVmMemory memory)
{
    internal IReadOnlyList<OriginalPpuWrite> Initialize()
    {
        if (memory.Bytes.Length != 0x20000 || memory.ReadByte(0x24) != 4 ||
            memory.ReadByte(0x25) is not (2 or 13) ||
            memory.ReadByte(0x1D6) != 0x80 || memory.ReadByte(0x1E7) != 2 ||
            memory.ReadByte(0x15E8) >= 0x10 || memory.ReadByte(0x61) != 2)
            throw new NotSupportedException("Scene-four entry tail requires its special-training battle setup.");

        return InitializeShared();
    }

    internal IReadOnlyList<OriginalPpuWrite> InitializeRaditz()
    {
        if (memory.Bytes.Length != 0x20000 || memory.ReadByte(0x24) != 4 ||
            memory.ReadByte(0x25) != 2 || memory.ReadByte(0x61) != 2 ||
            memory.ReadByte(0xEA3) != 5 || memory.ReadByte(0x15E8) != 0 ||
            memory.ReadByte(0x14C1) != 0 || memory.ReadByte(0x1D6) != 0)
            throw new NotSupportedException("Scene-four entry tail requires ordinary Raditz setup.");
        return InitializeShared();
    }

    private IReadOnlyList<OriginalPpuWrite> InitializeShared()
    {

        // 05:81EB retains the hand and field scroll for a later menu return.
        for (var i = 0; i < 12; i++) memory.WriteByte(0x17C6 + i, memory.ReadByte(0x140 + i));
        memory.WriteWord(0x17D3, memory.ReadWord(0x33));
        memory.WriteWord(0x17D5, memory.ReadWord(0x35));
        // 1C:802E clears the battle camera and its working scroll words.
        for (var i = 0; i < 16; i++) memory.WriteByte(0x17D7 + i, 0);
        memory.WriteWord(0x33, 0); memory.WriteWord(0x35, 0);
        var writes = new OriginalBattleBackgroundInitialization(data, memory).Initialize();
        foreach (var actor in new[] { 0x1420, 0x1460, 0x1480, 0x14A0 }) memory.WriteByte(actor, 0x80);
        memory.WriteWord(0x14DD, 0xFFFF);
        memory.WriteByte(0x14DF, 0); memory.WriteByte(0x14C7, 0);
        memory.WriteByte(0xB0, 0); memory.WriteByte(0xAC, 0); memory.WriteByte(0xAB, 0);
        return writes;
    }
}
