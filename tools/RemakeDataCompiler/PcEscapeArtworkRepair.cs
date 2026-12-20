using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Offline, bounded addition of the field sprites and floor data used by Escape.
// Existing media entries and catalogue indices remain byte-identical.
public static class PcEscapeArtworkRepair
{
    public static void Run(string rom,string previous,string destination)
    {
        var partial=destination+".partial";var report=destination+".escape-art.json";
        if(File.Exists(destination)||File.Exists(partial)||File.Exists(report))throw new IOException("Choose fresh Escape artwork evidence.");
        byte[] manifest;using(var z=ZipFile.OpenRead(previous)){using var input=z.GetEntry("game.json")!.Open();using var stream=new MemoryStream();input.CopyTo(stream);manifest=stream.ToArray();}
        var doc=JsonNode.Parse(manifest)!.AsObject();var parent=Convert.ToHexString(SHA256.HashData(manifest));
        var source=new OriginalEffectData(File.ReadAllBytes(rom));var decoder=new PcFieldArtConverter(source);
        var flight=doc["WorldFlight"]!.Deserialize<PcWorldFlightData>()!;var art=doc["FieldFlightArtwork"]!.Deserialize<PcFieldFlightArtwork>()!;
        var retained=JsonSerializer.SerializeToNode(art)!.AsObject();art.EscapePieces??=[];var oldImages=art.Images.Count;var oldShadows=flight.Shadows.Count;
        var ids=doc["Images"]!.AsArray().Select(i=>i!["Id"]!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
        var contexts=ids.Where(id=>id.StartsWith("field/player/",StringComparison.Ordinal)).Select(id=>id.Split('/')).Where(p=>p.Length==5)
            .Select(p=>new PcWorldFlightContext(int.Parse(p[2]),int.Parse(p[3]))).Where(p=>p.Family<=2).Concat(doc["Rooms"]!.AsArray().SelectMany(room=>Enumerable.Range(0,3).Select(family=>new PcWorldFlightContext(family,room!["ObjectGroup"]!.GetValue<int>())))).Concat(doc["Maps"]!.AsArray().SelectMany(map=>Enumerable.Range(0,3).Select(family=>new PcWorldFlightContext(family,map!["ObjectGroup"]!.GetValue<int>())))).Distinct().OrderBy(p=>p.Family).ThenBy(p=>p.Group).ToArray();
        foreach(var context in contexts)
        {
            var r=decoder.Resources(context.Family,context.Group,false);var table=0x020000|source.ReadWord(0x028000+context.Family*2);
            foreach(var pose in Enumerable.Range(0,25))Image($"field/player/{context.Family}/{context.Group}/{pose}",pose,0);
            for(var facing=0;facing<4;facing++)foreach(var stopped in new[]{false,true})
                Image(PcWorldFlightData.Streak(context.Family,context.Group,facing,stopped),stopped?2:source.ReadByte(0x0183B8+facing),source.ReadByte(0x0183A4+facing));
            void Image(string id,int pose,int flags)
            {
                var exists=ids.Contains(id)||art.Images.ContainsKey(id);if(exists&&pose is not(23 or 24))return;
                var d=decoder.Layout(0x020000|source.ReadWord(table+pose*2),r.Vram,r.Palette,0,flags,(flags&64)!=0,(flags&128)!=0);
                if(pose is 23 or 24)
                {
                    var count=decoder.LastLayoutPieceCount;var parts=new List<string>();
                    for(var index=0;index<count;index++)
                    {
                        var partId=id+"/piece/"+index;var part=decoder.Layout(0x020000|source.ReadWord(table+pose*2),r.Vram,r.Palette,0,flags,(flags&64)!=0,(flags&128)!=0,pieceIndex:index);
                        art.Images.TryAdd(partId,new(new PcImage(partId,string.Empty,part.Width,part.Height,part.X,part.Y,Convert.ToHexString(SHA256.HashData(part.Pixels)),part.Priority),part.Pixels));parts.Add(partId);
                    }
                    art.EscapePieces[id]=parts.ToArray();
                }
                if(exists)return;
                art.Images.Add(id,new(new PcImage(id,string.Empty,d.Width,d.Height,d.X,d.Y,Convert.ToHexString(SHA256.HashData(d.Pixels)),d.Priority),d.Pixels));
            }
        }
        flight.Contexts=flight.Contexts.Concat(contexts).Concat(doc["Maps"]!.AsArray().SelectMany(map=>Enumerable.Range(0,3).Select(family=>new PcWorldFlightContext(family,map!["ObjectGroup"]!.GetValue<int>())))).Distinct().OrderBy(p=>p.Family).ThenBy(p=>p.Group).ToArray();
        foreach(var node in doc["Maps"]!.AsArray())
        {
            var id=node!["Id"]!.GetValue<int>();if(flight.Shadows.ContainsKey(id))continue;
            var map=new OriginalFieldMap(source,(byte)id);var columns=map.Width/32;var rows=map.Height/32;var heights=new byte[columns*rows];
            for(var y=0;y<map.Height;y+=32)for(var x=0;x<map.Width;x+=32)
            {var meta=map.Sample(x,y)!.Value.Metatile;heights[y/32*columns+x/32]=source.ReadByte(0x0186D8+((meta>>1)&15)+((meta>>2)&0xFF0));}
            flight.Shadows.Add(id,new(columns,rows,heights));
        }
        doc["FieldFlightArtwork"]=JsonSerializer.SerializeToNode(art);doc["WorldFlight"]=JsonSerializer.SerializeToNode(flight);
        foreach(var list in new[]{doc["PreviousContentIdentities"]!.AsArray(),doc["Opening"]!["CompatibleParentIdentities"]!.AsArray()})
            if(!list.Any(v=>v!.GetValue<string>()==parent))list.Add(parent);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,partial);
        using(var z=ZipFile.Open(partial,ZipArchiveMode.Update)){z.GetEntry("game.json")!.Delete();using var output=z.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,doc);}
        using(var c=new PcContent(partial,validateImagePixels:false,deferAnimations:true))
        {
            if(c.Data.FieldFlightArtwork!.Images.Count!=art.Images.Count||!c.Data.PreviousContentIdentities.Contains(parent))throw new InvalidDataException("Escape artwork failed loading.");
            foreach(var (id,old) in retained["Images"]!.AsObject())if(!JsonNode.DeepEquals(old,doc["FieldFlightArtwork"]!["Images"]![id]))throw new InvalidDataException("Prior field artwork changed.");
        }
        var entries=0;using(var old=ZipFile.OpenRead(previous))using(var next=ZipFile.OpenRead(partial))
            foreach(var entry in old.Entries.Where(e=>e.FullName!="game.json"))
            {using var a=entry.Open();using var b=next.GetEntry(entry.FullName)!.Open();if(!SHA256.HashData(a).SequenceEqual(SHA256.HashData(b)))throw new InvalidDataException("Prior payload changed.");entries++;}
        File.Move(partial,destination);File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,ParentIdentity=parent,AddedImages=art.Images.Count-oldImages,AddedFloorMaps=flight.Shadows.Count-oldShadows,RetainedFieldImages=oldImages,SpritePieceGroups=art.EscapePieces.Count,RetainedPackedEntries=entries,RuntimeRequiresRom=false},new JsonSerializerOptions{WriteIndented=true}));
    }
}
