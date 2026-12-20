using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

internal static class PcGinyuWaitUpgrade
{
    internal static void Run(string previous,string mediaPath,string destination,bool victory=false)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve existing Ginyu wait packages.");
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        using var archive=ZipFile.OpenRead(previous);
        using var media=ZipFile.OpenRead(mediaPath);
        using var manifestStream=media.GetEntry("manifest.json")!.Open();
        using var manifest=JsonDocument.Parse(manifestStream);
        var proof=manifest.RootElement;
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        if(proof.GetProperty("ParentSha256").GetString()!=Hash(File.ReadAllBytes(previous))||
            !proof.GetProperty("OriginalCoreExecuted").GetBoolean()||proof.GetProperty("OriginalRomModified").GetBoolean())
            throw new InvalidDataException("Ginyu wait source or parent differs.");
        foreach(var source in proof.GetProperty("SourceProof").EnumerateArray())
            foreach(var file in source.GetProperty("SourceFiles").EnumerateObject())
                if(Hash(File.ReadAllBytes(file.Name))!=file.Value.GetString())
                    throw new InvalidDataException("Changed actual original wait export: "+file.Name);
        var pauses=victory?new[]{86,133,519,537,659,682,713}:new[]{82,181,199,1142};
        var section=victory?"GinyuVictory":"GinyuArrival";
        var waits=proof.GetProperty("WaitingFrames").Deserialize<Dictionary<int,string[]>>()!;
        if(!waits.Keys.Order().SequenceEqual(pauses)||
            waits.Values.Any(frames=>frames.Length is <1 or >512))
            throw new InvalidDataException("Ginyu's original four waiting pages are incomplete.");
        var d=parent.Data;var images=d.Images.ToList();var known=images.ToDictionary(i=>i.Id);
        var added=new Dictionary<string,byte[]>();
        foreach(var id in waits.Values.SelectMany(frames=>frames).Distinct())
        {
            if(victory&&d.GinyuVictory.Frames.Contains(id))
            {
                if(!known.TryGetValue(id,out var retained)||retained.Width!=256||retained.Height!=224)
                    throw new InvalidDataException("Invalid retained healing-pod image.");
                continue;
            }
            var prefix=victory?"story/namek/ginyu-victory-wait/":"story/namek/ginyu-intro/";
            if(!id.StartsWith(prefix,StringComparison.Ordinal)||id.Length!=prefix.Length+64)
                throw new InvalidDataException("Invalid Ginyu wait image name.");
            using var stream=media.GetEntry("images/"+id+".rgba")!.Open();using var buffer=new MemoryStream();stream.CopyTo(buffer);var rgba=buffer.ToArray();
            if(rgba.Length!=256*224*4||Hash(rgba)!=id[prefix.Length..])throw new InvalidDataException("Invalid Ginyu wait image.");
            if(known.TryGetValue(id,out var old))
            {if(old.Width!=256||old.Height!=224||!parent.Pixels(id).SequenceEqual(rgba))throw new InvalidDataException("Ginyu wait image collision.");continue;}
            var image=new PcImage(id,"images/"+id+".rgba",256,224,0,0,Hash(rgba));
            known.Add(id,image);images.Add(image);added.Add(image.Entry,rgba);
        }
        byte[] Entry(string name){using var stream=archive.GetEntry(name)!.Open();using var buffer=new MemoryStream();stream.CopyTo(buffer);return buffer.ToArray();}
        var bank=d.BattleArtwork!.Skills!.BinaryBank!;var binary=Entry(bank.Entry);
        BinaryPrimitives.WriteInt32LittleEndian(binary.AsSpan(14),images.Count);
        var palettes=Entry(PcSkillPaletteBankCodec.Entry);
        BinaryPrimitives.WriteInt32LittleEndian(palettes.AsSpan(14),images.Count);
        var masks=PcImageMaskCodec.Write(images);
        using var gameStream=archive.GetEntry("game.json")!.Open();var game=JsonNode.Parse(gameStream)!;
        game[section]!["Pauses"]=JsonSerializer.SerializeToNode(pauses.Select(f=>new PcNamekReturnPause(f,f+1)).ToArray());
        game[section]!["WaitingFrames"]=JsonSerializer.SerializeToNode(waits);
        if(victory)game[section]!["WaitingLoopStarts"]=proof.GetProperty("WaitingLoopStarts").Deserialize<JsonNode>();
        game["BattleArtwork"]!["Skills"]!["BinaryBank"]=JsonSerializer.SerializeToNode(bank with{Sha256=Hash(binary)});
        game["BattleArtwork"]!["Skills"]!["PaletteBank"]=JsonSerializer.SerializeToNode(d.BattleArtwork.Skills.PaletteBank! with{CatalogueCount=images.Count,Sha256=Hash(palettes)});
        game["ImageMasks"]=JsonSerializer.SerializeToNode(new PcImageMaskBankAsset(PcImageMaskCodec.Entry,Hash(masks),images.Count));
        foreach(var image in images.Skip(d.Images.Count))game["Images"]!.AsArray().Add(JsonSerializer.SerializeToNode(image));
        game["PreviousContentIdentities"]=JsonSerializer.SerializeToNode(d.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray());
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var entry in archive.Entries)
            {
                using var target=output.CreateEntry(entry.FullName,CompressionLevel.Fastest).Open();
                if(entry.FullName=="game.json"){using var writer=new Utf8JsonWriter(target);game.WriteTo(writer);}
                else if(entry.FullName==bank.Entry)target.Write(binary);
                else if(entry.FullName==PcSkillPaletteBankCodec.Entry)target.Write(palettes);
                else if(entry.FullName==PcImageMaskCodec.Entry)target.Write(masks);
                else{using var source=entry.Open();source.CopyTo(target);}
            }
            foreach(var(entry,bytes)in added){using var stream=output.CreateEntry(entry,CompressionLevel.Fastest).Open();stream.Write(bytes);}
        }
        using(var verified=new PcContent(destination+".partial",validateImagePixels:false,deferAnimations:true))
            if(victory?(verified.Data.GinyuVictory.Pauses.Length!=7||verified.Data.GinyuVictory.WaitingFrames.Count!=7):
                (verified.Data.GinyuArrival.Pauses.Length!=4||verified.Data.GinyuArrival.WaitingFrames.Count!=4))
                throw new InvalidDataException("Ginyu wait upgrade did not retain its original gates.");
        File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{Passed=true,ParentSha256=Hash(File.ReadAllBytes(previous)),
            MediaSha256=Hash(File.ReadAllBytes(mediaPath)),OutputSha256=Hash(File.ReadAllBytes(destination)),AddedImages=added.Count,
            Scene=section,TruePauses=pauses,AutomaticNameCards=victory?Array.Empty<int>():new[]{404,562,718,875,1056},
            NativeRuntimeRomRequired=false,OriginalSourceProof=proof.Clone()},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"{section} waiting upgrade: {added.Count} actual-source images,{pauses.Length} true waits.");
    }
}
