using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Offline conversion only. The player receives finite native clips and textures.
public static class PcContinuationConverter
{
    public static PcSkillClip Resolve(OriginalEffectData source,OriginalBattleGraphics graphics,int player,int opponent,bool enemy,bool air,int flags,int result,int continuation,
        Func<byte[],int,byte[]?,string> texture,Action<int,byte[]>? reference=null, Action<int,byte[]>? upperBackground=null)
    {
        var layers=new PcSkillLayerReference();var effects=new List<PcEffectFrame>();var visuals=new List<PcVisualFrame>();
        var overlayCache=new Dictionary<string,string?>();byte[] columns=[255,255];bool[] guarded=[false,false];bool[] uploaded=[false,false];int?[] masks=[null,null];
        var motion=PcPhysicalMotionReference.Build(source,18,air,enemy,result,flags,graphics:graphics,playerIdentity:player,enemyIdentity:opponent,continuation:continuation,
            resultOverride:new BattleResultState(continuation,result-1,100),
            observeEffects:(frame,m,v,front,body,back)=>
            {
                if(m.ReadByte(0x153B)!=0||m.ReadByte(0x153C)!=0||m.ReadByte(0x1480)<128||m.ReadByte(0x14A0)<128)throw new NotSupportedException("Continuation needs another palette/actor owner.");
                var leftHidden=m.ReadByte(0x1420)==128;var rightHidden=m.ReadByte(0x1460)==128;
                if(m.ReadByte(0x1420)!=player&&!leftHidden||m.ReadByte(0x1460)!=opponent&&!rightHidden)throw new NotSupportedException("Continuation changes display identity.");
                for(var side=0;side<2;side++)if(uploaded[side])
                {
                    var mask=masks[side]??65535;if((mask&255)!=(mask>>8))throw new NotSupportedException("Continuation needs indexed fighter colors.");
                    columns[side]=(byte)mask;guarded[side]=masks[side].HasValue&&m.ReadByte(0x1429+side*64)<128;
                }
                PcEffectSprite[] Range(int start,int end)
                {
                    var sprites=new List<PcEffectSprite>();
                    for(var at=start;at<end;at+=4)
                    {
                        var high=m.ReadByte(0x600+(at>>4))>>((at&12)>>1);var x=m.ReadByte(0x400+at)|((high&1)<<8);if(x>=256)x-=512;
                        var f=m.ReadByte(0x403+at);var size=(high&2)!=0?16:8;var rgba=PcBattleEffectReference.Texture(v,m.ReadByte(0x402+at),f,size);
                        if(!Enumerable.Range(0,size*size).Any(i=>rgba[i*4+3]!=0))continue;
                        // The shared track may not snapshot either fighter's palette.
                        if(((f>>1)&7) is 1 or 2)throw new NotSupportedException("Continuation effect uses a fighter palette.");
                        sprites.Add(new(texture(rgba,size,null),x,m.ReadByte(0x401+at),(f&64)!=0,(f&128)!=0){Depth=(byte)(3+((f>>4)&3)*3)});
                    }
                    return sprites.ToArray();
                }
                // Effect12 deliberately disables actor shadows.
                effects.Add(new(Range(0,front),Range(body,back)){Shadows=new(false,false,false)});
                var key=layers.Key(m,v);if(!overlayCache.TryGetValue(key,out var overlay))
                {
                    var(rgba,depth)=layers.Overlay(m,v);if(!rgba.SequenceEqual(layers.Reference(m,v)))throw new InvalidDataException("Continuation dynamic layer differs from original raster.");
                    overlay=depth.Any(p=>p!=0)?texture(rgba,256,depth):null;overlayCache.Add(key,overlay);
                }
                var terrain=layers.Flashed?0:layers.TerrainMask(m);PcBattleBackdrop? fill=null;
                if(terrain==0){var rgb=v.Cgram.Span[0]|v.Cgram.Span[1]<<8;byte E(int n)=>(byte)((n&31)<<3|(n&31)>>2);fill=new(E(rgb),E(rgb>>5),E(rgb>>10));}
                visuals.Add(new([overlay],[fill],leftHidden?(byte)0:columns[0],rightHidden?(byte)0:columns[1],!leftHidden&&guarded[0],!rightHidden&&guarded[1],terrain));
                reference?.Invoke(frame,layers.Reference(m,v,actors:true,fill:layers.Flashed||terrain==0));
                upperBackground?.Invoke(frame,layers.UpperBackground(m,v));
            },observeDisplay:(frame,lane,tick)=>{if(lane is 0 or 2){uploaded[lane/2]=tick.Display.UploadedBytes.HasValue;masks[lane/2]=tick.Fade.Mask;}},observeWrites:layers.Writes,observePalette:layers.Palette);
        return new(){Motion=motion,Effects=effects.ToArray(),Visuals=new(){Frames=visuals.ToArray()}};
    }
    public static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a fresh continuation output.");
        using var parent=new PcContent(previous);var d=parent.Data;var art=d.BattleArtwork!;var bank=art.Skills!;
        var canonical=bank.Tracks.Any(t=>t.Scene==7);
        if(d.Format!="lotss-pc-content-58"||bank.Tracks.Any(t=>t.Scene==7&&t.Context is not(1 or 240)))throw new InvalidDataException("Expected format58 without expanded continuation tracks.");
        var rom=File.ReadAllBytes(reference);var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);
        var clips=bank.Clips.ToList();var tracks=bank.Tracks.ToList();var oldClips=clips.Count;var oldImages=d.Images.Count;
        var knownImages=d.Images.Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);var added=new Dictionary<string,byte[]>();var keys=new Dictionary<string,int>();
        var proofs=new Dictionary<int,string[]>();var contexts=new List<object>();
        if(canonical)
        {
            var parentProof=JsonDocument.Parse(File.ReadAllText(previous+".continuations.json")).RootElement;
            proofs=parentProof.GetProperty("SourceFrames").EnumerateObject().ToDictionary(p=>int.Parse(p.Name),p=>p.Value.EnumerateArray().Select(x=>x.GetString()!).ToArray());
            contexts=parentProof.GetProperty("Contexts").EnumerateArray().Select(c=>(object)c.Clone()).ToList();
        }
        string Texture(byte[] pixels,int size,byte[]? depth)
        {
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(pixels);if(depth is not null)hash.AppendData(depth);var id="battle/continuations/"+Convert.ToHexString(hash.GetHashAndReset());
            if(knownImages.Add(id)&&added.TryAdd(id,pixels))d.Images.Add(new(id,"images/"+id+".rgba",size,depth is null?size:128,0,0,Convert.ToHexString(SHA256.HashData(pixels)),depth));
            return id;
        }
        var count=contexts.Count;
        var representatives=Enumerable.Range(0,105).Where(id=>(art.LargeActors[id]&128)==0).GroupBy(id=>PcContinuationVisualContext.Family(art,id)).ToDictionary(g=>g.Key,g=>g.First());
        if(representatives.Count!=8)throw new InvalidDataException("Missing native marker-family representative.");
        foreach(var markerFamily in Enumerable.Range(0,canonical?7:8))
        foreach(var flags in art.MapFlags.Distinct().Order())foreach(var air in new[]{false,true})foreach(var enemy in new[]{false,true})foreach(var continuation in new[]{1,240})
        {
            if(continuation==240&&enemy)continue;
            for(var result=2;result<=4;result++)
            {
                var recipient=markerFamily==7?(enemy?0:21):representatives[markerFamily];var player=enemy?recipient:0;var opponent=enemy?21:recipient;
                var context=PcContinuationVisualContext.Create(art,recipient,continuation);
                var clip=Resolve(source,graphics,player,opponent,enemy,air,flags,result,continuation,Texture);
                var key=markerFamily+"-"+Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(clip)));
                if(!keys.TryGetValue(key,out var index))
                {
                    var frames=new List<string>();
                    var referenceClip=Resolve(source,graphics,player,opponent,enemy,air,flags,result,continuation,Texture,(frame,pixels)=>frames.Add(Convert.ToHexString(SHA256.HashData(pixels))));
                    if(JsonSerializer.Serialize(referenceClip)!=JsonSerializer.Serialize(clip))throw new InvalidDataException("Reference observation changed native continuation records.");
                    index=clips.Count;clips.Add(clip);keys.Add(key,index);proofs.Add(index,frames.ToArray());
                }
                tracks.Add(new(0,0,enemy,air,flags,result,index){Scene=7,Context=context});
                contexts.Add(new{Flags=flags,Air=air,Enemy=enemy,Result=result,Continuation=continuation,Context=context,MarkerFamily=markerFamily,Player=player,Opponent=opponent,Clip=index});count++;
            }
            Console.WriteLine($"Resolved continuation contexts:{count}; new clips:{keys.Count}.");
        }
        bank.Clips=clips.ToArray();bank.Tracks=tracks.ToArray();d.PreviousContentIdentities=d.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();
        var native=PcSkillBankCodec.Write(bank.Clips,d.Images);byte[] oldNative;
        using(var zip=ZipFile.OpenRead(previous)){using var input=zip.GetEntry(PcSkillBankCodec.Entry)!.Open();using var memory=new MemoryStream();input.CopyTo(memory);oldNative=memory.ToArray();}
        if(!oldNative.AsSpan(18).SequenceEqual(native.AsSpan(18,oldNative.Length-18)))throw new InvalidDataException("Prior resolved animation bytes changed.");
        bank.BinaryBank=new(PcSkillBankCodec.Entry,Convert.ToHexString(SHA256.HashData(native)),clips.Count,clips.Select(c=>new PcSkillAudioClock(c.Motion.Frames.Length,c.Motion.Cues)).ToArray());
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
        File.WriteAllText(destination+".continuations.json",JsonSerializer.Serialize(new{Passed=true,ReferenceSha256=Convert.ToHexString(SHA256.HashData(rom)),SourceContexts=count,UniqueClips=proofs.Count,NewClips=keys.Count,MarkerFamilies=8,OldClips=oldClips,OldImages=oldImages,NewImages=d.Images.Count-oldImages,OldAnimationBytesPreserved=true,Contexts=contexts,SourceFrames=proofs,OriginalCpuExecuted=false,RuntimeConnected=false,FullCampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Continuation conversion complete:{count} contexts/{keys.Count} clips; old{oldClips} clips/{oldImages} images retained.");
    }
}
