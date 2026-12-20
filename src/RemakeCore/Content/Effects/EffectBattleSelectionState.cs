namespace DbzLotss.RemakeCore.Content.Effects;

// Typed gameplay outcomes enter private visual state at their source boundary.
internal static class EffectBattleSelectionState
{
    internal static void BindRows(EffectVmMemory memory, EffectOrdinarySkillInput input)
    {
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
        var player = input.Party.Single(row => row.Index == input.SelectedPlayerIndex);
        var enemy = input.Enemies.Single(row => row.Index == input.SelectedEnemyIndex);
        player.Write(memory, 0x1400);
        enemy.Write(memory, 0x1440);
        memory.WriteWord(0x14C3, player.Index * 32);
        memory.WriteWord(0x14C5, enemy.Formation * 32);
        memory.WriteByte(0x14C1, input.Result.BranchSelector14C1);
        memory.WriteByte(0x14C2, input.EnemyAttacks ? 1 : 0);
        memory.WriteByte(0x14C7, input.Result.FlowFlags);
        memory.WriteByte(0x14D3, input.Result.Modifier);
        memory.WriteByte(0x14D4, 0);
        memory.WriteByte(0x14DF, input.Result.RepeatCount);
        memory.WriteByte(0x14E8, input.Result.Staged);
        memory.WriteWord(0x14E4, 0);
        memory.WriteByte(0x1506, 0);
        var environment = input.Environment;
        if (environment.BountyCourse) memory.WriteByte(0x1D6, 0x40);
        if (input.SpiritBombCharge is { } charge) memory.WriteByte(0xC37, charge);
        memory.WriteByte(0x1A0, environment.Map);
        memory.WriteByte(0x1E7, environment.Flags);
        memory.WriteByte(0xEA3, environment.Encounter);
        memory.WriteByte(0x164B, environment.ArenaIndex);
        memory.WriteByte(0xD51, environment.Terrain);
        memory.WriteByte(0x17D2, environment.Air ? 1 : 0);
        memory.WriteByte(0x1EE, environment.PreviousKaioken ? 0x80 : 0);
    }

    internal static void ApplyObservedResult(EffectVmMemory memory, EffectSelectedSkillResult input)
    {
        var result = input.Result;
        memory.WriteByte(0x14CC, result.HitCount);
        memory.WriteByte(0x14CD, result.Rank);
        memory.WriteByte(0x14CE, result.Companion);
        memory.WriteWord(0x14CF, result.Damage24);
        memory.WriteByte(0x14D1, result.DamageHigh);
        memory.WriteByte(0x14D3, input.Modifier);
        memory.WriteByte(0x2F, input.Latch);
        if (input.AttackSeed is { } attack) memory.WriteWord(0x2F, attack);
        if (input.DefenseSeed is { } defense) memory.WriteWord(0x31, defense);
    }

    // 05:86EA / OriginalBattleSelection.Finish. Resident graphics stay owned.
    internal static void FinishSelection(IEffectGraphicsData data, EffectVmMemory memory)
    {
        for (var offset = 0; offset < 32; offset++)
        {
            memory.WriteByte(0x1420 + offset, 0);
            memory.WriteByte(0x1460 + offset, 0);
        }
        memory.WriteByte(0x1429, 15);
        memory.WriteByte(0x1469, 15);
        new EffectBattleActorSetup(data, memory).InitializeActors();
        foreach (var slot in new[] { 0x1400, 0x1440 })
        {
            var flags = memory.ReadByte(slot) & 0x24;
            var attribute = data.ReadByte(0x0D8200 + (memory.ReadByte(slot + 0x20) & 127));
            var pulse = (attribute & 127) == 0 && memory.ReadByte(0x1EE) >= 128 ? 0x81
                : flags == 0x20 ? 0x82 : flags == 0x24 ? 0x83 : 0x80;
            memory.WriteByte(slot == 0x1400 ? 0x153B : 0x153C, pulse);
        }
        memory.WriteByte(0xAC, 0);
        // The typed selection has already chosen the actors and action.
        memory.WriteByte(0xAB, 3);
        if (memory.ReadByte(0x1480) != 0x69) memory.WriteByte(0x1480, 0x80);
        memory.WriteByte(0x14A0, 0x80);
    }

    // Graphics-only part of 05:9C57 and9FA8. Runtime supplies real copyback rows.
    internal static void FinishAction(EffectVmMemory memory)
    {
        foreach (var address in new[] { 0x1420, 0x1460, 0x1421, 0x1461 })
            memory.WriteByte(address, 0x80);
        memory.WriteByte(0x1570, 0);
        memory.WriteByte(0xB7, 0);
        memory.WriteByte(0xB6, 5);
        memory.WriteByte(0xAC, 0);
        memory.WriteByte(0xAB, 1);
    }
}
