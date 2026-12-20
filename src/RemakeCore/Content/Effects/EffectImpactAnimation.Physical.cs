namespace DbzLotss.RemakeCore.Content.Effects;

public sealed partial class EffectImpactAnimation
{
    // 05:F3AA. Tier0 is retained only when the battle's01E7 bit80 is set.
    private void UpdatePhysicalBlast()
    {
        ClearTileMaps();
        if (B(0x1546) == 0x80)
        {
            B(0xB0, B(0xB0) & 0xFD);
            W(0x10, 0x162);
            W(0x17DD, 0);

            // 05:99E7 loads a raw map through00:C5ED into7F:0000.
            // Its table index is a byte offset and advances by three.
            var index = W(0x10);
            W(0x10, index + 3);
            var pointer = data.ReadWord(0x1D85F7 + index) |
                data.ReadByte(0x1D85F9 + index) << 16;
            new EffectGraphicsResourceLoader(data, memory).LoadRaw(pointer, 0x10000);
            var horizontal = 0x50;
            if (Active != 0x1440)
            {
                MirrorTileMap();
                // F952 leaves the last left-hand tile cursor and the
                // exhausted16-word row counter in shared direct page.
                W(0, (22 - 1) * 64 + 30);
                W(4, 0xFFFF);
                horizontal = 0xFFB0;
            }
            W(0x17DB, horizontal);
            Transfer();
            B(0x1546, B(0x1546) + 1);
            return;
        }

        Transfer();
        W(0x801, 0x6400);
        W(0x803, 0x800);
        for (var index = 63; index >= 0; index--)
            B(0x240 + index, B(0x280 + index));
        B(0x715, B(0x715) + 1);
        Ppu(0x210B, 0x42);
        Ppu(0x2108, 0x61);
        B(0x1546, 0);
    }
}
