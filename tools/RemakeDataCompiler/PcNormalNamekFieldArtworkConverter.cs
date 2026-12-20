using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcNormalNamekFieldArtworkConverter
{
    public static void Upgrade(string rom, string previous, string destination, string reportPath)
    {
        if (File.Exists(destination) || File.Exists(destination + ".partial") || File.Exists(reportPath))
            throw new IOException("Choose fresh normal Namek artwork and report paths.");
        var source = new OriginalEffectData(File.ReadAllBytes(rom));
        // Header0B -> player01/object10hex. 03:ECD4 temporarily installs0Bhex.
        if (source.ReadWord(0x028484 + 11 * 2) != 0x1001 ||
            source.ReadWord(0x03ECE2) != 0x0BA9 || source.ReadWord(0x028038) != 0x9DB2 ||
            source.ReadWord(0x029DB2) != 0xF200 || source.ReadWord(0x029DB4) != 0x2090)
            throw new InvalidDataException("Original normal Namek header/object layout pins differ.");
        using var parent = new PcContent(previous, validateImagePixels:false, deferAnimations:true);
        var game = parent.Data;
        if (game.Map(11).ObjectGroup != 11 || game.NormalNamekFieldGroup is not null)
            throw new InvalidDataException("Choose the existing temporary-Namek parent without this upgrade.");
        var document = Document(previous);
        var root = JsonNode.Parse(document)!.AsObject();
        var imageNodes = root["Images"]!.AsArray();
        var maskImages = game.Images.ToList();
        var existing = game.Images.Select((image,index)=>(image,index)).ToDictionary(pair=>pair.image.Id);
        var additions = new Dictionary<string,byte[]>(StringComparer.Ordinal);
        var qualified = new List<object>();
        var art = new PcFieldArtConverter(source);
        var map = game.Map(11);
        for (var family=0;family<=2;family++)
        {
            var resources=art.Resources(family,16,false);
            foreach (var type in map.Objects.Select(obj=>obj.Type).Distinct())
                Export($"field/object/{family}/16/{type}",0x020000|source.ReadWord(0x02802E+type*2),1);
            foreach (var type in map.Npcs.Select(npc=>npc.Type).Distinct())
            {
                var table=0x020000|source.ReadWord(0x02806C+type*2);
                for(var pose=0;pose<2;pose++) Export($"field/npc/{family}/16/{type}/{pose}",0x020000|source.ReadWord(table+pose*2),1);
            }
            var playerTable=0x020000|source.ReadWord(0x028000+family*2);
            foreach(var pose in PcNormalNamekFieldArtwork.PlayerPoses(game,family))
                Export($"field/player/{family}/16/{pose}",0x020000|source.ReadWord(playerTable+pose*2),0);

            void Export(string id,int pointer,int bank)
            {
                var image=art.Layout(pointer,resources.Vram,resources.Palette,bank);
                var hash=Hash(image.Pixels);
                if(existing.TryGetValue(id,out var old))
                {
                    var metadata=old.image;
                    if(metadata.Width!=image.Width||metadata.Height!=image.Height||metadata.OriginX!=image.X||metadata.OriginY!=image.Y||
                        metadata.Sha256!=hash||!parent.Pixels(id).SequenceEqual(image.Pixels)||
                        metadata.Priority is{} priority&&!priority.SequenceEqual(image.Priority))
                        throw new InvalidDataException("Retained normal Namek image differs from source: "+id);
                    qualified.Add(new{Id=id,Sha256=hash,Reused=true});
                    return;
                }
                var entry="images/"+id+".rgba";
                var added=new PcImage(id,entry,image.Width,image.Height,image.X,image.Y,hash,image.Priority);
                imageNodes.Add(JsonSerializer.SerializeToNode(added with{Priority=null,Columns=null}));
                maskImages.Add(added);
                additions.Add(entry,image.Pixels);
                qualified.Add(new{Id=id,Sha256=hash,Reused=false});
            }
        }
        // Format58 stores priority/column arrays in a parallel image-indexed
        // bank. Preserve every old image's masks and append the new source
        // arrays in exactly the same order as the appended Images records.
        var maskBytes=PcImageMaskCodec.Write(maskImages);
        var maskAsset=new PcImageMaskBankAsset(PcImageMaskCodec.Entry,Hash(maskBytes),maskImages.Count);
        root["ImageMasks"]=JsonSerializer.SerializeToNode(maskAsset);
        var decodedMasks=PcImageMaskCodec.Read(maskBytes,maskAsset,imageNodes.Deserialize<List<PcImage>>()!);
        for(var index=0;index<game.Images.Count;index++)
            if(!Same(game.Images[index].Priority,decodedMasks[index].Priority)||!Same(game.Images[index].Columns,decodedMasks[index].Columns))
                throw new InvalidDataException("Existing normal Namek parent mask changed.");
        // Both packed animation owners also pin the total image catalogue.
        // Only that header word changes; all existing image indices, motion,
        // palette rows and sound cue records retain their original bytes.
        var catalogueUpdates=new Dictionary<string,byte[]>(StringComparer.Ordinal);
        Header(PcSkillBankCodec.Entry,"LOTSSPCSK1",root["BattleArtwork"]!["Skills"]!["BinaryBank"]!.AsObject(),false);
        if(root["BattleArtwork"]!["Skills"]!["PaletteBank"] is JsonObject paletteAsset)
            Header(PcSkillPaletteBankCodec.Entry,"LOTSSPCPAL",paletteAsset,true);
        root["NormalNamekFieldGroup"]=16;
        var identity=Hash(document);
        AddIdentity(root["PreviousContentIdentities"]!.AsArray(),identity);
        AddIdentity(root["Opening"]!["CompatibleParentIdentities"]!.AsArray(),identity);
        var oldPayloads=Payloads(previous);
        var partial=destination+".partial";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        try
        {
            File.Copy(previous,partial);
            using(var zip=ZipFile.Open(partial,ZipArchiveMode.Update))
            {
                zip.GetEntry("game.json")!.Delete();
                using(var output=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open())JsonSerializer.Serialize(output,root);
                zip.GetEntry(PcImageMaskCodec.Entry)!.Delete();
                using(var output=zip.CreateEntry(PcImageMaskCodec.Entry,CompressionLevel.Fastest).Open())output.Write(maskBytes);
                foreach(var pair in catalogueUpdates)
                {
                    zip.GetEntry(pair.Key)!.Delete();
                    using var output=zip.CreateEntry(pair.Key,CompressionLevel.Fastest).Open();output.Write(pair.Value);
                }
                foreach(var pair in additions)
                {
                    if(zip.GetEntry(pair.Key) is not null)throw new InvalidDataException("Duplicate normal Namek asset entry.");
                    using var output=zip.CreateEntry(pair.Key,CompressionLevel.Fastest).Open();output.Write(pair.Value);
                }
            }
            var after=Payloads(partial);
            if(after.Count!=oldPayloads.Count+additions.Count||oldPayloads.Where(pair=>pair.Key!=PcImageMaskCodec.Entry&&!catalogueUpdates.ContainsKey(pair.Key)).Any(pair=>!after.TryGetValue(pair.Key,out var hash)||hash!=pair.Value))
                throw new InvalidDataException("Existing archive media changed.");
            using(var check=new PcContent(partial,validateImagePixels:false,deferAnimations:true))
                if(check.Data.NormalNamekFieldGroup!=16||check.Data.Map(11).ObjectGroup!=11)
                    throw new InvalidDataException("Normal Namek qualification or temporary group changed.");
            File.Move(partial,destination);
        }
        catch {if(File.Exists(partial))File.Delete(partial);throw;}
        File.WriteAllText(reportPath,JsonSerializer.Serialize(new{
            Passed=true,ParentIdentity=identity,ContentIdentity=Hash(Document(destination)),Qualified=qualified,
            AddedMedia=additions.Count,PreservedMedia=oldPayloads.Count-1-catalogueUpdates.Count,ExistingMediaByteIdentical=true,
            RebuiltMaskBank=maskAsset,ExistingImageMaskValuesPreserved=game.Images.Count,
            UpdatedCatalogueHeaders=catalogueUpdates.Keys,ExistingAnimationAndPaletteRecordBytesPreserved=true,
            TemporaryArrivalGroup=11,NormalFieldGroup=16,RuntimeRomRequired=false,OriginalCpuExecuted=false
        },new JsonSerializerOptions{WriteIndented=true}));

        void Header(string entry,string magic,JsonObject asset,bool palette)
        {
            byte[] bytes;
            using(var zip=ZipFile.OpenRead(previous))
            using(var input=zip.GetEntry(entry)!.Open())
            using(var buffer=new MemoryStream()){input.CopyTo(buffer);bytes=buffer.ToArray();}
            if(bytes.Length<18||!bytes.AsSpan(0,10).SequenceEqual(System.Text.Encoding.ASCII.GetBytes(magic))||
                System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(14,4))!=game.Images.Count)
                throw new InvalidDataException("Parent image catalogue differs in "+entry);
            var updated=bytes.ToArray();
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(updated.AsSpan(14,4),maskImages.Count);
            if(!updated.AsSpan(0,14).SequenceEqual(bytes.AsSpan(0,14))||!updated.AsSpan(18).SequenceEqual(bytes.AsSpan(18)))
                throw new InvalidDataException("Existing animation/palette records changed.");
            catalogueUpdates.Add(entry,updated);asset["Sha256"]=Hash(updated);
            if(palette)asset["CatalogueCount"]=maskImages.Count;
        }
    }

    private static bool Same(byte[]? first,byte[]? second)=>first is null?second is null:second is not null&&first.SequenceEqual(second);
    private static void AddIdentity(JsonArray identities, string parent)
    { if (!identities.Any(n => n?.GetValue<string>() == parent)) identities.Add(parent); }
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    private static byte[] Document(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        using var source = (zip.GetEntry("game.json") ?? throw new InvalidDataException("Missing game.json.")).Open();
        using var buffer = new MemoryStream(); source.CopyTo(buffer); return buffer.ToArray();
    }
    private static Dictionary<string, string> Payloads(string path)
    {
        var result = new Dictionary<string, string>();
        using var zip = ZipFile.OpenRead(path);
        foreach (var entry in zip.Entries.Where(e => e.FullName != "game.json"))
        { using var data = entry.Open(); result.Add(entry.FullName, Convert.ToHexString(SHA256.HashData(data))); }
        return result;
    }
}
