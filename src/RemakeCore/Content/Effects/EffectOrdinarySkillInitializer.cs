namespace DbzLotss.RemakeCore.Content.Effects;

public sealed record EffectOrdinarySkillState(EffectVmMemory Memory, EffectVideoMemory Video,
    IReadOnlyList<EffectVideoWrite> PpuWrites, EffectVideoUpload InitialUpload);

public static class EffectOrdinarySkillInitializer
{
    public static bool SupportsSpiritBomb(EffectOrdinarySkillInput? input)
    {
        return input is { EnemyAttacks: false, SpiritBombCharge: { } charge } &&
            input.Result.Staged == 0 &&
            input.Party.Single(row => row.Index == input.SelectedPlayerIndex).Snapshot.CardId == 58 &&
            SupportsSpiritBomb(input.Action, input.Effect, charge);
    }

    public static bool SupportsSpiritBomb(byte action, byte effect, byte charge)
    {
        if ((charge & 0x70) != 0 || (charge & 15) > 5) return false;
        return effect switch
        {
            0x59 => action == 53 && (charge & 15) != 0,
            0x54 => action == 53 && charge == 0,
            0x55 => action == 54 && charge == 0,
            _ => false
        };
    }

    public static bool SupportsSkippedTurn(EffectOrdinarySkillInput input)
        => input.StatusSkipped && input.Action<=80 && input.Effect==0x15 &&
            input.Result.Staged==0 && input.Result.FlowFlags==8 && input.Result.Result.HitCount==0 &&
            input.Result.Result.Rank==0 && input.Result.Result.Damage24==0 &&
            (input.EnemyAttacks ? input.Enemies : input.Party).Single(row=>row.Index==
                (input.EnemyAttacks ? input.SelectedEnemyIndex : input.SelectedPlayerIndex)).Snapshot.StatusCounter>=128;

    public static bool SupportsEscape(EffectOrdinarySkillInput input)
        => input.EscapeAttempt && input.EnemyAttacks && input.Action==0 && input.Effect==0x16 &&
            input.Result.Staged==0 && input.Result.FlowFlags==1 && input.Result.Result.HitCount==0 &&
            input.Result.Result.Rank==0 &&
            input.Result.Result.Damage24==0;

    public static bool SupportsMoon(EffectOrdinarySkillInput? input)
        => input is { Action: 0, Effect: 0x5A, EnemyAttacks: false, MoonSupport: not null };

    public static bool SupportsEntry(byte effect, byte actorControl, byte flowFlags, byte staged) =>
        (actorControl & 8) == 0 && (flowFlags & 0x44) != 0x44 && staged != 2 &&
        effect is >= 0x20 and < 0x70 &&
        effect is not (0x44 or 0x4B or 0x52 or 0x5F or 0x5A or 0x54 or 0x55 or 0x59 or 0x2A or 0x68);

    // Effects44,4B,52 and5F reach8887's immediate-result entry without the group bit.
    public static bool SupportsImmediateEntry(byte effect, byte actorControl, byte flowFlags, byte staged)
        => (effect is 0x44 or 0x4B or 0x52 or 0x5F) && (actorControl & 8) == 0 && (flowFlags & 0x44) != 0x44 && staged != 2;

    public static bool SupportsImmediate(EffectOrdinarySkillInput? input)
    {
        if (input is null || input.Action is not (37 or 44 or 51 or 64)) return false;
        var actor = (input.EnemyAttacks ? input.Enemies : input.Party).Single(row => row.Index ==
            (input.EnemyAttacks ? input.SelectedEnemyIndex : input.SelectedPlayerIndex));
        return input.Effect == input.Action + 31 && (input.Action != 64 || actor.Snapshot.CardId == 5) &&
            (input.Action != 37 || input.DefenseBoost is not null) && (input.Action != 44 || input.PowerBoost is not null) &&
            SupportsImmediateEntry(input.Effect, actor.Control, input.Result.FlowFlags, input.Result.Staged);
    }

    // 05:8887 selects this immediate-result branch from C7&44==44.
    // The ordinary effect admission still excludes specialized source entries.
    public static bool SupportsGroupedEntry(byte effect, byte flowFlags, byte staged)
        => effect != 0x4D && (flowFlags & 0x44) == 0x44 &&
           SupportsEntry(effect, 0, (byte)(flowFlags & ~4), staged);

    public static bool SupportsGrouped(EffectOrdinarySkillInput? input)
        => input is not null && (SupportsSpiritBomb(input)
            ? (input.Result.FlowFlags & 0x44) == 0x44
            : input.Action != 0 && input.Effect == input.Action + 31 &&
                SupportsGroupedEntry(input.Effect, input.Result.FlowFlags, input.Result.Staged));

    public static EffectOrdinarySkillState InitializeGrouped(IEffectGraphicsData data, EffectOrdinarySkillInput input)
        => InitializeGrouped(data, input, null);

    public static EffectOrdinarySkillState InitializeGrouped(IEffectGraphicsData data, EffectOrdinarySkillInput input,
        EffectBattleGraphicsResidency? residency)
        => InitializeCore(data, input, residency, grouped: true);

    // 05:894A keeps the ordinary physical effect selected by8887. A physical
    // group retains control8 with flow4/14; only Ki flow44 skips this entry.
    public static bool SupportsPhysicalEntry(byte effect, byte actorControl, byte flowFlags, byte staged)
        => (effect < 0x20 || effect is >= 0x6D and <= 0x6F) && ((actorControl & 8) == 0 || (flowFlags & 0x44) == 4) && (flowFlags & 0x44) != 0x44 && staged != 2;

    public static bool SupportsPhysical(EffectOrdinarySkillInput? input)
    {
        if (input is null || input.Action != 0) return false;
        var actor = input.EnemyAttacks
            ? input.Enemies.Single(row => row.Index == input.SelectedEnemyIndex)
            : input.Party.Single(row => row.Index == input.SelectedPlayerIndex);
        return SupportsPhysicalEntry(input.Effect, actor.Control, input.Result.FlowFlags, input.Result.Staged);
    }

    public static EffectOrdinarySkillState InitializePhysical(IEffectGraphicsData data,
        EffectOrdinarySkillInput input, EffectBattleGraphicsResidency? residency = null)
        => InitializeCore(data, input, residency, grouped: false, physical: true);

    public static bool Supports(EffectOrdinarySkillInput? input)
    {
        if (input is null) return false;
        if (input.GohanReaction is {Rage:false} fear) return fear.Supports(input);
        if (input.StatusSkipped) return SupportsSkippedTurn(input);
        if (input.EscapeAttempt) return SupportsEscape(input);
        if (input.HelperSupport is { } helper) return helper.Supports(input);
        if (input.SpiritBombCharge is not null) return SupportsSpiritBomb(input);
        var actor = input.EnemyAttacks
            ? input.Enemies.Single(row => row.Index == input.SelectedEnemyIndex)
            : input.Party.Single(row => row.Index == input.SelectedPlayerIndex);
        return (input.Effect != 0x4D || input.BodySwitch is not null) &&
            SupportsEntry(input.Effect, actor.Control, input.Result.FlowFlags, input.Result.Staged);
    }

    public static EffectOrdinarySkillState Initialize(IEffectGraphicsData data, EffectOrdinarySkillInput input)
        => Initialize(data, input, null);

    public static EffectOrdinarySkillState Initialize(IEffectGraphicsData data, EffectOrdinarySkillInput input,
        EffectBattleGraphicsResidency? residency)
        => InitializeCore(data, input, residency, grouped: false);

    private static EffectOrdinarySkillState InitializeCore(IEffectGraphicsData data, EffectOrdinarySkillInput input,
        EffectBattleGraphicsResidency? residency, bool grouped, bool physical = false)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(input);
        var player = input.Party.Single(row => row.Index == input.SelectedPlayerIndex);
        var enemy = input.Enemies.Single(row => row.Index == input.SelectedEnemyIndex);
        if (!(physical ? SupportsPhysical(input) : grouped ? SupportsGrouped(input) : Supports(input)))
            throw new NotSupportedException("This selected effect requires a different source entry initializer.");

        var memory = residency?.CreateMemory() ?? new EffectVmMemory(new byte[0x20000]);
        var video = residency?.CreateVideo() ?? new EffectVideoMemory();
        var writes = new List<EffectVideoWrite>();
        if (residency is not null)
        {
            writes.AddRange(residency.SettingsWrites());
            // The prior final actor tick can queue transfers after its last picture.
            // Drain that pending NMI before the next selection overwrites its buffers.
            writes.AddRange(new EffectVideoTransfers(data, memory, video)
                .ExecuteBlankingUpload().RegisterWrites);
        }
        // Selection.Finish clears these working display records, retaining the
        // separate resident layout/tile buffers and decompression scratch.
        for (var offset = 0; offset < 32; offset++)
        {
            memory.WriteByte(0x1420 + offset, 0);
            memory.WriteByte(0x1460 + offset, 0);
        }
        var environment = input.Environment;
        if (environment.BountyCourse) memory.WriteByte(0x1D6, 0x40);
        if (input.SpiritBombCharge is { } charge) memory.WriteByte(0xC37, charge);
        foreach (var row in input.Party)
        {
            row.Write(memory, 0xB00 + row.Index * 32);
            memory.WriteByte(0x152D + row.Index, row.StatusGate);
        }
        foreach (var row in input.Enemies)
        {
            row.Write(memory, 0xE00 + row.Formation * 32);
            memory.WriteByte(0x1536 + row.Formation, row.StatusGate);
        }
        player.Write(memory, 0x1400);
        enemy.Write(memory, 0x1440);
        memory.WriteWord(0x14C3, player.Index * 32);
        memory.WriteWord(0x14C5, enemy.Formation * 32);
        memory.WriteByte(0x14C1, input.Result.BranchSelector14C1);
        memory.WriteByte(0x14C2, input.EnemyAttacks ? 1 : 0);
        memory.WriteByte(0x14C7, input.Result.FlowFlags);
        memory.WriteByte(0x14D3, input.Result.Modifier);
        memory.WriteByte(0x14DF, input.Result.RepeatCount);
        memory.WriteByte(0x2F, input.Result.Latch);
        if (input.Result.AttackSeed is { } attackSeed) memory.WriteWord(0x2F, attackSeed);
        if (input.Result.DefenseSeed is { } defenseSeed) memory.WriteWord(0x31, defenseSeed);
        memory.WriteByte(0x14E8, input.Result.Staged);
        memory.WriteWord(0x14E4, 0);
        // Shared05:8004 scene entry selects the battle message family/table.
        // The action-name header has completed, clearing7B3 and7B5. Fresh
        // private memory already owns those zero bytes and inactive7B6.
        memory.WriteByte(0xD66, 0x1D);
        new EffectBattleVisualScript(data, memory).InitializeBattleTable();
        memory.WriteWord(0x4F, environment.Clock4F);
        memory.WriteWord(0x51, environment.Clock51);
        memory.WriteByte(0x1EE, environment.PreviousKaioken ? 0x80 : 0);
        memory.WriteByte(0x17D2, environment.Air ? 1 : 0);
        var result = input.Result.Result;
        memory.WriteByte(0x14CC, result.HitCount);
        memory.WriteByte(0x14CD, result.Rank);
        memory.WriteByte(0x14CE, result.Companion);
        memory.WriteWord(0x14CF, result.Damage24);
        memory.WriteByte(0x14D1, result.DamageHigh);

        input.HelperSupport?.Prepare(memory);

        // The arena is initialized once at battle entry. Subsequent effects
        // retain the current background image, palettes and graphics buffers.
        if (residency is null) InitializeArena(data, memory, video, environment, writes);
        writes.AddRange(new EffectBattleSetup(memory).Start(input.Effect));
        input.BodySwitch?.Apply(memory);
        var setup = new EffectBattleActorSetup(data, memory);
        setup.ResetScroll();
        if (grouped) memory.WriteByte(0xB0, 0x10);
        // The ordinary action-name wait has already completed. Group8887
        // instead reaches this boundary immediately after its result setup.
        memory.WriteByte(0x1429, 0);
        memory.WriteByte(0x1469, 0);
        setup.InitializeActors();
        if (grouped)
        {
            memory.WriteByte(0x1429, 0);
            memory.WriteByte(0x1469, 0);
        }
        foreach (var lane in new[] { 0, 2 })
        {
            var slot = lane == 0 ? 0x1400 : 0x1440;
            var identity = memory.ReadByte(slot + 0x20) & 127;
            if (residency is null && (data.ReadByte(0x0D8200 + identity) & 128) != 0)
            {
                var layout = 0x10000 + data.ReadWord(0x05C021 + lane);
                memory.WriteByte(layout, 0);
                memory.WriteByte(layout + 1, 0x80);
            }
            memory.WriteByte(0x153B + lane / 2, Pulse(data, memory, slot));
        }
        if (!physical)
        {
            memory.WriteByte(0x1427, 2);
            memory.WriteByte(0x1467, 2);
        }
        memory.WriteByte((input.EnemyAttacks ? 0x1440 : 0x1400) + 0x12, input.Action);
        if (input.HelperSupport is { } helper)
        {
            helper.FinishSetup(memory);
        }
        else if (grouped)
        {
            // 05:8887 -> B11D. The ordinary tier5/action-wait tail is bypassed.
            memory.WriteWord(0x726, 65535);
            memory.WriteByte(0xB6, (input.EnemyAttacks ? 1 : 0) + 3);
        }
        else
        {
            memory.WriteByte(0xB6, physical ? memory.ReadByte(0x14C2) & 1 : 2);
            memory.WriteByte(0x1541, 2);
            writes.AddRange(new EffectImpactAnimation(data, memory).StartTierGraphics(5));
        }
        if (input.SpiritBombCharge is not null && input.Effect == 0x59) memory.WriteByte(0xB6, 3);
        // Flush the entry's queued graphics before actor scratch is reused.
        var upload = new EffectVideoTransfers(data, memory, video).ExecuteBlankingUpload();
        writes.AddRange(upload.RegisterWrites);
        return new(memory, video, writes, upload);
    }

    private static int Pulse(IEffectGraphicsData data, EffectVmMemory memory, int slot)
    {
        var flags = memory.ReadByte(slot) & 0x24;
        var attribute = data.ReadByte(0x0D8200 + (memory.ReadByte(slot + 0x20) & 127));
        if ((attribute & 127) == 0 && memory.ReadByte(0x1EE) >= 128) return 0x81;
        return flags == 0x20 ? 0x82 : flags == 0x24 ? 0x83 : 0x80;
    }

    private static void InitializeArena(IEffectGraphicsData data, EffectVmMemory memory, EffectVideoMemory video,
        EffectOrdinarySkillEnvironment environment, List<EffectVideoWrite> writes)
    {
        var scratch = new EffectVmMemory(new byte[0x20000]);
        new EffectGraphicsResourceLoader(data, scratch).LoadPlanar(0x08EB84, 0x9000);
        foreach (var destination in new ushort[] { 0x0F70, 0x1F70 })
        {
            video.SetVramAddress(destination, 0x80);
            writes.Add(new(0x2115, 0x80));
            writes.Add(new(0x2116, (byte)destination));
            writes.Add(new(0x2117, (byte)(destination >> 8)));
            for (var index = 0; index < scratch.ReadWord(0x89); index++)
            {
                var value = (byte)scratch.ReadByte(0x9000 + index);
                video.WriteVramPort((index & 1) != 0, value);
                writes.Add(new((index & 1) == 0 ? 0x2118 : 0x2119, value));
            }
        }
        for (var index = 0; index < 32; index++) memory.WriteByte(0x300 + index, data.ReadByte(0x10827D + index));
        memory.WriteByte(0xAF, 1);
        memory.WriteByte(0xB1, 1);
        memory.WriteByte(0xB2, 0x11);
        memory.WriteByte(0x1A0, environment.Map);
        memory.WriteByte(0xD51, environment.Terrain);
        memory.WriteByte(0x1E7, environment.Flags);
        memory.WriteByte(0x164B, environment.ArenaIndex);
        memory.WriteByte(0xEA3, environment.Encounter);
        writes.AddRange(new EffectBattleBackground(data, memory).InitializeIndex(environment.ArenaIndex, environment.Flags));
        writes.AddRange(new EffectBattleBackgroundUpload(memory, video).Upload());
        memory.WriteByte(0x715, 1);
    }
}
