namespace DbzLotss.RemakeCore.Content.Effects;

// Graphics-only source scene1E entry. Gameplay owns HP/Ki/growth and stock.
// 05:C6A4 enters6C directly;1F is reserved for subsequent queued actors.
public static class EffectCriticalRecoveryGraphics
{
    public static EffectBattleGraphicsResidency Initialize(IEffectGraphicsData data,
        EffectOrdinarySkillInput input,byte textSpeed)
    {
        var graphics=EffectBattleEntryInitializer.Initialize(data,input);
        var memory=graphics.CreateMemory();
        var identity=input.Party.Single(row=>row.Index==input.SelectedPlayerIndex).Snapshot.CardId;
        memory.WriteByte(0x1D0,textSpeed);
        // C525 calls B110 with1400/1440: clear only each display suffix
        // at+20. Preserve raw record fields, including level02 for opcode65.
        for(int i=0;i<32;i++){memory.WriteByte(0x1420+i,0);memory.WriteByte(0x1460+i,0);}
        memory.WriteByte(0x1400,0xC0);memory.WriteByte(0x1440,0xC0);
        memory.WriteByte(0x1401,identity);memory.WriteByte(0x1441,0x1B);memory.WriteByte(0x145C,0x1B);
        memory.WriteByte(0x14C1,0x1E);memory.WriteByte(0x14C2,0);memory.WriteByte(0x14FC,1);
        memory.WriteByte(0x14E9,memory.ReadByte(0x14E8));memory.WriteByte(0x14E8,2);
        var writes=new EffectBattleSetup(memory).Start(0x6C);
        memory.WriteByte(0xB0,0);memory.WriteByte(0xAB,0x19);memory.WriteByte(0xAC,0);
        memory.WriteByte(0xB6,5);memory.WriteByte(0x14CC,3);memory.WriteByte(0x14CD,3);
        new EffectBattleActorSetup(data,memory).InitializeActors();
        memory.WriteByte(0x1427,2);memory.WriteByte(0x1467,2);
        var screens=graphics.CopyScreens();var tiles=graphics.CopyTiles();
        foreach(var write in writes)
        {
            if(write.Register is >=0x2107 and <=0x210A)screens[write.Register-0x2107]=write.Value;
            if(write.Register==0x210B){tiles[0]=(byte)(write.Value&7);tiles[1]=(byte)(write.Value>>4&7);}
        }
        // C6A4's14FC=1 is an initialization-only request. The shared tail
        // at05:81AC skips ordinary background upload, then81B8 clears it
        // before the first mode04 frame. It is not transition phase01.
        memory.WriteByte(0x14FC,0);memory.WriteByte(0x14FE,0);
        memory.WriteByte(0x24,4);memory.WriteByte(0x25,4);
        return new(memory.Bytes.Span,graphics.CreateVideo(),screens,tiles);
    }
    // C8F4/C914 continue the existing scene1E display;1F occurs only
    // between queued actors, then6C follows using the same private video.
    public static EffectBattleGraphicsResidency Continue(IEffectGraphicsData data,
        EffectBattleGraphicsResidency previous,int actor,bool bridge)
    {
        var memory=previous.CreateMemory();memory.WriteByte(0x1401,actor);
        var writes=new EffectBattleSetup(memory).Start(bridge?0x1F:0x6C);
        var actors=new EffectBattleActorSetup(data,memory);actors.InitializeActors();actors.ResetScroll();
        memory.WriteByte(0x1427,2);memory.WriteByte(0x1467,2);memory.WriteByte(0xB0,0);
        memory.WriteByte(0xAC,bridge?3:0);
        var screens=previous.CopyScreens();var tiles=previous.CopyTiles();
        foreach(var write in writes)
        {
            if(write.Register is >=0x2107 and <=0x210A)screens[write.Register-0x2107]=write.Value;
            if(write.Register==0x210B){tiles[0]=(byte)(write.Value&7);tiles[1]=(byte)(write.Value>>4&7);}
        }
        return new(memory.Bytes.Span,previous.CreateVideo(),screens,tiles);
    }
    // C8BA starts65 after the6C graphics and its Amazing-caption have ended.
    public static void StartLevelCaption(IEffectGraphicsData messages,EffectVmMemory memory,int level)
    {
        memory.WriteByte(0xAC,1);memory.WriteByte(0xB6,3);memory.WriteByte(0x71B,0);
        new EffectBattleResultNumber(memory).FormatValue(level);
        new EffectBattleVisualScript(messages,memory).StartSelected(0x65);
    }
}
