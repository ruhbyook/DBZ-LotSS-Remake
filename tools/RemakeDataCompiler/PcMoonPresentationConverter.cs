using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcMoonPresentationConverter
{
    // Only freshly qualified complete Moon arena frames enter the typed pack.
    // No source CPU, native library or old engine is invoked by this converter.
    public static void Upgrade(string reference,string previous,string sourceProof,string sourceFrames,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||File.Exists(destination+".moon.json"))throw new IOException("Choose fresh Moon transformation outputs.");
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        var rom=File.ReadAllBytes(reference);var sourceBytes=File.ReadAllBytes(sourceProof);using var packet=JsonDocument.Parse(sourceBytes);var root=packet.RootElement;
        if(!root.GetProperty("Passed").GetBoolean()||!root.GetProperty("DeterministicRepeat").GetBoolean()||root.GetProperty("OriginalCpuExecuted").GetBoolean()||root.GetProperty("NativeLibraryCalls").GetInt32()!=0||
            Hash(rom)!=root.GetProperty("ReferenceSha256").GetString()||root.GetProperty("ReferenceAssemblySha256").GetString()!="1B2380B964A501BFA0EA66998CB21C6A027E1B76B3237AE276F4CBB375E2F953"||
            root.GetProperty("ReferenceCoreSha256").GetString()!="533A1603FFBC8D9FFA25893B980EDA6D56A55D03095100ED99F4EADBB5587D85")throw new InvalidDataException("Expected the independently qualified pure Moon source receipt.");
        var source=root.GetProperty("Observation");
        if(source.GetProperty("Player").GetInt32()!=66||source.GetProperty("TransformedPlayer").GetInt32()!=77||source.GetProperty("Enemy").GetInt32()!=53||source.GetProperty("EnemyAttacks").GetBoolean()||
            source.GetProperty("Map").GetInt32()!=22||source.GetProperty("Flags").GetInt32()!=1||source.GetProperty("Air").GetBoolean()||source.GetProperty("Encounter").GetInt32()!=83||source.GetProperty("Script").GetInt32()!=36||source.GetProperty("BackgroundIndex").GetInt32()!=4||
            source.GetProperty("Effect").GetInt32()!=0x5A||source.GetProperty("Frames").GetInt32()!=436||source.GetProperty("MovieFrames").GetInt32()!=347||source.GetProperty("FormChangeAfterFrame").GetInt32()!=203||
            source.GetProperty("InitialMessage").GetInt32()!=328||source.GetProperty("ResultMessage").GetInt32()!=38||!source.GetProperty("ResultMessageComplete").GetBoolean()||source.GetProperty("InputGates").GetArrayLength()!=0||
            !source.GetProperty("SelectedImmediate5AEntry").GetBoolean()||source.GetProperty("OrdinaryTier5Prelude").GetBoolean()||!source.GetProperty("CompleteOam").GetBoolean()||!source.GetProperty("OpaqueSourceArena").GetBoolean()||source.GetProperty("RetainedMoonMovieRasterChecks").GetInt32()!=0)
            throw new InvalidDataException("Changed bounded first-Frieza66-to77 source context/timeline.");
        var cues=source.GetProperty("Sounds").EnumerateArray().Select(q=>new PcMotionCue(q.GetProperty("Frame").GetInt32(),q.GetProperty("Command").GetInt32())).ToArray();
        if(!cues.SequenceEqual(new[]{new PcMotionCue(208,27),new PcMotionCue(346,155)}))throw new InvalidDataException("Changed source Moon finite sound requests.");
        var expected=source.GetProperty("FrameHashes").EnumerateArray().Select(v=>v.GetString()!).ToArray();
        if(expected.Length!=436||source.GetProperty("GeometryPaletteHashes").GetArrayLength()!=436)throw new InvalidDataException("Incomplete source Moon complete-raster evidence.");
        using var parent=new PcContent(previous);var data=parent.Data;var bank=data.BattleArtwork!.Skills!;
        if(data.BattleArtwork.MapFlags[22]!=1||bank.Tracks.Any(t=>t.Scene==PcMoonPresentationContext.Scene)||data.Messages.Any(m=>m.Id is 65864 or 65574))throw new InvalidDataException("Expected current native content before Moon scene15.");
        var oldClips=bank.Clips.Length;var oldTracks=bank.Tracks.Length;var oldImages=data.Images.Count;var images=new Dictionary<string,byte[]>();var ids=new List<string>();
        for(var frame=0;frame<436;frame++)
        {
            var pixels=File.ReadAllBytes(Path.Combine(sourceFrames,$"frame{frame:D4}.rgba"));
            if(pixels.Length!=256*128*4||Hash(pixels)!=expected[frame])throw new InvalidDataException($"Qualified Moon source frame{frame} changed; no pack emitted.");
            var id="battle/moon-transformation/"+expected[frame];ids.Add(id);
            if(!images.TryAdd(id,pixels))continue;
            if(data.Images.Any(i=>i.Id==id))throw new InvalidDataException("Unexpected pre-existing Moon image identity.");
            var priority=new byte[256*128];for(var at=0;at<priority.Length;at++)if(pixels[at*4+3]!=0)priority[at]=10;
            data.Images.Add(new(id,"images/"+id+".rgba",256,128,0,0,expected[frame],priority));
        }
        var motion=new PcMotionClip{Frames=Enumerable.Range(0,436).Select(_=>new PcMotionFrame(0,0,0,0,0,0,0,0,0,0,0,0,0,0,16)).ToArray(),Cues=cues};
        var clip=new PcSkillClip{Motion=motion,Effects=Enumerable.Range(0,436).Select(_=>new PcEffectFrame([],[]){Shadows=new(false,false,false)}).ToArray(),Visuals=new(){Frames=ids.Select(id=>new PcVisualFrame([id],[null],0,0,false,false,0)).ToArray()}};
        bank.Clips=bank.Clips.Append(clip).ToArray();bank.Tracks=bank.Tracks.Append(new PcSkillTrack(66,0,false,false,1,4,oldClips){Scene=PcMoonPresentationContext.Scene,Target=53}).ToArray();
        var world=new PcWorldConverter(new OriginalEffectData(rom));
        foreach(var id in new[]{66,77,53})data.ActorTextNames[id]=world.Name(0x02ACE8,id);
        foreach(var id in new[]{328,38})
        {
            var pages=world.Text(1,id);
            if(pages.Length!=1||pages.Any(p=>string.IsNullOrWhiteSpace(p.Text)||p.Text.Contains("[glyph:",StringComparison.Ordinal)))throw new InvalidDataException("Unsupported native Moon battle text.");
            data.Messages.Add(new(65536+id,[new("text",id,pages)]));
        }
        data.PreviousContentIdentities=data.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        var native=PcSkillBankCodec.Write(bank.Clips,data.Images);using var oldZip=ZipFile.OpenRead(previous);
        using var oldStream=oldZip.GetEntry(PcSkillBankCodec.Entry)!.Open();using var oldBytes=new MemoryStream();oldStream.CopyTo(oldBytes);var oldNative=oldBytes.ToArray();
        if(!oldNative.AsSpan(18).SequenceEqual(native.AsSpan(18,oldNative.Length-18)))throw new InvalidDataException("Prior animation payload changed in the Moon append.");
        bank.BinaryBank=new(PcSkillBankCodec.Entry,Hash(native),bank.Clips.Length,bank.Clips.Select(c=>new PcSkillAudioClock(c.Motion.Frames.Length,c.Motion.Cues)).ToArray());
        var masks=PcImageMaskCodec.Write(data.Images);data.ImageMasks=new(PcImageMaskCodec.Entry,Hash(masks),data.Images.Count);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);var preserved=0;
        using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var entry in oldZip.Entries)
            {
                if(entry.FullName is "game.json"||entry.FullName==PcSkillBankCodec.Entry||entry.FullName==PcImageMaskCodec.Entry)continue;
                using var input=entry.Open();using var copy=output.CreateEntry(entry.FullName,CompressionLevel.Fastest).Open();input.CopyTo(copy);preserved++;
            }
            foreach(var (id,pixels) in images){using var entry=output.CreateEntry("images/"+id+".rgba",CompressionLevel.Fastest).Open();entry.Write(pixels);}
            using(var entry=output.CreateEntry(PcSkillBankCodec.Entry,CompressionLevel.Fastest).Open())entry.Write(native);
            using(var entry=output.CreateEntry(PcImageMaskCodec.Entry,CompressionLevel.Fastest).Open())entry.Write(masks);
            var fullClips=bank.Clips;var fullImages=data.Images;bank.Clips=[];data.Images=fullImages.Select(i=>i with{Priority=null,Columns=null}).ToList();
            try{using var entry=output.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(entry,data);}finally{bank.Clips=fullClips;data.Images=fullImages;}
        }
        File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".moon.json",JsonSerializer.Serialize(new{Passed=true,SourceProofSha256=Hash(sourceBytes),ParentSha256=Hash(File.ReadAllBytes(previous)),SourceFrames=436,MovieFrames=347,FormFrame=204,ResultFrame=347,Actor=66,TransformedActor=77,Enemy=53,Map=22,Flags=1,Air=false,Encounter=83,Script=36,BackgroundIndex=4,OldClips=oldClips,OldTracks=oldTracks,OldImages=oldImages,NewClips=1,NewTracks=1,NewImages=images.Count,PreservedOtherEntries=preserved,OldAnimationPayloadPreserved=true,PriorTracksUnchanged=true,SourceFrameHashes=expected,FiniteCueKey=PcBattleAudioPlayback.Key(motion),Cues=cues,BattleText=data.Messages.Where(m=>m.Id is 65864 or 65574).ToArray(),OriginalCpuExecuted=false,RuntimeConnected=false,CampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
    }
}
