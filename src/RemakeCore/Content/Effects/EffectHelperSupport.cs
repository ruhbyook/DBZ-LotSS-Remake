namespace DbzLotss.RemakeCore.Content.Effects;

public sealed record EffectHelperSupport(EffectSelectedSkillRecord Actor)
{
    public bool Supports(EffectOrdinarySkillInput input)
        => !input.EnemyAttacks && input.Result.Staged is 0 or 2 &&
            (Actor.Snapshot.CardId switch
            {
                9 => input.Action == 61 && input.Effect == 0x5C && input.Result.Staged == 0,
                83 => input.Action == 0 && input.Effect == 0x6B,
                _ => false
            });

    internal void Prepare(EffectVmMemory memory)
    {
        for (var offset = 0; offset < 32; offset++) memory.WriteByte(0x1400 + offset, 0);
        Actor.Write(memory, 0x1400);
        if (Actor.Snapshot.CardId == 9)
        {
            memory.WriteByte(0x140F, 1);
            memory.WriteByte(0xC35, 0x30);
            memory.WriteByte(0xC42, memory.ReadByte(0xC42) | 0x40);
            memory.WriteWord(0x14E4, 0x42);
        }
    }

    internal void FinishSetup(EffectVmMemory memory)
    {
        memory.WriteByte(0xB6, 2);
        memory.WriteByte(0xB0, 0);
        foreach (var slot in new[] { 0x1400, 0x1440 })
        {
            memory.WriteByte(slot + 0x27, 2);
            memory.WriteByte(slot + 0x29, 15);
        }
        memory.WriteByte(0x153B, 0x80);
        memory.WriteByte(0x153C, 0x80);
        if (Actor.Snapshot.CardId != 83) return;
        memory.WriteByte(0x1421, 0x80);
        memory.WriteByte(0x71B, 0);
        memory.WriteWord(0x726, 0xFFFF);
        if (memory.ReadByte(0x14E8) == 2)
        {
            memory.WriteByte(0x1467, 1);
            memory.WriteByte(0x1487, 1);
        }
    }
}
