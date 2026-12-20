using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcSceneBoundaryFadeChecks
{
    internal static object Run(byte[] rom)
    {
        var source = new OriginalEffectData(rom);
        var checks = 0;
        var rows = new List<object>();
        void Check(bool value, string reason)
        {
            checks++;
            if (!value) throw new InvalidDataException(reason);
        }
        foreach (var command in new byte[] { 0xA1, 0x81, 0x41, 0x61 })
        {
            var initial = command >= 128 ? (byte)15 : (byte)0;
            var memory = new EffectVmMemory(new byte[0x20000]);
            memory.WriteByte(0x716, command); memory.WriteByte(0x29, initial);
            var native = new PcSceneBoundaryFade(command, initial);
            var ticks = 0;
            var picture = Enumerable.Range(0, 32 * 32 * 4).Select(i => (byte)(i * 13)).ToArray();
            for (var at = 3; at < picture.Length; at += 4) picture[at] = 255;
            var sourceMosaicSize = 1;
            var originalPicture = picture.ToArray();
            while (memory.ReadByte(0x716) != 0)
            {
                var services = new OriginalFrameServices(source, memory);
                services.ExecuteScreenFade();
                var mosaic = services.ExecuteMosaic();
                native.Advance();
                Check(native.Command == memory.ReadByte(0x716) && native.Phase == memory.ReadByte(0x71A) &&
                    native.Delay == memory.ReadByte(0x719) && native.Brightness == memory.ReadByte(0x29),
                    $"Source/native fade registers {command:X2}/{ticks}");
                if (mosaic.Count != 0)
                    Check(native.MosaicSize == (mosaic[^1].Value >> 4) + 1, "Source/native mosaic size after the same fade service.");
                if (mosaic.Count != 0) sourceMosaicSize = (mosaic[^1].Value >> 4) + 1;
                var rendered = native.Render(picture, 32);
                for (var y = 0; y < 32; y++)
                for (var x = 0; x < 32; x++)
                for (var channel = 0; channel < 3; channel++)
                {
                    var sourcePixel = ((y - y % sourceMosaicSize) * 32 + x - x % sourceMosaicSize) * 4;
                    Check(rendered[(y * 32 + x) * 4 + channel] ==
                        picture[sourcePixel + channel] * memory.ReadByte(0x29) / 15,
                        "Source register-derived background mosaic and brightness pixels.");
                }
                rendered[0] ^= 255;
                Check(picture.SequenceEqual(originalPicture) && !ReferenceEquals(rendered, native.Render(picture, 32)),
                    "Rendering owns fresh pixels and retains the captured source picture.");
                Check(++ticks < 128, "The source fade reaches its natural finite boundary.");
            }
            Check(native.Completed && native.Brightness == (command >= 128 ? 0 : 15),
                "The native fade completes at the original terminal brightness.");
            rows.Add(new { Command = command, Ticks = ticks });
        }
        return new { Passed = true, Checks = checks, Cases = rows, OriginalCpuExecuted = false };
    }
}
