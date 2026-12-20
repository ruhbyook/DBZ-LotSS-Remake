using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Incremental offline decoding. The existing media and animation records are copied exactly.
public static class PcHealingTankConverter
{
    public static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose fresh healing tank content.");
        var rom=File.ReadAllBytes(reference);var source=new OriginalEffectData(rom);var art=new PcFieldArtConverter(source);
        using var zip=ZipFile.OpenRead(previous);byte[] Read(string name){using var s=zip.GetEntry(name)!.Open();using var b=new MemoryStream();s.CopyTo(b);return b.ToArray();}
        var originalJson=Read("game.json");var root=JsonNode.Parse(originalJson)!;
        if(root["Format"]!.GetValue<string>()!="lotss-pc-content-58"||root["HealingTankArt"] is not null)throw new InvalidDataException("Expected qualified tank-free format58.");
        var images=JsonSerializer.Deserialize<List<PcImage>>(root["Images"]!.ToJsonString())!;
        var masks=root["ImageMasks"]!.Deserialize<PcImageMaskBankAsset>()!;images=PcImageMaskCodec.Read(Read(masks.Entry),masks,images);
        var count=images.Count;var added=new Dictionary<string,byte[]>();var metadata=new PcHealingTankArt{Images=new string[3][]};
        // Source03:9311 selects list32 for interior kind0C; recordsE0/E3.
        var pointer=0x020000|source.ReadWord(0x02E4C8+0x32*2);
        if(source.ReadByte(pointer)!=0xE0||source.ReadByte(pointer+1)!=0xE3||source.ReadByte(pointer+2)!=255)throw new InvalidDataException("Tank object list changed.");
        for(var family=0;family<3;family++)
        {
            if(!PcReferenceFieldGraphics.Compare(rom,family,21,true))throw new InvalidDataException("Tank graphics projection differs.");
            var resources=art.Resources(family,21,true);metadata.Images[family]=new string[2];
            for(var part=0;part<2;part++)
            {
                var record=0x02E629+source.ReadByte(pointer+part)*5;var type=source.ReadByte(record)&31;
                if(type!=(part==0?27:30)||source.ReadWord(record+1)!=128||source.ReadWord(record+3)!=(part==0?48:84))throw new InvalidDataException("Tank object coordinates changed.");
                var decoded=art.Layout(0x020000|source.ReadWord(0x02802E+type*2),resources.Vram,resources.Palette,1);
                var id=$"field/healing-tank/{family}/{part}";var entry=id+".rgba";metadata.Images[family][part]=id;added.Add(entry,decoded.Pixels);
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
        root["Images"]=JsonSerializer.SerializeToNode(images.Select(i=>i with{Priority=null,Columns=null}).ToArray());root["HealingTankArt"]=JsonSerializer.SerializeToNode(metadata);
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
        File.WriteAllText(destination+".healing-tank.json",JsonSerializer.Serialize(new{Passed=true,ReferenceSha256=Convert.ToHexString(SHA256.HashData(rom)),ParentIdentity=parent,PreservedImages=count,AddedImages=added.Count,GraphicsFamilies=3,AnimationRecordsPreserved=true,CatalogueCountHeaderUpdated=true,OriginalCpuExecuted=false,RuntimeRequiresRom=false,RuntimeConnected=false,FullCampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Added{added.Count} tank textures;retained{count} existing images and animation records;updated bank catalogue count.");
    }
}
