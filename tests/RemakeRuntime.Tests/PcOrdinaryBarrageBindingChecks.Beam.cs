using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static partial class PcOrdinaryBarrageBindingChecks
{
    internal static object RunBeam(PcContent content,byte[] rom,string nativeContext,string sourceProof,string componentManifest,string parentContent)
    {
        var inputBytes=File.ReadAllBytes(nativeContext);using var inputDocument=JsonDocument.Parse(inputBytes);var input=inputDocument.RootElement;
        var sourceBytes=File.ReadAllBytes(sourceProof);using var proof=JsonDocument.Parse(sourceBytes);
        using var manifest=JsonDocument.Parse(File.ReadAllBytes(componentManifest));var export=manifest.RootElement;
        var checks=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        Check(input.GetProperty("Actor").GetInt32()==61&&input.GetProperty("Action").GetInt32()==7&&input.GetProperty("SelectedEnemyIdentity").GetInt32()==38&&
            input.GetProperty("SelectedEnemyIndex").GetInt32()==1&&input.GetProperty("Map").GetInt32()==22&&input.GetProperty("MapFlags").GetInt32()==1&&
            input.GetProperty("SourceSelectionFinish").GetBoolean()&&!input.GetProperty("Air").GetBoolean(),"Exact actual selected Piccolo61 action7 against Lu38 at grounded Namek22");
        var actual=input.GetProperty("ActualLocalResult");
        Check(actual.GetProperty("Hits").GetInt32()==1&&actual.GetProperty("Rank").GetInt32()==2&&actual.GetProperty("Modifier").GetInt32()==1&&actual.GetProperty("RawDamage").GetInt32()==423,
            "Exact event-scoped actual beam profile includes its unmodified raw damage");
        Check(proof.RootElement.GetProperty("Passed").GetBoolean()&&proof.RootElement.GetProperty("NativeContextSha256").GetString()==Sha(inputBytes)&&
            proof.RootElement.GetProperty("NativeCheckpointSha256").GetString()==input.GetProperty("NativeCheckpointSha256").GetString(),"Independent source is bound to the exact actual source-records packet/checkpoint");
        var checkpoint=input.GetProperty("NativeCheckpoint").GetString()!;var after=input.GetProperty("AfterCheckpoint").GetString()!;
        Check(Sha(File.ReadAllBytes(checkpoint))==input.GetProperty("NativeCheckpointSha256").GetString()&&Sha(File.ReadAllBytes(after))==input.GetProperty("AfterCheckpointSha256").GetString(),"Public before/after saves retain their exact hashes");
        Check(export.GetProperty("Contexts").GetArrayLength()==1&&export.GetProperty("Contexts")[0].GetProperty("Action").GetInt32()==7&&
            export.GetProperty("Contexts")[0].GetProperty("Hits").GetInt32()==1&&export.GetProperty("Contexts")[0].GetProperty("Rank").GetInt32()==2&&export.GetProperty("Contexts")[0].GetProperty("Modifier").GetInt32()==1,
            "Only the actual raw7 component profile is claimed");
        var retained=RetainedBeamParent(content,parentContent,componentManifest);
        var result=Verify(content,rom,[(proof,sourceProof,Sha(sourceBytes))],componentManifest,[],beam:true);
        var report=JsonNode.Parse(JsonSerializer.Serialize(result))!.AsObject();
        report["InputValidationChecks"]=checks;report["RetainedParent"]=JsonSerializer.SerializeToNode(retained);
        report["NativeContextSha256"]=Sha(inputBytes);report["SourceProofSha256"]=Sha(sourceBytes);
        report["ActualAction"]=7;report["ActualActor"]=61;report["ActualTarget"]=38;report["SelectedEnemyIndex"]=1;
        report["ActualProfile"]=JsonNode.Parse(actual.GetRawText());report["OldNativeControlsRenderedAgain"]=0;
        report["ContentSha256"]=export.GetProperty("ContentSha256").GetString();
        Check(Sha(File.ReadAllBytes(nativeContext))==Sha(inputBytes)&&Sha(File.ReadAllBytes(sourceProof))==Sha(sourceBytes),"Independent beam inputs remain read-only");
        return report;
    }

    private static object RetainedBeamParent(PcContent content,string parentContent,string componentManifest)
    {
        var checks=0;void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        const string suffix=".ordinary-barrage.json";
        Check(componentManifest.EndsWith(suffix,StringComparison.Ordinal),"Expected original unused-component publisher sidecar");
        var currentContent=componentManifest[..^suffix.Length];
        using var manifest=JsonDocument.Parse(File.ReadAllBytes(componentManifest));var export=manifest.RootElement;
        var oldBytes=File.ReadAllBytes(parentContent);var newBytes=File.ReadAllBytes(currentContent);
        Check(export.GetProperty("Passed").GetBoolean()&&export.GetProperty("ParentSha256").GetString()==Sha(oldBytes)&&
            export.GetProperty("ContentSha256").GetString()==Sha(newBytes),"Exact direct parent and component archive hashes");
        using var oldZip=ZipFile.OpenRead(parentContent);using var newZip=ZipFile.OpenRead(currentContent);using var oldContent=new PcContent(parentContent);
        static byte[] Entry(ZipArchive zip,string name)
        {using var input=(zip.GetEntry(name)??throw new InvalidDataException("Missing retained asset "+name)).Open();using var output=new MemoryStream();input.CopyTo(output);return output.ToArray();}
        var oldJson=Entry(oldZip,"game.json");var newJson=Entry(newZip,"game.json");
        Check(Sha(newJson)==content.Identity,"Loaded native content matches the exact new component archive");
        var oldBank=oldContent.Data.BattleArtwork!.Skills!.BinaryBank!;var newBank=content.Data.BattleArtwork!.Skills!.BinaryBank!;
        var oldPayload=Entry(oldZip,oldBank.Entry);var newPayload=Entry(newZip,newBank.Entry);
        Check(Sha(oldPayload)==oldBank.Sha256&&Sha(newPayload)==newBank.Sha256&&oldPayload.Length>=18&&newPayload.Length>=oldPayload.Length&&
            oldPayload.AsSpan(18).SequenceEqual(newPayload.AsSpan(18,oldPayload.Length-18)),"Exact retained animation payload prefix");
        Check(export.GetProperty("OldClips").GetInt32()==oldBank.ClipCount&&export.GetProperty("OldAnimationPayloadPreserved").GetBoolean()&&
            JsonSerializer.Serialize(oldBank.Audio)==JsonSerializer.Serialize(newBank.Audio.Take(oldBank.Audio.Length)),"All previous clip indices and finite sound clocks are retained");
        static string Domain(byte[] json)
        {
            var n=JsonNode.Parse(json) as JsonObject??throw new InvalidDataException("Missing content domain object.");
            n.Remove("Images");n.Remove("ImageMasks");n.Remove("PreviousContentIdentities");
            var skills=n["BattleArtwork"]?["Skills"] as JsonObject??throw new InvalidDataException("Missing content skill object.");
            skills.Remove("BinaryBank");skills.Remove("Clips");return n.ToJsonString();
        }
        Check(Domain(oldJson)==Domain(newJson)&&export.GetProperty("ActualTracksAdded").GetInt32()==0&&export.GetProperty("ExistingOwnerTracksUnchanged").GetBoolean(),
            "All old tracks, gameplay, body metadata and world data are exact");
        Check(content.Data.PreviousContentIdentities.Contains(Sha(oldJson))&&oldContent.Data.PreviousContentIdentities.All(content.Data.PreviousContentIdentities.Contains),"Retained native save ancestry");
        Check(content.Data.Images.Count>=oldContent.Data.Images.Count,"Retained image prefix is complete");
        static bool Same(byte[]? a,byte[]? b)=>a is null?b is null:b is not null&&a.AsSpan().SequenceEqual(b);
        for(var i=0;i<oldContent.Data.Images.Count;i++)
        {
            var a=oldContent.Data.Images[i];var b=content.Data.Images[i];
            Check(a.Id==b.Id&&a.Entry==b.Entry&&a.Width==b.Width&&a.Height==b.Height&&a.OriginX==b.OriginX&&a.OriginY==b.OriginY&&
                a.Sha256==b.Sha256&&Same(a.Priority,b.Priority)&&Same(a.Columns,b.Columns),"Retained body/effect/venue image and masks at "+i);
        }
        return new{Checks=checks,Parent=Path.GetFullPath(parentContent),ParentSha256=Sha(oldBytes),ContentSha256=Sha(newBytes),OldNativeFramesRenderedAgain=0,
            AnimationPrefixUnchanged=true,OldImagesAndMasksUnchanged=true,OwnerTracksAndGameplayUnchanged=true};
    }
}
