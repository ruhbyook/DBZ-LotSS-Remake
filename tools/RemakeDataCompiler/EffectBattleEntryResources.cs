using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeDataCompiler;

// Offline read closure for the real battle screen and selection header.
public static class EffectBattleEntryResources
{
    public static ushort[] Collect(IEffectGraphicsData data, EffectGraphicsProgramData programs)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(programs);
        void Span(int address, int count)
        {
            for (var index = 0; index < count; index++) data.ReadByte(address + index);
        }
        Span(0x058205, 1);
        Span(0x1D9568, 64);
        Span(0x1D95A9, 36);
        Span(0x1D8445, 16);
        Span(0x1D8D80, 11 * 9);
        Span(0x1D8DE3, 17);
        Span(0x1D8DF4, 23);
        Span(0x1D8E0B, 47);

        var memory = new EffectVmMemory(new byte[0x20000]);
        new EffectBattleScreenResources(data, memory, new EffectVideoMemory()).Initialize();
        // These are the finite resource IDs used by1D:83D0's card renderer.
        foreach (var id in Enumerable.Range(0x0F, 0x1B).Concat(new[] { 0x38, 0x43 }).Distinct())
        {
            var pointer = 0x020000 | data.ReadWord(0x02DA16 + id * 2);
            var width = data.ReadByte(pointer);
            var height = data.ReadByte(pointer + 1);
            var columns = width <= 0x80 ? width + 1 : 1;
            var rows = height <= 0x80 ? height + 1 : 1;
            Span(pointer, checked(4 + columns * rows * 2));
        }

        var actors = new EffectActorGraphics(data);
        var portraits = new EffectBattlePortrait(data, memory);
        for (var identity = 0; identity < 106; identity++)
        {
            if (!actors.HasIdentity(identity)) continue;
            portraits.RefreshSelected(0, identity);
            portraits.RefreshSelected(1, identity);
        }
        foreach (var identity in new[] { 0xFE, 0xFF })
        {
            portraits.RefreshSelected(0, identity);
            portraits.RefreshSelected(1, identity);
        }

        var messages = new HashSet<ushort>();
        for (var action = 0; action <= 80; action++)
            messages.Add(data.ReadByte(0x1D8E3A + action));
        for (var index = 0; index < 47; index++)
        {
            var message = data.ReadByte(0x1D8E0B + index);
            if (message != 0xFF) messages.Add(message);
        }
        messages.UnionWith(new ushort[] { 0, 5, 0x3B, 0x42, 0x50, 0x57, 0x5D, 0x97, 0xB6, 0xB7, 0xEA, 0x148, 0x26 });
        return EffectBattleCaptionResources.Collect(data, programs, messages);
    }
}
