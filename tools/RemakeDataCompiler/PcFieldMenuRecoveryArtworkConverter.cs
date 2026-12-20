using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcFieldMenuRecoveryArtworkConverter
{
    public static void Populate(OriginalEffectData source, PcFieldMenuArtwork art)
    {
        var dimensions = source.ReadWord(0x02E0F2 + 0x15 * 4);
        art.Windows.Add(0x15, new PcBattleUiWindow(source.ReadWord(0x02E0F4 + 0x15 * 4),
            dimensions & 255, dimensions >> 8, source.ReadWord(0x02E233 + 0x15 * 3)));
        var itemWindow = source.ReadWord(0x02E0F2 + 0x16 * 4);
        art.Windows.Add(0x16, new PcBattleUiWindow(source.ReadWord(0x02E0F4 + 0x16 * 4),
            itemWindow & 255, itemWindow >> 8, source.ReadWord(0x02E233 + 0x16 * 3)));
        var memory = new EffectVmMemory(new byte[0x20000]);
        var labels = new OriginalPlanningMenuArtwork(source, memory);
        labels.Label(0x18, 0x00EA);
        labels.Label(0x19, 0x01AA);
        labels.Template(0x2B);
        OriginalHudResource.Draw(source, memory, 0x2A, 0x00B4, 0);
        OriginalHudResource.Draw(source, memory, 0x2C, 0x01B4, null);
        art.RecoveryTemplate = Enumerable.Range(0, 1024)
            .Select(index => (ushort)memory.ReadWord(0x3000 + index * 2)).ToArray();
    }
}
