using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime.Tests;

public sealed record NativeSkillSound(int Frame, int Command);
public sealed record NativeSkillSite(int Slot, int Command, int Address, int Root, int? Branch, int? Operand);
public sealed record NativeSkillFilmSource(string Name, string Protocol, EffectOrdinarySkillInput Input,
    string[] FrameHashes, NativeSkillSound[] Sounds, IReadOnlyDictionary<int, NativeSkillSite[]>? Sites,
    string ContextSha256, string ProofSha256, int SourceCase, bool ActualObservedProfile);

// Explicit adapters for two retained formats. These recipes intentionally
// retain their original literal-zero visual clocks and source result inputs.
public static class PcNativeSkillFilmSources
{
    public static NativeSkillFilmSource[] Open(string manifestPath)
    {
        var manifest = JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(manifestPath));
        if (manifest.GetProperty("Format").GetString() != "lotss-native-skill-film-inputs-1")
            throw new InvalidDataException("Unsupported native skill witness manifest.");
        return manifest.GetProperty("Cases").EnumerateArray().Select(OpenCase).ToArray();
    }

    private static NativeSkillFilmSource OpenCase(JsonElement request)
    {
        static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        static JsonElement Parse(byte[] bytes) => JsonSerializer.Deserialize<JsonElement>(bytes);
        var protocol = request.GetProperty("Protocol").GetString()!;
        var contextBytes = File.ReadAllBytes(request.GetProperty("Context").GetString()!);
        var proofBytes = File.ReadAllBytes(request.GetProperty("SourceProof").GetString()!);
        var contextSha = Sha(contextBytes);
        var proofSha = Sha(proofBytes);
        var packet = Parse(contextBytes);
        var proof = Parse(proofBytes);
        if (!proof.GetProperty("Passed").GetBoolean() || proof.GetProperty("OriginalCpuExecuted").GetBoolean() ||
            proof.GetProperty("NativeLibraryCalls").GetInt32() != 0 ||
            proof.GetProperty("NativeContextSha256").GetString() != contextSha)
            throw new InvalidDataException("Independent source does not bind its context.");
        if (Sha(File.ReadAllBytes(packet.GetProperty("NativeCheckpoint").GetString()!)) != packet.GetProperty("NativeCheckpointSha256").GetString())
            throw new InvalidDataException("Retained contact checkpoint changed.");

        var sourceIndex = request.GetProperty("SourceCase").GetInt32();
        var row = proof.GetProperty("Cases")[sourceIndex];
        var action = row.GetProperty("Action").GetInt32();
        var hits = row.GetProperty("Hits").GetInt32();
        var rank = row.GetProperty("Rank").GetInt32();
        var modifier = row.GetProperty("Modifier").GetInt32();
        var enemyAttacks = false;
        var context = packet;
        var selectedPlayer = 0;
        var selectedEnemy = 0;
        var damage = 0;
        var latch = 0;
        var flow = 0;
        var actual = false;

        switch (protocol)
        {
            case "Legacy14339PiccoloRaw7":
                if (contextSha != "E779D80014985AD8777B88D83D269942648A3F71D0B083B7485E58D3D48BD743" ||
                    proofSha != "6221D298C2C6712EFEC84302950F3E20BC2565B62E2E1864F528DA8CAAA85E30" ||
                    row.GetProperty("Actor").GetInt32() != 1 || row.GetProperty("Target").GetInt32() != 2 ||
                    action != 7 || row.GetProperty("Effect").GetInt32() != 0x26 || rank is < 0 or > 1 ||
                    !row.GetProperty("OpaqueSourceArena").GetBoolean())
                    throw new InvalidDataException("Only exact retained14339 Piccolo raw7 rows use this adapter.");
                selectedPlayer = packet.GetProperty("Party").EnumerateArray().Single(player =>
                    player.GetProperty("Record").GetProperty("CardId").GetInt32() == 1).GetProperty("Index").GetInt32();
                selectedEnemy = packet.GetProperty("Enemies").EnumerateArray().Single().GetProperty("Index").GetInt32();
                // Literal source recipe in NormalMenuSkillInitializedReference.
                // These are visual input projections, not new public outcomes.
                damage = 100;
                latch = 0x34;
                flow = 2;
                break;
            case "TimeFreeze14432Actual":
                if (contextSha != "83D90FDB3B7A8C717C4AB1A2126545DC598F1789CF00F4B6830BAB2E4C95086F" ||
                    proofSha != "F51C7477F18F6417DF02611701D68E865E5BE13F980DAD5B05023BB2323FA47A" ||
                    row.GetProperty("Actor").GetInt32() != 37 || row.GetProperty("Target").GetInt32() != 66 ||
                    action != 34 || hits != 4 || rank != 4 || modifier != 0)
                    throw new InvalidDataException("Only the retained14432 actual Guldo result uses this adapter.");
                context = packet.GetProperty("NormalizedContext");
                selectedPlayer = context.GetProperty("SelectedPlayerIndex").GetInt32();
                selectedEnemy = context.GetProperty("SelectedEnemyIndex").GetInt32();
                damage = row.GetProperty("Damage24").GetInt32();
                latch = row.GetProperty("Latch").GetInt32();
                flow = context.GetProperty("SourceFlow14C7").GetInt32();
                enemyAttacks = true;
                actual = true;
                break;
            default:
                throw new InvalidDataException("Unknown retained source argument adapter.");
        }

        EffectSelectedSkillRecord Record(JsonElement entry, bool enemy)
        {
            var index = entry.GetProperty("Index").GetInt32();
            //14339's independent initializer uses enemy.Index as its physical
            // long-record offset.14432 records Formation explicitly.
            var formation = enemy && protocol != "Legacy14339PiccoloRaw7"
                ? entry.GetProperty("Formation").GetInt32() : index;
            return new(index, formation, entry.GetProperty("Record").Deserialize<BattleRecordSnapshot>()!);
        }
        int EnvironmentValue(string name) => context.GetProperty(name).GetInt32();
        var environment = new EffectOrdinarySkillEnvironment(checked((byte)EnvironmentValue("Map")),
            checked((byte)EnvironmentValue("Flags")), checked((byte)EnvironmentValue("Encounter")),
            EnvironmentValue("BackgroundIndex"), checked((byte)EnvironmentValue("Terrain")),
            context.GetProperty("Air").GetBoolean(), 0, 0, false);
        var result = new EffectSelectedSkillResult(new BattleResultState(hits, rank, damage),
            checked((byte)modifier), checked((byte)latch), 0, checked((byte)flow), 0);
        var input = new EffectOrdinarySkillInput(context.GetProperty("Party").EnumerateArray().Select(entry => Record(entry, false)),
            context.GetProperty("Enemies").EnumerateArray().Select(entry => Record(entry, true)),
            selectedPlayer, selectedEnemy, enemyAttacks, checked((byte)action), checked((byte)(action + 31)), result, environment);
        var hashes = row.GetProperty("FrameHashes").EnumerateArray().Select(hash => hash.GetString()!).ToArray();
        if (hashes.Length != row.GetProperty("Frames").GetInt32())
            throw new InvalidDataException("Retained source frame count differs.");
        var sounds = row.GetProperty("Sounds").EnumerateArray().Select(sound =>
            new NativeSkillSound(sound.GetProperty("Frame").GetInt32(), sound.GetProperty("Command").GetInt32())).ToArray();
        IReadOnlyDictionary<int, NativeSkillSite[]>? sites = null;
        if (protocol == "TimeFreeze14432Actual")
        {
            static int? Nullable(JsonElement value) => value.ValueKind == JsonValueKind.Null ? null : value.GetInt32();
            sites = row.GetProperty("SourceCommandSites").EnumerateArray().GroupBy(site => site.GetProperty("Frame").GetInt32())
                .ToDictionary(group => group.Key, group => group.Select(site => new NativeSkillSite(
                    site.GetProperty("Slot").GetInt32(), site.GetProperty("Command").GetInt32(),
                    site.GetProperty("AbsoluteCommandCursor").GetInt32(), site.GetProperty("StreamBaseOffset").GetInt32(),
                    Nullable(site.GetProperty("BranchIndex")), Nullable(site.GetProperty("SelectedOperand")))).ToArray());
        }
        return new(request.GetProperty("Name").GetString()!, protocol, input, hashes, sounds, sites,
            contextSha, proofSha, sourceIndex, actual);
    }
}
