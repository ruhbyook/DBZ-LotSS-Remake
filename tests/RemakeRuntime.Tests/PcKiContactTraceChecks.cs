using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcKiContactTraceChecks
{
    internal static object Run(PcContent content,string nativeContext,string destination)
    {
        if(Directory.Exists(destination))throw new IOException("Choose a fresh event-scoped Ki trace output.");Directory.CreateDirectory(destination);
        string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b));
        var contextBytes=File.ReadAllBytes(nativeContext);using var packet=JsonDocument.Parse(contextBytes);var input=packet.RootElement;
        var checkpoint=input.GetProperty("NativeCheckpoint").GetString()!;var bytes=File.ReadAllBytes(checkpoint);var afterPath=input.GetProperty("AfterCheckpoint").GetString()!;var afterBytes=File.ReadAllBytes(afterPath);
        var checks=0;void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        Check(Hash(bytes)==input.GetProperty("NativeCheckpointSha256").GetString()&&Hash(afterBytes)==input.GetProperty("AfterCheckpointSha256").GetString(),"Unchanged qualified native before/after component checkpoints");
        var before=System.Text.Encoding.UTF8.GetString(bytes);var control=PcSession.Restore(content,before);var traced=PcSession.Restore(content,before);var resumed=PcSession.Restore(content,traced.Save());
        Check(traced.Save()==control.Save()&&resumed.Save()==traced.Save()&&traced.State is{Map:9,X:640,Y:256,Flying:false,TestAssisted:true,Battle.Encounter:19}&&traced.State.Party[0] is{Id:9,Level:5},"Exact retained public ground fixture, declared assisted ancestry");
        PcOrder[] orders=[new(0,0,1,0)];var inputSave=traced.Save();
        control.CommitRound(orders);var trace=traced.CommitRoundWithKiTrace(orders);var loadedTrace=resumed.CommitRoundWithKiTrace(orders);
        Check(control.Save()==traced.Save()&&traced.Save()==resumed.Save(),"Trace and plain CommitRound plus restored trace produce byte-identical gameplay saves");
        Check(trace.SequenceEqual(loadedTrace),"Exact saved future includes identical nonsaved observed contacts");
        Check(PcSession.Restore(content,traced.Save()).Save()==traced.Save(),"Trace committed state remains canonical");
        var expected=PcSession.Restore(content,System.Text.Encoding.UTF8.GetString(afterBytes));Check(control.Save()==expected.Save(),"Existing actual14386 outcome/resources/cards/random state are unchanged");
        Check(trace.Count==1,"Exactly the one actual chosen Gohan barrage contact, not later global/ally data: "+JsonSerializer.Serialize(trace));
        var contact=trace[0];var e=traced.State.Battle!.Events[contact.EventIndex];
        Check(contact is{Actor:0,Target:0,CasterIdentity:9,TargetIdentity:6,EnemyFormation:0,Map:9,Flags:1,Air:false,Action:3,FlowFlags:2}&&e is{Actor:0,EnemyActor:false,Target:0,Action:3,Kind:PcBattleEventKind.Damage},"Snapshot belongs to actual primary chosen contact and ordinaryOR02 source flow");
        Check(contact.RawHits is >=0 and <=4&&contact.Rank is >=0 and <=4&&contact.Modifier is >=1 and <=4&&(contact.RawHits!=0||contact.Modifier==1),"Full untruncated source result domain, with source miss modifier1");
        Check(contact.Damage==e.Damage&&contact.Missed==e.Missed&&contact.Ko==e.Ko&&contact.Missed==(contact.RawHits==0),"Observed result metadata matches this exact emitted event");
        Check(contact.CardAttack==5&&contact.CasterFavorite==2&&contact.Metadata==15&&contact.Scale==12,"Contact preserves the actual public card/side-data/favorite");
        var rawContext=contact.RawHits|(contact.Rank<<3)|(contact.Modifier<<6);
        Check((rawContext&7)==contact.RawHits&&((rawContext>>3)&7)==contact.Rank&&(rawContext>>6)==contact.Modifier,"Proposed next-owner context retains three rank bits without rank4/modifier overlap");
        var bad=PcSession.Restore(content,inputSave);var badBefore=bad.Save();var refused=false;
        try{_=bad.CommitRoundWithKiTrace([new(0,0,1,-999)]);}catch(ArgumentException){refused=true;}Check(refused&&bad.Save()==badBefore,"Trace wrapper keeps ordinary detached refusal atomic");
        var profileFile=Path.Combine(destination,"actual-profiles.json");File.WriteAllText(profileFile,JsonSerializer.Serialize(new[]{new{Hits=contact.RawHits,contact.Rank,contact.Modifier}},new JsonSerializerOptions{WriteIndented=true}));
        Check(Hash(File.ReadAllBytes(checkpoint))==Hash(bytes)&&Hash(File.ReadAllBytes(afterPath))==Hash(afterBytes)&&Hash(File.ReadAllBytes(nativeContext))==Hash(contextBytes),"Source fixture and actual public outcome remain read-only");
        var report=new{Passed=true,Checks=checks,InputNativeContext=Path.GetFullPath(nativeContext),InputNativeContextSha256=Hash(contextBytes),NativeCheckpoint=checkpoint,NativeCheckpointSha256=Hash(bytes),AfterCheckpoint=afterPath,AfterCheckpointSha256=Hash(afterBytes),
            Contacts=trace,Profiles=profileFile,ProfilesSha256=Hash(File.ReadAllBytes(profileFile)),OrdinaryAndTraceSaveEqual=true,RestoredTraceEqual=true,Original14386SaveEqual=true,PerEventActualProfileCaptured=true,PostRoundRetainedGlobalUsed=false,
            RawRankClamped=false,ProposedRawProfileContext=rawContext,ObserverSaved=false,ValidInputBranches=1,TracedExecutions=2,PlainControlExecutions=1,ExtraFieldTicks=0,StatsCardsOrRandomEdited=false,
            AssistedNativeComponent=true,RuntimeVisualOwnerConnected=false,SourceVisualProfileQualified=false,OriginalCpuExecuted=false,CampaignComplete=false};
        File.WriteAllText(Path.Combine(destination,"report.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
        return report;
    }
}
