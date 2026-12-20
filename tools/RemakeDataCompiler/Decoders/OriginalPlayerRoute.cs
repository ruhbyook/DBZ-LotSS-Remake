using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeGame;
// Development-only pure extraction of the existing field player/segment routines.
internal sealed class OriginalPlayerRoute(OriginalEffectData data,EffectVmMemory memory,int route)
{
    internal bool Advance()=>MovePlayer();
    private int Read()=>route;
    private int B(int a)=>memory.ReadByte(a); private void B(int a,int v)=>memory.WriteByte(a,v);
    private int W(int a)=>memory.ReadWord(a); private void W(int a,int v)=>memory.WriteWord(a,v);
    private bool MovePlayer()
    {
        switch (B(0x1DA))
        {
            case 0:
                B(0x164C, Read()); W(0x164D, 0); B(0x1DA, 1); return false;
            case 1:
                return LoadMovementSegment();
            case 2:
                var direction = B(0x164F);
                if (direction > 3) throw new InvalidDataException("Invalid retained event player movement.");
                B(0x1652, B(0x1652) - 1);
                if (B(0x1652) == 0) { B(0x1DA, 1); return false; }
                var pose = direction == 3 ? 8 : direction * 2 + 4;
                B(0x1E3, pose | ((B(0x4F) >> 2) & 1)); B(0xD59, direction);
                var target = direction < 2 ? 0x1A4 : 0x1A2;
                W(target, W(target) + ((direction is 0 or 3) ? W(0x1650) : -W(0x1650))); return false;
            default: throw new InvalidDataException("Undefined event player movement stage.");
        }
    }

    // 03:AD9A is the shared direction/speed/duration list reader at 06:DFAE.
    private bool LoadMovementSegment()
    {
        B(2, 6); W(0, 0xDFAE + B(0x164C) * 2); W(0, data.ReadWord(0x060000 | W(0)));
        var pointer = 0x060000 + W(0) + W(0x164D);
        var direction = data.ReadByte(pointer);
        if (direction == 255) { W(0x1DA, 0); return true; }
        if (direction > 3) throw new NotSupportedException("Undefined original event movement direction.");
        B(0x164F, direction); B(0x1650, data.ReadByte(pointer + 1)); B(0x1651, 0);
        B(0x1652, data.ReadByte(pointer + 2)); W(0x164D, W(0x164D) + 3); B(0x1DA, 2); return false;
    }

}
