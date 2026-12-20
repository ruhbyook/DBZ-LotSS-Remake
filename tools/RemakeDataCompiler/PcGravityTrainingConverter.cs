using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcGravityTrainingConverter
{
    public static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||File.Exists(destination+".gravity-training.json"))throw new IOException("Choose fresh Gravity outputs.");
        string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b));
        var rom=File.ReadAllBytes(reference);if(!Hash(rom).Equals("f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Unexpected Gravity source reference.");
        using var parent=new PcContent(previous);var d=parent.Data;var bank=d.BattleArtwork?.Skills??throw new InvalidDataException("Gravity requires native animation content.");
        if(d.Format!="lotss-pc-content-58"||!bank.Tracks.Any(t=>t.Scene==PcJumpTrainingContext.Scene&&t.Flags==2)||bank.Tracks.Any(t=>t.Scene==PcJumpTrainingContext.Scene&&t.Flags==16))throw new InvalidDataException("Expected qualified Jump content before ship gravity expansion.");
        var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var clips=bank.Clips.ToList();var tracks=bank.Tracks.ToList();var oldClips=clips.Count;
        var added=new Dictionary<string,byte[]>();var known=d.Images.Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);
        string Texture(byte[] pixels,int size,byte[]? depth)
        {
            using var h=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);h.AppendData(pixels);if(depth is not null)h.AppendData(depth);
            var id="battle/gravity-training/"+Convert.ToHexString(h.GetHashAndReset());
            if(known.Add(id)){added.Add(id,pixels);d.Images.Add(new(id,"images/"+id+".rgba",size,depth is null?size:128,0,0,Hash(pixels),depth));}
            return id;
        }
        var keys=new Dictionary<string,int>();var samples=new Dictionary<int,string[]>();var contexts=new List<object>();
        foreach(var opponent in Enumerable.Range(86,10))foreach(var effect in Enumerable.Range(0x70,12))foreach(var result in Enumerable.Range(0,5))
        {
            var built=PcGravityTrainingReference.Build(source,graphics,opponent,effect,result,Texture);var key=Hash(JsonSerializer.SerializeToUtf8Bytes(built.Clip));
            if(!keys.TryGetValue(key,out var index)){index=clips.Count;clips.Add(built.Clip);keys.Add(key,index);samples.Add(index,built.Proof.FrameHashes);}
            var enemy=(effect&1)!=0;
            tracks.Add(new(enemy?opponent:57,0,enemy,false,16,result,index){Scene=PcJumpTrainingContext.Scene,Context=effect,Target=enemy?57:opponent});
            contexts.Add(new{Player=57,Opponent=opponent,Enemy=enemy,Effect=effect,Air=false,Flags=16,Result=result,Context=effect,Clip=index,built.Proof.Frames,built.Proof.MaximumSprites,built.Proof.Setup,built.Proof.SourcePlanesChanged,built.Proof.TerrainMasks});
        }
        bank.Clips=clips.ToArray();bank.Tracks=tracks.ToArray();d.PreviousContentIdentities=d.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();
        var native=PcSkillBankCodec.Write(bank.Clips,d.Images);byte[] oldNative;
        using(var zip=ZipFile.OpenRead(previous)){using var input=zip.GetEntry(PcSkillBankCodec.Entry)!.Open();using var memory=new MemoryStream();input.CopyTo(memory);oldNative=memory.ToArray();}
        if(!oldNative.AsSpan(18).SequenceEqual(native.AsSpan(18,oldNative.Length-18)))throw new InvalidDataException("Previous animation payload changed during Gravity expansion.");
        bank.BinaryBank=new(PcSkillBankCodec.Entry,Hash(native),clips.Count,clips.Select(c=>new PcSkillAudioClock(c.Motion.Frames.Length,c.Motion.Cues)).ToArray());
        var masks=PcImageMaskCodec.Write(d.Images);d.ImageMasks=new(PcImageMaskCodec.Entry,Hash(masks),d.Images.Count);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using(var zip=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var image in d.Images){using var output=zip.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();output.Write(added.TryGetValue(image.Id,out var bytes)?bytes:parent.Pixels(image.Id));}
            using(var output=zip.CreateEntry(PcSkillBankCodec.Entry,CompressionLevel.Fastest).Open())output.Write(native);
            using(var output=zip.CreateEntry(PcImageMaskCodec.Entry,CompressionLevel.Fastest).Open())output.Write(masks);
            var retainedClips=bank.Clips;var retainedImages=d.Images;bank.Clips=[];d.Images=retainedImages.Select(i=>i with{Priority=null,Columns=null}).ToList();
            try{using var output=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,d);}finally{bank.Clips=retainedClips;d.Images=retainedImages;}
        }
        File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".gravity-training.json",JsonSerializer.Serialize(new{Passed=true,ReferenceSha256=Hash(rom),ParentIdentity=parent.Identity,Scene=PcJumpTrainingContext.Scene,SourceFrameHashes=samples,Contexts=contexts,NewClips=keys.Count,NewImages=added.Count,PreviousAnimationPayloadPreserved=true,OriginalCpuExecuted=false,GravityTrainingQualified=true,CampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
    }
}
