namespace DbzLotss.RemakeCore.Content.Effects;

// Graphics-only source sequence17. Persistent party stats are never committed
// from this private display memory. The native script acts on identity/suffixes.
public static class EffectSaiyanContactGraphics
{
    public static EffectBattleGraphicsResidency Initialize(IEffectGraphicsData data,EffectOrdinarySkillInput input,byte textSpeed)
    {
        var previous=EffectBattleEntryInitializer.Initialize(data,input);var m=previous.CreateMemory();
        m.WriteByte(0x1D0,textSpeed);m.WriteByte(0x1D6,0);m.WriteByte(0x14C1,0x17);m.WriteByte(0x14C2,1);
        m.WriteByte(0x14C7,2);m.WriteByte(0x1480,0x80);m.WriteByte(0x17D2,0);
        // C525 clears display suffixes, not the persistent rows or their HP.
        for(int i=0;i<32;i++){m.WriteByte(0x1420+i,0);m.WriteByte(0x1460+i,0);}
        m.WriteByte(0x1400,0xC0);m.WriteByte(0x1440,0xC0);m.WriteByte(0x1401,input.Party.First(p=>(p.Snapshot.SlotFlags&0xC0)==0xC0).Snapshot.CardId);
        m.WriteByte(0x1441,14);m.WriteByte(0x145C,14);m.WriteByte(0x14CC,3);m.WriteByte(0x14CD,3);
        m.WriteByte(0xAB,0x19);m.WriteByte(0xAC,0);m.WriteByte(0x14E8,0);
        var graphics=new EffectBattleGraphicsResidency(m.Bytes.Span,previous.CreateVideo(),previous.CopyScreens(),previous.CopyTiles());
        graphics=StartEffect(data,graphics,0x1F,false);m=graphics.CreateMemory();
        // C618 initializes the final identities again, without CA07 raising.
        var actors=new EffectBattleActorSetup(data,m);actors.InitializeActors();actors.ResetScroll();m.WriteByte(0xB6,2);
        new EffectBattleVisualScript(data,m).StartSelected(0);
        return new(m.Bytes.Span,graphics.CreateVideo(),graphics.CopyScreens(),graphics.CopyTiles());
    }
    public static EffectBattleGraphicsResidency StartEffect(IEffectGraphicsData data,EffectBattleGraphicsResidency previous,int effect,bool attack)
    {
        var m=previous.CreateMemory();
        // C81F releases the preceding timed caption before C779 setup.
        if(attack)m.WriteWord(0x726,65535);
        var writes=new EffectBattleSetup(m).Start(effect);
        var actors=new EffectBattleActorSetup(data,m);actors.InitializeActors();actors.ResetScroll();
        // C779 retains ResetScroll for attacks; C867 alone clears B0.
        if(!attack)m.WriteByte(0xB0,0);
        m.WriteByte(0xB6,2);
        if(attack)
        {
            // C806/C810/C815/C81A and C880. Fixed choreography, no damage roll.
            if(effect>=0x20){m.WriteByte(0x1427,2);m.WriteByte(0x1467,2);}
            m.WriteByte(0x14D3,3);m.WriteByte(0x14CC,4);m.WriteByte(0x14CD,4);m.WriteWord(0x14CF,65535);
        }
        else if(effect==0x1F){m.WriteByte(0x1427,2);m.WriteByte(0x1467,2);}
        var screens=previous.CopyScreens();var tiles=previous.CopyTiles();
        foreach(var w in writes){if(w.Register is>=0x2107 and<=0x210A)screens[w.Register-0x2107]=w.Value;if(w.Register==0x210B){tiles[0]=(byte)(w.Value&7);tiles[1]=(byte)(w.Value>>4&7);}}
        m.WriteByte(0x24,4);m.WriteByte(0x25,4);return new(m.Bytes.Span,previous.CreateVideo(),screens,tiles);
    }
    public static EffectBattleGraphicsResidency StartDefeat(IEffectGraphicsData messages,EffectBattleGraphicsResidency previous)
    {
        var m=previous.CreateMemory();m.WriteByte(0x1429,0x8F);m.WriteByte(0xB6,3);
        new EffectBattleVisualScript(messages,m).StartSelected(2);
        return new(m.Bytes.Span,previous.CreateVideo(),previous.CopyScreens(),previous.CopyTiles());
    }
    public static EffectBattleGraphicsResidency NextActor(IEffectGraphicsData data,IEffectGraphicsData messages,EffectBattleGraphicsResidency previous,byte identity)
    {
        var m=previous.CreateMemory();m.WriteByte(0x1401,identity);m.WriteByte(0x1429,0);
        var actors=new EffectBattleActorSetup(data,m);actors.InitializeActors();actors.ResetScroll();m.WriteByte(0xB0,0);
        new EffectBattlePortrait(data,m).RefreshLeft();m.WriteByte(0x14FC,128);m.WriteByte(0xB6,2);
        new EffectBattleVisualScript(messages,m).StartSelected(0);
        return new(m.Bytes.Span,previous.CreateVideo(),previous.CopyScreens(),previous.CopyTiles());
    }
}
