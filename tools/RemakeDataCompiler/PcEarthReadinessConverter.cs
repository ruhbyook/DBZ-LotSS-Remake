using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcEarthReadinessConverter
{
    public static void Upgrade(string romPath,string parent,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose fresh Earth readiness artwork.");
        var rom=File.ReadAllBytes(romPath);var source=new OriginalEffectData(rom);
        if(Enumerable.Range(0,4).Any(i=>source.ReadByte(0x03D3B5+i)!=PcEarthReadinessArtwork.Poses[i]))throw new InvalidDataException("Original reinforcement pose table changed.");
        using var input=ZipFile.OpenRead(parent);
        byte[] Read(ZipArchiveEntry e){using var stream=e.Open();using var memory=new MemoryStream();stream.CopyTo(memory);return memory.ToArray();}
        var document=Read(input.GetEntry("game.json")!);var root=JsonNode.Parse(document)!;
        if(root["EarthReadinessArtwork"] is not null)throw new InvalidDataException("Parent already contains reinforcement poses.");
        // Earlier sibling upgrades reintroduced text decoded before the
        // source quote mapping was fixed. Rebuild only affected text pages;
        // require the same operation/service graph and portrait identities.
        var world=new PcWorldConverter(source);var messages=root["Messages"]!.Deserialize<PcMessageScript[]>()!;
        var count=(source.ReadWord(0x078000)-0x8000)/2;var repairedMessages=0;var repairedPages=0;
        foreach(var message in messages.Where(m=>m.Operations.Any(o=>o.Pages?.Any(p=>p.Text.Contains('\uFFFD'))==true)))
        {
            var fresh=message.Id<count?world.Message(message.Id):message.Id>=65536?new PcMessageScript(message.Id,[new("text",message.Id-65536,world.Text(1,message.Id-65536))]):null;
            if(fresh is null||fresh.Operations.Length!=message.Operations.Length)throw new InvalidDataException("Changed text operation graph at"+message.Id);
            for(var op=0;op<message.Operations.Length;op++)
            {
                var old=message.Operations[op];var next=fresh.Operations[op];
                if(old.Kind!=next.Kind||old.Value!=next.Value||(old.Pages?.Length??0)!=(next.Pages?.Length??0))throw new InvalidDataException("Changed text service graph at"+message.Id);
                if(old.Pages is null)continue;
                for(var page=0;page<old.Pages.Length;page++)
                {
                    var before=old.Pages[page];var after=next.Pages![page];
                    if(before.Portrait!=after.Portrait)throw new InvalidDataException("Changed text portrait at"+message.Id);
                    if(!before.Text.Contains('\uFFFD'))continue;
                    if(after.Text.Contains('\uFFFD'))throw new InvalidDataException("Source text remains undecoded at"+message.Id);
                    old.Pages[page]=before with{Text=after.Text};repairedPages++;
                }
            }
            repairedMessages++;
        }
        root["Messages"]=JsonSerializer.SerializeToNode(messages);
        var decoder=new PcFieldArtConverter(source);var resources=decoder.Resources(2,9,false);var art=new PcEarthReadinessArtwork();
        for(var type=20;type<=23;type++)for(var step=0;step<2;step++)
        {
            var pose=PcEarthReadinessArtwork.Poses[type-20]+step;
            var table=0x020000|source.ReadWord(0x02806C+type*2);var layout=0x020000|source.ReadWord(table+pose*2);
            var decoded=decoder.Layout(layout,resources.Vram,resources.Palette,1);var id=$"field/earth-ready/{type}/{pose}";
            var image=new PcImage(id,id+".rgba",decoded.Width,decoded.Height,decoded.X,decoded.Y,Convert.ToHexString(SHA256.HashData(decoded.Pixels)),decoded.Priority);
            art.Images.Add(id,new(image,decoded.Pixels));
        }
        root["EarthReadinessArtwork"]=JsonSerializer.SerializeToNode(art);
        var identity=Convert.ToHexString(SHA256.HashData(document));
        foreach(var list in new[]{root["PreviousContentIdentities"]!.AsArray(),root["Opening"]!["CompatibleParentIdentities"]!.AsArray()})
            if(!list.Any(p=>p!.GetValue<string>()==identity))list.Add(identity);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))foreach(var entry in input.Entries)
        {
            using var target=output.CreateEntry(entry.FullName,CompressionLevel.Fastest).Open();
            if(entry.FullName=="game.json"){using var writer=new Utf8JsonWriter(target);root.WriteTo(writer);}
            else{using var stream=entry.Open();stream.CopyTo(target);}
        }
        File.Move(destination+".partial",destination);
        using var result=ZipFile.OpenRead(destination);var retained=0;
        foreach(var entry in input.Entries.Where(e=>e.FullName!="game.json"))
        {if(!SHA256.HashData(Read(entry)).AsSpan().SequenceEqual(SHA256.HashData(Read(result.GetEntry(entry.FullName)!))))throw new InvalidDataException("Changed unrelated payload "+entry.FullName);retained++;}
        File.WriteAllText(destination+".earth-readiness.json",JsonSerializer.Serialize(new{Passed=true,ParentIdentity=identity,ReferenceSha256=Convert.ToHexString(SHA256.HashData(rom)),AddedInlinePoses=art.Images.Count,RepairedMessages=repairedMessages,RepairedPages=repairedPages,RetainedPayloads=retained,OriginalCpuExecuted=false,RuntimeRequiresRom=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Added eight original reinforcement poses; retained "+retained+" existing payloads exactly.");
    }
    public static void AuditDialogue(string romPath,string contentPath,string report)
    {
        if(File.Exists(report))throw new IOException("Preserve previous dialogue audit.");
        var source=new OriginalEffectData(File.ReadAllBytes(romPath));var world=new PcWorldConverter(source);
        using var zip=ZipFile.OpenRead(contentPath);using var input=zip.GetEntry("game.json")!.Open();using var doc=JsonDocument.Parse(input);
        var messages=doc.RootElement.GetProperty("Messages").Deserialize<PcMessageScript[]>()!;
        var count=(source.ReadWord(0x078000)-0x8000)/2;var pages=0;var compared=0;var differences=new List<object>();
        foreach(var message in messages)
        {
            var fresh=message.Id<count?world.Message(message.Id):message.Id>=65536?new PcMessageScript(message.Id,[new("text",message.Id-65536,world.Text(1,message.Id-65536))]):null;
            if(fresh is null){differences.Add(new{Message=message.Id,Kind="unmapped source"});continue;}
            compared++;
            if(message.Operations.Length!=fresh.Operations.Length){differences.Add(new{Message=message.Id,Kind="operation count"});continue;}
            for(var op=0;op<message.Operations.Length;op++)
            {
                var old=message.Operations[op];var next=fresh.Operations[op];
                if(old.Kind!=next.Kind||old.Value!=next.Value||(old.Pages?.Length??0)!=(next.Pages?.Length??0))
                {differences.Add(new{Message=message.Id,Operation=op,Kind="operation graph"});continue;}
                for(var page=0;page<(old.Pages?.Length??0);page++)
                {
                    var before=old.Pages![page];var after=next.Pages![page];pages++;
                    if(before.Text!=after.Text||before.Portrait!=after.Portrait||before.Family is{} family&&family!=after.Family)
                        differences.Add(new{Message=message.Id,Operation=op,Page=page,Kind="text/portrait/window",Native=before,Original=after});
                }
            }
        }
        File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=differences.Count==0,ComparedMessages=compared,ComparedPages=pages,Differences=differences,OriginalCpuExecuted=false,PlayerFilesTouched=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Field dialogue: {compared} scripts/{pages} pages compared, {differences.Count} differences.");
    }

    public static void AuditMaps(string romPath,string contentPath,string report)
    {
        if(File.Exists(report))throw new IOException("Preserve previous map audit.");
        var source=new OriginalEffectData(File.ReadAllBytes(romPath));var world=new PcWorldConverter(source);using var content=new PcContent(contentPath);
        var differences=new List<object>();var cells=0;var warps=0;var npcs=0;var rooms=0;var mismatchedTerrain=0;var adapters=new List<object>();
        foreach(var map in content.Data.Maps)
        {
            var original=new OriginalFieldMap(source,checked((byte)map.Id),alternate:map.Id>=48);
            if(map.Width!=original.Width||map.Height!=original.Height){differences.Add(new{Map=map.Id,Kind="dimensions"});continue;}
            for(var y=0;y<map.Height;y+=8)for(var x=0;x<map.Width;x+=8)
            {
                var expected=original.Sample(x,y)!.Value.Terrain;var actual=map.TerrainAt(x,y);cells++;
                if(expected!=actual){mismatchedTerrain++;if(mismatchedTerrain<=16)differences.Add(new{Map=map.Id,X=x,Y=y,Kind="collision cell",Native=actual,Original=expected});}
            }
            if(map.Interior)continue;
            var expectedWarps=PcFieldMarkersConverter.Warps(source,map.Id);warps+=expectedWarps.Length;
            if(!expectedWarps.SequenceEqual(map.Warps))differences.Add(new{Map=map.Id,Kind="entrance/exit records",Native=map.Warps,Original=expectedWarps});
            var placements=world.Placements(map.Id,false);npcs+=placements.Length;
            if(!placements.SequenceEqual(map.Npcs.Select(n=>n with{Image=null})))differences.Add(new{Map=map.Id,Kind="NPC placement/trigger",Native=map.Npcs.Select(n=>n with{Image=null}),Original=placements});
        }
        foreach(var room in content.Data.Rooms)
        {
            var placements=world.Placements(room.Door,true);npcs+=placements.Length;rooms++;
            if(!placements.SequenceEqual(room.Npcs.Select(n=>n with{Image=null})))differences.Add(new{Door=room.Door,Kind="interior NPC placement/trigger",Native=room.Npcs.Select(n=>n with{Image=null}),Original=placements});
            var type=source.ReadByte(0x02E629+room.Door*5)&31;
            var expected=(Map:0x30+source.ReadByte(0x02E3FB+type),Exterior:(int)source.ReadByte(0x06F98D+room.Door),X:source.ReadWord(0x02E62A+room.Door*5)&~7,Y:(source.ReadWord(0x02E62C+room.Door*5)+16)&~7);
            if(room.Door is 158 or 159)
            {
                // These virtual fields reconstruct the opposite ship room at
                // 00:8BEF; their metadata anchor is02:D9B5's food spawn.
                if(source.ReadByte(0x008BF4)!=158||source.ReadByte(0x008BFC)!=159||source.ReadByte(0x02D9B5)!=0xA0||source.ReadByte(0x02D9BB)!=0xA0)throw new InvalidDataException("Ship adapter source changed.");
                expected=(expected.Map,(int)source.ReadByte(room.Door==158?0x008BF0:0x008BF8),(int)source.ReadWord(0x02D9B6),(int)source.ReadWord(0x02D9BC));
                adapters.Add(new{Door=room.Door,Kind="source virtual ship-field reconstruction",Source="00:8BEF/02:D9B5"});
            }
            else if(room.Door==50)
            {
                // Upper Guru exits through the lower room's door3F at03:BFD3.
                if(source.ReadByte(0x03BFD3)!=0xA9)throw new InvalidDataException("Guru adapter source changed.");
                var lower=source.ReadByte(0x03BFD4);
                expected=(expected.Map,(int)source.ReadByte(0x06F98D+lower),source.ReadWord(0x02E62A+lower*5)&~7,(source.ReadWord(0x02E62C+lower*5)+16)&~7);
                adapters.Add(new{Door=room.Door,Kind="source upper/lower Guru linkage",Source="03:BFD3"});
            }
            if((room.Map,room.ExteriorMap,room.ReturnX,room.ReturnY)!=expected)differences.Add(new{Door=room.Door,Kind="room/exterior return"});
        }
        File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=differences.Count==0,Maps=content.Data.Maps.Count,CollisionCells=cells,MismatchedTerrain=mismatchedTerrain,Warps=warps,NpcPlacements=npcs,Rooms=rooms,OrdinaryRooms=rooms-adapters.Count,SceneRoomAdapters=adapters,Differences=differences,OriginalCpuExecuted=false,PlayerFilesTouched=false,PixelOrAudioParity=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Map data: {content.Data.Maps.Count} maps/{cells} collision cells/{warps} warps/{npcs} NPC placements/{rooms} rooms, {differences.Count} differences.");
    }

}
