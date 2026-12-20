using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcInteriorBattleReference
{
    public static object Check(byte[] rom,PcContent content,string fixture)
    {
        var source=new OriginalEffectData(rom);var memory=new EffectVmMemory(new byte[0x20000]);
        // 00:8E76/scene01 changes1A0 to the room-map identity while
        // retaining1E7. Seed those exact source field-entry writes; no CPU.
        var room=0x30+source.ReadByte(0x02E3FB+(source.ReadByte(0x02E629+4*5)&31));
        memory.WriteByte(0x1BD,4);memory.WriteByte(0x1A0,room);
        memory.WriteByte(0x1E7,source.ReadByte(0x02E41B));
        if(memory.ReadByte(0x1A0)!=56||memory.ReadByte(0x1E7)!=0)throw new InvalidDataException("The original room entry retains its exterior graphics flags.");
        new OriginalBattleBackgroundInitialization(source,memory).Initialize();
        if(memory.ReadByte(0x14FB)!=7)throw new InvalidDataException("Original05:98C8 did not choose the Earth combat group7.");
        var game=PcSession.Restore(content,File.ReadAllText(fixture));var request=game.State.Battle!.NativeSkills!.Values.First();
        if(request.Environment is not{Map:56,Flags:0,ArenaIndex:7})throw new InvalidDataException("Native Popo captures disagree with the original field/battle context.");
        var native=EffectBattleEntryInitializer.Initialize(content.NativeBattleGraphics!.Data,request.Input(0,0)).CreateMemory();var checks=0;
        foreach(var range in new[]{(Start:0x280,Length:128),(Start:0x1741,Length:128),(Start:0x18000,Length:0x7000)})
        for(var i=0;i<range.Length;i++){checks++;if(native.ReadByte(range.Start+i)!=memory.ReadByte(range.Start+i))throw new InvalidDataException("Native background tiles/tilemaps/palette differ from original05:98C8 at"+(range.Start+i).ToString("X"));}
        return new{Passed=true,Checks=checks,OriginalRoom=56,RetainedFlags=0,CombatArena=7,PlanningArgument=0,SourceCpuExecuted=false};
    }
}
