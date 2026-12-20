using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcGroupedKiChecks
{
    private static string Hash(byte[] value)=>Convert.ToHexString(SHA256.HashData(value));
    private static string Json(object value)=>JsonSerializer.Serialize(value);
    private static string Domain(PcSession game)
    {
        var node=JsonNode.Parse(game.Save())!;node.AsObject().Remove("Content");node.AsObject().Remove("MotionAudioRelease");
        if(node["Battle"]?["SkillVisuals"] is JsonObject visuals)
        {foreach(var key in visuals.Where(v=>v.Value?["Scene"]?.GetValue<int>()==18).Select(v=>v.Key).ToArray())visuals.Remove(key);if(visuals.Count==0)node["Battle"]!.AsObject().Remove("SkillVisuals");}
        return node.ToJsonString();
    }
    private static (byte[] Before,JsonDocument Packet,string PacketHash) Input(string fixture)
    {
        var bytes=File.ReadAllBytes(fixture);var packet=JsonDocument.Parse(bytes);var before=File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(fixture))!,"before.pcsave.json"));
        if(Hash(bytes)!="4E9743C6DA0A68685D72C101441399A84C83B2EF0295F7CA865280AF005DDB99"||Hash(before)!=packet.RootElement.GetProperty("BeforeSha256").GetString())throw new InvalidDataException("Expected exact retained14355 public group predecessor.");
        return(before,packet,Hash(bytes));
    }
    // Separate JIT body so the preserved older runtime can report the actual
    // missing public group owner without resolving any new Scene18 CLR type.
    internal static object Baseline(PcContent content,string fixture)
    {
        var input=Input(fixture);using var packet=input.Packet;var game=PcSession.Restore(content,Encoding.UTF8.GetString(input.Before));var saved=game.Save();var copy=PcSession.Restore(content,saved);
        var orders=packet.RootElement.GetProperty("Orders").Deserialize<PcOrder[]>()!;game.CommitRound(orders);copy.CommitRound(orders);
        if(game.Save()!=copy.Save())throw new InvalidOperationException("Actual public group has no deterministic saved future.");
        var b=game.State.Battle!;var cast=b.Events.FindIndex(e=>e.Kind==PcBattleEventKind.GroupAttack&&!e.EnemyActor&&e.Actor==2&&e.Action==18);
        var contacts=b.Events.Select((e,i)=>(e,i)).Where(v=>v.e.Kind==PcBattleEventKind.Damage&&!v.e.EnemyActor&&v.e.Actor==2&&v.e.Action==18).ToArray();
        if(game.State.Map!=5||b.Encounter!=19||game.State.Party[2].Id!=10||cast<0||contacts.Length!=5||!contacts.Select(v=>v.e.Target).SequenceEqual(Enumerable.Range(0,5)))throw new InvalidOperationException("Baseline did not execute the retained actual public five-target Scatter cast.");
        if(contacts.Any(v=>b.SkillVisuals?.GetValueOrDefault(v.i)?.Scene==18))throw new InvalidOperationException("Baseline already has Scene18.");
        return new{Passed=false,ExpectedNegative=true,Stage="MissingGroupedKiContactOwner",Actor=10,CasterName=content.Data.Actor(10).Name,Map=5,Encounter=19,Action=18,ActualTargets=b.Enemies.Select(p=>p.Id).ToArray(),ActualContacts=contacts.Length,GroupedSkillVisuals=0,PublicOrder=true,CanonicalFuture=true,FixtureSha256=input.PacketHash,RuntimeSha256=Hash(File.ReadAllBytes(typeof(PcSession).Assembly.Location)),AssistedComponent=true,CampaignComplete=false};
    }
    internal static object Run(PcContent content,string sourceProof,string conversionProof,string parentContent,string fixture,string audioPath,string oldAudioPath)
    {
        var input=Input(fixture);using var packet=input.Packet;using var source=JsonDocument.Parse(File.ReadAllBytes(sourceProof));using var conversion=JsonDocument.Parse(File.ReadAllBytes(conversionProof));using var parent=new PcContent(parentContent);
        var checks=0;var futures=0;var rasters=0;var pcmBlocks=0;var refusals=0;var releases=0;var paths=new List<object>();
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession game,Action<PcSession> action)
        {
            var saved=game.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical grouped contact/release restore");action(game);action(copy);Check(game.Save()==copy.Save(),"Exact saved grouped contact/release future");_=PcSession.Restore(content,game.Save());futures++;
        }
        void Reject(PcSession game,Action<PcSave> edit)
        {var state=JsonSerializer.Deserialize<PcSave>(game.Save())!;edit(state);try{_=PcSession.Restore(content,Json(state));}catch(InvalidDataException){refusals++;return;}throw new InvalidOperationException("Wrong grouped contact owner accepted.");}
        Check(source.RootElement.GetProperty("Passed").GetBoolean()&&source.RootElement.GetProperty("Cases").GetArrayLength()==30&&source.RootElement.GetProperty("PublicFixtureSha256").GetString()==input.PacketHash&&
            conversion.RootElement.GetProperty("Passed").GetBoolean()&&conversion.RootElement.GetProperty("SourceComparisons").GetArrayLength()==30&&conversion.RootElement.GetProperty("Contexts").GetArrayLength()==25&&conversion.RootElement.GetProperty("NativeFixtureSha256").GetString()==input.PacketHash,"Exact independent30source comparisons and25actual target/result tracks");
        var bank=content.Data.BattleArtwork!.Skills!;Check(bank.Tracks.Count(t=>t.Scene==18)==25&&parent.Data.BattleArtwork!.Skills!.Tracks.All(t=>t.Scene!=18),"Only source-qualified grouped family is additive");
        var audio=new PcAudioBank(audioPath);var oldAudio=new PcAudioBank(oldAudioPath);PcGroupedKiAudio.ValidateBank(content.Data,audio);PcGroupedKiAudio.ValidateBank(parent.Data,oldAudio);
        var noAudio=false;try{PcGroupedKiAudio.ValidateBank(content.Data,oldAudio);}catch(InvalidDataException){noAudio=true;refusals++;}Check(noAudio,"Missing grouped finite phrase bank is refused");
        var original=Encoding.UTF8.GetString(input.Before);var game=PcSession.Restore(content,original);var old=PcSession.Restore(parent,original);var orders=packet.RootElement.GetProperty("Orders").Deserialize<PcOrder[]>()!;
        Check(Domain(game)==Domain(old)&&game.State is{Map:5,Flying:false,Phase:PcPhase.Battle,Battle:{Encounter:19,Round:1}}&&game.State.Party.Count==6&&game.State.Party[2].Id==10&&game.State.Battle.Enemies.Select(p=>p.Id).SequenceEqual(Enumerable.Repeat(6,5)),"Exact canonical public predecessor keeps real Krillin and five source Saibamen");
        Check(game.AvailableSkills(2,0).Contains(1)&&game.BattleOrderTargets(2,0,1).Contains(PcSession.AllBattleTargets)&&game.Data.ResolveAction(10,1,game.State.Hand[0].Attack).ActionId==18,"Public Ki menu offers actual all-target Scatter");
        var ki=game.State.Party[2].Ki;var cost=game.SkillCost(2,0,1);var stock=Json(game.State.Inventory);
        Step(game,g=>g.CommitRound(orders));old.CommitRound(orders);Check(Domain(game)==Domain(old),"Adding movies does not change damage, statuses, order, resources, RNG or story");
        var resolved=game.Save();var b=game.State.Battle!;var header=b.Events.FindIndex(e=>e.Kind==PcBattleEventKind.GroupAttack&&!e.EnemyActor&&e.Actor==2&&e.Action==18);var contacts=b.Events.Select((e,i)=>(Event:e,Index:i)).Where(v=>v.Event.Kind==PcBattleEventKind.Damage&&!v.Event.EnemyActor&&v.Event.Actor==2&&v.Event.Action==18).ToArray();
        Check(header>=0&&contacts.Length==5&&contacts.Select(v=>v.Event.Target).SequenceEqual(Enumerable.Range(0,5))&&game.State.Party[2].Ki==ki-cost&&Json(game.State.Inventory)==stock,"One cast visits each actual target once and debits Ki exactly once without stock changes");
        for(var n=0;n<contacts.Length;n++)
        {
            var v=b.SkillVisuals!.GetValueOrDefault(contacts[n].Index);Check(v is{Scene:18,PlayerIdentity:10,EnemyIdentity:6,Air:false,Flags:0,Action:18}&&PcGroupedKiContext.Phase(v.Context)==(n==0?1:2)&&PcGroupedKiContext.Count(v.Context)==5&&PcGroupedKiContext.Formation(v.Context)==n,"Actual source first/later physical target metadata");
        }
        // Real public header begins first contact immediately. No42-frame PC
        // placeholder/second cast is inserted before the actual source movie.
        for(var n=0;b.EventCursor<header;n++){Check(n<100,"Finite public pre-group event drain");game.AdvanceEvent();}
        Step(game,g=>g.BeginBattlePresentation());Check(b.EventCursor==contacts[0].Index&&b.Presentation?.Event==contacts[0].Index&&b.Presentation.SkillClip is not null,"Qualified group header adds no extra animation/pause");
        for(var n=0;n<contacts.Length;n++)
        {
            var at=contacts[n].Index;if(n>0){Check(b.EventCursor==at,"Previous target releases exactly its own event");Step(game,g=>g.BeginBattlePresentation());}
            var presentation=b.Presentation!;Check(presentation.SkillClip is not null,"Every real target owns its source clip");
            for(var f=0;game.BattlePresentationActive;f++)
            {Check(f<presentation.Frames,"Finite actual grouped movie");if(f==0||f==presentation.Frames/2||f==presentation.Frames-1)Step(game,g=>{g.TickMotionAudioRelease();g.TickBattlePresentation();});else{game.TickMotionAudioRelease();game.TickBattlePresentation();}}
        }
        while(game.MotionAudioReleaseCue is not null){Check(releases<400,"Finite actual group release");game.TickMotionAudioRelease();releases++;}
        foreach(var owner in new[]{game,old})for(var n=0;owner.State.Battle is{} live&&live.EventCursor<live.Events.Count;n++){Check(n<100,"Finite post-group public continuation");owner.AdvanceEvent();}
        Check(Domain(game)==Domain(old),"Complete actual five-target movies preserve gameplay continuation");

        // Separate declared VISUAL RESULT fixtures. The real public resolution
        // above is never rerolled or replaced. Only display result/Missed and
        // event cursor change on a disposable copy of the actual resolved
        // round, to verify every independently captured contact/result raster.
        foreach(var row in source.RootElement.GetProperty("Cases").EnumerateArray().Where(r=>r.GetProperty("Case").GetProperty("GroupPhase").GetInt32()>0))
        {
            var c=row.GetProperty("Case");var formation=c.GetProperty("FormationSlot").GetInt32();var result=c.GetProperty("Result").GetInt32();var at=contacts[formation].Index;var owner=PcSession.Restore(content,resolved);var live=owner.State.Battle!;var prior=live.SkillVisuals![at];var actualEvent=live.Events[at];
            live.SkillVisuals[at]=prior with{Result=result,Context=PcGroupedKiContext.Create(formation,result==0?1:0,formation,5,1)};live.Events[at]=actualEvent with{Missed=result==0};live.EventCursor=at;
            var visualInput=owner.Save();Check(PcSession.Restore(content,visualInput).Save()==visualInput,"Declared result-only visual fixture is canonical");Step(owner,g=>g.BeginBattlePresentation());var p=live.Presentation!;var motion=bank.Clips[p.SkillClip!.Value].Motion;var hashes=row.GetProperty("FrameHashes");
            Check(p.Frames==hashes.GetArrayLength()&&p.Frames==row.GetProperty("Frames").GetInt32()&&Json(motion.Cues)==Json(row.GetProperty("Sounds")),"Every real first/later profile uses exact source clock/cues");
            var cue=PcBattleAudioPlayback.Key(motion);var mixer=new PcAudioMixer(audio){Volume=1};var playback=new PcBattleAudioPlayback(audio,mixer);var sample=0;var hud=Json(owner.BattleHud);
            Reject(owner,s=>s.Map=0);Reject(owner,s=>s.Battle!.SkillVisuals![at]=live.SkillVisuals[at] with{EnemyIdentity=7});Reject(owner,s=>s.Battle!.SkillVisuals![at]=live.SkillVisuals[at] with{Context=prior.Context^64});
            for(var frame=0;frame<p.Frames;frame++)
            {
                var saved=owner.Save();var pixels=PcBattleRenderer.Render(owner,includeTerrain:true);Check(Hash(pixels)==hashes[frame].GetString(),$"Grouped source raster phase{c.GetProperty("GroupPhase").GetInt32()}/slot{formation}/result{result}/frame{frame}");rasters++;
                Check(owner.Save()==saved&&Json(owner.BattleHud)==hud,"Grouped rendering and HUD are read-only");playback.Synchronize(owner);var end=(frame+1)*PcAudioBank.SampleRate/60;var block=new short[(end-sample)*2];mixer.Mix(block);Check(block.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(sample*2,block.Length)),"Exact finite grouped sound matches source movie clock");sample=end;pcmBlocks++;
                if(frame==0||frame==p.Frames/2||frame==p.Frames-1)
                {
                    var restored=PcSession.Restore(content,saved);Check(PcBattleRenderer.Render(restored,includeTerrain:true).SequenceEqual(pixels),"Saved grouped picture restore");var restoredMixer=new PcAudioMixer(audio){Volume=1};new PcBattleAudioPlayback(audio,restoredMixer).Synchronize(restored);var block2=new short[128];restoredMixer.Mix(block2);Check(block2.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(frame*PcAudioBank.SampleRate/60*2,block2.Length)),"Saved grouped sound seeks exact offset");Step(owner,g=>{g.TickMotionAudioRelease();g.TickBattlePresentation();});
                }
                else{owner.TickMotionAudioRelease();owner.TickBattlePresentation();}
            }
            Check(!owner.BattlePresentationActive&&live.EventCursor==at+1,"Actual grouped source movie ends once without advancing another contact");
            playback.Synchronize(owner);var audibleTail=audio.Clip(cue).Samples.Skip(sample*2).Any(s=>s!=0);Check(!audibleTail||owner.MotionAudioReleaseCue==cue,"Audible grouped postmovie release has the one shared saved owner");
            var releaseTicks=0;
            while(sample<audio.Clip(cue).Frames)
            {
                Check(releaseTicks++<200,"Bounded finite group release");var end=Math.Min(audio.Clip(cue).Frames,(p.Frames+releaseTicks)*PcAudioBank.SampleRate/60);var block=new short[(end-sample)*2];mixer.Mix(block);Check(block.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(sample*2,block.Length)),"Native live voice retains the exact PCM release without restart");sample=end;pcmBlocks++;
                if(owner.MotionAudioReleaseCue is not null)
                {
                    var saved=owner.Save();var restored=PcSession.Restore(content,saved);Check(restored.Save()==saved,"Canonical audible release save");var rm=new PcAudioMixer(audio){Volume=1};new PcBattleAudioPlayback(audio,rm).Synchronize(restored);var seek=owner.MotionAudioReleasePosition!.Value;var block2=new short[Math.Min(128,(audio.Clip(cue).Frames-seek)*2)];rm.Mix(block2);Check(block2.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(seek*2,block2.Length)),"Saved grouped release restores absolute phrase offset");Step(owner,g=>g.TickMotionAudioRelease());releases++;
                }
                playback.Synchronize(owner);
            }
            while(owner.MotionAudioReleaseCue is not null){Check(releaseTicks++<210,"Shared release retires after finite PCM end");owner.TickMotionAudioRelease();}
            Check(owner.State.Party[2].Ki==ki-cost&&Json(owner.State.Inventory)==stock,"Visual result/cue tests do not spend another card, Ki or item");
            paths.Add(new{Phase=c.GetProperty("GroupPhase").GetInt32(),Formation=formation,Result=result,Frames=p.Frames,FiniteCue=cue,AudiblePostMovieRelease=audibleTail,DeclaredVisualResultOnly=true});
        }
        Check(Hash(File.ReadAllBytes(fixture))==input.PacketHash&&Hash(File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(fixture))!,"before.pcsave.json")))==Hash(input.Before),"Retained public fixture remains read-only");
        return new{Passed=true,Checks=checks,SavedFutures=futures,SourceRasters=rasters,PcmBlocks=pcmBlocks,ReleaseFutures=releases,WrongOwnerAndAudioRefusals=refusals,ActualPublicCastContacts=5,SourceCases=30,VisualResultFixtures=paths,Map=5,Encounter=19,Actor=10,CasterName=content.Data.Actor(10).Name,Action=18,OneKiDebit=true,NoExtraHeaderAnimation=true,OtherGroupsQualified=false,OtherCastersQualified=false,AssistedComponent=true,OriginalCpuExecuted=false,RuntimeRomRequired=false,GameWindowOpened=false,AudioDeviceOpened=false,PlayerFilesTouched=false,EarnedCampaignCheckpoint=false,CampaignComplete=false};
    }
}
