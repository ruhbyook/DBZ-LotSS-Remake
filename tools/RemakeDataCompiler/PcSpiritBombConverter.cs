using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
internal static class PcSpiritBombConverter
{
    internal static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve existing content.");Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,44);using var old=ZipFile.OpenRead(previous);using var doc=old.GetEntry("game.json")!.Open();var game=JsonSerializer.Deserialize<PcGameData>(doc)!;var data=new OriginalEffectData(File.ReadAllBytes(reference));
        var pointer=data.ReadWord(0x02B7D2+58*2);int List(int i)=>data.ReadByte(0x020000|((pointer+i)&65535));var count=List(0);if(count!=8||List(7)!=53)throw new InvalidDataException("Unexpected original Spirit Bomb list.");
        var s=game.SpiritBomb=new(){SelectorIndices=Enumerable.Repeat(-1,256).ToArray(),Metadata=new byte[256],Scales=new byte[256]};var seen=new bool[256];
        for(var i=1;i<65536-pointer;i++){var key=List(i);if(!seen[key]){seen[key]=true;s.SelectorIndices[key]=unchecked((byte)(i-1));}}
        if(new[]{0,53,54,56,57,58,59,60,61,62}.Any(i=>!seen[i]))throw new InvalidDataException("Incomplete original selector rescan.");
        for(var i=0;i<256;i++){s.Metadata[i]=(byte)List((count+i+1)&255);s.Scales[i]=(byte)List((count*2+((i*2)&255)+1)&255);}
        // The original reads past its five explicit rows for6..9 eligible
        // fighters. Export normalized thresholds,not adjacent source code;
        // the target roll is0..31,so values above32 are equivalent to32.
        game.Combat.TargetWeights=Enumerable.Range(0,72).Select(i=>(byte)Math.Min(32,(int)data.ReadByte(0x05B3ED+i))).ToArray();
        game.Format="lotss-pc-content-45";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create)){foreach(var im in game.Images){using var stream=output.CreateEntry(im.Entry,CompressionLevel.Fastest).Open();stream.Write(parent.Pixels(im.Id));}using var document=output.CreateEntry("game.json",CompressionLevel.Fastest).Open();document.Write(JsonSerializer.SerializeToUtf8Bytes(game));}
        using(var check=new PcContent(destination+".partial"))Console.WriteLine($"Validated {game.Images.Count} preserved images and768 resolved Spirit Bomb selector/side-data values.");File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=game.Images.Count,NewImages=0,ResolvedSpiritBytes=768,CpuExecuted=false,RuntimeCpuRequired=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
    }
}
