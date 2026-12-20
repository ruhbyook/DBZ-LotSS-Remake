using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcBattleEffectConverter
{
    public static void Upgrade(string rom,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||File.Exists(destination+".effects.json"))throw new IOException("Choose a fresh effect content output.");
        using var parent=new PcContent(previous);var d=parent.Data;var bank=d.BattleArtwork?.Motion??throw new InvalidDataException("Source motion content is required.");
        if(bank.Effects is not null)throw new InvalidDataException("Effects already converted.");
        var data=new OriginalEffectData(File.ReadAllBytes(rom));var graphics=new OriginalBattleGraphics(File.ReadAllBytes(rom));var added=new Dictionary<string,byte[]>();var textures=new Dictionary<string,string>();
        var effects=new List<PcMotionEffects>();var effectKeys=new Dictionary<string,int>();var placements=0;var frames=0;var transparent=0;
        foreach(var t in bank.Tracks)
        {
            var clip=t.Clip;var sequence=new List<PcEffectFrame>();
            var motion=PcPhysicalMotionReference.Build(data,t.Effect,t.Air,t.Enemy,t.Result,t.Flags,t.Strong,graphics,(frame,m,v,frontEnd,actorEnd,backEnd)=>
            {
                PcEffectSprite[] Range(int start,int end)
                {
                    var sprites=new List<PcEffectSprite>();
                    for(var at=start;at<end;at+=4)
                    {
                        var high=m.ReadByte(0x600+(at>>4))>>((at&12)>>1);var x=m.ReadByte(0x400+at)|((high&1)<<8);if(x>=256)x-=512;
                        var y=m.ReadByte(0x401+at);var flags=m.ReadByte(0x403+at);var size=(high&2)!=0?16:8;
                        var pixels=PcBattleEffectReference.Texture(v,m.ReadByte(0x402+at),flags,size);
                        if(!pixels.Where((value,index)=>(index&3)==3).Any(alpha=>alpha!=0)){transparent++;continue;}
                        // Ordinary effect sprites own generic palettes, not either fighter's colors.
                        if(((flags>>1)&7) is 1 or 2)throw new NotSupportedException("An effect sprite depends on a fighter palette and needs an identity-keyed asset.");
                        var hash=Convert.ToHexString(SHA256.HashData(pixels));var key=size+"/"+hash;
                        if(!textures.TryGetValue(key,out var id))
                        {
                            id="battle/effects/"+key;var entry="images/"+id+".rgba";textures.Add(key,id);added.Add(entry,pixels);d.Images.Add(new(id,entry,size,size,0,0,hash));
                        }
                        sprites.Add(new(id,x,y,(flags&64)!=0,(flags&128)!=0));placements++;
                    }
                    return sprites.ToArray();
                }
                var effect=m.ReadByte(0xB7);var side=m.ReadByte(0x1506);var enabled=effect!=0x12;
                if((side&3)==1&&effect<0x70)enabled&=effect==0x1F?m.ReadByte(0x14C1) is 0x13 or 0x17:effect<0x15||effect is 0x1A or 0x1B;
                sequence.Add(new(Range(0,frontEnd),Range(actorEnd,backEnd)){Shadows=new(enabled,m.ReadByte(0x1429)==0,m.ReadByte(0x1469)==0)});frames++;
            });
            if(!motion.Frames.SequenceEqual(bank.Clips[clip].Frames)||!motion.Cues.SequenceEqual(bank.Clips[clip].Cues))throw new InvalidDataException("Effect extraction changed qualified motion/cues.");
            var resolved=new PcMotionEffects{Frames=sequence.ToArray()};var signature=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(resolved)));
            if(!effectKeys.TryGetValue(signature,out var index)){index=effects.Count;effects.Add(resolved);effectKeys.Add(signature,index);}
            t.Effects=index;
        }
        var shadow=PcBattleEffectReference.Shadows(data);var shadowTextures=new List<PcShadowTexture>();
        for(var i=0;i<shadow.Textures.Length;i++)
        {
            var image=shadow.Textures[i];var id=$"battle/shadows/{i}";var entry="images/"+id+".rgba";var hash=Convert.ToHexString(SHA256.HashData(image.Pixels));
            added.Add(entry,image.Pixels);d.Images.Add(new(id,entry,image.Width,image.Height,image.OriginX,image.OriginY,hash));shadowTextures.Add(new(id,image.Width,image.Height,image.OriginX,image.OriginY));
        }
        bank.Shadows=new(){Styles=shadow.Styles,Textures=shadowTextures.ToArray()};
        bank.Effects=effects.ToArray();d.PreviousContentIdentities=d.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using(var zip=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var image in d.Images){using var bytes=zip.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();bytes.Write(added.TryGetValue(image.Entry,out var pixels)?pixels:parent.Pixels(image.Id));}
            using var doc=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open();doc.Write(JsonSerializer.SerializeToUtf8Bytes(d));
        }
        File.Move(destination+".partial",destination);File.WriteAllText(destination+".effects.json",JsonSerializer.Serialize(new{Passed=true,Contexts=bank.Tracks.Length,Timelines=effects.Count,Frames=frames,Placements=placements,Textures=added.Count,TransparentSourceSprites=transparent,EarlierImages=parent.Data.Images.Count-added.Count,Images=d.Images.Count,MotionAndCuesUnchanged=true,ShadowsConverted=true,ActorPaletteFadeConverted=false,FullEffectsComplete=false,CpuExecuted=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Converted{bank.Tracks.Length} physical contexts/{effects.Count} effect timelines/{frames} frames/{placements} texture placements/{added.Count} textures; earlier motion/cues unchanged. No original CPU or player hardware model.");
    }
}
