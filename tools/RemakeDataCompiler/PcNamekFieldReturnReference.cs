using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeDataCompiler;
public static class PcNamekFieldReturnReference
{
    public static int[] Flight(byte[] rom)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteWord(0x1A2,2696);m.WriteWord(0x1A4,2880);var route=new OriginalPlayerRoute(new(rom),m,6);var frames=new List<int>();
        for(var i=0;i<1024;i++){var done=route.Advance();frames.Add(m.ReadWord(0x1A4));if(done)return frames.ToArray();}throw new InvalidDataException("Unterminated return flight.");
    }
    public static (int Offset,bool Flying)[] Landing(byte[] rom,long clock)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteWord(0x1A2,2696);m.WriteWord(0x1A4,2688);m.WriteByte(0x1BC,0xC1);m.WriteByte(0xD59,1);m.WriteByte(0xD8A,1);
        var transition=new OriginalFieldFlightTransition(new(rom),m);transition.Begin(true);var frames=new List<(int,bool)>();
        for(var i=0;i<1024;i++){m.WriteWord(0x4F,(int)(clock+i));transition.Tick();frames.Add((2688-m.ReadWord(0xD5C),(m.ReadByte(0x1BC)&15)!=0));if(!transition.Active)return frames.ToArray();}throw new InvalidDataException("Unterminated return landing.");
    }
    public static int[] Departure(byte[] rom)
    {
        var source=new OriginalEffectData(rom);var pointer=0x060000|source.ReadWord(0x06DFAE+7*2);var stage=0;var cursor=0;var direction=0;var speed=0;var remaining=0;var y=2688;var frames=new List<int>();
        for(var i=0;i<1024;i++)
        {
            var done=false;if(stage==0)stage=1;
            else if(stage==1){direction=source.ReadByte(pointer+cursor);if(direction==255)done=true;else{speed=source.ReadByte(pointer+cursor+1);remaining=source.ReadByte(pointer+cursor+2);cursor+=3;stage=2;}}
            else{remaining=(remaining-1)&255;if(remaining>=241)stage=1;else if(direction<2)y+=direction==0?speed:-speed;else throw new InvalidDataException("Return departure not vertical.");}
            frames.Add(y);if(done)return frames.ToArray();
        }
        throw new InvalidDataException("Unterminated return departure.");
    }
}
