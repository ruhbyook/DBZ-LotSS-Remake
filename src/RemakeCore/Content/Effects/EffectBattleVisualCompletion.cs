namespace DbzLotss.RemakeCore.Content.Effects;

public static class EffectBattleVisualCompletion
{
    // The real public resolver has already copied back HP, Ki, progress and
    // forms. Only private graphics bookkeeping consumes those typed rows.
    public static EffectBattleGraphicsResidency Ordinary(EffectBattleGraphicsResidency finalGraphics,
        EffectOrdinarySkillInput actualAfter)
    {
        ArgumentNullException.ThrowIfNull(finalGraphics);
        ArgumentNullException.ThrowIfNull(actualAfter);
        var memory = finalGraphics.CreateMemory();
        foreach (var row in actualAfter.Party) row.Write(memory, 0xB00 + row.Index * 32);
        foreach (var row in actualAfter.Enemies) row.Write(memory, 0xE00 + row.Formation * 32);
        actualAfter.Party.Single(row => row.Index == actualAfter.SelectedPlayerIndex).Write(memory, 0x1400);
        actualAfter.Enemies.Single(row => row.Index == actualAfter.SelectedEnemyIndex).Write(memory, 0x1440);
        EffectBattleSelectionState.FinishAction(memory);
        return new(memory.Bytes.Span, finalGraphics.CreateVideo(),
            finalGraphics.CopyScreens(), finalGraphics.CopyTiles());
    }

    // Gohan returns directly through05:9281. Yajirobe's zero-HP helper skips
    // party copyback while the ordinary completion retains the enemy result.
    public static EffectBattleGraphicsResidency Helper(EffectBattleGraphicsResidency finalGraphics,
        EffectSelectedSkillRecord targetAfter, bool gohan)
    {
        var memory = finalGraphics.CreateMemory();
        if (gohan)
        {
            memory.WriteByte(0xB6,5);
            memory.WriteByte(0xAC,0);
            memory.WriteByte(0xAB,1);
        }
        else
        {
            targetAfter.Write(memory,0x1440);
            targetAfter.Write(memory,0xE00 + targetAfter.Formation * 32);
            EffectBattleSelectionState.FinishAction(memory);
        }
        memory.WriteByte(0xB8,memory.ReadByte(0xB8) & 0x3F);
        return new(memory.Bytes.Span,finalGraphics.CreateVideo(),
            finalGraphics.CopyScreens(),finalGraphics.CopyTiles());
    }

    // Earlier finite status saves have no native actor/effect entry. The resolver owns
    // the changed status, refreshed cards and random seeds for the next selection.
    public static EffectBattleGraphicsResidency SkippedAction(EffectBattleGraphicsResidency finalGraphics,
        IEnumerable<EffectSelectedSkillRecord> party, IEnumerable<EffectSelectedSkillRecord> enemies,
        ushort attackSeed, ushort defenseSeed)
    {
        var memory = finalGraphics.CreateMemory();
        foreach (var row in party) row.Write(memory, 0xB00 + row.Index * 32);
        foreach (var row in enemies) row.Write(memory, 0xE00 + row.Formation * 32);
        memory.WriteWord(0x2F,attackSeed);
        memory.WriteWord(0x31,defenseSeed);
        return new(memory.Bytes.Span,finalGraphics.CreateVideo(),
            finalGraphics.CopyScreens(),finalGraphics.CopyTiles());
    }

    // Graphics tail of05:92C9. Never run StoryReturn's level/stat/HP logic.
    // The displayed actor remains whatever effect68 actually produced.
    public static EffectBattleGraphicsResidency SuperSaiyan(EffectBattleGraphicsResidency finalGraphics,
        EffectSelectedSkillRecord actualTransformedGoku)
    {
        ArgumentNullException.ThrowIfNull(finalGraphics);
        ArgumentNullException.ThrowIfNull(actualTransformedGoku);
        var memory = finalGraphics.CreateMemory();
        var target = 0xB00 + actualTransformedGoku.Index * 32;
        actualTransformedGoku.Write(memory, target);
        memory.WriteByte(target + 0x18, memory.ReadByte(target + 0x18) | 0x70);
        memory.WriteByte(0x153B, 0);
        memory.WriteByte(0xB6, 5);
        memory.WriteByte(0xAC, 0);
        memory.WriteByte(0xAB, memory.ReadByte(0xAB) + 1);
        return new(memory.Bytes.Span, finalGraphics.CreateVideo(),
            finalGraphics.CopyScreens(), finalGraphics.CopyTiles());
    }
}
