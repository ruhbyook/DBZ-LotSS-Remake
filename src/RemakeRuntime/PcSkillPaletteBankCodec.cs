using System.Security.Cryptography;
using System.Text;

namespace DbzLotss.RemakeRuntime;

// Resolved native palette records. Image references retain their existing
// catalogue positions and every array retains its original order and values.
public static class PcSkillPaletteBankCodec
{
    public const string Entry = "battle/skill-palettes.bin";
    private const int Version = 1;
    private const int MaximumFrames = 1800;
    private const int PaletteBytes = 512;
    private const int EntryPhases = 256;
    private const int MotionBytes = 15 * sizeof(int);
    private const int MinimumFrameBytes = sizeof(int) + 1 + sizeof(int) * 2 + EntryPhases * sizeof(int);
    private const int MinimumClipBytes = sizeof(int) * 5 + 1 + MotionBytes + MinimumFrameBytes * 2;
    private static readonly byte[] Magic = "LOTSSPCPAL"u8.ToArray();

    public static byte[] Write(PcSkillPaletteData data, IReadOnlyList<PcImage> images)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(images);
        if (data.Images is null || data.Clips is null || data.Clips.Length == 0 ||
            data.Palettes is null || data.Palettes.Length == 0)
            throw new InvalidDataException("Missing native palette bank arrays.");
        var catalogue = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var index = 0; index < images.Count; index++)
        {
            var image = images[index];
            if (image is null || image.Id is null || !catalogue.TryAdd(image.Id, index))
                throw new InvalidDataException("Invalid native image catalogue.");
        }
        var indexed = new HashSet<int>();
        using var output = new MemoryStream();
        using var writer = new BinaryWriter(output, Encoding.UTF8, leaveOpen: true);
        writer.Write(Magic);
        writer.Write(Version);
        writer.Write(images.Count);
        writer.Write(data.Images.Length);
        writer.Write(data.Clips.Length);
        writer.Write(data.Palettes.Length);
        foreach (var item in data.Images)
        {
            if (item is null || item.Image is null || !catalogue.TryGetValue(item.Image, out var index) ||
                !indexed.Add(index) || item.Indices is null || !IndexedGeometry(images[index]) ||
                item.Indices.LongLength != (long)images[index].Width * images[index].Height)
                throw new InvalidDataException("Invalid indexed palette image.");
            writer.Write(index);
            writer.Write(item.Indices.Length);
            writer.Write(item.Indices);
        }
        foreach (var palette in data.Palettes)
        {
            if (palette is null || palette.Length != PaletteBytes)
                throw new InvalidDataException("Invalid native CGRAM row.");
            writer.Write(palette);
        }

        int Image(string? id, bool background)
        {
            if (id is null && background) return -1;
            if (id is null || !catalogue.TryGetValue(id, out var index) || !indexed.Contains(index) ||
                !ReferenceGeometry(images[index], background))
                throw new InvalidDataException("Invalid indexed palette texture reference.");
            return index;
        }

        void Sprites(PcEffectSprite[] sprites)
        {
            if (sprites is null || sprites.Length > 128)
                throw new InvalidDataException("Invalid native palette sprite count.");
            writer.Write(sprites.Length);
            foreach (var sprite in sprites)
            {
                if (sprite is null || sprite.X is < -256 or > 255 || sprite.Y is < 0 or > 255 ||
                    sprite.Depth is not (3 or 6 or 9 or 12))
                    throw new InvalidDataException("Invalid native palette sprite.");
                writer.Write(Image(sprite.Image, background: false));
                writer.Write(sprite.X);
                writer.Write(sprite.Y);
                writer.Write((byte)((sprite.Mirror ? 1 : 0) | (sprite.Flip ? 2 : 0)));
                writer.Write(sprite.Depth.Value);
            }
        }

        void Frames(PcSkillPaletteFrame[] frames, int? expected = null)
        {
            if (frames is null || frames.Length is < 1 or > MaximumFrames || expected is { } count && frames.Length != count)
                throw new InvalidDataException("Invalid native palette frame count.");
            writer.Write(frames.Length);
            foreach (var frame in frames)
            {
                if (frame is null || frame.Background is null || frame.Front is null || frame.Back is null ||
                    frame.Front.Length + frame.Back.Length > 128 || frame.Palettes is null || frame.Palettes.Length != EntryPhases)
                    throw new InvalidDataException("Invalid native palette frame.");
                writer.Write(Image(frame.Background.Image, background: true));
                writer.Write((byte)((frame.Background.Fill is not null ? 1 : 0) | (frame.Body is not null ? 2 : 0)));
                if (frame.Background.Fill is { } fill)
                {
                    writer.Write(fill.R);
                    writer.Write(fill.G);
                    writer.Write(fill.B);
                }
                if (frame.Body is { } body)
                {
                    writer.Write(body.LeftColumns);
                    writer.Write(body.RightColumns);
                    var shadowFlags = body.Shadows is { } shadows
                        ? 8 | (shadows.Enabled ? 1 : 0) | (shadows.Left ? 2 : 0) | (shadows.Right ? 4 : 0)
                        : 0;
                    writer.Write((byte)shadowFlags);
                }
                Sprites(frame.Front);
                Sprites(frame.Back);
                foreach (var palette in frame.Palettes)
                {
                    if ((uint)palette >= data.Palettes.Length)
                        throw new InvalidDataException("Invalid native palette row reference.");
                    writer.Write(palette);
                }
            }
        }

        var clipIds = new HashSet<int>();
        foreach (var clip in data.Clips)
        {
            if (clip is null || clip.Clip < 0 || !clipIds.Add(clip.Clip) || clip.Phases is null || clip.Phases.Length is < 1 or > 8)
                throw new InvalidDataException("Invalid native palette clip.");
            writer.Write(clip.Clip);
            Frames(clip.Frames);
            writer.Write(clip.Phases.Length);
            var phases = new HashSet<int>();
            foreach (var phase in clip.Phases)
            {
                if (phase is null || (uint)phase.Phase > 7 || !phases.Add(phase.Phase) || phase.Motion is null ||
                    phase.Motion.Length != clip.Frames.Length)
                    throw new InvalidDataException("Invalid native palette geometry phase.");
                writer.Write((byte)phase.Phase);
                writer.Write(phase.Motion.Length);
                foreach (var motion in phase.Motion)
                {
                    ValidateMotion(motion);
                    writer.Write(motion.LeftX); writer.Write(motion.LeftY); writer.Write(motion.LeftPose); writer.Write(motion.LeftFlags);
                    writer.Write(motion.RightX); writer.Write(motion.RightY); writer.Write(motion.RightPose); writer.Write(motion.RightFlags);
                    writer.Write(motion.CameraX); writer.Write(motion.CameraY);
                    writer.Write(motion.NearX); writer.Write(motion.NearY); writer.Write(motion.FarX); writer.Write(motion.FarY);
                    writer.Write(motion.Layers);
                }
                Frames(phase.Frames, clip.Frames.Length);
            }
        }
        writer.Flush();
        return output.ToArray();
    }

    public static PcSkillPaletteData Read(byte[] bytes, PcSkillPaletteBankAsset asset, IReadOnlyList<PcImage> images)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(images);
        if (asset.Entry != Entry || asset.CatalogueCount != images.Count || asset.ImageCount < 0 || asset.ImageCount > images.Count ||
            asset.ClipCount < 1 || asset.PaletteCount < 1 || asset.Sha256 is null || asset.Sha256.Length != 64 ||
            !asset.Sha256.Equals(Convert.ToHexString(SHA256.HashData(bytes)), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Invalid native palette bank descriptor.");
        using var input = new MemoryStream(bytes, writable: false);
        using var reader = new BinaryReader(input, Encoding.UTF8, leaveOpen: true);
        try
        {
            long Remaining() => input.Length - input.Position;
            int Count(int maximum, int minimumBytes)
            {
                var count = reader.ReadInt32();
                if (count < 0 || count > maximum || count > Remaining() / minimumBytes)
                    throw new InvalidDataException("Invalid native palette bank count.");
                return count;
            }
            byte Flags(int valid)
            {
                var value = reader.ReadByte();
                if ((value & ~valid) != 0) throw new InvalidDataException("Invalid native palette bank flags.");
                return value;
            }
            byte[] Bytes(int count)
            {
                if (count < 0 || count > Remaining()) throw new InvalidDataException("Truncated native palette bank.");
                var result = reader.ReadBytes(count);
                if (result.Length != count) throw new InvalidDataException("Truncated native palette bank.");
                return result;
            }
            if (!Bytes(Magic.Length).AsSpan().SequenceEqual(Magic) || reader.ReadInt32() != Version)
                throw new InvalidDataException("Unknown native palette bank version.");
            var catalogueCount = reader.ReadInt32();
            var imageCount = Count(images.Count, 8);
            var clipCount = Count(Array.MaxLength, MinimumClipBytes);
            var paletteCount = Count(Array.MaxLength, PaletteBytes);
            if (catalogueCount != asset.CatalogueCount || imageCount != asset.ImageCount ||
                clipCount != asset.ClipCount || paletteCount != asset.PaletteCount)
                throw new InvalidDataException("Native palette bank counts differ from the descriptor.");

            var indexed = new HashSet<int>();
            var indexedIds = new HashSet<string>(StringComparer.Ordinal);
            var paletteImages = new PcSkillPaletteImage[imageCount];
            for (var at = 0; at < imageCount; at++)
            {
                var index = reader.ReadInt32();
                var count = Count(256 * 128, 1);
                if ((uint)index >= images.Count || images[index] is not { } image || image.Id is null ||
                    !indexed.Add(index) || !indexedIds.Add(image.Id) || !IndexedGeometry(image) ||
                    count != (long)image.Width * image.Height)
                    throw new InvalidDataException("Invalid indexed palette image catalogue.");
                paletteImages[at] = new(image.Id, Bytes(count));
            }
            if (paletteCount > Remaining() / PaletteBytes)
                throw new InvalidDataException("Truncated native CGRAM catalogue.");
            var palettes = new byte[paletteCount][];
            for (var at = 0; at < palettes.Length; at++) palettes[at] = Bytes(PaletteBytes);

            string? Image(bool background)
            {
                var index = reader.ReadInt32();
                if (background && index == -1) return null;
                if ((uint)index >= images.Count || !indexed.Contains(index) || !ReferenceGeometry(images[index], background))
                    throw new InvalidDataException("Invalid indexed palette texture reference.");
                return images[index].Id;
            }
            PcEffectSprite[] Sprites()
            {
                var count = Count(128, 14);
                if (count == 0) return [];
                var sprites = new PcEffectSprite[count];
                for (var at = 0; at < sprites.Length; at++)
                {
                    var image = Image(background: false)!;
                    var x = reader.ReadInt32();
                    var y = reader.ReadInt32();
                    var flags = Flags(3);
                    var depth = reader.ReadByte();
                    if (x is < -256 or > 255 || y is < 0 or > 255 || depth is not (3 or 6 or 9 or 12))
                        throw new InvalidDataException("Invalid native palette sprite placement.");
                    sprites[at] = new(image, x, y, (flags & 1) != 0, (flags & 2) != 0) { Depth = depth };
                }
                return sprites;
            }
            PcSkillPaletteFrame[] Frames(int? expected = null)
            {
                var count = Count(MaximumFrames, MinimumFrameBytes);
                if (count == 0 || expected is { } length && count != length)
                    throw new InvalidDataException("Native palette frame clock differs.");
                var frames = new PcSkillPaletteFrame[count];
                for (var at = 0; at < frames.Length; at++)
                {
                    var image = Image(background: true);
                    var flags = Flags(3);
                    PcBattleBackdrop? fill = (flags & 1) == 0 ? null : new(reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
                    PcSkillPaletteBody? body = null;
                    if ((flags & 2) != 0)
                    {
                        var left = reader.ReadByte();
                        var right = reader.ReadByte();
                        var shadows = Flags(15);
                        if (shadows != 0 && (shadows & 8) == 0)
                            throw new InvalidDataException("Orphaned native palette shadow flags.");
                        body = new(left, right, shadows == 0 ? null : new((shadows & 1) != 0, (shadows & 2) != 0, (shadows & 4) != 0));
                    }
                    var front = Sprites();
                    var back = Sprites();
                    if (front.Length + back.Length > 128) throw new InvalidDataException("Too many native palette sprites.");
                    var phases = new int[EntryPhases];
                    input.ReadExactly(System.Runtime.InteropServices.MemoryMarshal.AsBytes(phases.AsSpan()));
                    if (!BitConverter.IsLittleEndian)
                        for (var phase = 0; phase < phases.Length; phase++)
                            phases[phase] = System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(phases[phase]);
                    if (phases.AsSpan().ContainsAnyExceptInRange(0, paletteCount - 1))
                        throw new InvalidDataException("Invalid native palette row reference.");
                    frames[at] = new(new(image, fill), front, back, phases) { Body = body };
                }
                return frames;
            }

            if (clipCount > Remaining() / MinimumClipBytes)
                throw new InvalidDataException("Truncated native palette clip catalogue.");
            var clips = new PcSkillPaletteClip[clipCount];
            var clipIds = new HashSet<int>();
            for (var at = 0; at < clips.Length; at++)
            {
                var index = reader.ReadInt32();
                if (index < 0 || !clipIds.Add(index)) throw new InvalidDataException("Invalid native palette clip reference.");
                var frames = Frames();
                var count = Count(8, 1 + sizeof(int) * 2 + MotionBytes + MinimumFrameBytes);
                if (count == 0) throw new InvalidDataException("Missing native palette geometry phases.");
                var phases = new PcSkillPalettePhase[count];
                var phaseIds = new HashSet<byte>();
                for (var phase = 0; phase < phases.Length; phase++)
                {
                    var id = reader.ReadByte();
                    var motionCount = Count(MaximumFrames, MotionBytes);
                    if (id > 7 || !phaseIds.Add(id) || motionCount != frames.Length)
                        throw new InvalidDataException("Invalid native palette geometry phase clock.");
                    var motion = new PcMotionFrame[motionCount];
                    for (var frame = 0; frame < motion.Length; frame++)
                    {
                        var value = new PcMotionFrame(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(),
                            reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(),
                            reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
                        ValidateMotion(value);
                        motion[frame] = value;
                    }
                    phases[phase] = new(id, motion, Frames(frames.Length));
                }
                clips[at] = new(index, frames) { Phases = phases };
            }
            if (input.Position != input.Length) throw new InvalidDataException("Trailing native palette bank bytes.");
            return new() { Images = paletteImages, Clips = clips, Palettes = palettes };
        }
        catch (EndOfStreamException error)
        {
            throw new InvalidDataException("Truncated native palette bank.", error);
        }
    }

    private static bool IndexedGeometry(PcImage image) =>
        (image.Width is 8 or 16) && image.Height == image.Width || image.Width == 256 && image.Height == 128;

    private static bool ReferenceGeometry(PcImage image, bool background) => background
        ? image.Width == 256 && image.Height == 128
        : (image.Width is 8 or 16) && image.Height == image.Width;

    private static void ValidateMotion(PcMotionFrame? frame)
    {
        if (frame is null || frame.LeftPose is < 0 or > 127 || frame.RightPose is < 0 or > 127 ||
            frame.LeftFlags is < 0 or > 255 || frame.RightFlags is < 0 or > 255 || frame.Layers is < 0 or > 255)
            throw new InvalidDataException("Invalid native palette motion pose.");
    }
}

public sealed record PcSkillPaletteBankAsset(string Entry, string Sha256, int CatalogueCount, int ImageCount, int ClipCount, int PaletteCount);