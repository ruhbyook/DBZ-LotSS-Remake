using System.Text.Json;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
internal static class PcGuardMovieLayerExporter
{
    internal static object Run(string inputPath)
    {
        using var config=JsonDocument.Parse(File.ReadAllBytes(inputPath));var input=config.RootElement;
        if(input.TryGetProperty("Frames",out var frames))
        {
            var count=0;
            foreach(var frame in frames.EnumerateArray())
            {
                var key=frame.GetProperty("Source").GetString()!;var destination=frame.GetProperty("Output").GetString()!;
                var layer=OriginalSpriteLayerRenderer.Render(new OriginalVideoMemory(File.ReadAllBytes(key+".vram"),File.ReadAllBytes(key+".cgram"),File.ReadAllBytes(key+".oam")),0);
                var mask=new byte[256*175];for(var i=0;i<mask.Length;i++)mask[i]=layer[i*4+3];
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);File.WriteAllBytes(destination,mask);count++;
            }
            return new{Passed=true,ObjectSelection=0,ExportedMasks=count,OriginalVideoOnly=true,RuntimeSnapshotRequired=false};
        }
        var prefix=input.GetProperty("Source").GetString()!;var vram=File.ReadAllBytes(prefix+".vram");var palette=File.ReadAllBytes(prefix+".cgram");var oam=File.ReadAllBytes(prefix+".oam");var source=File.ReadAllBytes(prefix+".argb32");
        var memory=File.ReadAllBytes(prefix+".wram");var brightness=memory[0x29]&15;var results=new List<object>();byte[]? chosen=null;var selection=-1;
        for(var mode=0;mode<256;mode++)
        {
            var pixels=OriginalSpriteLayerRenderer.Render(new OriginalVideoMemory(vram,palette,oam),checked((byte)mode));
            var opaque=0;var different=0;
            for(var at=0;at<256*175*4;at+=4)
            {
                if(pixels[at+3]==0)continue;opaque++;
                for(var channel=0;channel<3;channel++)
                    if((pixels[at+channel]>>3)*brightness/15!=(source[at+2-channel]>>3)){different++;break;}
            }
            if(opaque>500&&different==0){chosen=pixels;selection=mode;results.Add(new{ObjectSelection=mode,Opaque=opaque,Different=different});break;}
        }
        if(chosen is null)throw new InvalidDataException("No original OBJ selection matches the captured Freeza layer.");
        File.WriteAllBytes(input.GetProperty("Output").GetString()!,chosen);
        return new{Passed=true,ObjectSelection=selection,Matches=results,OriginalVideoOnly=true,RuntimeSnapshotRequired=false};
    }
}
