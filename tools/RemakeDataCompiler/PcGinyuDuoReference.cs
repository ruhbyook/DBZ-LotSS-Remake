using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcGinyuDuoReference
{
    public static int? Contact(byte[] rom,PcSave s)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1A0,s.Map);m.WriteWord(0x1A2,s.X);m.WriteWord(0x1A4,s.Y);m.WriteByte(0xD59,s.Facing);
        foreach(var flag in s.StoryFlags.Where(f=>f.StartsWith("quest:")).Select(f=>int.Parse(f.AsSpan(6))))m.WriteByte(0x170+(flag>>3),m.ReadByte(0x170+(flag>>3))|(1<<(flag&7)));
        var objects=new OriginalFieldObjects(new OriginalEffectData(rom),m);objects.LoadInteractionObjects();return objects.CheckInteractionObjects().Script;
    }
}
