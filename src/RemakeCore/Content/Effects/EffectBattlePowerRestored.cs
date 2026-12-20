namespace DbzLotss.RemakeCore.Content.Effects;

public static class EffectBattlePowerRestored
{
    // The caller has already completed the real upkeep and identity change.
    // This is the graphics copyback branch of05:9C57, with its observed row.
    public static EffectBattleGraphicsResidency ApplyObserved(
        EffectBattleGraphicsResidency graphics, EffectSelectedSkillRecord actor, bool enemy)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(actor);
        var memory = graphics.CreateMemory();
        memory.WriteByte(0xC36, 0);
        memory.WriteByte(0x1EE, 0);
        memory.WriteByte(0xC37, 0);
        actor.Write(memory, enemy ? 0x1440 : 0x1400);
        actor.Write(memory, enemy ? 0xE00 + actor.Formation * 32 : 0xB00 + actor.Index * 32);
        return new(memory.Bytes.Span, graphics.CreateVideo(), graphics.CopyScreens(), graphics.CopyTiles());
    }
}
