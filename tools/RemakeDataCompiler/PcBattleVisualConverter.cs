using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcBattleVisualConverter
{
    public static void Upgrade(string rom,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||File.Exists(destination+".visuals.json"))throw new IOException("Choose a fresh visual content output.");
        using var parent=new PcContent(previous);var d=parent.Data;var bank=d.BattleArtwork?.Motion??throw new InvalidDataException("Physical effect content required.");
        if(bank.Effects is null||bank.Visuals is not null)throw new InvalidDataException("An unupgraded physical effect parent is required.");
        var source=new OriginalEffectData(File.ReadAllBytes(rom));var graphics=new OriginalBattleGraphics(File.ReadAllBytes(rom));var palette=new PcBattlePaletteSampler(source);
        var images=new Dictionary<string,byte[]>();var overlays=new Dictionary<string,string?>();var viewCache=new Dictionary<string,string?>();var clips=new List<PcVisualClip>();var clipKeys=new Dictionary<string,int>();
        var actorMeta=0;var sourceRasters=0;var bgFrames=0;var fadeFrames=0;var sourceFrames=0;var oldImages=d.Images.Count;
        var imageIndices=d.Images.Select((im,i)=>(im.Id,i)).ToDictionary(v=>v.Id,v=>v.i);
        foreach(var id in Enumerable.Range(0,106).Where(graphics.HasIdentity))
        {
            OriginalActorGraphicsMemory? retained=null;
            for(var pose=0;pose<graphics.PoseCount(id);pose++)
            {
                OriginalActorPose decoded;
                try{decoded=graphics.Decode(id,pose,memory:retained);retained=decoded.Memory;}catch(InvalidDataException){continue;}
                if(!imageIndices.TryGetValue($"actors/{id}/{pose}",out var imageIndex))continue;var im=d.Images[imageIndex];
                if(!parent.Pixels(im.Id).SequenceEqual(decoded.Rgba)||im.Width!=decoded.Width||im.Height!=decoded.Height)throw new InvalidDataException("Fighter metadata would change retained source artwork:"+im.Id);
                var columns=new byte[im.Width*im.Height];var depth=new byte[columns.Length];
                foreach(var piece in decoded.Pieces.Reverse())for(var y=0;y<8;y++)for(var x=0;x<8;x++)
                {
                    var tx=(piece.Attributes&64)==0?x:7-x;var ty=(piece.Attributes&128)==0?y:7-y;var tile=piece.Tile|((piece.Attributes&1)<<8);var at=tile*32+ty*2;var bit=7-tx;var tiles=decoded.Memory.Tiles;
                    var color=(tiles[at]>>bit&1)|(tiles[at+1]>>bit&1)<<1|(tiles[at+16]>>bit&1)<<2|(tiles[at+17]>>bit&1)<<3;if(color==0)continue;
                    var target=(piece.Y+im.OriginY+y)*im.Width+piece.X+im.OriginX+x;columns[target]=(byte)bit;depth[target]=(byte)(3+((piece.Attributes>>4)&3)*3);
                }
                d.Images[imageIndex]=im with {Priority=depth,Columns=columns};actorMeta++;
            }
        }
        string? Image(PcBattleVisualReference reference,EffectVmMemory m,OriginalVideoMemory v,byte[] colors)
        {
            var key=reference.Key(m,v,colors);if(viewCache.TryGetValue(key,out var cached))return cached;
            var (pixels,depth)=reference.Overlay(m,v,colors);var expected=reference.ReferenceOverlay(m,v,colors);
            if(!pixels.SequenceEqual(expected))throw new InvalidDataException("Impact overlay differs from unchanged original Mode0 raster.");sourceRasters++;
            if(!depth.Any(p=>p!=0)){viewCache.Add(key,null);return null;}
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(pixels);hash.AppendData(depth);var fingerprint=Convert.ToHexString(hash.GetHashAndReset());
            if(!overlays.TryGetValue(fingerprint,out var image))
            {
                image="battle/impacts/"+fingerprint;var entry="images/"+image+".rgba";images.Add(entry,pixels);d.Images.Add(new(image,entry,256,128,0,0,Convert.ToHexString(SHA256.HashData(pixels)),depth));overlays.Add(fingerprint,image);
            }
            viewCache.Add(key,image);return image;
        }
        foreach(var t in bank.Tracks)
        {
            palette.Reset();var reference=new PcBattleVisualReference();var frames=new List<PcVisualFrame>();byte[] columns=[255,255];bool[] guarded=[false,false];bool[] uploads=[false,false];int?[] masks=[null,null];
            var motion=PcPhysicalMotionReference.Build(source,t.Effect,t.Air,t.Enemy,t.Result,t.Flags,t.Strong,graphics,(frame,m,v,front,actorEnd,back)=>
            {
                sourceFrames++;for(var side=0;side<2;side++)
                {
                    if(uploads[side]){var mask=masks[side]??65535;if((mask&255)!=(mask>>8))throw new NotSupportedException("A non-column fighter color treatment needs a resolved indexed color map.");columns[side]=(byte)mask;guarded[side]=masks[side].HasValue&&m.ReadByte(0x1429+side*64)<128;}
                    if(m.ReadByte(0x1429+side*64) is >0 and <128)guarded[side]=true;
                }
                if(columns.Any(c=>c!=255))fadeFrames++;
                var fx=bank.Effects[t.Effects!.Value].Frames[frame];
                void Depth(PcEffectSprite[] sprites,int begin,int end)
                {
                    if(sprites.Length!=(end-begin)/4)throw new InvalidDataException("Source effect ordering changed.");
                    for(var i=0;i<sprites.Length;i++){var depth=(byte)(3+((m.ReadByte(0x403+begin+i*4)>>4)&3)*3);if(sprites[i].Depth is{} old&&old!=depth)throw new InvalidDataException("Shared effect placements need context-specific depth.");sprites[i].Depth=depth;}
                }
                Depth(fx.Front,0,front);Depth(fx.Back,actorEnd,back);
                var colors=palette.Current??Enumerable.Range(0,palette.Selectors.Length).Select(_=>v.Cgram.Slice(64,64).ToArray()).ToArray();
                var active=(m.ReadByte(0x14C2)&1)==0?0:21;var style=palette.Style(active);
                if((m.ReadByte(0xB0)&2)!=0&&!colors[style].AsSpan().SequenceEqual(v.Cgram.Span.Slice(64,64)))throw new InvalidDataException("Impact palette changed outside its qualified original palette owner.");
                var ids=new string?[colors.Length];var fills=new PcBattleBackdrop?[colors.Length];
                if((m.ReadByte(0xB0)&2)!=0){bgFrames++;for(var i=0;i<colors.Length;i++)ids[i]=Image(reference,m,v,colors[i]);}
                if((m.ReadByte(0xB0)&12)==0)for(var i=0;i<colors.Length;i++)
                {
                    var rgb=(m.ReadByte(0xB0)&2)!=0?colors[i][0]|colors[i][1]<<8:v.Cgram.Span[0]|v.Cgram.Span[1]<<8;byte E(int n)=>(byte)((n&31)<<3|(n&31)>>2);fills[i]=new(E(rgb),E(rgb>>5),E(rgb>>10));
                }
                frames.Add(new(ids,fills,columns[0],columns[1],guarded[0],guarded[1]));
            },(frame,lane,tick)=>{if(lane is 0 or 2){var side=lane/2;uploads[side]=tick.Display.UploadedBytes.HasValue;masks[side]=tick.Fade.Mask;}},reference.Writes,palette.Tick);
            if(!motion.Frames.SequenceEqual(bank.Clips[t.Clip].Frames)||!motion.Cues.SequenceEqual(bank.Clips[t.Clip].Cues))throw new InvalidDataException("Visual conversion changed motion/cues.");
            var clip=new PcVisualClip{Frames=frames.ToArray()};var signature=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(clip)));
            if(!clipKeys.TryGetValue(signature,out var index)){index=clips.Count;clips.Add(clip);clipKeys.Add(signature,index);}t.Visuals=index;
        }
        bank.Visuals=new(){PaletteStyles=Enumerable.Range(0,106).Select(i=>(byte)palette.Style(i)).ToArray(),StyleCount=palette.Selectors.Length,Clips=clips.ToArray()};
        d.PreviousContentIdentities=d.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using(var zip=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var image in d.Images){using var output=zip.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();output.Write(images.TryGetValue(image.Entry,out var pixels)?pixels:parent.Pixels(image.Id));}
            using var doc=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open();doc.Write(JsonSerializer.SerializeToUtf8Bytes(d));
        }
        File.Move(destination+".partial",destination);File.WriteAllText(destination+".visuals.json",JsonSerializer.Serialize(new{Passed=true,Contexts=bank.Tracks.Length,VisualClips=clips.Count,ActorImages=actorMeta,OverlayTextures=images.Count,EarlierImages=oldImages,Images=d.Images.Count,SourceFrames=sourceFrames,ImpactFrames=bgFrames,FadedFrames=fadeFrames,OriginalOverlayComparisons=sourceRasters,PaletteStyles=palette.Selectors,EarlierPixelsMotionCuesUnchanged=true,CpuExecuted=false,CompleteBattlePresentation=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Resolved{bgFrames} impact/{fadeFrames} fade frames,{images.Count} impact textures,{actorMeta} fighter metadata images and{sourceRasters} exact original overlay rasters. Original CPU/window/audio not used.");
    }
}
