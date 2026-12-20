using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcSkillPaletteBankMalformedChecks
{
    internal static object Run()
    {
        var checks = 0;
        var refusals = new List<string>();
        void Check(bool yes, string why) { checks++; if (!yes) throw new InvalidDataException(why); }
        PcImage[] images = [new("tiny/bg", "tiny-bg.rgba", 256, 128, 0, 0, new string('0', 64)),
            new("tiny/fx", "tiny-fx.rgba", 8, 8, 0, 0, new string('0', 64))];
        var data = Tiny();
        var bytes = PcSkillPaletteBankCodec.Write(data, images);
        var asset = new PcSkillPaletteBankAsset(PcSkillPaletteBankCodec.Entry, Hash(bytes), images.Length,
            data.Images.Length, data.Clips.Length, data.Palettes.Length);
        var decoded = PcSkillPaletteBankCodec.Read(bytes, asset, images);
        Check(JsonSerializer.Serialize(data) == JsonSerializer.Serialize(decoded), "Tiny palette metadata round-trips every record and optional value exactly.");
        Check(PcSkillPaletteBankCodec.Write(decoded, images).AsSpan().SequenceEqual(bytes), "Native palette wire encoding is stable after decoding.");
        Check(decoded.Clips[0].Frames[0].Body is null && decoded.Clips[0].Frames[1].Body is { Shadows: null } &&
              decoded.Clips[0].Frames[2].Body is { Shadows: { Enabled: false, Left: true, Right: false } } &&
              decoded.Palettes[1].All(value => value == 255),
            "Null body, null shadows, explicit shadow flags and raw high palette bits remain distinct.");

        void Refuse(string name, byte[] input, PcSkillPaletteBankAsset descriptor)
        {
            var refused = false;
            try { _ = PcSkillPaletteBankCodec.Read(input, descriptor, images); }
            catch (InvalidDataException) { refused = true; }
            Check(refused, "Malformed native palette bank was accepted " + name);
            refusals.Add(name);
        }
        void Alter(string name, Action<byte[]> change)
        {
            var input = bytes.ToArray(); change(input);
            Refuse(name, input, asset with { Sha256 = Hash(input) });
        }
        Refuse("descriptor entry", bytes, asset with { Entry = "battle/other.bin" });
        Refuse("descriptor hash", bytes, asset with { Sha256 = new string('0', 64) });
        Refuse("descriptor catalogue count", bytes, asset with { CatalogueCount = images.Length + 1 });
        Refuse("descriptor indexed-image count", bytes, asset with { ImageCount = data.Images.Length - 1 });
        Refuse("descriptor clip count", bytes, asset with { ClipCount = data.Clips.Length + 1 });
        Refuse("descriptor palette count", bytes, asset with { PaletteCount = data.Palettes.Length + 1 });
        Alter("wire magic", input => input[0] ^= 1);
        Alter("wire version", input => BinaryPrimitives.WriteInt32LittleEndian(input.AsSpan(10), 2));
        Alter("wire catalogue count", input => BinaryPrimitives.WriteInt32LittleEndian(input.AsSpan(14), images.Length + 1));
        Alter("wire negative image count", input => BinaryPrimitives.WriteInt32LittleEndian(input.AsSpan(18), -1));
        Alter("wire excessive clip count", input => BinaryPrimitives.WriteInt32LittleEndian(input.AsSpan(22), int.MaxValue));
        Alter("wire negative palette count", input => BinaryPrimitives.WriteInt32LittleEndian(input.AsSpan(26), -1));
        Alter("wire image reference", input => BinaryPrimitives.WriteInt32LittleEndian(input.AsSpan(30), images.Length));
        Alter("wire index-mask length", input => BinaryPrimitives.WriteInt32LittleEndian(input.AsSpan(34), 32767));
        foreach (var length in new[] { 0, 9, 13, 29, bytes.Length - 1 })
        {
            var shortInput = bytes.AsSpan(0, length).ToArray();
            Refuse("truncation " + length, shortInput, asset with { Sha256 = Hash(shortInput) });
        }
        var trailing = bytes.Concat(new byte[] { 0 }).ToArray();
        Refuse("trailing byte", trailing, asset with { Sha256 = Hash(trailing) });
        var invalid = Tiny();
        invalid.Clips[0].Phases[0].Motion[0] = invalid.Clips[0].Phases[0].Motion[0] with { LeftPose = 128 };
        var badWrite = false;
        try { _ = PcSkillPaletteBankCodec.Write(invalid, images); }
        catch (InvalidDataException) { badWrite = true; }
        Check(badWrite, "The writer refuses an invalid motion pose.");
        return new { Passed = true, Checks = checks, Refused = refusals, InvalidWriterPoseRefused = badWrite,
            RoundTripBytes = bytes.Length, OriginalCpuExecuted = false, SyntheticCodecFixtureOnly = true };
    }

    private static PcSkillPaletteData Tiny()
    {
        var frames = new[]
        {
            new PcSkillPaletteFrame(new(null, null), [], [], Enumerable.Range(0, 256).Select(value => value & 1).ToArray()),
            new PcSkillPaletteFrame(new("tiny/bg", new(0, 17, 255)),
                [new("tiny/fx", -256, 0, true, false) { Depth = 3 }],
                [new("tiny/fx", 255, 255, false, true) { Depth = 12 }], new int[256]) { Body = new(0xAA, 0x55, null) },
            new PcSkillPaletteFrame(new(null, new(0, 0, 0)), [], [], new int[256]) { Body = new(255, 0, new(false, true, false)) }
        };
        var motion = new PcMotionFrame(100, 96, 17, 64, 160, 96, 18, 128, -4, 6, 1, 2, 3, 4, 24);
        return new()
        {
            Images = [new("tiny/bg", Enumerable.Range(0, 32768).Select(value => (byte)value).ToArray()), new("tiny/fx", new byte[64])],
            Palettes = [Enumerable.Range(0, 512).Select(value => (byte)value).ToArray(), Enumerable.Repeat((byte)255, 512).ToArray()],
            Clips = [new(7, frames) { Phases = Enumerable.Range(0, 8).Select(phase =>
                new PcSkillPalettePhase(phase, Enumerable.Repeat(motion with { CameraY = phase }, frames.Length).ToArray(), frames)).ToArray() }]
        };
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}
