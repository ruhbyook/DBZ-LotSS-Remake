using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DbzLotss.RemakeGame;

namespace DbzLotss.RemakeDataCompiler;

// Diagnostic files only. This does not modify or publish a content archive.
public static class PcGroupedExplosionComponentProbe
{
    public static void Run(string reference, string nativePacket, string expectedPacketSha256, string destination)
    {
        var output = Path.GetFullPath(destination);
        if (Directory.Exists(output) || File.Exists(output))
            throw new IOException("Choose a fresh grouped Explosion projection directory.");
        string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        var packetPath = Path.GetFullPath(nativePacket);
        var packetBytes = File.ReadAllBytes(packetPath);
        var packetHash = Hash(packetBytes);
        if (!string.Equals(packetHash, expectedPacketSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The explicitly pinned native grouped contact packet changed.");
        using var document = JsonDocument.Parse(packetBytes);
        var packet = document.RootElement;
        if (packet.GetProperty("Format").GetString() != "lotss-native-grouped-explosion-context-1" ||
            packet.GetProperty("Actor").GetInt32() != 14 || packet.GetProperty("Action").GetInt32() != 28 ||
            packet.GetProperty("Effect").GetInt32() != 0x3B || !packet.GetProperty("EnemyCast").GetBoolean() ||
            !packet.GetProperty("AssistedNativeComponent").GetBoolean() ||
            packet.GetProperty("EarnedCampaignCheckpoint").GetBoolean() ||
            packet.GetProperty("OriginalCpuExecuted").GetBoolean())
            throw new InvalidDataException("Expected the declared native Nappa grouped Explosion component packet.");
        // Packet paths retain the fixture's original working-directory semantics.
        // Missing files fail directly, without a replacement checkpoint search.
        foreach (var prefix in new[] { "NativeCheckpoint", "AfterCheckpoint" })
        {
            var path = Path.GetFullPath(packet.GetProperty(prefix).GetString()!);
            if (Hash(File.ReadAllBytes(path)) != packet.GetProperty(prefix + "Sha256").GetString())
                throw new InvalidDataException("A grouped fixture checkpoint changed.");
        }
        var contacts = packet.GetProperty("GroupedContacts").EnumerateArray().ToArray();
        if (contacts.Length != 2 || contacts.Where((contact, index) =>
                contact.GetProperty("NormalizedContext").GetProperty("GroupOrdinal").GetInt32() != index ||
                contact.GetProperty("NormalizedContext").GetProperty("GroupCount").GetInt32() != contacts.Length).Any())
            throw new InvalidDataException("Expected the actual two-contact first/later group projection.");

        var rom = File.ReadAllBytes(reference);
        var source = new OriginalEffectData(rom);
        var graphics = new OriginalBattleGraphics(rom);
        var options = new JsonSerializerOptions { WriteIndented = true };
        var textures = new List<object>();
        var knownTextures = new HashSet<string>(StringComparer.Ordinal);
        var cases = new List<object>();
        Directory.CreateDirectory(output);
        Directory.CreateDirectory(Path.Combine(output, "textures"));

        string Texture(byte[] pixels, int width, byte[]? priority)
        {
            var height = priority is null ? width : 128;
            if (pixels.Length != checked(width * height * 4) ||
                priority is not null && priority.Length != width * height)
                throw new InvalidDataException("The component callback returned inconsistent texture geometry.");
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            hash.AppendData(Encoding.UTF8.GetBytes($"{width}/{height}/{priority is not null}/"));
            hash.AppendData(pixels);
            if (priority is not null) hash.AppendData(priority);
            var key = Convert.ToHexString(hash.GetHashAndReset());
            var id = "probe/grouped-explosion/" + key;
            if (knownTextures.Add(id))
            {
                var entry = "textures/" + key + ".rgba";
                File.WriteAllBytes(Path.Combine(output, entry), pixels);
                var depthEntry = priority is null ? null : "textures/" + key + ".priority.bin";
                if (depthEntry is not null) File.WriteAllBytes(Path.Combine(output, depthEntry), priority!);
                textures.Add(new
                {
                    Id = id, Entry = entry, Width = width, Height = height, OriginX = 0, OriginY = 0,
                    Sha256 = Hash(pixels), PriorityEntry = depthEntry,
                    PrioritySha256 = priority is null ? null : Hash(priority)
                });
            }
            return id;
        }

        void Report(bool passed, string? error)
        {
            File.WriteAllText(Path.Combine(output, "projection.json"), JsonSerializer.Serialize(new
            {
                Format = "lotss-grouped-explosion-component-projection-1", Passed = passed,
                NativePacket = packetPath, NativePacketSha256 = packetHash,
                ReferenceSha256 = Hash(rom), Actor = 14, Action = 28, Effect = 0x3B,
                RequestedContacts = contacts.Length, CompletedContacts = cases.Count,
                Textures = textures, Cases = cases, Error = error,
                AssistedNativeComponent = true, EarnedCampaignCheckpoint = false,
                IndependentSourceCompared = false, NativeRasterCompared = false,
                ContentArchivePublished = false, RuntimeOwnerConnected = false, OriginalCpuExecuted = false
            }, options));
        }

        try
        {
            foreach (var contact in contacts)
            {
                var context = contact.GetProperty("NormalizedContext");
                var actual = contact.GetProperty("ActualLocalResult");
                foreach (var (contextKey, resultKey) in new[]
                {
                    ("RawHits", "Hits"), ("RawRank", "Rank"), ("RawDamage", "Damage24"),
                    ("EffectiveModifier", "Modifier"), ("Latch", "Latch"), ("Staged", "Staged")
                })
                    if (context.GetProperty(contextKey).GetInt32() != actual.GetProperty(resultKey).GetInt32())
                        throw new InvalidDataException("A normalized contact differs from its observed local result.");

                var built = PcGroupedExplosionReference.Build(source, graphics, context, Texture);
                var ordinal = context.GetProperty("GroupOrdinal").GetInt32();
                var clipEntry = $"contact-{ordinal}.clip.json";
                var evidenceEntry = $"contact-{ordinal}.evidence.json";
                var clipBytes = JsonSerializer.SerializeToUtf8Bytes(built.Clip, options);
                var evidenceBytes = JsonSerializer.SerializeToUtf8Bytes(built.Proof, options);
                File.WriteAllBytes(Path.Combine(output, clipEntry), clipBytes);
                File.WriteAllBytes(Path.Combine(output, evidenceEntry), evidenceBytes);
                cases.Add(new
                {
                    GroupOrdinal = ordinal, GroupCount = contacts.Length, NormalizedContext = context,
                    ActualLocalResult = actual, Flow14C7 = PcGroupedExplosionReference.SourceFlow(context),
                    SourceSide14C2 = 1, SourceGroupSideB6 = 4,
                    built.Proof.Frames, built.Proof.MaximumNonbodySprites,
                    built.Proof.CompleteActorSpritesBaked, built.Proof.CompleteArenaImagesBaked,
                    Clip = clipEntry, ClipSha256 = Hash(clipBytes),
                    Evidence = evidenceEntry, EvidenceSha256 = Hash(evidenceBytes),
                    Sounds = built.Clip.Motion.Cues
                });
                // Keep each completed contact inspectable if a later one refuses.
                Report(false, "Projection is still running.");
            }
            Report(true, null);
        }
        catch (Exception error)
        {
            Report(false, error.ToString());
            throw;
        }
    }
}
