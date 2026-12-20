using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Correct only resolved field/backdrop metadata in already qualified Scene12
// clips. Existing RGBA, OAM placements, motion, cues and unrelated clips remain.
public static class PcGiantPhysicalBackdropConverter
{
    public static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||File.Exists(destination+".giant-backdrops.json"))throw new IOException("Choose fresh physical backdrop outputs.");
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        var rom=File.ReadAllBytes(reference);
        if(Hash(rom)!="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")throw new InvalidDataException("Qualified physical source changed.");
        using var parent=new PcContent(previous);var data=parent.Data;var bank=data.BattleArtwork!.Skills!;var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);
        var groups=bank.Tracks.Where(t=>t.Scene==PcGiantPhysicalContext.Scene).GroupBy(t=>t.Clip).ToArray();
        if(groups.Length==0||!groups.SelectMany(g=>g).Any(t=>t.Enemy)||!groups.SelectMany(g=>g).Any(t=>!t.Enemy)||groups.SelectMany(g=>g).Any(t=>!PcGiantPhysicalContext.Valid(t.Actor,t.Target,t.Enemy,t.Action,t.Result,t.Context)))throw new InvalidDataException("Both qualified ordinary0/17 physical directions are required.");
        var updates=new List<object>();var sampledFrames=0;var changedFrames=0;var aliasProfiles=0;var sourceHashes=new Dictionary<int,string[]>();var nativeHashes=new Dictionary<int,string[]>();
        (PcMotionClip Motion,List<PcBattleBackdrop?> Fills,List<object> OwnershipUpdates,string[] SourceHashes,string[] NativeHashes) Sample(PcSkillTrack track,bool captureRaster=false)
        {
            var fills=new List<PcBattleBackdrop?>();var ownsBackdrop=false;var flashed=false;var ownershipUpdates=new List<object>();
            var layers=captureRaster?new PcSkillLayerReference(ownsAllBackgrounds:true,clipArenaHudRow:true):null;var sourceFrames=new List<string>();var nativeFrames=new List<string>();
            var motion=PcPhysicalMotionReference.Build(source,track.Enemy?0x6D:0x6E,track.Air,track.Enemy,track.Result,track.Flags,PcGiantPhysicalContext.Strong(track.Context),graphics,playerIdentity:track.Enemy?track.Target!.Value:track.Actor,enemyIdentity:17,giantPhysical:true,
                resultOverride:new BattleResultState(PcGiantPhysicalContext.Hits(track.Context),PcGiantPhysicalContext.Rank(track.Context),100),
                observePalette:(frame,m,tick)=>
                {
                    flashed=tick.Flashed;layers?.Palette(frame,m,tick);
                    if(tick.BackgroundUpdated)
                    {
                        if(!ownsBackdrop)ownershipUpdates.Add(new{Frame=frame,Reason="05:F9B0 BackgroundUpdated selects active source BG palette0"});
                        ownsBackdrop=true;
                    }
                },
                observeEffects:(frame,m,v,front,body,back)=>
                {
                    PcBattleBackdrop? fill=null;
                    if(ownsBackdrop||flashed){var rgb=v.Cgram.Span[0]|v.Cgram.Span[1]<<8;byte E(int n)=>(byte)((n&31)<<3|(n&31)>>2);fill=new(E(rgb),E(rgb>>5),E(rgb>>10));}
                    fills.Add(fill);
                    if(layers is not null)
                    {
                        sourceFrames.Add(Hash(layers.Reference(m,v,actors:true,fill:flashed)));
                        nativeFrames.Add(Hash(layers.Reference(m,v,actors:true,fill:flashed||ownsBackdrop)));
                    }
                },observeWrites:(frame,writes)=>layers?.Writes(frame,writes));
            sampledFrames+=fills.Count;aliasProfiles++;
            return(motion,fills,ownershipUpdates,sourceFrames.ToArray(),nativeFrames.ToArray());
        }
        foreach(var group in groups)
        {
            var track=group.First();var clip=bank.Clips[group.Key];var sampled=Sample(track,captureRaster:true);var motion=sampled.Motion;var fills=sampled.Fills;var ownershipUpdates=sampled.OwnershipUpdates;
            sourceHashes.Add(group.Key,sampled.SourceHashes);nativeHashes.Add(group.Key,sampled.NativeHashes);
            if(JsonSerializer.Serialize(motion)!=JsonSerializer.Serialize(clip.Motion)||fills.Count!=clip.Visuals.Frames.Length)throw new InvalidDataException($"Backdrop-only source sample changed physical motion/cues for clip{group.Key}.");
            // Old deduplication did not record backdrop colors. Check every
            // flags/air alias before reusing one metadata timeline; strength is
            // ignored by ordinary894A and each result owns a proved old clip.
            foreach(var alternative in group.GroupBy(t=>(t.Flags,t.Air)).Select(g=>g.First()).Skip(1))
            {
                var variant=Sample(alternative);
                if(JsonSerializer.Serialize(variant.Motion)!=JsonSerializer.Serialize(clip.Motion)||!variant.Fills.SequenceEqual(fills))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
                    File.WriteAllText(destination+".giant-backdrops.json",JsonSerializer.Serialize(new{Passed=false,Stage="SourceBackdropAliasMismatch",Clip=group.Key,First=track,Alternative=alternative,FirstFills=fills,AlternativeFills=variant.Fills,OriginalCpuExecuted=false},new JsonSerializerOptions{WriteIndented=true}));
                    throw new InvalidDataException($"Physical clip{group.Key} requires distinct backdrop metadata for flags{alternative.Flags}/air{alternative.Air}; no pack written.");
                }
            }
            var ranges=new List<object>();var start=0;
            while(start<fills.Count)
            {
                var end=start+1;while(end<fills.Count&&fills[end]==fills[start])end++;
                ranges.Add(new{Start=start,End=end,Fill=fills[start]});start=end;
            }
            var changed=0;
            for(var frame=0;frame<fills.Count;frame++)
            {
                var before=clip.Visuals.Frames[frame];var terrain=frame==0?clip.Motion.Frames[frame].Layers&12:before.TerrainMask;
                if(before.Fills[0]!=fills[frame]||before.TerrainMask!=terrain){changed++;clip.Visuals.Frames[frame]=before with{Fills=[fills[frame]],TerrainMask=terrain};}
            }
            changedFrames+=changed;
            updates.Add(new{Clip=group.Key,track.Actor,track.Target,track.Enemy,track.Air,track.Flags,track.Context,Frames=fills.Count,ChangedFrames=changed,OwnershipUpdates=ownershipUpdates,FillRanges=ranges});
            Console.WriteLine($"Qualified physical backdrop metadata clip{group.Key}: {fills.Count}frames/{changed} changes.");
        }
        var native=PcSkillBankCodec.Write(bank.Clips,data.Images);bank.BinaryBank=new(PcSkillBankCodec.Entry,Hash(native),bank.Clips.Length,bank.Clips.Select(c=>new PcSkillAudioClock(c.Motion.Frames.Length,c.Motion.Cues)).ToArray());
        data.PreviousContentIdentities=data.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);var copiedEntries=0;
        using(var input=ZipFile.OpenRead(previous))using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var entry in input.Entries)
            {
                if(entry.FullName is "game.json" or PcSkillBankCodec.Entry)continue;
                using var from=entry.Open();using var to=output.CreateEntry(entry.FullName,CompressionLevel.Fastest).Open();from.CopyTo(to);copiedEntries++;
            }
            using(var to=output.CreateEntry(PcSkillBankCodec.Entry,CompressionLevel.Fastest).Open())to.Write(native);
            var clips=bank.Clips;var images=data.Images;bank.Clips=[];data.Images=images.Select(i=>i with{Priority=null,Columns=null}).ToList();
            try{using var to=output.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(to,data);}finally{bank.Clips=clips;data.Images=images;}
        }
        File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".giant-backdrops.json",JsonSerializer.Serialize(new{Passed=true,ReferenceSha256=Hash(rom),ParentIdentity=parent.Identity,DistinctClips=groups.Length,FlagsAirAliasProfiles=aliasProfiles,SampledFrames=sampledFrames,ChangedFrames=changedFrames,CopiedEntries=copiedEntries,ImagesReexported=0,PriorPicturePayloadsPreserved=true,PriorMotionCuesAndEffectsPreserved=true,UnrelatedClipRecordsPreserved=true,TracksUnchanged=true,MetadataOnly=true,Updates=updates,SourceFrameHashes=sourceHashes,NativeFrameHashes=nativeHashes,SourceFrameHashConvention="Legacy transparent outside source flashes",NativeFrameHashConvention="Source-owned backdrop retained; live arena omitted",OriginalCpuExecuted=false,OpaqueNativeAcceptancePending=true,FullGiantPresentationComplete=false,CampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
    }
}
