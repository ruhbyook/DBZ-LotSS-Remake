using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
// Offline unchanged pure source helpers only. No CPU or runtime cartridge reader.
public static class PcZarbonReturnReference
{
    public sealed record FlightFrame(int Stage,int Wait,int Offset,int Pose,bool Done);
    public static FlightFrame[] Transition(byte[] rom,PcGameData d,int facing,bool landing,int startClock)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0xD59,facing);m.WriteByte(0x1BC,landing?0xC1:0x80);m.WriteWord(0x1A2,856);m.WriteWord(0x1A4,984);m.WriteByte(0x1E3,d.StandingPoses[facing]);
        var source=new OriginalFieldFlightTransition(new OriginalEffectData(rom),m);source.Begin(landing);var frames=new List<FlightFrame>();
        for(var i=0;i<512;i++){m.WriteWord(0x4F,startClock+i);source.Tick();frames.Add(new(m.ReadByte(0xD68),m.ReadByte(0x59),984-m.ReadWord(0xD5C),m.ReadByte(0x1E3),!source.Active));if(!source.Active)return frames.ToArray();}
        throw new InvalidDataException("Unterminated source takeoff/landing.");
    }
    public sealed record RouteFrame(int X,int Y,int Facing,int Stage,int Segments,int Remaining,bool Done);
    public static RouteFrame[] Route(byte[] rom,int id,int x,int y,int facing,int startClock)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteWord(0x1A2,x);m.WriteWord(0x1A4,y);m.WriteByte(0xD59,facing);var source=new OriginalPlayerRoute(new OriginalEffectData(rom),m,id);var frames=new List<RouteFrame>();
        for(var i=0;i<4096;i++){m.WriteWord(0x4F,startClock+i);var done=source.Advance();frames.Add(new(m.ReadWord(0x1A2),m.ReadWord(0x1A4),m.ReadByte(0xD59),m.ReadByte(0x1DA),m.ReadWord(0x164D)/3,m.ReadByte(0x1652),done));if(done)return frames.ToArray();}
        throw new InvalidDataException("Unterminated source player route.");
    }
    public static byte[] PlayerField(byte[] rom,PcGameData d,PcSave s,byte backgroundClock=0)
    {
        var source=new OriginalEffectData(rom);var m=new EffectVmMemory(new byte[0x20000]);var map=new OriginalFieldMap(source,11);
        var graphics=new OriginalFieldGraphics(source,false);graphics.LoadGroup(1);graphics.LoadGroup(11);graphics.LoadGroup(9);graphics.LoadGroup(5);m.WriteByte(0x1D2,1);m.WriteByte(0x1D3,11);graphics.LoadPalettes(m);
        var cameraX=Math.Clamp(s.X-128,0,map.Width-256);var cameraY=Math.Clamp(s.Y-120,0,map.Height-224);m.WriteWord(0x33,cameraX);m.WriteWord(0x35,cameraY);
        // Original field OAM retains its previous route camera while the BG transfer advances.
        if(s.Story!.Zarbon!.Return!.Route is{Stage:2} path)
        {
            var step=d.Zarbon.Return.Routes[s.Story.Zarbon.Return.Phase==PcZarbonReturnPhase.FirstFlight?0:1][path.Segment-1];
            if(path.Remaining<step.Duration)
            {
                var dx=step.Direction<2?0:step.Direction==3?step.Speed:-step.Speed;
                var dy=step.Direction>=2?0:step.Direction==0?step.Speed:-step.Speed;
                m.WriteWord(0x33,cameraX-dx);m.WriteWord(0x35,cameraY-dy);
            }
        }
        // Source DrawScriptedPlayer/DrawFlyingPlayer layout selection. The
        // existing pure writer handles projection,flips,bank bits and OAM.
        var writer=new OriginalSpriteLayoutWriter(source,m);var table=0x020000|source.ReadWord(0x028002);var flip=s.Facing==3?64:0;var clock=(int)s.Ticks;
        void Draw(int pose,int offset,int flags)
        {m.WriteWord(0,source.ReadWord(table+pose*2));m.WriteByte(2,2);m.WriteByte(3,flags);m.WriteByte(9,0);m.WriteByte(0x0E,240);m.WriteWord(0x0C,s.X);m.WriteWord(0x0A,s.Y-offset);writer.Append(cameraRelative:true);}
        if(s.Story!.Zarbon!.Return!.Transition is{} t){Draw(t.Pose,t.Offset+12,flip);Draw(0,0,flip);}
        else
        {
            var offset=36-((clock&8)!=0?1:0);Draw(source.ReadByte(0x0183B0+s.Facing*2)+((clock&8)!=0?1:0),offset,flip);
            if((clock&1)!=0)
            {
                Draw(source.ReadByte(0x0183B8+s.Facing),offset,source.ReadByte(0x0183A4+s.Facing));
                var metatile=map.Sample(s.X&0xFFE0,s.Y&0xFFE0)!.Value.Metatile;var index=((metatile>>1)&15)|((metatile>>2)&0xFF0);var height=source.ReadByte(0x0186D8+index);var displacement=height==1?0:(height*4)&255;Draw(0,displacement-8-(height==0?2:0),flip);
            }
        }
        var sprites=PcZarbonReference.OamPixels(m,graphics.Vram.Span,out var priority);
        // The caller owns the comparison phase. A static atlas-entry phase
        // remains available for older component callers; animated-field checks
        // must supply their matching low-byte field clock explicitly.
        var background=map.RenderLayer(cameraX,cameraY+1,256,224,backgroundClock);
        for(var i=0;i<priority.Length;i++)if(sprites[i*4+3]!=0&&priority[i]>background.Priority[i])sprites.AsSpan(i*4,4).CopyTo(background.Pixels.AsSpan(i*4,4));
        return background.Pixels;
    }
}
