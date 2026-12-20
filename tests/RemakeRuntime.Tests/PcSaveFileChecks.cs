using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcSaveFileChecks
{
    internal static object Run(PcContent content,string report)
    {
        var folder=Path.GetFullPath(report+".files");
        if(Directory.Exists(folder))throw new IOException("Preserve prior file-recovery evidence; choose a fresh report.");
        Directory.CreateDirectory(folder);
        var checks=0;var failures=0;
        void Check(bool value,string why){if(!value)throw new InvalidOperationException(why);checks++;}
        var game=PcSession.New(content,skipOpening:true);var original=game.Save();
        var target=Path.Combine(folder,"game.pcsave.json");
        PcSaveFiles.Write(game,target);
        Check(File.ReadAllText(target)==original&&game.Save()==original,"New save preserves the exact native snapshot and live session");
        Check(PcSaveFiles.Read(content,target).Save()==original,"New saved file restores canonically");
        game.State.Zeni++;var next=game.Save();PcSaveFiles.Write(game,target);
        Check(File.ReadAllText(target)==next&&PcSaveFiles.Read(content,target).Save()==next,"Atomic replacement commits the complete new snapshot");
        var digest=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(target)));
        void Preserved(string reason)
        {
            Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(target)))==digest,reason+": previous destination bytes remain intact");
            Check(game.Save()==next,reason+": live gameplay remains intact");
            Check(!Directory.EnumerateFiles(folder,"*.tmp").Any(),reason+": no temporary sibling remains");
        }
        using(var held=new FileStream(target,FileMode.Open,FileAccess.Read,FileShare.None))
        {
            var rejected=false;try{PcSaveFiles.Write(game,target);}catch(IOException){rejected=true;failures++;}
            Check(rejected,"A locked destination refuses replacement rather than truncating it");
        }
        Preserved("Locked destination");
        var attributes=File.GetAttributes(target);File.SetAttributes(target,attributes|FileAttributes.ReadOnly);
        try
        {
            var rejected=false;try{PcSaveFiles.Write(game,target);}catch(UnauthorizedAccessException){rejected=true;failures++;}
            Check(rejected,"A read-only destination is recoverably refused");Preserved("Read-only destination");
        }
        finally{File.SetAttributes(target,attributes);}
        var barrier=Path.Combine(folder,"not-a-directory");File.WriteAllText(barrier,"keep");
        try{PcSaveFiles.Write(game,Path.Combine(barrier,"save.json"));throw new InvalidOperationException("Invalid folder accepted");}
        catch(IOException){failures++;}
        Check(File.ReadAllText(barrier)=="keep","Invalid save folder preserves its existing file");Preserved("Invalid folder");
        var invalid=PcSession.Restore(content,next);invalid.State.Party[0].Hp=invalid.State.Party[0].MaxHp+1;
        try{PcSaveFiles.Write(invalid,target);throw new InvalidOperationException("Invalid native snapshot written");}
        catch(InvalidDataException){failures++;}
        Preserved("Invalid native snapshot");
        var broken=Path.Combine(folder,"broken.json");File.WriteAllText(broken,"{invalid");
        try{PcSaveFiles.Read(content,broken);throw new InvalidOperationException("Malformed JSON loaded");}
        catch(JsonException){failures++;}
        Check(File.ReadAllText(broken)=="{invalid","Malformed load stays read-only");Preserved("Malformed load");
        var wrong=Path.Combine(folder,"wrong-content.json");using(var document=JsonDocument.Parse(next))
        {
            var values=JsonSerializer.Deserialize<Dictionary<string,JsonElement>>(next)!;
            values["Content"]=JsonSerializer.SerializeToElement("NOT-THIS-GAME");File.WriteAllText(wrong,JsonSerializer.Serialize(values));
        }
        try{PcSaveFiles.Read(content,wrong);throw new InvalidOperationException("Wrong-content save loaded");}
        catch(InvalidDataException){failures++;}
        Preserved("Wrong-content load");
        var structure=Path.Combine(folder,"invalid-structure.json");
        var members=JsonSerializer.Deserialize<Dictionary<string,JsonElement>>(next)!;
        members["StoredParty"]=JsonSerializer.SerializeToElement((object?)null);File.WriteAllText(structure,JsonSerializer.Serialize(members));
        try{PcSaveFiles.Read(content,structure);throw new InvalidOperationException("Null mandatory save collection loaded");}
        catch(InvalidDataException){failures++;}
        Preserved("Invalid save structure");
        // Save As remains usable after any refused destination; nothing in
        // the live session is replaced or lost when another path succeeds.
        var rescue=Path.Combine(folder,"rescue.pcsave.json");PcSaveFiles.Write(game,rescue);
        Check(File.ReadAllText(rescue)==next&&PcSaveFiles.Read(content,rescue).Save()==next,"A different save path recovers the exact live game");
        Preserved("Successful Save As");
        return new{Passed=true,Checks=checks,ExpectedRefusals=failures,AtomicNewAndReplacement=true,LockedAndReadOnlyTargetsPreserved=true,MalformedAndForeignLoadsRejected=true,RescueSnapshotPreserved=true,Files=folder,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,EarnedCampaignClaim=false};
    }
}
