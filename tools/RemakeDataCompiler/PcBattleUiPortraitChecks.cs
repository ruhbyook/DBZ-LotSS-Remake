using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcBattleUiPortraitChecks
{
    // Compares complete sprites through the independent original OAM raster.
    // The source loader writes private graphics memory; no CPU is invoked.
    public static int Verify(PcBattleUiData art, OriginalEffectData data)
    {
        var comparisons = 0;
        foreach (var identity in new[] { 0, 1, 9, 59, 80 })
        foreach (var profile in new[]
        {
            (Request:0xC0,Flags:0xC1,Destination:0x1000,X:120,Y:32,Objects:0,Images:art.Portraits),
            (Request:0xA0,Flags:0xA0,Destination:0x0E00,X:176,Y:48,Objects:0,Images:art.ItemPortraits),
            (Request:0xA0,Flags:0xA6,Destination:0x2C00,X:32,Y:192,Objects:1,Images:art.LeftPortraits),
            (Request:0xA0,Flags:0xA8,Destination:0x2C80,X:224,Y:192,Objects:1,Images:art.RightPortraits)
        })
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            memory.WriteByte(0x61, 1);
            memory.WriteByte(0xD75, profile.Request); memory.WriteWord(0xD7A, profile.Destination);
            memory.WriteByte(0xD00, profile.Flags); memory.WriteByte(0xD01, identity);
            memory.WriteByte(0xD02, profile.Y); memory.WriteByte(0xD03, profile.X);
            var portraits = new OriginalUiPortraits(data, memory);
            portraits.RefreshRequested();
            var vram = new byte[65536];
            foreach (var queue in new[] { 0x800, 0x808 })
                memory.Bytes.Slice(memory.ReadWord(queue + 3), memory.ReadWord(queue + 6))
                    .CopyTo(vram.AsMemory(memory.ReadWord(queue + 1) * 2));
            portraits.AppendObjects();
            var video = new OriginalVideoMemory(vram, memory.Bytes.Slice(0x200, 512).ToArray(),
                memory.Bytes.Slice(0x400, 544).ToArray());
            var original = OriginalSpriteLayerRenderer.Render(video, (byte)profile.Objects);
            var native = new byte[original.Length];
            var image = profile.Images[identity];
            var left = profile.X + image.OriginX;
            var top = profile.Y - 1 + image.OriginY;
            for (var y = 0; y < image.Height; y++)
            for (var x = 0; x < image.Width; x++)
            {
                var at = (y * image.Width + x) * 4;
                if (image.Pixels[at + 3] != 0 && (uint)(left + x) < 256 && (uint)(top + y) < 224)
                    image.Pixels.AsSpan(at, 4).CopyTo(native.AsSpan(((top + y) * 256 + left + x) * 4, 4));
            }
            if (!original.AsSpan().SequenceEqual(native))
                throw new InvalidDataException($"Original whole portrait differs for identity{identity}/request{profile.Request:X2}/destination{profile.Destination:X4}.");
            comparisons++;
        }
        return comparisons;
    }
}
