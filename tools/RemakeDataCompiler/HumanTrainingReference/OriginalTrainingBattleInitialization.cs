using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// The sequence-10 branch and King Kai's empty low-sequence branch of 05:C468.
internal sealed class OriginalTrainingBattleInitialization(OriginalEffectData data, EffectVmMemory memory)
{
    internal IReadOnlyList<OriginalPpuWrite> Initialize()
    {
        // 05:C474..C490 returns before the scripted effect setup when the
        // request sequence is below 10. King Kai's card request takes this
        // branch with special-training state retained by scene 15.
        if (memory.Bytes.Length == 0x20000 && memory.ReadByte(0x24) == 4 &&
            memory.ReadByte(0x1D6) == 0x80 && (memory.ReadByte(0x1E7) & 2) != 0 &&
            memory.ReadByte(0x15E8) < 0x10)
            return [];
        if (memory.Bytes.Length != 0x20000 || memory.ReadByte(0x15E8) != 0x10 || (memory.ReadByte(0x1D6) & 0x60) == 0x60)
            throw new NotSupportedException("Training initialization requires scripted battle request 10 outside the special battle override.");
        B(0x14C1, 0x10); B(0x15E8, 0);
        foreach (var address in new[] { 0x153B, 0x153C, 0x1546, 0x1551, 0x14FD, 0x1507, 0x1517, 0x1700, 0xAC }) B(address, 0);
        B(0x1480, 0x80); B(0x29, 15); memory.WriteWord(0x33, 0); memory.WriteWord(0x35, 0);
        var writes = new List<OriginalPpuWrite>
        { new(0x2106, 0), new(0x2123, 0), new(0x2124, 0), new(0x2125, 0), new(0x2126, 255), new(0x2128, 255) };
        B(0x17D2, 1); writes.AddRange(new OriginalBattleBackgroundInitialization(data, memory).Initialize());
        B(0x14C2, 0); B(0x716, 0);
        writes.AddRange(new OriginalBattleEffectSetup(memory).Start(0x63));
        B(0xB0, 0); B(0x14E8, 2); B(0x14CC, 3); B(0x14CD, 3); B(0xAB, 0x19);
        foreach (var actor in new[] { 0x1400, 0x1440 })
        { for (var i = 0x20; i < 0x40; i++) B(actor + i, 0); B(actor, 0xC0); }
        B(0x1401, 0x23); B(0x1441, 0x1B); B(0x145C, 0x1B);
        var presentation = new OriginalCounterattackPresentation(data, memory);
        presentation.InitializeActors(); RaiseActors();
        B(0x1401, 0x0B); B(0x1441, 0x0C);
        presentation.InitializeActors(); presentation.ResetScroll(); RaiseActors();
        return writes;
    }

    private void RaiseActors() { B(0x1427, 2); B(0x1467, 2); }
    private void B(int address, int value) => memory.WriteByte(address, value);
}
