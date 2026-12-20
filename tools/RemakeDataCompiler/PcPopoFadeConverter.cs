using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Incremental offline decoding. The existing media and animation records are copied exactly.
public static class PcPopoFadeConverter
{
    public static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose fresh Popo dissolve content.");
        var rom=File.ReadAllBytes(reference);var source=new OriginalEffectData(rom);var art=new PcFieldArtConverter(source);
        using var zip=ZipFile.OpenRead(previous);byte[] Read(string name){using var s=zip.GetEntry(name)!.Open();using var b=new MemoryStream();s.CopyTo(b);return b.ToArray();}
        var originalJson=Read("game.json");var root=JsonNode.Parse(originalJson)!;
        if(root["Format"]!.GetValue<string>()!="lotss-pc-content-58"||root["PopoFadeArt"] is not null)throw new InvalidDataException("Expected qualified dissolve-free format58.");
        var images=JsonSerializer.Deserialize<List<PcImage>>(root["Images"]!.ToJsonString())!;
        var masks=root["ImageMasks"]!.Deserialize<PcImageMaskBankAsset>()!;images=PcImageMaskCodec.Read(Read(masks.Entry),masks,images);
        var count=images.Count;var added=new Dictionary<string,byte[]>();var metadata=new PcPopoFadeArt{Images=new string[15][]};
        // Script00 uses resource07 in Popo's interior. The actor buffer
        // contains four type06 figures with the same two-pose source layout.
        var resources=art.Resources(0,4,true);
        var descriptor=0x0283C4+7*4;var pointer=0x0F0000|source.ReadWord(descriptor);var vramTarget=source.ReadWord(descriptor+2)*2;
        var scratch=new byte[32768];var known=new bool[32768];var original=OriginalGraphicsDecompressor.Decode(source.ReadByte,pointer,scratch,known);
        var table=0x020000|source.ReadWord(0x02806C+6*2);
        for(var frame=0;frame<15;frame++)
        {
            var vram=(byte[])resources.Vram.Clone();var planar=(byte[])original.Clone();var mask=source.ReadWord(0x05C273+((14-frame)|16)*2);
            for(var i=0;i<planar.Length;i++)planar[i]&=(byte)(mask>>((i&1)*8));planar.CopyTo(vram,vramTarget);
            metadata.Images[frame]=new string[2];
            for(var pose=0;pose<2;pose++)
            {
                var layout=0x020000|source.ReadWord(table+pose*2);var decoded=art.Layout(layout,vram,resources.Palette,1);
                var id=$"field/popo-fade/{frame}/{pose}";var entry=id+".rgba";metadata.Images[frame][pose]=id;added.Add(entry,decoded.Pixels);
                images.Add(new(id,entry,decoded.Width,decoded.Height,decoded.X,decoded.Y,Convert.ToHexString(SHA256.HashData(decoded.Pixels)),decoded.Priority));
            }
        }
        var native=Read(PcSkillBankCodec.Entry);
        // The bank header owns the image catalogue count; its animation records
        // keep their original indices and remain byte-for-byte identical.
        if(!native.AsSpan(0,10).SequenceEqual("LOTSSPCSK1"u8)||System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(native.AsSpan(14,4))!=count)throw new InvalidDataException("Parent animation catalogue differs.");
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(native.AsSpan(14,4),images.Count);
        root["BattleArtwork"]!["Skills"]!["BinaryBank"]!["Sha256"]=Convert.ToHexString(SHA256.HashData(native));
        var newMasks=PcImageMaskCodec.Write(images);root["ImageMasks"]=JsonSerializer.SerializeToNode(new PcImageMaskBankAsset(PcImageMaskCodec.Entry,Convert.ToHexString(SHA256.HashData(newMasks)),images.Count));
        root["Images"]=JsonSerializer.SerializeToNode(images.Select(i=>i with{Priority=null,Columns=null}).ToArray());root["PopoFadeArt"]=JsonSerializer.SerializeToNode(metadata);
        var parent=Convert.ToHexString(SHA256.HashData(originalJson));
        foreach(var parents in new[]{root["PreviousContentIdentities"]!.AsArray(),root["Opening"]!["CompatibleParentIdentities"]!.AsArray()})if(!parents.Any(p=>p!.GetValue<string>()==parent))parents.Add(parent);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var e in zip.Entries)
            {
                using var target=output.CreateEntry(e.FullName,CompressionLevel.Fastest).Open();
                if(e.FullName=="game.json"){using var writer=new Utf8JsonWriter(target);root.WriteTo(writer);}
                else if(e.FullName==PcImageMaskCodec.Entry)target.Write(newMasks);
                else if(e.FullName==PcSkillBankCodec.Entry)target.Write(native);
                else{using var s=e.Open();s.CopyTo(target);}
            }
            foreach(var pair in added){using var s=output.CreateEntry(pair.Key,CompressionLevel.Fastest).Open();s.Write(pair.Value);}
        }
        File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".popo-fade.json",JsonSerializer.Serialize(new{Passed=true,ReferenceSha256=Convert.ToHexString(SHA256.HashData(rom)),ParentIdentity=parent,PreservedImages=count,AddedImages=added.Count,FadeSequences=1,Poses=2,AnimationRecordsPreserved=true,CatalogueCountHeaderUpdated=true,OriginalCpuExecuted=false,RuntimeRequiresRom=false,RuntimeConnected=false,FullCampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Added{added.Count} Popo dissolve textures;retained{count} existing images and animation records;updated bank catalogue count.");
    }
}
