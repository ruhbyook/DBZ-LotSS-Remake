using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeDataCompiler;

// Development-only translations of04:D60B/C957's actual address-selected
// cases,for comparison with the PC domain owner. No CPU or instruction runner.
public static class PcShipReference
{
    public static (int X,int Y)[] AftermathRoute(OriginalEffectData source,bool player)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteWord(0x1A2,336);m.WriteWord(0x1A4,896);var frames=new List<(int X,int Y)>();
        if(player)
        {
            var route=new OriginalPlayerRoute(source,m,4);
            for(var i=0;i<1024;i++){var done=route.Advance();frames.Add((m.ReadWord(0x1A2),m.ReadWord(0x1A4)));if(done)return frames.ToArray();}
        }
        else
        {
            // Independent data-driven actor route at03:AD68/AD9A,including setup/load/expiry ticks.
            var pointer=0x060000|source.ReadWord(0x06DFAE+3*2);var stage=0;var cursor=0;var direction=0;var speed=0;var remaining=0;var x=360;var y=736;
            for(var i=0;i<1024;i++)
            {
                var done=false;
                if(stage==0)stage=1;
                else if(stage==1){direction=source.ReadByte(pointer+cursor);if(direction==255)done=true;else{speed=source.ReadByte(pointer+cursor+1);remaining=source.ReadByte(pointer+cursor+2);cursor+=3;stage=2;}}
                else{remaining=(remaining-1)&255;if(remaining>=241)stage=1;else if(direction<2)y+=direction==0?speed:-speed;else x+=direction==3?speed:-speed;}
                frames.Add((x,y));if(done)return frames.ToArray();
            }
        }
        throw new InvalidDataException("Unterminated aftermath route.");
    }
    public static bool Advance(OriginalEffectData source,EffectVmMemory m,bool arrival,int clock)
    {
        int W(int a)=>m.ReadWord(a);void Word(int a,int v)=>m.WriteWord(a,v);int B(int a)=>m.ReadByte(a);void Byte(int a,int v)=>m.WriteByte(a,v);
        void Scroll(){Word(0x1210,W(0x1210)-4);Word(0x124A,W(0x124A)-2);}
        void Slow(){Word(0x1210,W(0x1210)-2);Word(0x124A,W(0x124A)-1);}
        void Shake()=>Word(0x124A,W(0x124A)+((clock&1)==0?4:-4));
        if((clock&31)==0)Byte(0x1221,B(0x1221)+1);
        var target=source.ReadWord((arrival?0x04C96B:0x04D61F)+B(0x1221)*2);
        switch(target)
        {
            case 0xD63F:Shake();break;
            case 0xD652:case 0xD660:if(B(0x122C)!=0)Byte(0x122C,B(0x122C)-1);Shake();if(W(0x124C)<32768)Word(0x124C,W(0x124C)-((((108-W(0x124C))&65535)>>6)+1));break;
            case 0xD697:Word(0x124C,768);Word(0x1214,384);Byte(0x1221,B(0x1221)+1);break;
            case 0xD6BD:case 0xD6C1:
                if(W(0x124C)!=0){Word(0x124C,W(0x124C)-((W(0x124C)>>5)+1));if(W(0x1214)!=0)Word(0x1214,W(0x1214)-((W(0x1214)>>6)+1));}break;
            case 0xD700:case 0xC9A1:case 0xC9A5:case 0xC9A2:break;
            case 0xD6F3:case 0xC993:Slow();break;
            case 0xD704:case 0xC98B:case 0xC98E:Scroll();break;
            case 0xD701:Scroll();return true;
            case 0xCA1B:case 0xCA1F:
                var delta=(W(0x124C)>>7)+1;Word(0x124C,W(0x124C)+delta);
                var near=(W(0x1214)>>6)+1;if(near>=delta)delta=near;Word(0x1214,W(0x1214)+delta);break;
            case 0xC9DE:Word(0x124C,65512);Word(0x124A,0);break;
            case 0xC9A8:
                for(var i=0;i<2;i++)if(W(0x124C)>=32768||W(0x124C)<108)Word(0x124C,W(0x124C)+1);return true;
            default:throw new InvalidDataException($"Unmapped source ship case{target:X4}.");
        }
        return false;
    }
}
