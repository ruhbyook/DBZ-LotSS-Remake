using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcImageMaskConverter
{
    public static void Upgrade(string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a fresh native image-mask output.");
        using var parent=new PcContent(previous);var d=parent.Data;var bank=d.BattleArtwork?.Skills??throw new InvalidDataException("Missing native skills.");var skillAsset=bank.BinaryBank??throw new InvalidDataException("A native skill-bank parent is required.");
        var bytes=PcImageMaskCodec.Write(d.Images);var original=d.Images;var clean=original.Select(i=>i with {Priority=null,Columns=null}).ToList();var asset=new PcImageMaskBankAsset(PcImageMaskCodec.Entry,Convert.ToHexString(SHA256.HashData(bytes)),original.Count);
        var restored=PcImageMaskCodec.Read(bytes,asset,clean);
        for(var i=0;i<original.Count;i++)
        {
            bool Same(byte[]? a,byte[]? b)=>a is null?b is null:b is not null&&a.SequenceEqual(b);
            if(original[i] with {Priority=null,Columns=null}!=restored[i] with {Priority=null,Columns=null}||!Same(original[i].Priority,restored[i].Priority)||!Same(original[i].Columns,restored[i].Columns))throw new InvalidDataException("Native image masks changed.");
        }
        d.ImageMasks=asset;
        if (d.Format == "lotss-pc-content-54") d.Format = "lotss-pc-content-55";
        d.PreviousContentIdentities=d.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);long jsonBytes;
        using(var input=ZipFile.OpenRead(previous))using(var zip=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var image in original){using var output=zip.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();output.Write(parent.Pixels(image.Id));}
            using(var output=zip.CreateEntry(PcSkillBankCodec.Entry,CompressionLevel.Fastest).Open())using(var source=input.GetEntry(PcSkillBankCodec.Entry)!.Open())source.CopyTo(output);
            using(var output=zip.CreateEntry(PcImageMaskCodec.Entry,CompressionLevel.Fastest).Open())output.Write(bytes);
            if (bank.PaletteBank is { } paletteAsset)
            {
                using var source = (input.GetEntry(paletteAsset.Entry) ?? throw new InvalidDataException("Missing native palette bank.")).Open();
                using var output = zip.CreateEntry(paletteAsset.Entry, CompressionLevel.Fastest).Open();
                source.CopyTo(output);
            }
            var palettes = bank.PaletteAnimations;
            var clips=bank.Clips;bank.Clips=[];d.Images=clean;
            try
            {
                if (bank.PaletteBank is not null) bank.PaletteAnimations = null;
                var json = JsonSerializer.SerializeToUtf8Bytes(d);
                jsonBytes = json.Length;
                using var output = zip.CreateEntry("game.json", CompressionLevel.Fastest).Open();
                output.Write(json);
            }
            finally
            {
                d.Images = original;
                bank.Clips = clips;
                bank.PaletteAnimations = palettes;
            }
        }
        using (var verified = new PcContent(destination + ".partial")) { }
        File.Move(destination+".partial",destination);File.WriteAllText(destination+".masks.json",JsonSerializer.Serialize(new{Passed=true,Format=d.Format,Parent=parent.Identity,Images=original.Count,Clips=bank.Clips.Length,Tracks=bank.Tracks.Length,MaskBytes=bytes.Length,JsonBytes=jsonBytes,ExactMasksAndMetadata=true,OriginalPixelBytesRetained=true,OriginalAnimationBankRetained=skillAsset.Sha256,CpuExecuted=false,CampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Native image masks: {original.Count} exact images, {bytes.Length} mask bytes, {jsonBytes} JSON bytes; native animation bank retained byte-for-byte.");
    }
}
