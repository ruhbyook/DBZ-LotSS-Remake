using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private PcBattleGraphicsResidency? legacyRefusalArenaSource;
    private EffectBattleGraphicsResidency? legacyRefusalArena;

    // Earlier saves can hold the mixed attack/ordinary background. Restore
    // its owned background resources without restarting the saved caption,
    // moving Vegeta, changing OBJ/UI tiles, or advancing a presentation tick.
    private EffectBattleGraphicsResidency LegacyCardRefusalArena(PcNativeResultPlayback owner)
    {
        if(ReferenceEquals(owner.Current,legacyRefusalArenaSource))return legacyRefusalArena!;
        var source=owner.Current;var battle=State.Battle!;var actor=battle.Events[battle.EventCursor].Actor;
        var module=Content.ResolveNativeBattleGraphics(source.ModuleSha256);
        var ordinary=EffectBattleEntryInitializer.Initialize(module.Data,CardRefusalInput(battle,actor));
        var expected=ordinary.CreateMemory();new EffectBattleActorSetup(module.Data,expected).ResetScroll();var memory=source.Graphics().CreateMemory();var normal=ordinary.CreateVideo();
        foreach(var (offset,length) in new[]{(0x18000,0x7000),(0x280,0x80),(0x1741,0x80),(0x1500,0x20),(0x17DF,8)})
            for(var i=0;i<length;i++)memory.WriteByte(offset+i,expected.ReadByte(offset+i));
        memory.WriteWord(0x200,expected.ReadWord(0x200));
        memory.WriteByte(0x14FB,expected.ReadByte(0x14FB));memory.WriteByte(0x14FC,0);memory.WriteByte(0x14FD,0);
        new EffectBattleActorSetup(module.Data,memory).ResetScroll();
        var vram=source.Vram.ToArray();normal.Vram.Span.Slice(0x8000,0x4000).CopyTo(vram.AsSpan(0x8000));normal.Vram.Span.Slice(0xD000,0x3000).CopyTo(vram.AsSpan(0xD000));
        var palette=source.Cgram.ToArray();for(var i=0;i<0x80;i++)palette[0x80+i]=(byte)expected.ReadByte(0x280+i);
        palette[0]=(byte)expected.ReadByte(0x200);palette[1]=(byte)expected.ReadByte(0x201);
        var screens=source.Screens.ToArray();var tiles=source.Tiles.ToArray();var ordinaryScreens=ordinary.CopyScreens();var ordinaryTiles=ordinary.CopyTiles();
        for(var i=2;i<4;i++){screens[i]=ordinaryScreens[i];tiles[i]=ordinaryTiles[i];}
        legacyRefusalArenaSource=source;
        return legacyRefusalArena=new(memory.Bytes.Span,vram,palette,source.Oam,source.VramControl,source.VramAddress,source.HdmaEnable,source.OamPorts,screens,tiles);
    }
}
