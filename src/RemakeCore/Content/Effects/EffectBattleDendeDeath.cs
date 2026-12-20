namespace DbzLotss.RemakeCore.Content.Effects;
// Source05:913x copies the ready Dende record but retains the working actor's
// display layout/family, then selects the scripted1C/1D victim and portrait.
public static class EffectBattleDendeDeath
{
    public static void Prepare(IEffectGraphicsData data,EffectVmMemory memory,EffectSelectedSkillRecord victim)
    {
        if(victim.Snapshot.CardId!=97||victim.Snapshot.Level<3||victim.Snapshot.CurrentHp==0)
            throw new InvalidDataException("Scripted Dende victim must be present and level3 or higher.");
        victim.Write(memory,0x1400);memory.WriteWord(0x14C3,victim.Index*32);memory.WriteByte(0x1420,97);
        memory.WriteByte(0x14C2,1);memory.WriteByte(0xB6,4);memory.WriteByte(0xB0,0);memory.WriteByte(0x14FC,128);
        memory.WriteByte(0xAB,0x16);memory.WriteByte(0xAC,3);memory.WriteByte(0x153B,0);memory.WriteByte(0x153C,0);
        new EffectBattlePortrait(data,memory).RefreshLeft();new EffectActorPalette(data,memory).LoadPalette(0x1400);
    }
}
