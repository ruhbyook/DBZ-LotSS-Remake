using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcBattleUiHudChecks
{
    public static object Verify(OriginalEffectData source)
    {
        var words = 0;
        foreach (var value in new[] { 0, 1, 9, 10, 99, 100, 999, 1000, 9999, 10000, 15999, 16000, 32767, 60000, 65535 })
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            new OriginalPlanningMenuArtwork(source, memory).Number16(value, 0x108);
            var expected = new List<byte>();
            for (var index = 0; index < 8; index++)
            {
                var word = memory.ReadWord(0x3108 + index * 2);
                if (word == 0) break;
                expected.Add((byte)word);
            }
            if (!expected.SequenceEqual(PcBattleUiNumbers.WordGlyphs(value)))
                throw new InvalidDataException("Source planning word glyphs differ for " + value);
            words++;
        }
        var gauges = 0;
        foreach (var maximum in new[] { 0, 1, 31, 32, 100, 1000, 60000, 65535 })
        foreach (var hp in new[] { 0, 1, maximum / 2, maximum })
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            memory.WriteWord(0xE03, hp); memory.WriteWord(0xE0A, maximum); memory.WriteWord(0x20, 0xA6);
            new OriginalBattleSelectionHud(source, memory).DrawGauge(0xE00);
            var expected = Enumerable.Range(0, 4).Select(index => (ushort)memory.ReadWord(0x30A6 + index * 2));
            if (!expected.SequenceEqual(PcBattleUiNumbers.GaugeTiles(hp, maximum)))
                throw new InvalidDataException($"Source HP gauge differs for{hp}/{maximum}.");
            gauges++;
        }
        return new { Passed = true, SourceWordFormats = words, SourceFixedPointGauges = gauges,
            MaximumHpKi = 65535, MaximumBattlePower = 0xFFFFFF, SourceCpuExecuted = false };
    }
}
