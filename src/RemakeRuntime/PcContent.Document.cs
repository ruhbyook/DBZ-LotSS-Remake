using System.Buffers;
using System.Buffers.Text;
using System.Text.Json.Serialization;
using System.Security.Cryptography;
using System.Text.Json;
namespace DbzLotss.RemakeRuntime;

public sealed partial class PcContent
{
    private static readonly JsonSerializerOptions DocumentJsonOptions = new() { DefaultBufferSize = 1024 * 1024, Converters = { new ArtworkBytes() } };

    // Older packs escape every '+' in base64 artwork. Decode these large
    // strings directly as UTF-8. Leave uncommon escapes to the JSON reader.
    private sealed class ArtworkBytes : JsonConverter<byte[]>
    {
        public override byte[] Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.String || reader.HasValueSequence ||
                !reader.ValueIsEscaped || reader.ValueSpan.Length < 4096)
                return reader.GetBytesFromBase64();

            var source = reader.ValueSpan;
            var buffer = ArrayPool<byte>.Shared.Rent(source.Length);
            try
            {
                var size = 0;
                int slash;
                while ((slash = source.IndexOf((byte)'\\')) >= 0)
                {
                    if (!source[slash..].StartsWith("\\u002B"u8)) return reader.GetBytesFromBase64();
                    source[..slash].CopyTo(buffer.AsSpan(size));
                    size += slash;
                    buffer[size++] = (byte)'+';
                    source = source[(slash + 6)..];
                }
                source.CopyTo(buffer.AsSpan(size));
                var bytes = buffer.AsSpan(0, size + source.Length);
                if (bytes.Length % 4 != 0) return reader.GetBytesFromBase64();
                var padding = bytes.EndsWith("=="u8) ? 2 : bytes.EndsWith("="u8) ? 1 : 0;
                var decoded = GC.AllocateUninitializedArray<byte>(bytes.Length / 4 * 3 - padding);
                if (Base64.DecodeFromUtf8(bytes, decoded, out _, out var length) != OperationStatus.Done || length != decoded.Length)
                    return reader.GetBytesFromBase64();
                return decoded;
            }
            finally { ArrayPool<byte>.Shared.Return(buffer); }
        }

        public override void Write(Utf8JsonWriter writer, byte[] value, JsonSerializerOptions options)
            => writer.WriteBase64StringValue(value);
    }

    // The large JSON entry used to allocate its complete decompressed byte[]
    // before hashing and parsing. Authenticate the exact bytes as the same
    // strict parser reads them instead. All data/bank validation still finishes
    // before PcContent is published; no failure moves into the first battle.
    private (PcGameData Data,string Identity) ReadGameDocument()
    {
        var asset=archive.GetEntry("game.json")??throw new InvalidDataException("Missing PC content: game.json");
        var length=checked((int)asset.Length); // Keep the earlier entry-size bound.
        using var input=asset.Open();
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var authenticated=new DocumentReadStream(input,hash,length);
        var data=JsonSerializer.Deserialize<PcGameData>(authenticated,DocumentJsonOptions)
            ??throw new InvalidDataException("Missing PC game data.");
        if(authenticated.BytesRead!=length||authenticated.ReadByte()!=-1)
            throw new InvalidDataException("PC content length differs: game.json");
        return(data,Convert.ToHexString(hash.GetHashAndReset()));
    }

    private sealed class DocumentReadStream(Stream input,IncrementalHash hash,int length):Stream
    {
        // The archive has a single reader. While the JSON parser consumes one
        // block, inflate and authenticate the next. Bound read-ahead to 1 MiB.
        private byte[] current = new byte[1024 * 1024];
        private byte[] next = new byte[1024 * 1024];
        private Task<int>? pending;
        private int offset, count;
        private int Fill(byte[] block)
        {
            var n = input.ReadAtLeast(block, block.Length, throwOnEndOfStream: false);
            if (n > length - BytesRead)
                throw new InvalidDataException("PC content length differs: game.json");
            var bytes = block.AsSpan(0, n);
            hash.AppendData(bytes);
            BytesRead += n;
            return CompactBase64(bytes);
        }

        // A literal '+' is equivalent to its JSON escape inside a string.
        // Work after hashing and leave boundary escapes, escaped backslashes,
        // and possible numeric exponents for the JSON reader.
        private static int CompactBase64(Span<byte> block)
        {
            int read = 0, write = 0, slash;
            while ((slash = block[read..].IndexOf((byte)'\\')) >= 0)
            {
                var i = read + slash;
                if (i > 0 && block[i - 1] is not ((byte)'\\' or (byte)'E' or (byte)'e') &&
                    block[i..].StartsWith("\\u002B"u8))
                {
                    block.Slice(read, slash).CopyTo(block[write..]);
                    write += slash;
                    block[write++] = (byte)'+';
                    read = i + 6;
                }
                else
                {
                    block.Slice(read, slash + 1).CopyTo(block[write..]);
                    write += slash + 1;
                    read = i + 1;
                }
            }
            block[read..].CopyTo(block[write..]);
            return write + block.Length - read;
        }

        public int BytesRead {get;private set;}
        public override bool CanRead=>input.CanRead;
        public override bool CanSeek=>false;
        public override bool CanWrite=>false;
        public override long Length=>throw new NotSupportedException();
        public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
        public override int Read(byte[] buffer,int offset,int count)=>Read(buffer.AsSpan(offset,count));
        public override int Read(Span<byte> buffer)
        {
            if (buffer.IsEmpty) return 0;
            if (offset == count)
            {
                if (pending == null) count = Fill(current);
                else
                {
                    var read = pending;
                    pending = null;
                    count = read.GetAwaiter().GetResult();
                    (current, next) = (next, current);
                }
                offset = 0;
                if (count == 0) return 0;
                if (BytesRead < length) pending = Task.Run(() => Fill(next));
            }
            int copied = Math.Min(buffer.Length, count - offset);
            current.AsSpan(offset, copied).CopyTo(buffer);
            offset += copied;
            return copied;
        }
        protected override void Dispose(bool disposing)
        {
            // On malformed JSON finish the outstanding read before the input
            // and hash are disposed, without masking the original exception.
            if (disposing && pending != null)
            {
                try { pending.GetAwaiter().GetResult(); }
                catch (Exception) when (pending.IsFaulted) { }
                pending = null;
            }
            base.Dispose(disposing);
        }
        public override int ReadByte()
        {
            Span<byte> buffer=stackalloc byte[1];return Read(buffer)==0?-1:buffer[0];
        }
        public override void Flush()=>throw new NotSupportedException();
        public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException();
        public override void SetLength(long value)=>throw new NotSupportedException();
        public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
        // Input/hash lifetimes belong to ReadGameDocument's using scope; base
        // disposal cannot close the archive that owns all later asset reads.
    }
}
