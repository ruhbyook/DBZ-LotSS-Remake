using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace DbzLotss.RemakeRuntime;

public static partial class PcSkillBankCodec
{
    internal static PcSkillClip[] ReadDeferred(byte[] bytes, PcSkillBankAsset asset, IReadOnlyList<PcImage> images, List<int>? lengths = null)
    {
        if (asset.Entry != Entry || asset.ClipCount < 1 || asset.ClipCount > (bytes.Length - magic.Length - 8) / 89 || asset.Audio is null ||
            asset.Audio.Length != asset.ClipCount ||
            !Convert.ToHexString(SHA256.HashData(bytes)).Equals(asset.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Invalid native skill bank asset.");
        var position = magic.Length;
        var catalogue = images.ToArray();
        try
        {
            if (!bytes.AsSpan(0, magic.Length).SequenceEqual(magic) ||
                ReadInt32() != asset.ClipCount || ReadInt32() != catalogue.Length)
                throw new InvalidDataException("Native skill bank catalogue differs.");

            // The descriptor guarantees at least magic + header + one clip.
            // Keep all structural validation eager, using offsets over the same
            // authenticated packed bytes rather than stream position calls.
            int ReadInt32()
            {
                if (sizeof(int) > bytes.Length - position) throw new EndOfStreamException();
                var value = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(position, sizeof(int)));
                position += sizeof(int);
                return value;
            }
            byte ReadByte()
            {
                if (position == bytes.Length) throw new EndOfStreamException();
                return bytes[position++];
            }
            int Count(int maximum)
            {
                var count = ReadInt32();
                if (count < 0 || count > maximum)
                    throw new InvalidDataException("Invalid native animation count.");
                return count;
            }
            void Skip(int count)
            {
                if (count < 0 || count > bytes.Length - position)
                    throw new InvalidDataException("Truncated native animation data.");
                position += count;
            }

            var clips = new PcSkillClip[asset.ClipCount];
            for (var index = 0; index < clips.Length; index++)
            {
                var start = position;
                var frames = Count(1800);
                var cues = Count(1800 * 128);
                var audio = asset.Audio[index];
                if (frames == 0 || audio is null || audio.Frames != frames || audio.Cues is null || audio.Cues.Length != cues)
                    throw new InvalidDataException("Native animation/audio clock differs.");
                Skip(checked(cues * 8));
                for (var frame = 0; frame < frames; frame++)
                {
                    Skip(15 * sizeof(int));
                    var front = Count(128);
                    Skip(front * 14);
                    var back = Count(128);
                    if (front + back > 128) throw new InvalidDataException("Too many native animation sprites.");
                    Skip(back * 14 + 1 + sizeof(int));
                    var fill = ReadByte();
                    if (fill > 1) throw new InvalidDataException("Invalid native animation flags.");
                    Skip(fill * 3 + 3 + sizeof(int));
                }
                var length = checked(position - start);
                if (lengths != null) { lengths.Add(length); continue; }
                clips[index] = new(frames, () =>
                {
                    // Reuse the exhaustive decoder on this unchanged clip's bytes.
                    // Its result stays private to this clip and retains mutable
                    // caller-visible arrays and exact source frame ordering.
                    using var selected = new MemoryStream(magic.Length + 8 + length);
                    using (var writer = new BinaryWriter(selected, Encoding.UTF8, leaveOpen: true))
                    {
                        writer.Write(magic);
                        writer.Write(1);
                        writer.Write(catalogue.Length);
                        writer.Write(bytes, start, length);
                    }
                    var packed = selected.ToArray();
                    var descriptor = new PcSkillBankAsset(Entry,
                        Convert.ToHexString(SHA256.HashData(packed)), 1, [audio]);
                    return Read(packed, descriptor, catalogue)[0];
                });
            }
            if (position != bytes.Length) throw new InvalidDataException("Trailing native animation data.");
            return clips;
        }
        catch (EndOfStreamException error)
        {
            throw new InvalidDataException("Truncated native animation data.", error);
        }
    }
}
