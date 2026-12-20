using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcGiantPhysicalStoryFormsConverter
{
    // Add only proven identity aliases; preserve every existing media entry.
    public static void Upgrade(string previous,string sourceProof,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||File.Exists(destination+".giant-story-forms.json"))throw new IOException("Choose fresh earned-Goku outputs.");
        string Hash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
        using var packet=JsonDocument.Parse(File.ReadAllText(sourceProof));var proof=packet.RootElement;
        if(!proof.GetProperty("Passed").GetBoolean()||proof.GetProperty("Baseline").GetInt32()!=0||!proof.GetProperty("Forms").EnumerateArray().Select(f=>f.GetInt32()).SequenceEqual(new[]{57,58})||proof.GetProperty("ActualStoryMap").GetInt32()!=5||proof.GetProperty("Flags").GetInt32()!=0||proof.GetProperty("Air").GetBoolean()||proof.GetProperty("BackgroundIndex").GetInt32()!=7||proof.GetProperty("OriginalCpuExecuted").GetBoolean()||proof.GetProperty("NativeLibraryCalls").GetInt32()!=0||proof.GetProperty("ReferenceSha256").GetString()!="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")throw new InvalidDataException("Expected actual earned-Goku source alias receipt.");
        var comparisons=proof.GetProperty("Comparisons").EnumerateArray().ToArray();
        if(comparisons.Length!=24||comparisons.Any(c=>!c.GetProperty("Passed").GetBoolean()||!c.GetProperty("FullRasterEqual").GetBoolean()||!c.GetProperty("CompleteOamPoseCameraPaletteEqual").GetBoolean()||!c.GetProperty("FiniteCuesEqual").GetBoolean())||comparisons.GroupBy(c=>(c.GetProperty("Player").GetInt32(),c.GetProperty("EnemyAttacks").GetBoolean())).Count()!=4)throw new InvalidDataException("Incomplete exact earned-Goku source aliases.");
        var sources=proof.GetProperty("SourcePackets").EnumerateArray().ToArray();
        if(sources.Length!=6||sources.Any(p=>Hash(p.GetProperty("Path").GetString()!)!=p.GetProperty("Sha256").GetString()))throw new InvalidDataException("Source form evidence changed.");
        using var parent=new PcContent(previous);var data=parent.Data;var bank=data.BattleArtwork!.Skills!;
        var baseline=bank.Tracks.Where(t=>t.Scene==PcGiantPhysicalContext.Scene&&t.Flags==0&&!t.Air).ToArray();
        if(data.BattleArtwork.MapFlags[5]!=0||bank.Tracks.Any(t=>t.Scene==PcGiantPhysicalContext.Scene&&(t.Enemy?t.Target is 57 or 58:t.Actor is 57 or 58))||baseline.Length==0||baseline.Any(t=>t.Enemy?t.Actor!=17||t.Target!=0:t.Actor!=0||t.Target!=17)||!baseline.Any(t=>t.Enemy)||!baseline.Any(t=>!t.Enemy))throw new InvalidDataException("Expected qualified body0 actual-Earth giant directions before earned-form aliases.");
        var tracks=bank.Tracks.ToList();var oldTracks=tracks.Count;
        foreach(var form in new[]{57,58})foreach(var track in baseline)
            tracks.Add(new(track.Enemy?17:form,track.Action,track.Enemy,track.Air,track.Flags,track.Result,track.Clip){Context=track.Context,Scene=track.Scene,Target=track.Enemy?form:17});
        bank.Tracks=tracks.ToArray();data.PreviousContentIdentities=data.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);var retained=0;
        using(var input=ZipFile.OpenRead(previous))using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var entry in input.Entries)
            {
                if(entry.FullName=="game.json")continue;
                using var from=entry.Open();using var to=output.CreateEntry(entry.FullName,CompressionLevel.Fastest).Open();from.CopyTo(to);retained++;
            }
            var clips=bank.Clips;var images=data.Images;bank.Clips=[];data.Images=images.Select(i=>i with{Priority=null,Columns=null}).ToList();
            try{using var to=output.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(to,data);}finally{bank.Clips=clips;data.Images=images;}
        }
        File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".giant-story-forms.json",JsonSerializer.Serialize(new{Passed=true,SourceProof=Path.GetFullPath(sourceProof),SourceProofSha256=Hash(sourceProof),ParentIdentity=parent.Identity,OldTracks=oldTracks,AddedTracks=tracks.Count-oldTracks,Forms=new[]{57,58},PriorTracksUnchanged=true,PriorZipPayloadsPreserved=true,RetainedEntries=retained,ClipsUnchanged=bank.Clips.Length,ImagesUnchanged=data.Images.Count,NewPictures=0,NewFiniteCues=0,ActualStoryAcceptancePending=true,OriginalCpuExecuted=false,FullEarthPartyPresentationComplete=false,CampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
    }
}
