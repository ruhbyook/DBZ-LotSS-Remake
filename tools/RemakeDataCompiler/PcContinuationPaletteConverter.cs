using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Battle.Damage;
namespace DbzLotss.RemakeDataCompiler;
public static class PcContinuationPaletteConverter
{
    public static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose new continuation palette outputs.");
        using var parent=new PcContent(previous);var d=parent.Data;var art=d.BattleArtwork!;var bank=art.Skills!;
        if(bank.ContinuationPalettes is not null||!bank.Tracks.Any(t=>t.Scene==7))throw new InvalidDataException("Expected native continuation parent without palette expansion.");
        var rom=File.ReadAllBytes(reference);var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var sampler=new PcBattlePaletteSampler(source);
        var styleCount=art.Motion!.Visuals!.StyleCount;if(sampler.Selectors.Length!=styleCount)throw new InvalidDataException("Palette selectors changed.");
        var known=d.Images.Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);var added=new Dictionary<string,byte[]>();var oldImages=d.Images.Count;
        string? Texture(byte[] pixels,byte[] depth)
        {
            if(!depth.Any(v=>v!=0))return null;using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(pixels);hash.AppendData(depth);var id="battle/continuations/"+Convert.ToHexString(hash.GetHashAndReset());
            if(known.Add(id)){added.Add(id,pixels);d.Images.Add(new(id,"images/"+id+".rgba",256,128,0,0,Convert.ToHexString(SHA256.HashData(pixels)),depth));}return id;
        }
        var projected=new Dictionary<int,PcContinuationColor[][]>();var rasters=0;var frames=0;
        var representatives=d.Actors.Where(a=>(art.LargeActors[a.Id]&128)==0).GroupBy(a=>sampler.Style(a.Id)).ToDictionary(g=>g.Key,g=>g.First().Id);
        string SpriteTexture(byte[] pixels,int size,byte[]? depth)
        {
            if(depth is not null)return Texture(pixels,depth)!;
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(pixels);var id="battle/continuations/"+Convert.ToHexString(hash.GetHashAndReset());
            if(!known.Contains(id))throw new InvalidDataException("Caster style changes continuation effect sprites.");return id;
        }
        foreach(var t in bank.Tracks.Where(t=>t.Scene==7&&t.Context is 1 or 240).GroupBy(t=>t.Clip).Select(g=>g.First()))
        {
            var colors=new PcContinuationColor[styleCount][];var basis=bank.Clips[t.Clip];
            for(var style=0;style<styleCount;style++)
            {
                var caster=representatives[style];var player=t.Enemy?0:caster;var opponent=t.Enemy?caster:21;
                var clip=PcContinuationConverter.Resolve(source,graphics,player,opponent,t.Enemy,t.Air,t.Flags,t.Result,t.Context,SpriteTexture);
                if(JsonSerializer.Serialize(clip.Motion)!=JsonSerializer.Serialize(basis.Motion)||JsonSerializer.Serialize(clip.Effects)!=JsonSerializer.Serialize(basis.Effects))throw new InvalidDataException("Caster style changes continuation motion/effects.");
                colors[style]=clip.Visuals.Frames.Select((f,i)=>
                {
                    var b=basis.Visuals.Frames[i];
                    if(f.LeftColumns!=b.LeftColumns||f.RightColumns!=b.RightColumns||f.LeftGuarded!=b.LeftGuarded||f.RightGuarded!=b.RightGuarded||f.TerrainMask!=b.TerrainMask)throw new InvalidDataException("Caster style changes continuation visibility.");
                    return new PcContinuationColor(f.Overlays[0],f.Fills[0]);
                }).ToArray();
                // Resolve() compares every new dynamic layer with the original
                // tile raster; no palette clock or initialization is simulated.
                rasters+=clip.Motion.Frames.Length;frames+=clip.Motion.Frames.Length;
            }
            projected.Add(t.Clip,colors);Console.WriteLine($"Resolved continuation palettes {projected.Count}/18.");
        }
        var tracks=new List<PcContinuationPaletteTrack>();var clips=new List<PcContinuationColor[]>();var keys=new Dictionary<string,int>();
        foreach(var t in bank.Tracks.Where(t=>t.Scene==7).GroupBy(t=>t.Clip).Select(g=>g.First()))
        {
            var basis=bank.Find(0,0,t.Enemy,t.Air,t.Flags,t.Result,PcContinuationVisualContext.Kind(t.Context),7)!.Value;
            if(JsonSerializer.Serialize(bank.Clips[basis].Motion)!=JsonSerializer.Serialize(bank.Clips[t.Clip].Motion))throw new InvalidDataException("Marker family changed shared motion/cues.");
            for(var style=0;style<styleCount;style++)
            {
                var color=projected[basis][style];var key=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(color)));
                if(!keys.TryGetValue(key,out var at)){at=clips.Count;clips.Add(color);keys.Add(key,at);}tracks.Add(new(t.Clip,style,at));
            }
        }
        bank.ContinuationPalettes=new(){Styles=art.Motion.Visuals.PaletteStyles.ToArray(),Tracks=tracks.ToArray(),Clips=clips.ToArray()};
        d.PreviousContentIdentities=d.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();
        byte[] native;using(var zip=ZipFile.OpenRead(previous)){using var input=zip.GetEntry(PcSkillBankCodec.Entry)!.Open();using var memory=new MemoryStream();input.CopyTo(memory);native=memory.ToArray();}
        // Only the native image-count header changes. Every animation byte stays.
        BinaryPrimitives.WriteInt32LittleEndian(native.AsSpan(14,4),d.Images.Count);bank.BinaryBank=bank.BinaryBank! with{Sha256=Convert.ToHexString(SHA256.HashData(native))};
        var masks=PcImageMaskCodec.Write(d.Images);d.ImageMasks=new(PcImageMaskCodec.Entry,Convert.ToHexString(SHA256.HashData(masks)),d.Images.Count);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using(var zip=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var image in d.Images){using var bytes=zip.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();bytes.Write(added.TryGetValue(image.Id,out var pixels)?pixels:parent.Pixels(image.Id));}
            using(var bytes=zip.CreateEntry(PcSkillBankCodec.Entry,CompressionLevel.Fastest).Open())bytes.Write(native);
            using(var bytes=zip.CreateEntry(PcImageMaskCodec.Entry,CompressionLevel.Fastest).Open())bytes.Write(masks);
            var retained=bank.Clips;var images=d.Images;bank.Clips=[];d.Images=images.Select(i=>i with{Priority=null,Columns=null}).ToList();
            try{using var output=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,d);}finally{bank.Clips=retained;d.Images=images;}
        }
        File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".palettes.json",JsonSerializer.Serialize(new{Passed=true,PaletteStyles=styleCount,MotionContexts=projected.Count,SourceFrames=frames,SourceFramesUsingComparedLayers=rasters,DistinctLayersComparedWithOriginal=true,PaletteTracks=tracks.Count,UniqueColorClips=clips.Count,OldImages=oldImages,AddedImages=added.Count,OldAnimationBytesPreserved=true,OriginalCpuExecuted=false,RuntimeConnected=false,FullCampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Qualified all{styleCount} continuation impact palettes;{rasters} source frames using compared layers,{added.Count} added textures.");
    }
}
