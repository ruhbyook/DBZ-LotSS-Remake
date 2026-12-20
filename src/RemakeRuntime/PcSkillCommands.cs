using System.IO.Compression;

namespace DbzLotss.RemakeRuntime;

// Skill clips keep their frame and sound clocks. Instructions update the
// previous pose, camera and two ordered layers of moving effect sprites.
// Expansion feeds the existing battle decoder, including its integrity checks.
internal static class PcSkillCommands
{
    private const int Front = 1 << 22, Back = 1 << 23;
    private const int Channels = 22;
    private readonly record struct Sprite(int Image, int X, int Y, ushort Flags);

    private sealed class Frame
    {
        public readonly int[] Values = new int[Channels];
        public readonly Sprite[] Near = new Sprite[128], Far = new Sprite[128];
        public int NearCount, FarCount;

        public void Read(BinaryReader input)
        {
            // Left/right position, pose, flags, camera planes and layer mask.
            for (int i = 0; i < 15; i++) Values[i] = input.ReadInt32();
            NearCount = ReadSprites(input, Near);
            FarCount = ReadSprites(input, Far);
            Values[15] = input.ReadByte(); // shadows
            Values[16] = input.ReadInt32(); // overlay
            Values[17] = input.ReadBoolean()
                ? input.ReadByte() | (input.ReadByte() << 8) | (input.ReadByte() << 16) : -1;
            Values[18] = input.ReadByte(); // left/right visibility
            Values[19] = input.ReadByte();
            Values[20] = input.ReadByte(); // guard flags
            Values[21] = input.ReadInt32(); // terrain
        }

        public void Write(BinaryWriter output)
        {
            for (int i = 0; i < 15; i++) output.Write(Values[i]);
            WriteSprites(output, Near.AsSpan(0, NearCount));
            WriteSprites(output, Far.AsSpan(0, FarCount));
            output.Write(checked((byte)Values[15]));
            output.Write(Values[16]);
            var fill = Values[17];
            output.Write(fill != -1);
            if (fill != -1)
            {
                output.Write((byte)fill);
                output.Write((byte)(fill >> 8));
                output.Write(checked((byte)(fill >> 16)));
            }
            for (int i = 18; i <= 20; i++) output.Write(checked((byte)Values[i]));
            output.Write(Values[21]);
        }

        private static int ReadSprites(BinaryReader input, Sprite[] sprites)
        {
            int count = input.ReadInt32();
            if ((uint)count > sprites.Length) throw new InvalidDataException("Too many sprites.");
            for (int i = 0; i < count; i++)
                sprites[i] = new(input.ReadInt32(), input.ReadInt32(), input.ReadInt32(), input.ReadUInt16());
            return count;
        }

        private static void WriteSprites(BinaryWriter output, ReadOnlySpan<Sprite> sprites)
        {
            output.Write(sprites.Length);
            foreach (var sprite in sprites)
            {
                output.Write(sprite.Image);
                output.Write(sprite.X);
                output.Write(sprite.Y);
                output.Write(sprite.Flags);
            }
        }

        public int Changes(Frame prior)
        {
            int mask = 0;
            for (int i = 0; i < Channels; i++) if (Values[i] != prior.Values[i]) mask |= 1 << i;
            if (!Near.AsSpan(0, NearCount).SequenceEqual(prior.Near.AsSpan(0, prior.NearCount))) mask |= Front;
            if (!Far.AsSpan(0, FarCount).SequenceEqual(prior.Far.AsSpan(0, prior.FarCount))) mask |= Back;
            return mask;
        }

        public void Record(BinaryWriter writer, Frame prior, int mask)
        {
            writer.Write7BitEncodedInt(mask);
            for (int i = 0; i < Channels; i++)
                if ((mask & (1 << i)) != 0) Delta(writer, Values[i] - prior.Values[i]);
            if ((mask & Front) != 0) RecordLayer(writer, Near.AsSpan(0, NearCount), prior.Near.AsSpan(0, prior.NearCount));
            if ((mask & Back) != 0) RecordLayer(writer, Far.AsSpan(0, FarCount), prior.Far.AsSpan(0, prior.FarCount));
        }

        public void Apply(BinaryReader reader, int mask)
        {
            if ((uint)mask >= 1 << 24) throw new InvalidDataException("Invalid motion mask.");
            for (int i = 0; i < Channels; i++)
                if ((mask & (1 << i)) != 0) Values[i] += Delta(reader);
            if ((mask & Front) != 0) NearCount = ApplyLayer(reader, Near, NearCount);
            if ((mask & Back) != 0) FarCount = ApplyLayer(reader, Far, FarCount);
        }
    }

    private static void Delta(BinaryWriter writer, int n) => writer.Write7BitEncodedInt((n << 1) ^ (n >> 31));
    private static int Delta(BinaryReader reader)
    {
        int n = reader.Read7BitEncodedInt();
        return (n >>> 1) ^ -(n & 1);
    }

    // Move the entire formation by the first sprite's displacement. Only
    // individual exceptions (new artwork, drift or flags) need extra commands.
    private static void RecordLayer(BinaryWriter writer, ReadOnlySpan<Sprite> sprites, ReadOnlySpan<Sprite> prior)
    {
        writer.Write((byte)sprites.Length);
        if (sprites.IsEmpty) return;
        var origin = prior.IsEmpty ? default : prior[0];
        int dx = sprites[0].X - origin.X, dy = sprites[0].Y - origin.Y;
        Delta(writer, dx);
        Delta(writer, dy);
        for (int i = 0; i < sprites.Length; i++)
        {
            var old = i < prior.Length ? prior[i] : origin;
            var next = sprites[i];
            int x = next.X - old.X - dx, y = next.Y - old.Y - dy;
            int bits = (next.Image == old.Image ? 0 : 1) | (x == 0 ? 0 : 2) |
                (y == 0 ? 0 : 4) | (next.Flags == old.Flags ? 0 : 8);
            if (bits == 0) continue;
            writer.Write((byte)(i + 1));
            writer.Write((byte)bits);
            if ((bits & 1) != 0) Delta(writer, next.Image - old.Image);
            if (x != 0) Delta(writer, x);
            if (y != 0) Delta(writer, y);
            if ((bits & 8) != 0) writer.Write(next.Flags);
        }
        writer.Write((byte)0);
    }

    private static int ApplyLayer(BinaryReader reader, Sprite[] sprites, int previous)
    {
        int count = reader.ReadByte();
        if (count > sprites.Length) throw new InvalidDataException("Invalid motion sprite count.");
        if (count == 0) return 0;
        var origin = previous == 0 ? default : sprites[0];
        int dx = Delta(reader), dy = Delta(reader);
        int update = reader.ReadByte() - 1;
        for (int i = 0; i < count; i++)
        {
            var old = i < previous ? sprites[i] : origin;
            int id = old.Image, x = old.X + dx, y = old.Y + dy;
            ushort flags = old.Flags;
            if (update == i)
            {
                int bits = reader.ReadByte();
                if (bits is < 1 or > 15) throw new InvalidDataException("Invalid sprite change.");
                if ((bits & 1) != 0) id += Delta(reader);
                if ((bits & 2) != 0) x += Delta(reader);
                if ((bits & 4) != 0) y += Delta(reader);
                if ((bits & 8) != 0) flags = reader.ReadUInt16();
                update = reader.ReadByte() - 1;
            }
            sprites[i] = new(id, x, y, flags);
        }
        if (update != -1) throw new InvalidDataException("Invalid sprite order.");
        return count;
    }

    private static int CopyClock(BinaryReader reader, BinaryWriter writer)
    {
        int frames = reader.ReadInt32(), cues = reader.ReadInt32();
        if (frames is < 1 or > 1800 || cues is < 0 or > 1800 * 128)
            throw new InvalidDataException("Invalid skill clock.");
        writer.Write(frames);
        writer.Write(cues);
        for (int i = 0; i < cues * 2; i++) writer.Write(reader.ReadInt32());
        return frames;
    }

    public static byte[] Encode(byte[] source, int offset, int[] lengths)
    {
        using var input = new BinaryReader(new MemoryStream(source, offset, lengths.Sum(), false));
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        foreach (var length in lengths)
        {
            long end = input.BaseStream.Position + length;
            int frames = CopyClock(input, writer);
            var prior = new Frame();
            var next = new Frame();
            int held = 0;
            void FlushHold()
            {
                if (held == 0) return;
                writer.Write7BitEncodedInt(0);
                writer.Write7BitEncodedInt(held);
                held = 0;
            }
            for (int i = 0; i < frames; i++)
            {
                next.Read(input);
                int changes = next.Changes(prior);
                if (changes == 0) { held++; continue; }
                FlushHold();
                next.Record(writer, prior, changes);
                (prior, next) = (next, prior);
            }
            FlushHold();
            if (input.BaseStream.Position != end) throw new InvalidDataException("Skill boundary differs.");
        }
        var commands = stream.GetBuffer().AsSpan(0, checked((int)stream.Length));
        var packed = new byte[BrotliEncoder.GetMaxCompressedLength(commands.Length)];
        if (!BrotliEncoder.TryCompress(commands, packed, out int size, quality: 5, window: 20))
            throw new InvalidDataException("Cannot pack movement instructions.");
        return packed[..size];
    }

    public static byte[] Decode(byte[] packed, int[] lengths)
    {
        using var compressed = new MemoryStream(packed, false);
        using var stream = new BrotliStream(compressed, CompressionMode.Decompress);
        using var reader = new BinaryReader(new BufferedStream(stream, 65536));
        var bytes = new byte[lengths.Sum()];
        using var output = new BinaryWriter(new MemoryStream(bytes));
        foreach (var length in lengths)
        {
            long end = output.BaseStream.Position + length;
            int remaining = CopyClock(reader, output);
            var frame = new Frame();
            while (remaining > 0)
            {
                int mask = reader.Read7BitEncodedInt();
                int duration = mask == 0 ? reader.Read7BitEncodedInt() : 1;
                if (duration < 1 || duration > remaining) throw new InvalidDataException("Invalid pose duration.");
                if (mask != 0) frame.Apply(reader, mask);
                for (int i = 0; i < duration; i++) frame.Write(output);
                remaining -= duration;
            }
            if (output.BaseStream.Position != end) throw new InvalidDataException("Incorrect skill duration.");
        }
        if (reader.BaseStream.ReadByte() != -1) throw new InvalidDataException("Trailing movement instructions.");
        return bytes;
    }
}
