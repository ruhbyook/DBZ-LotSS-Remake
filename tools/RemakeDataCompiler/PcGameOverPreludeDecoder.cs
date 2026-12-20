using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;

// Offline-only successor to the frozen terminal/warning increment. Pieces
// remain separate so native PC clipping can retain the source layout rule.
public static class PcGameOverPreludeDecoder
{
    public sealed record Piece(int X,int Y,int Size,byte[] Rgba);
    public sealed record Sprite(Piece[] Pieces);
    public sealed record Actor(int Identity,Sprite Pose2,Sprite Pose9);
    public sealed record Assets(Actor[] Actors,Sprite[] EarlyParticles,Sprite[] RadialParticles,byte[] Sine);
    public static Assets Decode(string rom)
    {
        var source=new OriginalEffectData(File.ReadAllBytes(rom));var graphics=new OriginalBattleGraphics(File.ReadAllBytes(rom));
        var memory=new EffectVmMemory(new byte[0x20000]);var loader=new OriginalGraphicsResourceLoader(source,memory);
        loader.LoadRaw(0x00EB76);loader.LoadPlanar(0x00EB76,0x9000);
        if(memory.ReadWord(0x89)!=0xC0)throw new InvalidDataException("Unexpected original GameOver particle block.");
        var particleTiles=new byte[0x4000];memory.Bytes.Slice(0x9000,0xC0).Span.CopyTo(particleTiles.AsSpan(0x2000));
        var palette=new byte[256];for(var i=0;i<6;i++)palette[0x42+i]=source.ReadByte(0x00B007+i);
        Sprite Layout(int pointer)
        {
            var size=(source.ReadByte(pointer)&1)==0?8:16;var pieces=new List<Piece>();
            for(var cursor=1;cursor<513;cursor+=4)
            {
                var y=source.ReadByte(pointer+cursor);if(y==128)return new(pieces.ToArray());
                var flags=source.ReadByte(pointer+cursor+2);var tile=source.ReadByte(pointer+cursor+1)|((flags&1)<<8);
                pieces.Add(new(unchecked((sbyte)source.ReadByte(pointer+cursor+3)),unchecked((sbyte)y),size,Pixels(particleTiles,palette,tile,flags,size)));
            }
            throw new InvalidDataException("Unterminated original GameOver particle layout.");
        }
        var early=Enumerable.Range(0,16).Select(i=>Layout(source.ReadWord(0x00F77F+i*2))).ToArray();
        var radial=Enumerable.Range(0,12).Select(i=>Layout(source.ReadWord(0x00F773+i*2))).ToArray();
        var actors=new List<Actor>();
        foreach(var selector in Enumerable.Range(0,6))
        {
            var id=source.ReadByte(0x00A7E3+selector*2);OriginalActorGraphicsMemory? prior=null;
            Sprite Pose(int pose)
            {
                var loaded=graphics.Load(id,pose,prior);prior=loaded.Memory;
                var colors=new byte[32];var identity=0x1ECB06+id*4;
                var colorsAt=source.ReadByte(identity)|source.ReadByte(identity+1)<<8|source.ReadByte(identity+2)<<16;
                for(var i=0;i<32;i++)colors[i]=source.ReadByte(colorsAt+i);
                var pieces=loaded.Pieces.Select(p=>
                {
                    var tile=p.Tile|((p.Attributes&1)<<8);
                    if(loaded.Memory.KnownTiles is not{} known||tile>=known.Length||!known[tile])throw new InvalidDataException("GameOver actor pose requires unknown tile residency.");
                    return new Piece(p.X,p.Y,8,Pixels(loaded.Memory.Tiles,colors,tile,p.Attributes&0xC1,8));
                }).ToArray();return new(pieces);
            }
            // A7EF first loads2; A801 replaces it with9, then restores2.
            var pose2=Pose(2);var pose9=Pose(9);_=Pose(2);actors.Add(new(id,pose2,pose9));
        }
        return new(actors.ToArray(),early,radial,Enumerable.Range(0,128).Select(i=>source.ReadByte(0x0481FE+i)).ToArray());
    }
    private static byte[] Pixels(byte[] tiles,byte[] palette,int tile,int flags,int size)
    {
        var result=new byte[size*size*4];
        for(var y=0;y<size;y++)for(var x=0;x<size;x++)
        {
            var tx=(flags&64)==0?x:size-1-x;var ty=(flags&128)==0?y:size-1-y;
            var cell=(tile&0x1F0)|((tile+(tx/8))&15);cell=(cell+(ty/8)*16)&511;
            var offset=cell*32+(ty&7)*2;var bit=7-(tx&7);
            var color=(tiles[offset]>>bit&1)|(tiles[offset+1]>>bit&1)<<1|(tiles[offset+16]>>bit&1)<<2|(tiles[offset+17]>>bit&1)<<3;
            if(color==0)continue;var pal=((flags>>1)&7)*32+color*2;
            if(pal+1>=palette.Length)throw new InvalidDataException("Original GameOver piece palette outside retained source colors.");
            var bgr=palette[pal]|palette[pal+1]<<8;var target=(y*size+x)*4;
            for(var c=0;c<3;c++){var channel=bgr>>(c*5)&31;result[target+c]=(byte)((channel<<3)|(channel>>2));}result[target+3]=255;
        }
        return result;
    }
}
