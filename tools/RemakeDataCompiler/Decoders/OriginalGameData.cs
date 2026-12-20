using System.Security.Cryptography;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Content;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeGame;

/// <summary>Local ROM data used by the playable host, not a generated example pack.</summary>
public sealed class OriginalGameData
{
    private readonly OriginalRomExtractionReport report;
    private readonly IReadOnlyList<OriginalActionOption>[] actionOptions;
    private readonly byte[] originalRom;
    internal OriginalEffectData CreateEffectData() => new(originalRom);

    private OriginalGameData(byte[] bytes)
    {
        var header = bytes.Length % 0x8000 == 512 ? 512 : 0;
        if (bytes.Length - header != 0x100000)
            throw new InvalidDataException("This build requires the supported 1 MiB LotSS ROM, with or without a copier header.");
        originalRom = (byte[])bytes.Clone();
        ReadOnlySpan<byte> rngSignature = [0xC2, 0x20, 0xA5, 0x2F, 0x0A, 0x0A, 0x18, 0x65,
            0x2F, 0x18, 0x69, 0x11, 0, 0x85, 0x2F, 0xE2, 0x20, 0x6B];
        if (!bytes.AsSpan(header + 0x2A3, rngSignature.Length).SequenceEqual(rngSignature))
            throw new InvalidDataException("The ROM's engine signature is unsupported.");
        RomIdentity = Convert.ToHexString(SHA256.HashData(bytes.AsSpan(header)));
        report = LotssOriginalRomExtractor.Extract(bytes);
        if (report.CardSetup.Sites.Any(site => !site.Verified))
            throw new InvalidDataException("Card setup engine signatures do not match the supported game.");
        CardValueProfiles = report.CardSetup.ValueProfiles.Select(profile =>
            (IReadOnlyList<byte>)Array.AsReadOnly(profile.Entries.Select(value => checked((byte)value)).ToArray())).ToArray();
        CardStyles = Array.AsReadOnly(report.CardSetup.StyleTable.Entries.Select(value => checked((byte)value)).ToArray());
        actionOptions = report.Battlers.Select(battler => ReadActionOptions(bytes, header, battler)).ToArray();
        ActionSelectorProfiles = Array.AsReadOnly(bytes.AsSpan(header + 0x1903D, report.Battlers.Count).ToArray());
        TargetPolicyProfiles = Array.AsReadOnly(bytes.AsSpan(header + 0x68370, report.Battlers.Count).ToArray());
        TargetCardAttributes = Array.AsReadOnly(bytes.AsSpan(header + 0x68200, 128).ToArray());
        // Five designed weight rows, plus the literal adjacent bytes read with larger rosters.
        TargetWeightWindow = Array.AsReadOnly(bytes.AsSpan(header + 0x2B3ED, 9 * 8).ToArray());
        RawSelectorCosts = Array.AsReadOnly(bytes.AsSpan(header + 0x1884B, 256).ToArray());
        ActionSelectorSchedules = Enumerable.Range(0, 17).Select(index =>
        {
            var pointer = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(header + 0x18FB5 + index * 2, 2));
            return (IReadOnlyList<byte>)Array.AsReadOnly(bytes.AsSpan(header + 0x18000 + pointer - 0x8000, 6).ToArray());
        }).ToArray();
        ActionResolverTargets = Array.AsReadOnly(Enumerable.Range(0, report.Battlers.Count).Select(index =>
            System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(header + 0x18A11 + index * 2, 2))).ToArray());
        TurnProgressProfiles = Array.AsReadOnly(Enumerable.Range(0, report.Battlers.Count).Select(index =>
            (byte)((bytes[header + 0x68269 + index / 2] >> (index % 2 == 0 ? 4 : 0)) & 15)).ToArray());
        TurnProgressDeltas = Array.AsReadOnly(bytes.AsSpan(header + 0x2A03E, 24).ToArray());
        if (TurnProgressProfiles.Any(profile => profile * 4 + 3 >= TurnProgressDeltas.Count))
            throw new InvalidDataException("Unsupported turn-progress profile.");
        EnemyBpOffsets = Array.AsReadOnly(Enumerable.Range(0, 8).Select(index =>
            System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(header + 0xF7F2 + index * 2, 2))).ToArray());
    }

    public string RomIdentity { get; }
    public IReadOnlyList<IReadOnlyList<byte>> CardValueProfiles { get; }
    public IReadOnlyList<byte> CardStyles { get; }
    public IReadOnlyList<ushort> EnemyBpOffsets { get; }
    public IReadOnlyList<byte> TurnProgressProfiles { get; }
    public IReadOnlyList<byte> TurnProgressDeltas { get; }
    public IReadOnlyList<byte> ActionSelectorProfiles { get; }
    public IReadOnlyList<byte> TargetPolicyProfiles { get; }
    public IReadOnlyList<byte> TargetCardAttributes { get; }
    public IReadOnlyList<byte> TargetWeightWindow { get; }
    public IReadOnlyList<IReadOnlyList<byte>> ActionSelectorSchedules { get; }
    public IReadOnlyList<byte> RawSelectorCosts { get; }
    public IReadOnlyList<ushort> ActionResolverTargets { get; }
    public int BattlerCount => report.Battlers.Count;
    public int ActionCount => report.ActionMetadata.Actions.Count;
    public int EncounterCount => report.EncounterGroups.Count;
    public int MapCount => report.MapEncounterTables.Count;

    public static OriginalGameData Load(string romPath) => new(File.ReadAllBytes(romPath));

    internal static OriginalGameData FromRomBytes(byte[] bytes) => new(bytes);

    public CardSetupActorPolicy CardPolicy(int battlerId)
    {
        var value = report.CardSetup.ActorPolicies.Single(policy => policy.ActorIndex == battlerId);
        if (!value.ProfilesValid) throw new InvalidDataException("Invalid actor card profiles.");
        return new CardSetupActorPolicy(value.ActorIndex, value.AttackProfile, value.DefenseProfile,
            value.ModeSeed, value.DefaultMode, value.SetupWord, value.UsesPackedProfileNibbles);
    }

    public IReadOnlyList<OriginalActionOption> ActionOptions(int battlerId) => actionOptions[battlerId];

    public ActionListEntry ResolveActionChoice(int battlerId, int listIndex, byte attackCard, byte spiritBombState = 0)
    {
        var options = ActionOptions(battlerId);
        var selected = options[listIndex];
        if (selected.Selector == 0xFF)
            throw new ArgumentException("This list position is reserved for variant side data.", nameof(listIndex));
        var variant = ActionVariantExpander.Expand(selected.Selector, attackCard, spiritBombState);
        var sideIndex = listIndex + variant.SideDataIndexDelta;
        if (sideIndex >= options.Count || variant.ActionId >= ActionCount)
            throw new InvalidDataException("The selected action variant has invalid side data.");
        var sideData = options[sideIndex];
        return new ActionListEntry(selected.Selector, variant.ActionId, KiCost(variant.ActionId),
            sideData.Metadata, sideData.DamageScale);
    }

    public int KiCost(int actionId) => report.ActionMetadata.Actions[actionId].KiCost;

    public byte ActionFlags(int actionId) => checked((byte)report.ActionMetadata.Actions[actionId].PropertyFlagsRaw);

    private static IReadOnlyList<OriginalActionOption> ReadActionOptions(byte[] bytes, int header, OriginalBattlerRecord battler)
    {
        var start = checked(header + battler.SkillPcOffset);
        var count = battler.SkillIds.Count;
        // $83:8808 reads count+index+1; $83:881D reads 2*count+2*index+1.
        if (count == 0 || start < header || start + 1L + count * 4L > bytes.Length)
            throw new InvalidDataException("Invalid action pointer list.");
        return Array.AsReadOnly(Enumerable.Range(0, count).Select(index => new OriginalActionOption(
            index, checked((byte)battler.SkillIds[index]), bytes[start + count + index + 1],
            bytes[start + count * 2 + index * 2 + 1], bytes[start + count * 2 + index * 2 + 2])).ToArray());
    }

    public IReadOnlyList<int> Encounter(int groupId) =>
        report.EncounterGroups[groupId].Slots.Where(id => id.HasValue).Select(id => id!.Value).ToArray();

    public IReadOnlyList<int?> EncounterSlots(int groupId) =>
        report.EncounterGroups[groupId].Slots.ToArray();

    /// <summary>Physical ROM order, unlike the editor's left/center/right display order.</summary>
    internal IReadOnlyList<int?> RawEncounterSlots(int groupId) =>
        report.EncounterGroups[groupId].RawSlots.Select(id => id == 255 ? (int?)null : id).ToArray();

    /// <summary>Legacy raw export-table lookup, not a spatial map. Original field selection uses OriginalFieldEncounterData.</summary>
    public int EncounterGroupAt(int mapId, int cellX, int cellY)
    {
        var map = report.MapEncounterTables[mapId];
        if (cellX < 0 || cellX >= map.Width || cellY < 0 || cellY >= map.Height)
            throw new ArgumentOutOfRangeException(nameof(cellX), "Outside the encounter grid.");
        return map.GroupIndexes[cellY * map.Width + cellX];
    }

    /// <summary>Base table record only; encounter-specific BP adjustment is a separate setup step.</summary>
    public BattleRecord CreateEnemy(int battlerId)
    {
        var data = report.Battlers[battlerId];
        if (data.Health <= 0 || data.BattlePower <= 0)
            throw new InvalidOperationException("This battler needs a player level curve or a scripted initialization.");
        return CreateRecord(data, data.Level, data.Health, data.Ki, data.BattlePower, data.Rage);
    }

    public BattleRecord CreateEncounterEnemy(int battlerId, OriginalRandomState random)
    {
        ArgumentNullException.ThrowIfNull(random);
        var record = CreateEnemy(battlerId);
        record.BaseBattlePower = EnemyBattlePowerSetup.Adjust(checked((int)record.BaseBattlePower),
            random.AdvanceAttack(), EnemyBpOffsets);
        record.EffectiveBattlePower = record.BaseBattlePower;
        return record;
    }

    public BattleRecord CreatePlayer(int battlerId, int curveIndex, int level)
    {
        var curve = report.LevelCurves.Single(value => value.Index == curveIndex);
        var row = curve.Levels.Single(value => value.Level == level);
        var record = CreateRecord(report.Battlers[battlerId], level, row.Health, row.Ki, row.BattlePower, row.Rage);
        record.SlotFlags = 0xC0;
        record.OriginalRosterIndex = checked((byte)curveIndex);
        return record;
    }

    private static BattleRecord CreateRecord(OriginalBattlerRecord battler, int level, int hp, int ki, long bp, int rage) => new()
    {
        SlotFlags = 0x40,
        CardId = checked((byte)battler.Index),
        Level = checked((byte)level),
        CurrentHp = hp,
        MaxHp = hp,
        CurrentKi = ki,
        MaxKi = ki,
        BaseBattlePower = bp,
        EffectiveBattlePower = bp,
        Defense = battler.Defense,
        DefenseScale = battler.Defense,
        PriorityValue = checked((byte)rage),
        FavoriteCardStyle = checked((byte)battler.FavoriteCard)
    };
}

public sealed record OriginalActionOption(int ListIndex, byte Selector, byte Metadata, byte DamageScale, byte Companion);
