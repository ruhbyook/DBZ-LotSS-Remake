using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcOrdinaryBarrageConnectedDataChecks
{
    internal static object Run(PcContent content,string configurationPath)
    {
        var checks=0;var futures=0;var renders=0;var pcm=0;var pcmFrames=0;var refused=0;var payloads=0;var followingMovies=0;var documents=new List<JsonDocument>();var pins=new List<(string Path,string Hash)>();
        string FileHash(string path){using var stream=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(stream));}
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        string Pin(JsonElement item){var path=item.GetProperty("Path").GetString()!;var hash=item.GetProperty("Sha256").GetString()!;Check(FileHash(path)==hash,"Immutable final-data input: "+path);pins.Add((path,hash));return path;}
        JsonElement Document(JsonElement item){var path=Pin(item);var doc=JsonDocument.Parse(File.ReadAllBytes(path));documents.Add(doc);return doc.RootElement;}
        using var configDoc=JsonDocument.Parse(File.ReadAllBytes(configurationPath));var config=configDoc.RootElement;
        try
        {
            var contentPath=Pin(config.GetProperty("Content"));var audioPath=Pin(config.GetProperty("Audio"));var parentPath=Pin(config.GetProperty("ComponentParent"));
            var publication=Document(config.GetProperty("CanonicalReceipt"));var aliases=Document(config.GetProperty("AliasReceipt"));var rankProof=Document(config.GetProperty("RankAliasReceipt"));var clocks=Document(config.GetProperty("AudioClockReceipt"));
            Check(publication.GetProperty("Passed").GetBoolean()&&publication.GetProperty("ParentSha256").GetString()==FileHash(parentPath)&&aliases.GetProperty("Passed").GetBoolean()&&
                aliases.GetProperty("ParentSha256").GetString()==publication.GetProperty("ContentSha256").GetString()&&aliases.GetProperty("ContentSha256").GetString()==FileHash(contentPath)&&
                aliases.GetProperty("BasisProofSha256").GetString()==config.GetProperty("CanonicalReceipt").GetProperty("Sha256").GetString()&&aliases.GetProperty("RankProofReceiptSha256").GetString()==config.GetProperty("RankAliasReceipt").GetProperty("Sha256").GetString()&&rankProof.GetProperty("Passed").GetBoolean(),"Pinned final component->canonical->v2alias/rank-proof chain");
            Check(publication.GetProperty("AllImageAndAnimationEntriesUnchanged").GetBoolean()&&aliases.GetProperty("NewClips").GetInt32()==0&&aliases.GetProperty("NewImages").GetInt32()==0&&aliases.GetProperty("NewCueKeys").GetInt32()==0&&
                aliases.GetProperty("PaletteAdmissionUnchanged").GetBoolean()&&aliases.GetProperty("FavoriteGuardsUnchanged").GetBoolean()&&aliases.GetProperty("BodyClassesUnchanged").GetBoolean()&&!aliases.GetProperty("GroupedOrEnemyOrAirAdded").GetBoolean(),"Data-only final connection preserves palette/favorite/body/side admission");
            using var parent=new PcContent(parentPath);using var oldZip=ZipFile.OpenRead(parentPath);using var newZip=ZipFile.OpenRead(contentPath);
            byte[] Entry(ZipArchive zip,string name){using var stream=zip.GetEntry(name)!.Open();using var bytes=new MemoryStream();stream.CopyTo(bytes);return bytes.ToArray();}
            var oldJson=Entry(oldZip,"game.json");var newJson=Entry(newZip,"game.json");Check(Hash(newJson)==content.Identity,"Final archive is the loaded native data");
            JsonObject Domain(byte[] raw)
            {
                var node=JsonNode.Parse(raw)?.AsObject()??throw new InvalidDataException("Expected game object: "+Hash(raw));
                if(node["BattleArtwork"] is not JsonObject artwork||artwork["Skills"] is not JsonObject skills)
                    throw new InvalidDataException("Missing game artwork/skills in "+Hash(raw)+"; roots="+string.Join(",",node.Select(p=>p.Key))+"; artwork="+node["BattleArtwork"]?.GetType().Name);
                node.Remove("PreviousContentIdentities");skills.Remove("Tracks");return node;
            }
            Check(JsonNode.DeepEquals(Domain(oldJson),Domain(newJson)),"Final connection changes only tracks and save ancestry");
            Check(oldZip.Entries.Select(e=>e.FullName).Order().SequenceEqual(newZip.Entries.Select(e=>e.FullName).Order()),"Exact retained final component payload entry set");
            foreach(var entry in oldZip.Entries.Where(e=>e.FullName!="game.json"))
            {var target=newZip.GetEntry(entry.FullName)!;using var a=entry.Open();using var b=target.Open();Check(entry.Length==target.Length&&SHA256.HashData(a).SequenceEqual(SHA256.HashData(b)),"Unchanged final component payload "+entry.FullName);payloads++;}
            var bank=content.Data.BattleArtwork!.Skills!;var oldBank=parent.Data.BattleArtwork!.Skills!;
            Check(oldBank.Tracks.SequenceEqual(bank.Tracks.Take(oldBank.Tracks.Length))&&content.Data.PreviousContentIdentities.Contains(parent.Identity)&&parent.Data.PreviousContentIdentities.All(content.Data.PreviousContentIdentities.Contains),"Final connection retains every prior selector and compatible save identity");
            var bindings=new List<JsonElement>();var nativeCases=0;
            foreach(var pair in config.GetProperty("NativeSources").EnumerateArray())
            {
                var component=Document(pair.GetProperty("ComponentProof"));var native=Document(pair.GetProperty("NativeProof"));Check(component.GetProperty("Passed").GetBoolean()&&native.GetProperty("Passed").GetBoolean(),"Pinned component/native qualification pair");
                var rows=component.GetProperty("Contexts").EnumerateArray().ToArray();
                if(pair.TryGetProperty("LiteralSourceFormat",out var literal))
                {
                    const string legacy="Legacy14339Raw3Flag0Weak";
                    Check(literal.GetString()==legacy&&component.GetProperty("SourceFormat").GetString()==legacy&&component.GetProperty("SourceProofSha256").GetString()=="6221D298C2C6712EFEC84302950F3E20BC2565B62E2E1864F528DA8CAAA85E30"&&
                        !component.GetProperty("MotionFieldsProvided").GetBoolean()&&!native.GetProperty("SourceMotionFieldsProvided").GetBoolean()&&!native.GetProperty("ModernEvidenceSchemaWeakened").GetBoolean()&&native.GetProperty("NewSourceVmRuns").GetInt32()==0&&native.GetProperty("PublicGameplayInputs").GetInt32()==0,
                        "Explicit literal14339 legacy schema; no invented independent motion fields or modern-case metadata");
                    var profiles=native.GetProperty("Profiles").EnumerateArray().ToArray();var comparisons=component.GetProperty("SourceComparisons").EnumerateArray().ToArray();Check(rows.Length==7&&profiles.Length==7&&comparisons.Length==7,"Exactly seven legacy14339 profiles");
                    foreach(var profile in profiles)
                    {
                        var hits=profile.GetProperty("Hits").GetInt32();var rank=profile.GetProperty("RawRank").GetInt32();var modifier=profile.GetProperty("Modifier").GetInt32();var clip=profile.GetProperty("NativeClip").GetInt32();var frames=profile.GetProperty("Frames").GetInt32();
                        var row=rows.Single(r=>r.GetProperty("Hits").GetInt32()==hits&&r.GetProperty("Rank").GetInt32()==rank&&r.GetProperty("Modifier").GetInt32()==modifier);
                        var comparison=comparisons.Single(r=>r.GetProperty("Hits").GetInt32()==hits&&r.GetProperty("Rank").GetInt32()==rank&&r.GetProperty("Modifier").GetInt32()==modifier);
                        Check(hits==1&&rank is 0 or 1&&modifier is >=1 and <=4&&!(rank==1&&modifier==4)&&row.GetProperty("SourceFormat").GetString()==legacy&&row.GetProperty("Actor").GetInt32()==0&&row.GetProperty("Target").GetInt32()==2&&
                            row.GetProperty("Action").GetInt32()==3&&row.GetProperty("Map").GetInt32()==0&&row.GetProperty("Flags").GetInt32()==0&&!row.GetProperty("Air").GetBoolean()&&row.GetProperty("BackgroundIndex").GetInt32()==7&&row.GetProperty("SourceEqual").GetBoolean()&&row.GetProperty("NativeClip").GetInt32()==clip&&
                            row.GetProperty("FrameHashes").GetArrayLength()==frames&&!row.GetProperty("MotionFieldsProvided").GetBoolean()&&profile.GetProperty("FullSourceRgbaCompared").GetBoolean()&&!profile.GetProperty("IndependentMotionFieldsInvented").GetBoolean()&&
                            comparison.GetProperty("Passed").GetBoolean()&&comparison.GetProperty("Frames").GetInt32()==frames&&comparison.GetProperty("SourceRgbaEqual").GetBoolean()&&comparison.GetProperty("CompleteDrawStateEqual").GetBoolean()&&comparison.GetProperty("CuesEqual").GetBoolean()&&
                            bank.Clips[clip].Motion.Frames.Length==frames&&PcBattleAudioPlayback.Key(bank.Clips[clip].Motion)==profile.GetProperty("FiniteCue").GetString(),"Literal legacy actor0/target2/map0/flags0 profile matches its native clip, full raster proof and finite cue");
                        bindings.Add(row);nativeCases++;
                    }
                    continue;
                }
                var cases=native.GetProperty("ResolvedComponentCases").EnumerateArray().ToArray();Check(rows.Length==cases.Length,"Native proof covers this complete added component set");
                foreach(var c in cases)
                {
                    var row=rows.Single(r=>r.GetProperty("Actor").GetInt32()==c.GetProperty("Actor").GetInt32()&&r.GetProperty("Target").GetInt32()==c.GetProperty("Target").GetInt32()&&r.GetProperty("Map").GetInt32()==c.GetProperty("Map").GetInt32()&&
                        r.GetProperty("Action").GetInt32()==c.GetProperty("Action").GetInt32()&&r.GetProperty("Hits").GetInt32()==c.GetProperty("RawHits").GetInt32()&&r.GetProperty("Rank").GetInt32()==c.GetProperty("Rank").GetInt32()&&r.GetProperty("Modifier").GetInt32()==c.GetProperty("Modifier").GetInt32());
                    var clip=c.GetProperty("Clip").GetInt32();Check(row.GetProperty("SourceEqual").GetBoolean()&&row.GetProperty("NativeClip").GetInt32()==clip&&row.GetProperty("FrameHashes").GetArrayLength()==c.GetProperty("Frames").GetInt32()&&bank.Clips[clip].Motion.Frames.Length==c.GetProperty("Frames").GetInt32(),"Retained native source profile/clip/frame binding");bindings.Add(row);nativeCases++;
                }
            }
            Check(nativeCases==27&&bindings.Count==27,"Exactly27 qualified old/new source bases; no old raster replay");
            var tracks=bank.Tracks.Where(t=>t.Scene==20).ToArray();var expected=new HashSet<(int Flags,int Context)>();
            foreach(var flags in new[]{0,1})
            {
                for(var rank=0;rank<=4;rank++)expected.Add((flags,PcOrdinaryBarrageContext.Create(0,rank,1,0)));
                for(var hits=1;hits<=4;hits++)for(var rank=0;rank<=(flags==1?4:1);rank++)for(var modifier=1;modifier<=4;modifier++)expected.Add((flags,PcOrdinaryBarrageContext.Create(hits,rank,modifier,0)));
            }
            Check(expected.Count==122&&tracks.Length==122&&tracks.Select(t=>(t.Flags,t.Context)).Distinct().Count()==122&&tracks.Select(t=>(t.Flags,t.Context)).ToHashSet().SetEquals(expected)&&tracks.Count(t=>t.Flags==1)==85&&tracks.Count(t=>t.Flags==0)==37,"EXACT final122 selectors:85ordinaryflag1 plus37weakflag0");
            foreach(var track in tracks)
            {
                var hits=PcOrdinaryBarrageContext.Hits(track.Context);var rank=PcOrdinaryBarrageContext.RawRank(track.Context);var modifier=PcOrdinaryBarrageContext.Modifier(track.Context);var basisRank=hits==0?0:Math.Min(rank,3);var basisHits=hits==0?0:1;
                var basis=bindings.Single(r=>r.GetProperty("Flags").GetInt32()==track.Flags&&r.GetProperty("Hits").GetInt32()==basisHits&&r.GetProperty("Rank").GetInt32()==basisRank&&r.GetProperty("Modifier").GetInt32()==modifier);
                Check(track.Actor==0&&track.Target is null&&track.Action==3&&!track.Enemy&&!track.Air&&PcOrdinaryBarrageContext.Palette(track.Context)==0&&track.Result==PcOrdinaryBarrageContext.Result(hits,rank)&&track.Clip==basis.GetProperty("NativeClip").GetInt32(),"Every final key selects its exact qualified component with full rawrank retained");
                Check(bank.Find(track.Flags==1?9:0,3,false,false,track.Flags,track.Result,track.Context,20,track.Flags==1?6:2)==track.Clip,"Actual normal-body lookup selects canonical key "+track.Flags+"/"+track.Context);
            }
            PcOrdinaryBarrageContext.Validate(content.Data);
            var intactTracks=bank.Tracks;
            foreach(var (flags,pairedContext) in new[]{(1,89),(0,88)})
            {
                var rejected=false;try{bank.Tracks=intactTracks.Where(t=>!(t.Scene==20&&t.Flags==flags&&t.Context==pairedContext)).ToArray();try{PcOrdinaryBarrageContext.Validate(content.Data);}catch(InvalidDataException){rejected=true;}}finally{bank.Tracks=intactTracks;}
                Check(rejected,"Final rawrank4 requires its matching positive/miss rank3 companion");refused++;
            }
            var audio=new PcAudioBank(audioPath);PcOrdinaryBarrageAudio.ValidateBank(content.Data,audio);
            Check(clocks.GetProperty("Passed").GetBoolean()&&clocks.GetProperty("Profiles").EnumerateArray().Where(p=>p.GetProperty("NeedsRuntimeEntry").GetBoolean()).Count()==4,"Exactly four measured finite clocks were added by14416");
            foreach(var profile in clocks.GetProperty("Profiles").EnumerateArray().Where(p=>p.GetProperty("NeedsRuntimeEntry").GetBoolean()))
            {
                var key=profile.GetProperty("Key").GetString()!;var motion=tracks.Select(t=>bank.Clips[t.Clip].Motion).First(m=>PcBattleAudioPlayback.Key(m)==key);var runtime=PcMotionAudioReleaseData.Release(motion);
                Check(audio.Contains(key)&&audio.Clip(key).Frames==profile.GetProperty("PcmFrames").GetInt32()&&runtime.PcmFrames==profile.GetProperty("PcmFrames").GetInt32()&&runtime.NonzeroEnd==profile.GetProperty("NonzeroEnd").GetInt32()&&PcMotionAudioReleaseData.HasAudibleRelease(motion)==(profile.GetProperty("AudibleTailSamples").GetInt32()>0),"Measured new finite clock/silent-or-audible ownership "+key);
            }
            var tail=Tail();
            foreach(var pin in pins)Check(FileHash(pin.Path)==pin.Hash,"Read-only retained input after final check: "+pin.Path);
            return new{Passed=true,Checks=checks,QualifiedSourceBases=nativeCases,CanonicalKeys=122,Flag1Keys=85,Flag0Keys=37,RetainedPayloadEntriesCompared=payloads,OldSourceFramesRerendered=0,NewPublicCombatCasts=0,DisplayOnlyTail=tail,SourceFramesRendered=renders,PcmComparisons=pcm,SourceStereoFramesMixed=pcmFrames,SavedFutures=futures,MalformedRefusals=refused,OriginalCpuExecuted=false,CampaignComplete=false};

            object Tail()
            {
                var contextPath=Pin(config.GetProperty("Context"));var packetBytes=File.ReadAllBytes(contextPath);using var packet=JsonDocument.Parse(packetBytes);var packetRoot=packet.RootElement;
                Check(Hash(packetBytes)=="3BCF0438C855232F0257DC610DAB1F645EF30C9816236060700A258623A752E9","Original ground14386 component context");
                var afterPath=packetRoot.GetProperty("AfterCheckpoint").GetString()!;var afterBytes=File.ReadAllBytes(afterPath);Check(Hash(afterBytes)==packetRoot.GetProperty("AfterCheckpointSha256").GetString(),"Actual unedited14386 resolved cast snapshot");pins.Add((afterPath,Hash(afterBytes)));
                var game=PcSession.Restore(content,System.Text.Encoding.UTF8.GetString(afterBytes));var battle=game.State.Battle!;var index=battle.Events.FindIndex(e=>e is{Actor:0,EnemyActor:false,Target:0,Action:3,Kind:PcBattleEventKind.Damage,Damage:29});
                Check(index>=0&&game.State.TestAssisted&&game.State.Party[0] is{Id:9,Ki:11}&&battle.Enemies[0] is{Id:6,Hp:59971},"Real14386 result remains unchanged; this is not a new rolled outcome");
                string GameDomain(PcSession g,bool clock)
                {
                    var node=JsonNode.Parse(g.Save())!.AsObject();node.Remove("MotionAudioRelease");var b=node["Battle"]!.AsObject();
                    if(b["SkillVisuals"] is JsonObject visuals){visuals.Remove(index.ToString());if(visuals.Count==0)b.Remove("SkillVisuals");}
                    if(clock){b.Remove("Presentation");b.Remove("Hud");b["EventCursor"]=0;}return node.ToJsonString();
                }
                var untouched=GameDomain(game,false);var gameplay=GameDomain(game,true);var assisted=JsonSerializer.Deserialize<PcSave>(game.Save())!;
                (assisted.Battle!.SkillVisuals??=[])[index]=new(3,4,1,false,9,6){Scene=20,Context=89};game=PcSession.Restore(content,JsonSerializer.Serialize(assisted));battle=game.State.Battle!;
                Check(GameDomain(game,false)==untouched,"DISPLAY ONLY: the chosen event annotation is the sole fixture change; actual damage/resources/cards/RNG/HUD preserved");
                void Canonical(){var save=game.Save();Check(PcSession.Restore(content,save).Save()==save,"Canonical display-only sound/picture predecessor");}
                void Step(Action<PcSession> action){var copy=PcSession.Restore(content,game.Save());action(game);action(copy);Check(game.Save()==copy.Save(),"Exact saved display-only public future");Canonical();futures++;}
                void Reject(string label,Action<PcSave> mutate){var save=JsonSerializer.Deserialize<PcSave>(game.Save())!;mutate(save);var failed=false;try{_=PcSession.Restore(content,JsonSerializer.Serialize(save));}catch(InvalidDataException){failed=true;}Check(failed,"Malformed new-tail state refused: "+label);refused++;}
                while(battle.EventCursor<index)Step(g=>g.AdvanceEvent());Step(g=>g.BeginBattlePresentation());
                Check(battle.Presentation is{SkillClip:not null,Frames:628,PlayerIdentity:9,EnemyIdentity:6,EnemyAttacks:false},"Display-only context89 binds actual bodies and new628-frame component clip");
                var clipIndex=battle.Presentation!.SkillClip!.Value;var clip=bank.Clips[clipIndex];var cue=PcBattleAudioPlayback.Key(clip.Motion);var phrase=audio.Clip(cue);var profile=PcMotionAudioReleaseData.Release(clip.Motion);
                Check(cue=="battle-motion-FE6E18E53CA2221EB42479D25501C86A694274BB2B4D428642B2BDBFECED1837"&&profile is{PcmFrames:382933,NonzeroEnd:375967}&&phrase.Frames==382933&&PcMotionAudioReleaseData.HasAudibleRelease(clip.Motion)&&PcMotionAudioReleaseData.ReleaseEndFrame(clip.Motion)==718,"Measured new audible tail: picture628, complete finite phrase718");
                var source=Document(config.GetProperty("TailSource"));var row=source.GetProperty("Cases").EnumerateArray().Single(r=>r.GetProperty("Hits").GetInt32()==1&&r.GetProperty("Rank").GetInt32()==3&&r.GetProperty("Modifier").GetInt32()==1);
                Check(row.GetProperty("Frames").GetInt32()==628&&source.GetProperty("Passed").GetBoolean(),"Existing independent actual-class source movie for the display-only profile");
                var mixer=new PcAudioMixer(audio){Volume=1};var playback=new PcBattleAudioPlayback(audio,mixer);var contact=row.GetProperty("Sounds").EnumerateArray().First(s=>s.GetProperty("Command").GetInt32()==18).GetProperty("Frame").GetInt32();
                void Seek(PcSession g,int count)
                {
                    var save=g.Save();var restored=PcSession.Restore(content,save);Check(restored.Save()==save,"Canonical new finite PCM seek");var local=new PcAudioMixer(audio){Volume=1};var sound=new PcBattleAudioPlayback(audio,local);sound.Synchronize(restored);var position=restored.State.MotionAudioRelease is not null?restored.MotionAudioReleasePosition!.Value:restored.State.Battle!.Presentation!.Frame*PcAudioBank.SampleRate/60;
                    var block=new short[count*2];local.Mix(block);Check(block.AsSpan().SequenceEqual(phrase.Samples.AsSpan(position*2,block.Length))&&restored.Save()==save,"Saved exact source PCM offset "+position);pcm++;pcmFrames+=count;
                }
                for(var frame=0;frame<628;frame++)
                {
                    Check(battle.Presentation!.Frame==frame&&GameDomain(game,true)==gameplay,"Display-only movie clock preserves resolved gameplay");
                    if(frame==0||frame==contact||frame==627)
                    {var save=game.Save();Check(Hash(PcBattleRenderer.Render(game))==row.GetProperty("FrameHashes")[frame].GetString()&&game.Save()==save,"Representative NEW tail-profile source frame "+frame);renders++;Seek(game,64);}
                    if(frame==627)
                    {
                        playback.Synchronize(game);var start=627*PcAudioBank.SampleRate/60;var end=628*PcAudioBank.SampleRate/60;var block=new short[(end-start)*2];mixer.Mix(block);Check(block.AsSpan().SequenceEqual(phrase.Samples.AsSpan(start*2,block.Length)),"Last movie PCM reaches promotion boundary naturally");pcm++;pcmFrames+=end-start;
                        Step(g=>{g.TickMotionAudioRelease();g.TickBattlePresentation();});playback.Synchronize(game);
                        Check(game.State.MotionAudioRelease is{Frame:628} release&&release.Clip==clipIndex&&mixer.EffectVoices==1&&mixer.EffectPosition(cue)==end,"Natural Scene20 completion promotes its existing finite voice without restarting");
                    }
                    else if(frame==0||frame==contact)Step(g=>{g.TickMotionAudioRelease();g.TickBattlePresentation();});
                    else{game.TickMotionAudioRelease();game.TickBattlePresentation();}
                }
                var releaseEntry=game.Save();Reject("before movie boundary",s=>s.MotionAudioRelease!.Frame=627);Reject("past finite phrase",s=>s.MotionAudioRelease!.Frame=718);
                var releaseFrames=0;var playedFirstRelease=false;
                while(game.State.MotionAudioRelease is{} release)
                {
                    Check(release.Frame==628+releaseFrames&&releaseFrames<90&&GameDomain(game,true)==gameplay,"Shared unpaused tail clock ages only the optional sound owner");
                    if(!game.BattlePresentationActive&&game.State.Battle is{} next&&next.EventCursor<next.Events.Count){Step(g=>g.BeginBattlePresentation());followingMovies++;Check(next.Presentation!.SkillClip is null,"Only actual remaining status presentations are used; no synthetic next combat cast");}
                    if(!playedFirstRelease)
                    {var position=mixer.EffectPosition(cue);playback.Synchronize(game);playback.Synchronize(game);Check(mixer.EffectVoices==1&&mixer.EffectPosition(cue)==position,"Later public status picture retains the prior finite voice");var start=628*PcAudioBank.SampleRate/60;var end=629*PcAudioBank.SampleRate/60;var block=new short[(end-start)*2];mixer.Mix(block);Check(block.AsSpan().SequenceEqual(phrase.Samples.AsSpan(start*2,block.Length)),"First promoted release samples continue source PCM");pcm++;pcmFrames+=end-start;playedFirstRelease=true;}
                    if(release.Frame is 628 or 673 or 704 or 705 or 717)Seek(game,Math.Min(64,phrase.Frames-game.MotionAudioReleasePosition!.Value));
                    if(release.Frame==717)
                    {
                        var lastMixer=new PcAudioMixer(audio){Volume=1};var lastPlayback=new PcBattleAudioPlayback(audio,lastMixer);lastPlayback.Synchronize(game);var position=game.MotionAudioReleasePosition!.Value;var last=new short[(phrase.Frames-position)*2];lastMixer.Mix(last);
                        Check(last.AsSpan().SequenceEqual(phrase.Samples.AsSpan(position*2))&&lastMixer.EffectPosition(cue) is null,"Final quiet samples expire at exact source phrase end");pcm++;pcmFrames+=last.Length/2;
                        Step(g=>{g.TickMotionAudioRelease();if(g.BattlePresentationActive)g.TickBattlePresentation();});lastPlayback.Synchronize(game);var silence=new short[128];lastMixer.Mix(silence);Check(silence.All(s=>s==0)&&lastMixer.EffectVoices==0,"Boundary718 has neither truncated tail nor phantom restart");
                    }
                    else if(release.Frame is 628 or 673 or 704 or 705)Step(g=>{g.TickMotionAudioRelease();if(g.BattlePresentationActive)g.TickBattlePresentation();});
                    else{game.TickMotionAudioRelease();if(game.BattlePresentationActive)game.TickBattlePresentation();}
                    releaseFrames++;
                }
                Check(releaseFrames==90&&followingMovies==2&&game.State.MotionAudioRelease is null&&!game.BattlePresentationActive&&GameDomain(game,true)==gameplay,"Two real status movies and shared idle clock retire release628->718 with no gameplay change");Canonical();
                var ended=game.Save();game.TickMotionAudioRelease();Check(game.Save()==ended&&!JsonNode.Parse(ended)!.AsObject().ContainsKey("MotionAudioRelease"),"Retired release returns to canonical null legacy shape");
                Check(Hash(File.ReadAllBytes(afterPath))==Hash(afterBytes),"Original actual14386 outcome remains read-only");
                return new{DisplayOnlyAssisted=true,ActualRolledOutcomeClaimed=false,InputResolvedDamage=29,AnnotationOnlyContext=89,RawHits=1,RawRank=3,Modifier=1,PictureFrames=628,ReleaseStart=628,ReleaseEnd=718,ReleaseTicks=releaseFrames,Cue=cue,PcmFrames=phrase.Frames,NonzeroEnd=profile.NonzeroEnd,FollowingPublicStatusPresentations=followingMovies,NewCombatCasts=0,StatsCardsRngStockOrDamageEdited=false,NaturalPromotion=true,SourcePcmSeeking=true,ResolvedGameplayUnchanged=true};
            }
        }
        finally{foreach(var document in documents)document.Dispose();}
    }
}
