using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcSkillBankConverter
{
    public static void Upgrade(string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a fresh native skill-bank output.");
        using var parent=new PcContent(previous);var d=parent.Data;var bank=d.BattleArtwork?.Skills??throw new InvalidDataException("Missing resolved skill clips.");
        var bytes=PcSkillBankCodec.Write(bank.Clips,d.Images);var clips=bank.Clips;
        bank.BinaryBank=new(PcSkillBankCodec.Entry,Convert.ToHexString(SHA256.HashData(bytes)),clips.Length,clips.Select(c=>new PcSkillAudioClock(c.Motion.Frames.Length,c.Motion.Cues)).ToArray());
        var restored=PcSkillBankCodec.Read(bytes,bank.BinaryBank,d.Images);
        // This is an offline, field-for-field check before the representation is published.
        for(var i=0;i<clips.Length;i++)if(!JsonSerializer.SerializeToUtf8Bytes(clips[i]).SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(restored[i])))throw new InvalidDataException("Native animation representation changed a resolved frame.");
        if (d.Format is "lotss-pc-content-51" or "lotss-pc-content-52" or "lotss-pc-content-53")
            d.Format = "lotss-pc-content-54";
        d.PreviousContentIdentities=d.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);long jsonBytes;
        using(var zip=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var image in d.Images){using var output=zip.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();output.Write(parent.Pixels(image.Id));}
            using(var output=zip.CreateEntry(PcSkillBankCodec.Entry,CompressionLevel.Fastest).Open())output.Write(bytes);
            if (bank.PaletteBank is { } paletteAsset)
            {
                using var input = ZipFile.OpenRead(previous);
                using var source = (input.GetEntry(paletteAsset.Entry) ?? throw new InvalidDataException("Missing native palette bank.")).Open();
                using var output = zip.CreateEntry(paletteAsset.Entry, CompressionLevel.Fastest).Open();
                source.CopyTo(output);
            }
            if (d.ImageMasks is { } maskAsset)
            {
                using var input = ZipFile.OpenRead(previous);
                using var source = (input.GetEntry(maskAsset.Entry) ?? throw new InvalidDataException("Missing native image masks.")).Open();
                using var output = zip.CreateEntry(maskAsset.Entry, CompressionLevel.Fastest).Open();
                source.CopyTo(output);
            }
            var images = d.Images;
            var palettes = bank.PaletteAnimations;
            bank.Clips=[];
            try
            {
                if (bank.PaletteBank is not null) bank.PaletteAnimations = null;
                if (d.ImageMasks is not null)
                    d.Images = images.Select(image => image with { Priority = null, Columns = null }).ToList();
                var json = JsonSerializer.SerializeToUtf8Bytes(d);
                jsonBytes = json.Length;
                using var output = zip.CreateEntry("game.json", CompressionLevel.Fastest).Open();
                output.Write(json);
            }
            finally
            {
                bank.Clips = clips;
                d.Images = images;
                bank.PaletteAnimations = palettes;
            }
        }
        using (var verified = new PcContent(destination + ".partial")) { }
        File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".bank.json",JsonSerializer.Serialize(new{Passed=true,Format=d.Format,Parent=parent.Identity,Clips=clips.Length,Frames=clips.Sum(c=>c.Motion.Frames.Length),Tracks=bank.Tracks.Length,Images=d.Images.Count,AnimationBytes=bytes.Length,JsonBytes=jsonBytes,ExactRoundTrip=true,PriorIndicesRetained=true,CpuExecuted=false,CampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Native PC bank: {clips.Length} exact clips, {bytes.Length} animation bytes, {jsonBytes} JSON bytes; prior clip indices retained. No ROM, source engine or window.");
    }
}
