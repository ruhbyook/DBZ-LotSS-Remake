using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcSelectedBeamPlaybackChecks
{
    internal static object Run(PcContent content,string configuration)
    {
        static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        static string FileHash(string path){using var stream=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(stream));}
        using var configDocument=JsonDocument.Parse(File.ReadAllBytes(configuration));var config=configDocument.RootElement;
        var checks=0;var futures=0;var renders=0;var seeks=0;var refusals=0;var eventsDrained=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        byte[] Pinned(string name)
        {var bytes=File.ReadAllBytes(config.GetProperty(name).GetString()!);Check(Hash(bytes)==config.GetProperty(name+"Sha256").GetString(),"Exact pinned "+name);return bytes;}
        var indexed = new PcIndexedSkillPlaybackEvidence(content, config, Check);
        var packetBytes=Pinned("NativeContext");using var packet=JsonDocument.Parse(packetBytes);var input=packet.RootElement;
        var sourceBytes=Pinned("SourceProof");using var source=JsonDocument.Parse(sourceBytes);var proof=source.RootElement;
        var componentBytes=Pinned("ActualComponentManifest");using var components=JsonDocument.Parse(componentBytes);var component=components.RootElement;
        var nativeBytes=Pinned("ComponentNativeProof");using var native=JsonDocument.Parse(nativeBytes);var nativeProof=native.RootElement;
        var publicationBytes=Pinned("OwnerManifest");using var publicationDocument=JsonDocument.Parse(publicationBytes);var publication=publicationDocument.RootElement;
        var aliasBytes=Pinned("AliasManifest");using var aliasDocument=JsonDocument.Parse(aliasBytes);var aliases=aliasDocument.RootElement;
        Check(FileHash(config.GetProperty("ParentContent").GetString()!)==config.GetProperty("ParentContentSha256").GetString(),"Exact pinned parent archive");
        Check(FileHash(config.GetProperty("Audio").GetString()!)==config.GetProperty("AudioSha256").GetString(),"Exact pinned audio archive");
        var audio=new PcAudioBank(config.GetProperty("Audio").GetString()!);
        var beforePath=input.GetProperty("NativeCheckpoint").GetString()!;var beforeBytes=File.ReadAllBytes(beforePath);var before=System.Text.Encoding.UTF8.GetString(beforeBytes);
        var afterPath=input.GetProperty("AfterCheckpoint").GetString()!;var afterBytes=File.ReadAllBytes(afterPath);
        Check(Hash(beforeBytes)==input.GetProperty("NativeCheckpointSha256").GetString()&&Hash(afterBytes)==input.GetProperty("AfterCheckpointSha256").GetString(),"Immutable actual public beam before/after checkpoints");
        Check(input.GetProperty("Actor").GetInt32()==61&&input.GetProperty("Action").GetInt32()==7&&input.GetProperty("SelectedEnemyIdentity").GetInt32()==38&&
            input.GetProperty("SelectedEnemyIndex").GetInt32()==1&&input.GetProperty("SourceSelectionFinish").GetBoolean(),"Actual Piccolo61 selected raw7 source setup against physical Lu38 slot1");
        Check(proof.GetProperty("Passed").GetBoolean()&&!proof.GetProperty("OriginalCpuExecuted").GetBoolean()&&proof.GetProperty("NativeLibraryCalls").GetInt32()==0&&
            proof.GetProperty("NativeContextSha256").GetString()==Hash(packetBytes)&&proof.GetProperty("NativeCheckpointSha256").GetString()==Hash(beforeBytes),"Independent actual source proof belongs to this packet and checkpoint");
        var row=proof.GetProperty("Cases").EnumerateArray().Single(r=>r.GetProperty("Action").GetInt32()==7&&r.GetProperty("Target").GetInt32()==38&&
            r.GetProperty("RawHits").GetInt32()==1&&r.GetProperty("Rank").GetInt32()==2&&r.GetProperty("Modifier").GetInt32()==1);
        var hashes=row.GetProperty("FrameHashes").EnumerateArray().Select(h=>h.GetString()).ToArray();
        Check(hashes.Length==543&&row.GetProperty("Frames").GetInt32()==543,"Exact source actual-profile frame clock");
        Check(component.GetProperty("Passed").GetBoolean()&&component.GetProperty("Contexts").GetArrayLength()==1&&nativeProof.GetProperty("Passed").GetBoolean()&&
            nativeProof.GetProperty("NativeContextSha256").GetString()==Hash(packetBytes)&&nativeProof.GetProperty("SourceProofSha256").GetString()==Hash(sourceBytes)&&
            nativeProof.GetProperty("StrictNativeSourceFrames").GetInt32()==543&&nativeProof.GetProperty("IsolatedBodyRgbaComparisons").GetInt32()==1086&&
            nativeProof.GetProperty("SourcePoseOffsetComparisons").GetInt32()==1086,"Pinned complete native component/body/offset proof covers all543 frames");
        var binding=component.GetProperty("Contexts")[0];var clipIndex=binding.GetProperty("NativeClip").GetInt32();
        Check(binding.GetProperty("Action").GetInt32()==7&&binding.GetProperty("SourceProofSha256").GetString()==Hash(sourceBytes)&&
            binding.GetProperty("FrameHashes").EnumerateArray().Select(h=>h.GetString()).SequenceEqual(hashes),"Published component retains the exact full independent source frame sequence");
        using var finalComponents=JsonDocument.Parse(Pinned("CurrentComponentManifest"));var finalComponent=finalComponents.RootElement;
        var retainedActualBinding=finalComponent.GetProperty("Contexts").EnumerateArray().Single(c=>c.GetProperty("Action").GetInt32()==7&&c.GetProperty("Hits").GetInt32()==1&&c.GetProperty("Rank").GetInt32()==2&&c.GetProperty("Modifier").GetInt32()==1);
        Check(finalComponent.GetProperty("Passed").GetBoolean()&&retainedActualBinding.GetProperty("Actor").GetInt32()==61&&retainedActualBinding.GetProperty("Target").GetInt32()==38&&
            retainedActualBinding.GetProperty("NativeClip").GetInt32()==clipIndex&&retainedActualBinding.GetProperty("FrameHashes").EnumerateArray().Select(h=>h.GetString()).SequenceEqual(hashes),
            "Final source basis retains the already fully qualified actual profile at its exact clip index");
        Check(publication.GetProperty("Passed").GetBoolean()&&publication.GetProperty("ParentSha256").GetString()==finalComponent.GetProperty("ContentSha256").GetString()&&
            publication.GetProperty("Existing17PriorityPreserved").GetBoolean()&&publication.GetProperty("ExistingTracksUnchanged").GetBoolean()&&
            publication.GetProperty("AllImageAndAnimationEntriesUnchanged").GetBoolean()&&publication.GetProperty("BodyPairKeysAdded").GetInt32()==0&&
            publication.GetProperty("VenueKeysAdded").GetInt32()==0,"Raw7 owner publication changes data selection while retaining existing assets/owners");
        const string ownerSuffix=".ordinary-barrage-tracks.json";var ownerPath=config.GetProperty("OwnerManifest").GetString()!;
        Check(ownerPath.EndsWith(ownerSuffix,StringComparison.Ordinal),"Original owner publication sidecar");
        var publishedContent=ownerPath[..^ownerSuffix.Length];
        Check(Hash(File.ReadAllBytes(publishedContent))==publication.GetProperty("ContentSha256").GetString(),"Original seventeen-profile owner archive retains its publication hash");
        const string aliasSuffix=".ordinary-barrage-aliases.json";var aliasPath=config.GetProperty("AliasManifest").GetString()!;
        Check(aliasPath.EndsWith(aliasSuffix,StringComparison.Ordinal),"Original raw7 alias publisher sidecar");
        var aliasContent=aliasPath[..^aliasSuffix.Length];
        Check(aliases.GetProperty("Passed").GetBoolean()&&aliases.GetProperty("ParentSha256").GetString()==publication.GetProperty("ContentSha256").GetString()&&
            aliases.GetProperty("BasisProofSha256").GetString()==Hash(publicationBytes)&&aliases.GetProperty("ExistingTrackPrefixUnchanged").GetBoolean()&&
            aliases.GetProperty("AllImageAnimationAudioEntriesUnchanged").GetBoolean()&&aliases.GetProperty("BasisProfilesVerified").GetInt32()==17&&
            aliases.GetProperty("NewTracks").GetInt32()==68&&aliases.GetProperty("CanonicalProfiles").GetInt32()==85&&aliases.GetProperty("Action").GetInt32()==7&&
            aliases.GetProperty("Flags").GetInt32()==1&&aliases.GetProperty("Palette").GetInt32()==2&&aliases.GetProperty("NewClips").GetInt32()==0&&
            aliases.GetProperty("NewImages").GetInt32()==0&&aliases.GetProperty("NewCueKeys").GetInt32()==0&&aliases.GetProperty("FramesRerendered").GetInt32()==0,
            "Exact seventeen-to-eighty-five data-only alias publication preserves the qualified owner and every asset entry");
        Check(Hash(File.ReadAllBytes(aliases.GetProperty("ProofReceipt").GetString()!))==aliases.GetProperty("ProofReceiptSha256").GetString(),"Alias receipt retains its exact independently qualified source/primary proof");
        byte[] GameJson(string path)
        {using var archive=ZipFile.OpenRead(path);using var stream=archive.GetEntry("game.json")!.Open();using var bytes=new MemoryStream();stream.CopyTo(bytes);return bytes.ToArray();}
        var ownerGameJson=GameJson(publishedContent);var aliasGameJson=GameJson(aliasContent);
        Check(content.Data.PreviousContentIdentities.Contains(Hash(aliasGameJson))&&Hash(File.ReadAllBytes(aliasContent))==aliases.GetProperty("ContentSha256").GetString(),"The indexed content retains the exact historical85-selector alias archive");
        var ownerData=JsonSerializer.Deserialize<PcGameData>(ownerGameJson)??throw new InvalidDataException("Missing qualified owner metadata.");var ownerBank=ownerData.BattleArtwork!.Skills!;
        var aliasData=JsonSerializer.Deserialize<PcGameData>(aliasGameJson)!;
        var finalBank=aliasData.BattleArtwork!.Skills!;
        Check(ownerBank.Tracks.SequenceEqual(finalBank.Tracks.Take(ownerBank.Tracks.Length))&&finalBank.Tracks.Length==ownerBank.Tracks.Length+68&&
            ownerBank.BinaryBank!.Sha256==finalBank.BinaryBank!.Sha256&&ownerData.ImageMasks!.Sha256==aliasData.ImageMasks!.Sha256&&
            ownerData.Images.Count==aliasData.Images.Count&&JsonSerializer.Serialize(ownerBank.BinaryBank.Audio)==JsonSerializer.Serialize(finalBank.BinaryBank.Audio),
            "All existing selectors, clip payload, image masks and finite clocks remain exact at the alias boundary");
        string AliasDomain(byte[] json)
        {
            var node=JsonNode.Parse(json) as JsonObject??throw new InvalidDataException("Missing alias content object.");node.Remove("PreviousContentIdentities");
            var skills=node["BattleArtwork"]?["Skills"] as JsonObject??throw new InvalidDataException("Missing alias skills object.");skills.Remove("Tracks");return node.ToJsonString();
        }
        Check(AliasDomain(ownerGameJson)==AliasDomain(aliasGameJson)&&content.Data.PreviousContentIdentities.Contains(Hash(ownerGameJson))&&
            ownerData.PreviousContentIdentities.All(content.Data.PreviousContentIdentities.Contains),"Alias publication changes only selector data and adds native ancestry");
        var oldRaw3=ownerBank.Tracks.Where(t=>t.Scene==20&&t.Action==3).ToArray();
        Check(oldRaw3.Length==122&&oldRaw3.SequenceEqual(finalBank.Tracks.Where(t=>t.Scene==20&&t.Action==3)),"All122 established raw3 selectors retain their exact original order and clip selection");
        var basis=ownerBank.Tracks.Where(t=>t.Scene==20&&t.Action==7).ToArray();var finalRaw7=finalBank.Tracks.Where(t=>t.Scene==20&&t.Action==7).ToArray();
        Check(basis.Length==17&&finalRaw7.Length==85&&finalRaw7.All(t=>t.Actor==0&&t.Target is null&&!t.Enemy&&!t.Air&&t.Flags==1&&PcOrdinaryBarrageContext.Palette(t.Context)==2),
            "Final raw7 selectors retain the same normal ground flag1/palette2/side class");
        var expectedKeys=new HashSet<int>();
        for(var hits=1;hits<=4;hits++)for(var rank=0;rank<=4;rank++)for(var modifier=1;modifier<=4;modifier++)expectedKeys.Add(PcOrdinaryBarrageContext.Create(hits,rank,modifier,2));
        for(var rank=0;rank<=4;rank++)expectedKeys.Add(PcOrdinaryBarrageContext.Create(0,rank,1,2));
        Check(finalRaw7.Select(t=>t.Context).Distinct().Count()==85&&expectedKeys.SetEquals(finalRaw7.Select(t=>t.Context)),"Exact85-key raw hit/rank/modifier domain without broader palette, air or enemy admission");
        foreach(var track in finalRaw7)
        {
            var hits=PcOrdinaryBarrageContext.Hits(track.Context);var rank=PcOrdinaryBarrageContext.RawRank(track.Context);var modifier=PcOrdinaryBarrageContext.Modifier(track.Context);
            var sourceContext=PcOrdinaryBarrageContext.Create(hits==0?0:1,hits==0?0:Math.Min(rank,3),modifier,2);
            var sourceTrack=basis.Single(t=>t.Context==sourceContext);
            Check(track.Clip==sourceTrack.Clip&&track.Result==PcOrdinaryBarrageContext.Result(hits,rank)&&
                publication.GetProperty("CanonicalProfiles").EnumerateArray().Any(p=>p.GetProperty("Action").GetInt32()==7&&p.GetProperty("Context").GetInt32()==sourceTrack.Context&&
                    p.GetProperty("Result").GetInt32()==sourceTrack.Result&&p.GetProperty("Clip").GetInt32()==sourceTrack.Clip),"Every raw7 key selects its exact qualified seventeen-profile basis clip");
            if(rank==4)
            {
                var companion=finalRaw7.Single(t=>t.Context==PcOrdinaryBarrageContext.Create(hits,3,modifier,2));
                Check(companion.Action==7&&companion.Clip==track.Clip&&companion.Result==PcOrdinaryBarrageContext.Result(hits,3)&&
                    (hits!=0||track.Result==0&&companion.Result==0),"Same-action raw-rank4 companion retains exact clip and miss-kind0 semantics");
            }
        }
        var aliasRows=aliases.GetProperty("Aliases").EnumerateArray().ToArray();var added=finalBank.Tracks.Skip(ownerBank.Tracks.Length).ToArray();
        Check(aliasRows.Length==68&&added.Length==68,"Alias receipt covers each appended selector exactly once");
        for(var i=0;i<added.Length;i++)
        {
            var track=added[i];var alias=aliasRows[i];var sourceTrack=finalRaw7.Single(t=>t.Context==alias.GetProperty("SourceContext").GetInt32());
            Check(alias.GetProperty("Action").GetInt32()==7&&alias.GetProperty("Flags").GetInt32()==1&&alias.GetProperty("Palette").GetInt32()==2&&alias.GetProperty("SameClip").GetBoolean()&&
                alias.GetProperty("Context").GetInt32()==track.Context&&alias.GetProperty("Result").GetInt32()==track.Result&&alias.GetProperty("Clip").GetInt32()==track.Clip&&sourceTrack.Clip==track.Clip&&
                alias.GetProperty("RawHits").GetInt32()==PcOrdinaryBarrageContext.Hits(track.Context)&&alias.GetProperty("RawRank").GetInt32()==PcOrdinaryBarrageContext.RawRank(track.Context),
                "Each alias receipt row matches its exact appended selector and same-clip source");
        }
        var originalFinalTracks=content.Data.BattleArtwork!.Skills!.Tracks;
        try
        {
            var missRank3=finalRaw7.Single(t=>t.Context==PcOrdinaryBarrageContext.Create(0,3,1,2));
            content.Data.BattleArtwork!.Skills!.Tracks=originalFinalTracks.Where(t=>t!=missRank3).Append(missRank3 with{Action=3}).ToArray();
            var refused=false;try{PcOrdinaryBarrageContext.Validate(content.Data);}catch(InvalidDataException){refused=true;}
            Check(refused,"A raw3 miss-kind0 track cannot satisfy raw7's required rank4 companion");
        }
        finally{content.Data.BattleArtwork!.Skills!.Tracks=originalFinalTracks;}
        PcOrdinaryBarrageContext.Validate(content.Data);PcOrdinaryBarrageAudio.ValidateBank(content.Data,audio);
        const int rawContext=1105;const string cue="battle-motion-F8E728F6CD67DCD04E5A7DD38D8218555E69ED2190813A3958A7C22D35018A8A";
        var bank=content.Data.BattleArtwork!.Skills!;var found=bank.Find(61,7,false,false,1,3,rawContext,20,38);
        Check(found==clipIndex&&bank.Tracks.Any(t=>t.Scene==20&&t.Actor==0&&t.Target is null&&t.Action==7&&t.Context==rawContext&&t.Clip==clipIndex),"Shared raw7/P2 class track selects actual historical bodies without pair/venue keys");
        var clip=bank.Clips[clipIndex];var phrase=audio.Clip(cue);
        const string componentSuffix=".ordinary-barrage.json";var actualComponentPath=config.GetProperty("ActualComponentManifest").GetString()!;
        Check(actualComponentPath.EndsWith(componentSuffix,StringComparison.Ordinal),"Original actual-component sidecar path");
        var actualArchive=actualComponentPath[..^componentSuffix.Length];
        var actualPrefixProof=VerifyActualPrefix(content,actualArchive,indexed.ContentPath,component.GetProperty("ContentSha256").GetString()!,clipIndex,Check);
        Check(PcBattleAudioPlayback.Key(clip.Motion)==cue&&clip.Motion.Frames.Length==543&&phrase.Frames==296000&&phrase.LoopStart is null&&
            PcMotionAudioReleaseData.Release(clip.Motion) is{PcmFrames:296000,NonzeroEnd:281884}&&!PcMotionAudioReleaseData.HasAudibleRelease(clip.Motion),"Reused qualified finite cue has the actual543-frame clock and quiet padding");
        var pcmBytes=new byte[phrase.Samples.Length*2];for(var i=0;i<phrase.Samples.Length;i++)BinaryPrimitives.WriteInt16LittleEndian(pcmBytes.AsSpan(i*2),phrase.Samples[i]);
        Check(Hash(pcmBytes)=="CF631BDB462C65946EC8D1AA15F5A5C23A6492C9AEEF3E24D669B894C41E2ACC","Exact independently measured14416 source PCM is retained byte for byte");
        string Domain(PcSession session,bool display=false)
        {
            var root=JsonNode.Parse(session.Save())!.AsObject();root.Remove("Content");
            if(root["Battle"] is JsonObject battle)
            {
                if(battle["SkillVisuals"] is JsonObject visuals)
                {foreach(var key in visuals.Where(v=>v.Value?["Scene"]?.GetValue<int>()==20&&v.Value?["Action"]?.GetValue<int>()==7).Select(v=>v.Key).ToArray())visuals.Remove(key);if(visuals.Count==0)battle.Remove("SkillVisuals");}
                if(display){battle.Remove("Presentation");battle.Remove("Hud");battle["EventCursor"]=0;}
            }
            return root.ToJsonString();
        }
        void Canonical(PcSession session)
        {var save=session.Save();Check(PcSession.Restore(content,save).Save()==save,"Canonical connected raw7 save");}
        void Step(PcSession session,Action<PcSession> action)
        {var save=session.Save();var loaded=PcSession.Restore(content,save);Check(loaded.Save()==save,"Canonical public predecessor");action(session);action(loaded);Check(session.Save()==loaded.Save(),"Exact public saved future");Canonical(session);futures++;}
        void Reject(PcSession session,string label,Action<PcSave> edit)
        {var state=JsonSerializer.Deserialize<PcSave>(session.Save())!;edit(state);var refused=false;try{PcSession.Restore(content,JsonSerializer.Serialize(state));}catch(InvalidDataException){refused=true;}Check(refused,"Malformed raw7 owner rejected: "+label);refusals++;}
        void Drain(PcSession session)
        {var count=0;while(session.State.Battle is{} b&&b.EventCursor<b.Events.Count){Check(!session.BattlePresentationActive&&count++<200,"Bounded remaining event drain");session.AdvanceEvent();eventsDrained++;}}
        short[] Samples(int position,int count)
        {var result=new short[count*2];var take=Math.Min(count,Math.Max(0,phrase.Frames-position));phrase.Samples.AsSpan(position*2,take*2).CopyTo(result);return result;}
        using var parent=new PcContent(config.GetProperty("ParentContent").GetString()!);
        var expectedBefore=JsonSerializer.Deserialize<PcSave>(beforeBytes)??throw new InvalidDataException("Missing original before-state.");
        var expectedRound=JsonSerializer.Deserialize<PcSave>(afterBytes)??throw new InvalidDataException("Missing original actual round.");
        var game=PcSession.Restore(content,before);var control=PcSession.Restore(parent,before);
        Check(game.State is{Map:22,X:2240,Y:1256,Flying:false,TestAssisted:true,Battle.Encounter:68}&&game.State.Party is{Count:1}&&
            game.State.Party[0] is{Id:61,Level:37,Ki:143},"Exact retained actual public fixture with no further assistance");
        Check(game.AvailableSkills(0,0).Contains(1)&&game.BattleOrderTargets(0,0,1).Contains(1)&&game.SkillCost(0,0,1)==4,"Public normal menu admits the original raw7 order");
        PcOrder[] orders=[new(0,0,1,1)];control.CommitRound(orders);Step(game,s=>s.CommitRound(orders));
        Check(Domain(game)==Domain(control)&&Domain(control)==Domain(PcSession.Restore(parent,System.Text.Encoding.UTF8.GetString(afterBytes))),"Actual HP/Ki/cards/status/economy/RNG exactly equal unmarked parent and original committed outcome");
        var battle=game.State.Battle!;var eventIndex=input.GetProperty("ActualEventIndex").GetInt32();
        Check(battle.Events[eventIndex] is{Actor:0,Target:1,EnemyActor:false,Action:7,Kind:PcBattleEventKind.Damage,Damage:423,Missed:false,Ko:false},"Same actual chosen contact and damage423");
        while(battle.EventCursor<eventIndex){Step(game,s=>s.AdvanceEvent());control.AdvanceEvent();}
        var visual=battle.SkillVisuals![eventIndex];
        Check(visual is{Scene:20,Action:7,Result:3,Context:1105,PlayerIdentity:61,EnemyIdentity:38,Flags:1,Air:false},"Recorder owns event-local full-rank/P2 metadata and exact historical slot1 roles");
        Reject(game,"future owner without HUD",s=>s.Battle!.Hud=null);
        Reject(game,"action mismatch",s=>s.Battle!.SkillVisuals![eventIndex]=visual with{Action=3});
        Reject(game,"raw7 with P0",s=>s.Battle!.SkillVisuals![eventIndex]=visual with{Context=81});
        Reject(game,"invalid rank5",s=>s.Battle!.SkillVisuals![eventIndex]=visual with{Context=(rawContext&~56)|(5<<3)});
        Reject(game,"wrong historical target",s=>s.Battle!.SkillVisuals![eventIndex]=visual with{EnemyIdentity=25});
        Reject(game,"opposing roles",s=>s.Battle!.Events[eventIndex]=s.Battle.Events[eventIndex] with{EnemyActor=true});
        Reject(game,"air",s=>s.Battle!.SkillVisuals![eventIndex]=visual with{Air=true});
        Reject(game,"guarded target family19",s=>{s.Battle!.SkillVisuals![eventIndex]=visual with{EnemyIdentity=41};var hud=s.Battle.Hud!.Frames[eventIndex];hud.Enemies[1]=hud.Enemies[1] with{Id=41};});
        var fixedGameplay=Domain(game,true);var fixedHud=JsonSerializer.Serialize(game.BattleHud);
        var expectedHud=expectedRound.Battle!.Hud!.Frames[eventIndex];var expectedAfterBeamHud=expectedRound.Battle.Hud.Frames[eventIndex+1];
        var expectedFollowUp=expectedRound.Battle.Events[eventIndex+1];
        Check(expectedFollowUp is{Kind:PcBattleEventKind.FollowUp,Actor:0,EnemyActor:false,Target:1,Action:0,Damage:412}&&
            expectedHud.Party[0].Ki==expectedBefore.Party[0].Ki&&expectedHud.Enemies[1].Hp==60000&&
            expectedAfterBeamHud.Party[0].Ki==143&&expectedAfterBeamHud.Enemies[1].Hp==59577&&
            expectedRound.Party[0].Ki==expectedBefore.Party[0].Ki-4&&expectedRound.Battle.Enemies[1].Hp==60000-423-412,
            "Immutable actual round distinguishes beam423, later physical follow-up412 and the four-Ki completion");
        var hudWitness=new{ExpectedPre=expectedHud,ActualPre=game.BattleHud,ExpectedPostBeam=expectedAfterBeamHud,
            ExpectedResolved=new{expectedRound.Party[0].Ki,TargetHp=expectedRound.Battle.Enemies[1].Hp},ActualResolved=new{game.State.Party[0].Ki,TargetHp=battle.Enemies[1].Hp}};
        Check(JsonSerializer.Serialize(game.BattleHud)==JsonSerializer.Serialize(expectedHud)&&game.State.Party[0].Ki==expectedRound.Party[0].Ki&&
            battle.Enemies[1].Hp==expectedRound.Battle.Enemies[1].Hp,"Historical HUD and complete resolved round match the immutable actual fixture: "+JsonSerializer.Serialize(hudWitness));
        var pendingClockSave=game.Save();
        var clockPairs=PcSkillPaletteClockPairChecks.Run(content,pendingClockSave,eventIndex,clipIndex,0);
        var phase4F=(int)(game.State.Ticks&7);var phase51=game.FrameCounter&255;
        var correctedRow=indexed.SourceCase(61,7,1,2,1,phase4F,phase51,Hash(packetBytes));
        hashes=correctedRow.GetProperty("FrameHashes").Deserialize<string[]>()!;
        Step(game,s=>s.BeginBattlePresentation());var movieStart=game.Save();
        PcIndexedSkillPlaybackEvidence.VerifyCapturedPhases(game,Check);
        Check(battle.Presentation is{Event:var currentEvent,SkillClip:var currentClip,MotionClip:null,Frame:0,Frames:543,PlayerIdentity:61,EnemyIdentity:38,EnemyAttacks:false}&&currentEvent==eventIndex&&currentClip==clipIndex,
            "Public selected raw7 begins the qualified reusable component owner");
        Check(visual.PlayerPalettePulse==0&&visual.EnemyPalettePulse==0&&battle.Presentation!.PalettePhase==phase4F&&battle.Presentation.EffectPalettePhase==phase51,"Normal raw7 captures both indexed clocks while body pulse metadata remains zero");
        var normalShape=JsonNode.Parse(movieStart)!["Battle"]!;
        Check(normalShape["Presentation"]!["PalettePhase"]!.GetValue<int>()==phase4F&&
            !normalShape["SkillVisuals"]![eventIndex.ToString()]!.AsObject().ContainsKey("PlayerPalettePulse")&&
            !normalShape["SkillVisuals"]![eventIndex.ToString()]!.AsObject().ContainsKey("EnemyPalettePulse"),"Default body pulse fields remain omitted alongside explicit indexed entry clocks");
        Reject(game,"missing indexed geometry phase",s=>s.Battle!.Presentation!.PalettePhase=null);
        Reject(game,"negative indexed geometry phase",s=>s.Battle!.Presentation!.PalettePhase=-1);
        Reject(game,"indexed geometry phase8",s=>s.Battle!.Presentation!.PalettePhase=8);
        Reject(game,"negative indexed effect phase",s=>s.Battle!.Presentation!.EffectPalettePhase=-1);
        Reject(game,"indexed effect phase256",s=>s.Battle!.Presentation!.EffectPalettePhase=256);
        Reject(game,"orphan indexed effect phase",s=>s.Battle!.Presentation!.SkillClip=null);
        Reject(game,"active owner without HUD",s=>s.Battle!.Hud=null);
        Reject(game,"wrong movie clip",s=>s.Battle!.Presentation!.SkillClip=0);
        Reject(game,"reversed movie roles",s=>s.Battle!.Presentation!.EnemyAttacks=true);
        Reject(game,"shortened movie",s=>s.Battle!.Presentation!.Frames=542);
        Reject(game,"silent movie with audible release",s=>s.MotionAudioRelease=new(){Clip=clipIndex,Frame=543});
        var boundaries=clip.Motion.Cues.Select(c=>c.Frame).Concat(Enumerable.Range(0,16)).Concat(new[]{271,542}).Where(f=>f>=0&&f<543).ToHashSet();
        var resetControl=PcSession.Restore(content,movieStart);PcBattleCompletionClockControl.Apply(resetControl);
        var resetGameplay=Domain(resetControl,true);
        var movieMixer=new PcAudioMixer(audio){Volume=1};var movieAudio=new PcBattleAudioPlayback(audio,movieMixer);
        for(var frame=0;frame<543;frame++)
        {
            Check(battle.Presentation!.Frame==frame,"Exact public raw7 movie clock");
            if(boundaries.Contains(frame))
            {
                PcIndexedSkillPlaybackEvidence.VerifyPicture(game,correctedRow,frame,Check);
                PcIndexedSkillPlaybackEvidence.VerifyLegacy(game,frame,Check);
                var save=game.Save();var pixels=PcBattleRenderer.Render(game);renders++;
                Check(Hash(pixels)==hashes[frame]&&pixels.AsSpan(127*256*4,256*4).IndexOfAnyExcept((byte)0)<0&&game.Save()==save,"Representative public full-source RGBA, read-only render and source HUD-row boundary");
                var loaded=PcSession.Restore(content,save);
                Check(loaded.Save()==save&&PcBattleRenderer.Render(loaded).SequenceEqual(pixels)&&JsonSerializer.Serialize(loaded.BattleHud)==fixedHud,"Exact saved raw7 picture and historical HUD");
                var resumeMixer=new PcAudioMixer(audio){Volume=1};var resumeAudio=new PcBattleAudioPlayback(audio,resumeMixer);resumeAudio.Synchronize(loaded);resumeAudio.Synchronize(loaded);
                var samples=new short[2048];resumeMixer.Mix(samples);var position=frame*PcAudioBank.SampleRate/60;
                Check(resumeAudio.ActiveCue==cue&&resumeMixer.EffectVoices==1&&samples.SequenceEqual(Samples(position,1024)),"Finite PCM saved seek resumes once at exact public frame offset");seeks++;
                Step(game,s=>s.TickBattlePresentation());
            }
            else game.TickBattlePresentation();
            Check(Domain(game,true)==(game.BattlePresentationActive?fixedGameplay:resetGameplay),"Presentation retains all resources/RNG and the exact completion clock transition");
            if(game.BattlePresentationActive)Check(JsonSerializer.Serialize(game.BattleHud)==fixedHud,"Movie retains fixed pre-contact historical HUD");
        }
        Check(!game.BattlePresentationActive&&battle.EventCursor==eventIndex+1&&game.State.MotionAudioRelease is null,"Natural543 completion consumes one event without an audible release");Canonical(game);
        PcBattleCompletionClockControl.Apply(control);
        Check(JsonSerializer.Serialize(game.BattleHud)==JsonSerializer.Serialize(expectedAfterBeamHud)&&battle.Events[battle.EventCursor]==expectedFollowUp,
            "Beam completion exposes the real pre-follow-up HUD before the final Ki debit");
        Step(game,s=>Check(s.AdvanceEvent()==expectedFollowUp,"Public next event is the original physical follow-up412"));
        Check(JsonSerializer.Serialize(game.BattleHud)==JsonSerializer.Serialize(expectedRound.Battle.Hud.Frames[eventIndex+2])&&
            game.BattleHud.Party[0].Ki==139&&game.BattleHud.Enemies[1].Hp==59165,"Physical follow-up completion exposes original finalHP59165 andKi139");
        var seekState=PcSession.Restore(content,movieStart);
        movieAudio.Synchronize(seekState);movieAudio.Synchronize(seekState);
        var completeSamples=new short[phrase.Samples.Length];movieMixer.Mix(completeSamples);
        Check(movieAudio.ActiveCue==cue&&completeSamples.SequenceEqual(phrase.Samples)&&movieMixer.EffectVoices==0,"Finite public cue plays its complete measured phrase once and naturally retires");
        var padding=phrase.Samples.Skip(543*PcAudioBank.SampleRate/60*2).ToArray();
        Check(padding.Length==6400*2&&padding.All(v=>v==0),"Exact6400-sample quiet padding remains in the retained source PCM");
        var finishedMixer=new PcAudioMixer(audio){Volume=1};var finishedAudio=new PcBattleAudioPlayback(audio,finishedMixer);finishedAudio.Synchronize(PcSession.Restore(content,game.Save()));var silence=new short[2048];finishedMixer.Mix(silence);
        Check(finishedAudio.ActiveCue is null&&finishedMixer.EffectVoices==0&&silence.All(v=>v==0),"Saved completed raw7 movie cannot restart its finite cue");
        Drain(game);Drain(control);Check(battle.Hud is null&&battle.EventCursor==battle.Events.Count,"Natural retired-HUD boundary");Canonical(game);
        Check(Domain(game)==Domain(control),"Complete event drain preserves original gameplay");
        game=PcSession.Restore(content,game.Save());var player=game.PlanningPlayers.First();
        var card=Enumerable.Range(0,game.State.Hand.Count).First(c=>game.AvailableSkills(player,c).Contains(0)&&game.BattleOrderTargets(player,c,0).Count>0);
        var target=game.BattleOrderTargets(player,card,0).First();PcOrder[] next=[new(player,card,0,target)];
        control.CommitRound(next);Step(game,s=>s.CommitRound(next));Check(Domain(game)==Domain(control),"Following legal normal combat round matches unmarked parent");
        Drain(game);Drain(control);Canonical(game);Check(Domain(game)==Domain(control),"Following normal round drains and saves canonically");
        var fallbackCases=new List<object>();
        Fallback("held-BP-card-caster",s=>
        {
            var slot=s.State.Inventory.FindIndex(i=>i.Id==6);Check(slot>=0&&s.BattleItemTargets(slot).Contains(0),"Actually held BP card is publicly usable on Piccolo");
            s.UseBattleItem(slot,0);Check((s.State.Party[0].ToRecord(s.Data).SlotFlags&32)!=0,"Real public BP card sets the source charged-body bit");
        },1,false);
        Fallback("charged-target",s=>s.State.Battle!.Enemies[1].BodyFlags=(byte)(s.State.Battle.Enemies[1].ToRecord(s.Data).SlotFlags|32),1,true);
        Fallback("favorite-six-caster",s=>s.State.Party[0].BattleFavorite=6,1,true);
        Fallback("favorite-six-target",s=>s.State.Battle!.Enemies[1].BattleFavorite=6,1,true);
        Fallback("air",s=>s.State.Flying=true,1,true);
        Fallback("source-group-marker",s=>s.State.Party[0].BodyFlags=(byte)(s.State.Party[0].ToRecord(s.Data).SlotFlags|16),PcSession.AllBattleTargets,true);
        Fallback("actual-guarded-Jissu-target",_=>{},0,false);
        Check(Hash(File.ReadAllBytes(beforePath))==Hash(beforeBytes)&&Hash(File.ReadAllBytes(afterPath))==Hash(afterBytes)&&Hash(File.ReadAllBytes(config.GetProperty("NativeContext").GetString()!))==Hash(packetBytes),"All retained source fixtures remain read-only");
        return new{Passed=true,Checks=checks,ActualPublicRounds=2,ActualProfile=new{Actor=61,Target=38,TargetIndex=1,Action=7,RawHits=1,RawRank=2,Modifier=1,Context=1105,Damage=423,Frames=543,Clip=clipIndex,Cue=cue},
            NewPublicFramesRendered=renders,PinnedFullComponentFrames=543,PinnedIsolatedBodyComparisons=1086,FinitePcmSavedSeeks=seeks,FullFinitePcmFrames=296000,QuietPaddingFrames=6400,
            SavedFutures=futures,MalformedOwnersRefused=refusals,EventsDrained=eventsDrained,RetiredHudCanonical=true,NextNormalCombatParentEqual=true,AdditionalMainCaseAssistance=false,
            ClockPairComponentChecks=clockPairs,EffectPaletteClock="source0051",GeometryAndBodyClock="source004F",
            SourceEffectEntryAfterHeader=true,PrefixSavedFrames=16,AliasSelectorsVerified=85,QualifiedSourceBasisProfiles=17,OldRaw3SelectorsPreserved=122,AliasDataFramesRerendered=0,AliasManifestSha256=Hash(aliasBytes),
            WrongActionRank4MissCompanionRefused=true,ActualPrefixProof=actualPrefixProof,
            HudExpectationsDerivedFromImmutableRound=true,BeamDamage=423,PhysicalFollowUpDamage=412,FinalTargetHp=59165,
            ExtraDecodedPcContentsForPrefixChecks=0,
            FallbackAdmissionCases=fallbackCases,EnemyRoleAdmission="Opposing-role save refusal plus source recorder side guard; no invented new enemy-Piccolo acquisition.",
            TargetAttributeZeroPreviousKaiokenPulse81PublicRouteQualified=false,
            AssistedRetainedNativeComponent=true,CampaignComplete=false,OriginalCpuExecuted=false};

        void Fallback(string label,Action<PcSession> arrange,int chosen,bool cloneOnlyFlags)
        {
            var session=PcSession.Restore(content,before);var old=PcSession.Restore(parent,before);
            arrange(session);arrange(old);Canonical(session);
            Check(session.AvailableSkills(0,0).Contains(1)&&session.BattleOrderTargets(0,0,1).Contains(chosen),"Fallback admission retains the legal public order: "+label);
            var admitted=label is "held-BP-card-caster" or "charged-target";
            var expectedLeft=label=="held-BP-card-caster"?(byte)3:(byte)0;var expectedRight=label=="charged-target"?(byte)2:(byte)0;
            IReadOnlyList<PcKiContactTrace>? traced=null;
            PcOrder[] selected=[new(0,0,1,chosen)];old.CommitRound(selected);
            if(admitted)Step(session,s=>{var observed=s.CommitRoundWithKiTrace(selected);if(ReferenceEquals(s,session))traced=observed;});
            else Step(session,s=>s.CommitRound(selected));
            Check(Domain(session)==Domain(old),"Pulse/fallback admission cannot alter original combat resources: "+label);
            var current=session.State.Battle!;var contacts=current.Events.Select((e,i)=>(e,i)).Where(v=>v.e is{Actor:0,Action:7,EnemyActor:false,Kind:PcBattleEventKind.Damage}).ToArray();
            Check(contacts.Length>0,"Public raw7 contact exists: "+label);
            int? preActorFlags=null,preTargetFlags=null;
            if(admitted)
            {
                Check(traced is{Count:1}&&contacts.All(v=>current.SkillVisuals?.GetValueOrDefault(v.i) is{Scene:20} pulse&&
                    pulse.PlayerPalettePulse==expectedLeft&&pulse.EnemyPalettePulse==expectedRight),"Qualified charged body uses the reusable Scene20 owner with correct saved pulse roles: "+label);
                var prePlayers=JsonSerializer.Deserialize<DbzLotss.RemakeCore.Battle.BattleRecord[]>(traced![0].PlayerRecordsJson!)!;
                var preEnemies=JsonSerializer.Deserialize<DbzLotss.RemakeCore.Battle.BattleRecord[]>(traced[0].EnemyRecordsJson!)!;
                preActorFlags=prePlayers[0].SlotFlags;preTargetFlags=preEnemies[chosen].SlotFlags;
                Check(PcActorPalettePulse.Kind(prePlayers[0].SlotFlags,DbzLotss.RemakeCore.Battle.Power.CardBattlePower.GetOriginalCardAttribute(prePlayers[0].CardId),false)==expectedLeft&&
                    PcActorPalettePulse.Kind(preEnemies[chosen].SlotFlags,DbzLotss.RemakeCore.Battle.Power.CardBattlePower.GetOriginalCardAttribute(preEnemies[chosen].CardId),false)==expectedRight,
                    "Saved pulse kind derives from exact pre-PostDamage selected rows, independently of final target flags: "+label);
            }
            else Check(contacts.All(v=>current.SkillVisuals?.GetValueOrDefault(v.i)?.Scene!=20),"Other unqualified raw7 classes retain their finite fallback: "+label);
            var first=contacts[0].i;while(current.EventCursor<first)session.AdvanceEvent();Step(session,s=>s.BeginBattlePresentation());
            var presentation=current.Presentation!;var expectedFrames=42;var sampleFrame=-1;
            if(admitted)
            {
                Check(presentation.SkillClip is not null&&presentation.MotionClip is null&&presentation.PalettePhase==(int)(session.State.Ticks&7)&&presentation.EffectPalettePhase==(session.FrameCounter&255),"Qualified pulse presentation captures its actual native clock phase: "+label);
                var selectedClip=content.Data.BattleArtwork!.Skills!.Clips[presentation.SkillClip!.Value];expectedFrames=selectedClip.Motion.Frames.Length;
                sampleFrame=Enumerable.Range(0,expectedFrames).First(f=>label=="charged-target"?selectedClip.Visuals.Frames[f].RightColumns!=0:selectedClip.Visuals.Frames[f].LeftColumns!=0);
            }
            else Check(presentation is{SkillClip:null,MotionClip:null,Frames:42,PalettePhase:null},"Unqualified raw7 retains its finite ordinary presentation: "+label);
            var elapsed=0;
            while(session.BattlePresentationActive)
            {
                Check(elapsed<expectedFrames,"Bounded pulse/fallback movie");
                if(admitted&&elapsed==sampleFrame)
                {
                    var selectedClip=content.Data.BattleArtwork!.Skills!.Clips[presentation.SkillClip!.Value];
                    var expectedImage=PcResolvedSkillRenderer.Render(content,selectedClip,elapsed,61,current.Enemies[chosen].Id,
                        session.ScriptedBattleBackground??content.Data.BattleArtwork.BackgroundIndex(session.State.Map,content.Data.Map(session.State.Map).TerrainAt(session.State.X,session.State.Y)),
                        true,expectedLeft,expectedRight,presentation.PalettePhase!.Value,
                        content.Data.BattleArtwork.Skills!.PaletteAnimations!.Frame(presentation.SkillClip!.Value,presentation.EffectPalettePhase!.Value,elapsed,presentation.PalettePhase.Value));
                    var save=session.Save();Check(PcBattleRenderer.Render(session).SequenceEqual(expectedImage)&&session.Save()==save,"Public pulse roles bind their correct native left/right palette projection: "+label);
                }
                session.TickBattlePresentation();elapsed++;
            }
            Check(elapsed==expectedFrames,"Pulse/fallback naturally completes without a stalled owner");if(admitted)PcBattleCompletionClockControl.Apply(old);Drain(session);Drain(old);Canonical(session);
            Check(Domain(session)==Domain(old),"Pulse/fallback retires canonically with identical parent gameplay: "+label);
            fallbackCases.Add(new{Label=label,Chosen=chosen,SourceFlagFixtureAssistance=cloneOnlyFlags,RealHeldCardUsed=label=="held-BP-card-caster",Raw7Contacts=contacts.Length,
                FiniteFrames=elapsed,NativeOwnerSelected=admitted,PlayerPalettePulse=expectedLeft,EnemyPalettePulse=expectedRight,PreContactActorFlags=preActorFlags,PreContactTargetFlags=preTargetFlags,
                PostRoundTargetFlags=chosen>=0?(int?)current.Enemies[chosen].ToRecord(content.Data).SlotFlags:null,Canonical=true,ParentDomainEqual=true});
        }
    }

    private static object VerifyActualPrefix(PcContent content,string actualArchive,string finalArchive,string expectedArchiveHash,int actualClip,Action<bool,string> check)
    {
        static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        using(var stream=File.OpenRead(actualArchive))check(Convert.ToHexString(SHA256.HashData(stream))==expectedArchiveHash,"Exact immutable actual-component archive hash");
        static byte[] Entry(ZipArchive archive,string name)
        {using var input=(archive.GetEntry(name)??throw new InvalidDataException("Missing retained asset "+name)).Open();using var output=new MemoryStream();input.CopyTo(output);return output.ToArray();}
        using var original=ZipFile.OpenRead(actualArchive);using var final=ZipFile.OpenRead(finalArchive);
        var data=JsonSerializer.Deserialize<PcGameData>(Entry(original,"game.json"))??throw new InvalidDataException("Missing actual-component metadata.");
        var oldBank=data.BattleArtwork!.Skills!.BinaryBank!;var newBank=content.Data.BattleArtwork!.Skills!.BinaryBank!;
        check(data.BattleArtwork.Skills.Clips.Length==0&&actualClip>=0&&actualClip<oldBank.ClipCount&&oldBank.Entry==PcSkillBankCodec.Entry&&newBank.Entry==PcSkillBankCodec.Entry,
            "Actual qualified clip belongs to the declared native binary-bank format");
        var oldPayload=Entry(original,oldBank.Entry);var newPayload=Entry(final,newBank.Entry);
        check(Hash(oldPayload)==oldBank.Sha256&&Hash(newPayload)==newBank.Sha256&&oldPayload.Length>=18&&newPayload.Length>=oldPayload.Length&&
            oldPayload.AsSpan(0,10).SequenceEqual("LOTSSPCSK1"u8)&&newPayload.AsSpan(0,10).SequenceEqual("LOTSSPCSK1"u8)&&
            BinaryPrimitives.ReadInt32LittleEndian(oldPayload.AsSpan(10,4))==oldBank.ClipCount&&BinaryPrimitives.ReadInt32LittleEndian(oldPayload.AsSpan(14,4))==data.Images.Count&&
            BinaryPrimitives.ReadInt32LittleEndian(newPayload.AsSpan(10,4))==newBank.ClipCount&&BinaryPrimitives.ReadInt32LittleEndian(newPayload.AsSpan(14,4))==content.Data.Images.Count&&
            oldPayload.AsSpan(18).SequenceEqual(newPayload.AsSpan(18,oldPayload.Length-18)),
            "All actual clip motion/components/cues/image indices retain their exact binary payload after the ten-byte magic and two count words");
        check(JsonSerializer.Serialize(oldBank.Audio)==JsonSerializer.Serialize(newBank.Audio.Take(oldBank.Audio.Length)),"Every original actual-component finite cue clock remains at its original clip index");
        var masks=data.ImageMasks??throw new InvalidDataException("Missing retained image mask descriptor.");
        var images=PcImageMaskCodec.Read(Entry(original,masks.Entry),masks,data.Images);
        static bool Same(byte[]? a,byte[]? b)=>a is null?b is null:b is not null&&a.AsSpan().SequenceEqual(b);
        check(content.Data.Images.Count>=images.Count&&images.Select((a,i)=>(a,i)).All(v=>content.Data.Images[v.i] is{} b&&v.a.Id==b.Id&&v.a.Entry==b.Entry&&
            v.a.Width==b.Width&&v.a.Height==b.Height&&v.a.OriginX==b.OriginX&&v.a.OriginY==b.OriginY&&v.a.Sha256==b.Sha256&&Same(v.a.Priority,b.Priority)&&Same(v.a.Columns,b.Columns)),
            "Exact original actual-component/body/venue image and decoded mask prefix, using the shared native mask codec");
        return new{OriginalClips=oldBank.ClipCount,OriginalImages=images.Count,ActualClip=actualClip,BinaryPayloadPrefixUnchanged=true,ImageAndMaskPrefixUnchanged=true,
            ExtraDecodedPcContents=0,FullRasterFramesRenderedAgain=0};
    }

}
