namespace DbzLotss.RemakeCore.Content.Effects;

public sealed record EffectProjectileReturnEntry(byte SourceMode14C2, ushort SourceFlags1527)
{
    public ushort VisualId => SourceFlags1527 == 0x20 ? (ushort)0x3B : (ushort)5;

    public static byte? EffectForAction(byte action) => action switch
    {
        23 => 0x57,
        24 => 0x5D,
        50 => 0x58,
        _ => null
    };

    public bool Supports(EffectOrdinarySkillInput input)
    {
        var flags = input.Action == 50 ? SourceFlags1527 is 0 or 0x8020 : SourceFlags1527 is 0 or 0x20;
        var mode = (input.EnemyAttacks ? 1 : 0) | (SourceFlags1527 == 0x20 ? 0 : 8);
        return flags && EffectForAction(input.Action) == input.Effect && SourceMode14C2 == mode &&
            input.Result.Staged != 2 && (input.Result.FlowFlags & 4) == 0 &&
            (SourceMode14C2 < 8 || (input.Result.FlowFlags & 0x40) == 0) &&
            input.Result.Result.HitCount is >= 1 and <= 2 &&
            (input.Action == 50 ? input.Result.Result.HitCount == 1 : input.Result.Result.Rank >= 1);
    }
}

// The successful05:BA8B gate enters05:8B4B. The gameplay resolver already
// owns its result and any repeated-target arithmetic. No actor reinitialization
// or auxiliary82 request belongs to the36/37/51 return branches.
public static class EffectBattleProjectileReturnInitializer
{
    public static EffectBattleGraphicsResidency Initialize(IEffectGraphicsData data,
        EffectOrdinarySkillInput input, EffectBattleGraphicsResidency previous,
        EffectProjectileReturnEntry entry)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(entry);
        if (!entry.Supports(input)) throw new NotSupportedException("This projectile has a distinct source return entry.");
        var memory = previous.CreateMemory();
        var video = previous.CreateVideo();
        if (memory.ReadByte(0xB7) != input.Action + 31 ||
            (memory.ReadByte(0x14C2) & 1) != (input.EnemyAttacks ? 1 : 0))
            throw new InvalidDataException($"The returning projectile lost its completed source predecessor: " +
                $"B7={memory.ReadByte(0xB7):X2}, expected={input.Action + 31:X2}, " +
                $"mode={memory.ReadByte(0x14C2):X2}, side={(input.EnemyAttacks ? 1 : 0)}, " +
                $"flags={memory.ReadWord(0x1527):X4}, readiness={memory.ReadByte(0xB8):X2}.");
        if (memory.ReadByte(0x24) >= 128 && memory.ReadByte(0x15E8) != 0)
            throw new NotSupportedException("The preceding auxiliary scene has not returned to battle.");

        var transfers = new EffectVideoTransfers(data, memory, video);
        transfers.ExecuteBlankingUpload();
        var left = input.Party.Single(row => row.Index == input.SelectedPlayerIndex);
        var right = input.Enemies.Single(row => row.Index == input.SelectedEnemyIndex);
        left.Write(memory, 0x1400);
        right.Write(memory, 0x1440);
        memory.WriteWord(0x14C3, left.Index * 32);
        memory.WriteWord(0x14C5, right.Formation * 32);
        memory.WriteByte(0x14C2, entry.SourceMode14C2);
        memory.WriteByte(0x14C7, input.Result.FlowFlags);
        memory.WriteByte(0x14DF, input.Result.RepeatCount);
        memory.WriteByte(0x14E8, input.Result.Staged);
        EffectBattleSelectionState.ApplyObservedResult(memory, input.Result);
        // The frame player stops at actor readiness, before A435/A581.
        // Their visual flag postlude clears1527/28, then sets20 for36/37
        // or8020 for51. A52E's transformed-target return leaves zero.
        // The actual typed continuation gate already captured that branch.
        memory.WriteWord(0x1527, entry.SourceFlags1527);
        memory.WriteWord(0x4F, input.Environment.Clock4F);
        memory.WriteWord(0x51, input.Environment.Clock51);

        if ((data.ReadByte(0x0D8200 + (memory.ReadByte(0x1401) & 127)) & 127) == 0 &&
            memory.ReadByte(0xC36) >= 128)
            memory.WriteByte(0x153B, 0x81);
        if (entry.SourceFlags1527 != 0x20)
            memory.WriteByte((input.EnemyAttacks ? 0x1440 : 0x1400) + 0x12, 0);
        new EffectBattleVisualScript(data, memory).StartSelected(entry.VisualId);
        memory.WriteByte(0xB6, 2);
        new EffectBattleSetup(memory).Start(input.Effect);
        memory.WriteByte(0xAC, 0);
        // The preceding native film stops at readiness. Source result
        // application and its phase7 decision are represented by this entry.
        memory.WriteByte(0xAB, 8);
        transfers.ExecuteBlankingUpload();

        // C98F writes210B=32 for all three admitted return effects.
        var tiles = previous.CopyTiles();
        tiles[0] = 2;
        tiles[1] = 3;
        return new(memory.Bytes.Span, video, previous.CopyScreens(), tiles);
    }
}
