using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
// Unchanged opening arithmetic bodies from the qualified original source.
// Only developer comparisons use this memory projection;the player does not.
public sealed class PcOpeningMotionReference(byte[] rom)
{
    private readonly OriginalEffectData data=new(rom);private EffectVmMemory memory=new(new byte[0x20000]);
    private int B(int a)=>memory.ReadByte(a);private int W(int a)=>memory.ReadWord(a);private void B(int a,int v)=>memory.WriteByte(a,v);private void W(int a,int v)=>memory.WriteWord(a,v);
    private bool FinishZoom(){W(0x1202,0);W(0x1204,0);return false;}private void Next()=>B(0x1232,B(0x1232)+1);
    public sealed record Result(int Scale,int Angle,int X,int Y,int CenterX,int CenterY,int Step,bool ScaleUp,int Camera,int Color,PcImageTransform Matrix,bool Active);
    public Result Run(PcOpeningState n,int clock,int original,string operation,bool exiting=false)
    {
        memory=new(new byte[0x20000]);B(0x121B,4);B(0x121C,0x83);W(0x1200,n.Angle);W(0x1202,n.Scale);W(0x1204,n.Scale);W(0x1210,n.ScrollX);W(0x1214,n.ScrollY);W(0x1216,n.CenterX);W(0x1218,n.CenterY);B(0x121D,n.ZoomStep);B(0x1232,n.CameraStep);W(0x1234,n.ScaleUp?1:0);W(0x4F,clock);W(0x200,n.Backdrop);W(0x240,original);B(0x1220,exiting?7:1);B(0x71B,0x83);
        var active=true;if(operation=="zoom")active=AdvanceZoom();else if(operation=="camera")AdvanceDialogueCamera();else if(operation=="color")UpdateBackdropPalette();else if(operation!="matrix")throw new ArgumentException("Unknown source comparison.");ComputeTransform();
        return new(W(0x1202),W(0x1200),W(0x1210),W(0x1214),W(0x1216),W(0x1218),B(0x121D),(W(0x1234)&1)!=0,B(0x1232)&15,W(0x200),new((short)W(0x1206),(short)W(0x1208),(short)W(0x120A),(short)W(0x120C)),active);
    }
    internal void UpdateBackdropPalette()
    {
        if (B(0x121C) < 128) return;
        var mode = (B(0x4F) & 12) >> 2;
        for (var pass = 0; pass < 2; pass++)
        foreach (var (mask, step) in new[] { (31, 1), (0x3E0, 32), (0x7C00, 1024) })
        {
            var target = mode == 0 ? mask : mode == 2 ? 0 : W(0x240) & mask; W(0, target);
            var current = W(0x200) & mask;
            if (mode is 0 or 3)
            { if (current < target) W(0x200, W(0x200) + step); }
            else if (current != 0 && current >= target) W(0x200, W(0x200) - step);
        }
        if (B(0x12DC) < 128) B(0x715, B(0x715) + 1);
    }
    internal void ComputeTransform()
    {
        // 04:80A9 uses a byte sine table and two hardware multiplies per coefficient,
        // with an exact quarter-turn exception. Floating-point trig changes rounding.
        B(1, 0);
        var angle = B(0x1200);
        Coefficient(0x1206, (angle + 64) & 255, W(0x1202), false);
        Coefficient(0x1208, angle, W(0x1202), false);
        Coefficient(0x120A, angle, W(0x1204), true);
        Coefficient(0x120C, (angle + 64) & 255, W(0x1204), false);
    }
    private void Coefficient(int address, int phase, int scale, bool reverse)
    {
        var magnitude = scale;
        if ((phase & 127) != 64)
        {
            var multiplier = data.ReadByte(0x0481FE + (phase & 127));
            B(0, multiplier * (scale & 255) >> 8);
            magnitude = multiplier * (scale >> 8) + W(0);
        }
        W(address, (phase >= 128) != reverse ? -magnitude : magnitude);
    }
    internal bool AdvanceZoom()
    {
        if ((B(0x121C) & 15) != 3) throw new NotSupportedException("Only the first cinematic's zoom variant is implemented.");
        var scale = W(0x1202);
        if (scale < 0x120)
        {
            W(0x1218, W(0x1218) + 1);
            W(0x1216, W(0x1216) + (data.ReadByte(0x048A8F + (B(0x121B) & 63)) >= 128 ? -1 : 1));
        }
        if (scale == 0 || scale >= 32768) return FinishZoom();
        W(0, 0x8D27); W(2, 4);
        var row = data.ReadWord(0x048D27 + (W(0x121D) & 7) * 2); W(0, row);
        if (data.ReadWord(0x040000 + row) >= scale && B(0x121D) < 7) B(0x121D, B(0x121D) + 1);
        var decrement = data.ReadByte(0x040002 + row); W(4, decrement);
        scale = (scale - decrement) & 65535; W(0x1202, scale); W(0x1204, scale);
        if (scale >= 32768) return FinishZoom();
        if (scale < 0x140 && W(0x1200) != 0)
            W(0x1200, W(0x1200) + (data.ReadByte(0x048A8F + (W(0x121B) & 63)) >= 128 ? 1 : -1));
        return true;
    }
    internal void AdvanceDialogueCamera()
    {
        if (B(0x71B) == 128) return;
        if (B(0x1220) < 7)
        {
            var scale = W(0x1202);
            if ((W(0x1234) & 1) == 0)
            {
                if (scale >= 0xF1) W(0x1202, scale - 1); else W(0x1234, W(0x1234) + 1);
            }
            else if (scale < 0xFF) W(0x1202, scale + 1); else W(0x1234, W(0x1234) + 1);
        }
        W(0x1204, W(0x1202));
        var frame = B(0x4F);
        switch (B(0x1232) & 15)
        {
            case 0:
                if ((frame & 3) != 0) return;
                if (W(0x1214) < 8) W(0x1214, W(0x1214) + 1); else Next();
                return;
            case 1:
                if ((frame & 1) != 0) return;
                if (W(0x1214) != 0) W(0x1214, W(0x1214) - 1); else Next();
                return;
            case 2 or 15:
                if ((frame & 31) == 0) Next();
                return;
            case 3 or 4 or 7:
                if ((frame & 1) == 0) W(0x1210, W(0x1210) + 1);
                break;
            case 5 or 6 or 8:
                if ((frame & 1) == 0) W(0x1210, W(0x1210) - 1);
                break;
            case 9:
                var angle = W(0x1200);
                if (angle < 32768 || angle >= 0xFFF0) W(0x1200, angle - 1); else Next();
                return;
            case 10:
                angle = W(0x1200);
                if (angle >= 32768 || angle < 5) W(0x1200, angle + 1); else Next();
                return;
            case 11:
                angle = W(0x1200);
                if (angle != 0) W(0x1200, angle + (angle >= 32768 ? 1 : -1));
                break;
            case 12:
                if ((frame & 1) == 0) W(0x1214, W(0x1214) - 1);
                break;
            case 13:
                if ((frame & 1) == 0) W(0x1214, W(0x1214) + 1);
                break;
        }
        if ((frame & 7) == 0) Next();
    }
}
