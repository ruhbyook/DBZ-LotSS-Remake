using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using Cpu=DbzLotss.RemakeDataCompiler.TitleReference.OriginalFieldSourceCpu;
namespace DbzLotss.RemakeDataCompiler;

public static class PcCaveImpactReference
{
    public static object Run(string rom,string pack,string output)
    {
        Directory.CreateDirectory(output);using var content=new PcContent(pack,validateImagePixels:false,deferAnimations:true);
        var source=new OriginalEffectData(File.ReadAllBytes(rom));var art=new PcFieldArtConverter(source);var resources=art.Resources(1,12,false);
        var checks=0;var frames=0;var frozen=0;var impacts=0;var futures=0;var recoveries=0;var captured=false;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        var g=PcSession.New(content,skipOpening:true);g.State.Map=10;g.State.X=1408;g.State.Y=1280;g.State.WorldPlayerGroup=1;g.State.Facing=1;
        g.State.Party=[PcFighter.Create(content.Data,9,1,9)];g.State.StoryFlags.Add("quest:197");
        g.Move(0,-1);g.Move(0,-1);
        while(g.NamekCaveBoulderActive)
        {
            Check(++frames<2000,"Boulder passage must recover and finish.");var before=g.Save();var copy=PcSession.Restore(content,before);var wasFrozen=g.State.CaveBoulder!.Frozen;var hp=g.State.Party[0].Hp;
            g.TickNamekCaveBoulder(0,-1);copy.TickNamekCaveBoulder(0,-1);Check(g.Save()==copy.Save(),"Saved cave future differs.");futures++;
            var b=g.State.CaveBoulder!;if(g.State.Party[0].Hp!=hp)impacts++;if(wasFrozen&&!b.Frozen)recoveries++;
            if(!b.Frozen)continue;frozen++;
            var (cx,cy)=PcFieldRenderer.Camera(g);var m=new EffectVmMemory(new byte[0x20000]);
            m.WriteWord(0x1A2,g.State.X);m.WriteWord(0x1A4,g.State.Y);m.WriteWord(0x33,cx);m.WriteWord(0x35,cy);m.WriteByte(0x1BC,0x90);m.WriteByte(0x1E2,1);m.WriteByte(0x1E3,content.Data.StandingPoses[1]);m.WriteByte(0xD59,1);m.WriteWord(0x4F,(int)g.State.Ticks&65535);
            m.WriteByte(0x1671,0xB8);m.WriteWord(0x1673,b.RockX);m.WriteWord(0x1675,b.RockY);m.WriteByte(0x1677,b.RockPose);
            m.WriteByte(0x1678,0xB9);m.WriteWord(0x167A,b.ImpactX);m.WriteWord(0x167C,b.ImpactY);m.WriteByte(0x167E,64);
            Cpu.Run(source,m,0x018000,maxInstructions:200000);Check(m.ReadWord(0x55)==0,"Original hit flag suppresses all ordinary player pieces.");
            Cpu.Run(source,m,0x03B588,maxInstructions:200000);
            for(var i=m.ReadWord(0x55);i<512;i+=4)m.WriteByte(0x401+i,240);
            var palette=new byte[512];resources.Palette.CopyTo(palette,256);
            var layer=OriginalSpriteLayerRenderer.RenderWithPriority(new OriginalVideoMemory(resources.Vram,palette,m.Bytes.Span.Slice(0x400,544)));
            var map=g.Data.Map(10);var atlas=content.Image(map.Atlas);var expected=PcFieldRenderer.RenderMap(content,map,cx,cy+1,256,224,g.State.Ticks);
            for(var y=0;y<224;y++)for(var x=0;x<256;x++)
            {
                var at=y*256+x;if(layer.Pixels[at*4+3]==0)continue;var wx=cx+x;var wy=cy+y+1;
                var tile=map.Tiles[(wy/8)*(map.Width/8)+wx/8];var atlasAt=(tile/(atlas.Width/8)*8+wy%8)*atlas.Width+tile%(atlas.Width/8)*8+wx%8;
                if(layer.Priority[at]>(atlas.Priority?[atlasAt]??0))layer.Pixels.AsSpan(at*4,4).CopyTo(expected.AsSpan(at*4,4));
            }
            var actual=PcFieldRenderer.Render(g,showNpcs:false);
            if(!actual.SequenceEqual(expected))
            {
                File.WriteAllBytes(Path.Combine(output,"source-mismatch.rgba"),expected);File.WriteAllBytes(Path.Combine(output,"native-mismatch.rgba"),actual);
                var mismatch=Enumerable.Range(0,256*224).Where(i=>!actual.AsSpan(i*4,4).SequenceEqual(expected.AsSpan(i*4,4))).ToArray();
                throw new InvalidDataException($"Crushed frame {frames} differs at {mismatch.Length} pixels,first {mismatch[0]%256},{mismatch[0]/256}.");
            }
            Check(true,"Original crushed frame raster.");Check(PcFieldRenderer.Render(copy,showNpcs:false).SequenceEqual(actual),"Saved impact raster differs.");
            if(!captured&&b.RockY>b.ImpactY+64)
            {
                File.WriteAllBytes(Path.Combine(output,"source-impact.rgba"),expected);File.WriteAllBytes(Path.Combine(output,"native-impact.rgba"),actual);
                File.WriteAllText(Path.Combine(output,"impact.pcsave.json"),g.Save());captured=true;
            }
        }
        Check(impacts>0&&frozen>0&&recoveries==impacts&&g.State.CaveBoulder is{Passed:true,Frozen:false,ImpactVisible:false},"Connected impact/recovery/passage.");
        File.WriteAllText(Path.Combine(output,"recovered.pcsave.json"),g.Save());
        var result=new{Passed=true,Checks=checks,Frames=frames,SourceRasterFrames=frozen,Impacts=impacts,Recoveries=recoveries,SavedFutures=futures,CpuExecuted=true,NoGameWindow=true,NoAudioDevice=true,PlayerFilesChanged=false};
        File.WriteAllText(Path.Combine(output,"source.json"),JsonSerializer.Serialize(result));return result;
    }
}
