using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;

namespace DbzLotss.RemakeDataCompiler;

// Development oracle uses existing translated C# routines only. It is not
// referenced by the PC executable and never invokes a CPU or native library.
public static class PcReferenceConversation
{
    public sealed record Result(int Message,int[] Flags,int Source,int SourceKind,int Money);
    public static Result Resolve(byte[] rom,int id,int[] flags)
    {
        var memory=new EffectVmMemory(new byte[0x20000]);var data=new OriginalEffectData(rom);
        foreach(var flag in flags)memory.WriteByte(0x170+(flag>>3),memory.ReadByte(0x170+(flag>>3))|1<<(flag&7));
        new OriginalFieldConversation(data,memory).PrepareNpc((byte)id);
        new OriginalFieldConversation(data,memory).ResolveDialogue((byte)id);
        var result=Enumerable.Range(0,32).Where(i=>(memory.ReadByte(0x170+(i>>3))&(1<<(i&7)))!=0).ToArray();
        return new(memory.ReadWord(0x72C),result,memory.ReadByte(0x1640),memory.ReadByte(0x1641),memory.ReadWord(0xD53));
    }
}
