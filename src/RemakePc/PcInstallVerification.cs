using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal static partial class PcInstallVerification
{
    internal static void SuperSaiyan(PcContent content,string input,string report)
    {
        var bytes=File.ReadAllBytes(input);var game=PcSession.LoadSave(content,System.Text.Encoding.UTF8.GetString(bytes));
        if(game.ActiveSuperSaiyan is null)throw new InvalidDataException("Expected a saved native Super Saiyan movie.");
        var data=game.ActiveSuperSaiyan;var audio=new PcAudioBank(Path.Combine(AppContext.BaseDirectory,"content","audio.pcaudio"));
        var ticks=0;var held=0;var confirmations=0;var futures=0;var pcm=0;
        while(game.ActiveSuperSaiyan is not null)
        {
            if(ticks>1800)throw new InvalidDataException("Installed Super Saiyan movie did not finish.");
            var saved=game.Save();var copy=PcSession.Restore(content,saved);if(copy.Save()!=saved)throw new InvalidDataException("Installed movie save changed.");
            _=PcBattleRenderer.Render(game);var caption=PcSuperSaiyanRenderer.Caption(game);if(caption is not null)_=content.Pixels(caption);
            var mixer=new PcAudioMixer(audio){Volume=1};var playback=new PcBattleAudioPlayback(audio,mixer);playback.Synchronize(game);
            var track=game.ActiveSuperSaiyan;var p=game.State.Battle!.Presentation!;var key=PcBattleAudioPlayback.Key(content.Data.BattleArtwork!.Skills!.Clips[track.Clip].Motion);
            var frame=p.Frame+(track.Gates.Any(g=>g.Frame==p.Frame)?1:0);var offset=frame*PcAudioBank.SampleRate/60;var samples=new short[64];
            if(playback.ActiveCue!=key||playback.SamplePosition!=offset)throw new InvalidDataException("Installed movie PCM cursor differs.");
            mixer.Mix(samples);if(game.SuperSaiyanNeedsConfirmation?samples.Any(v=>v!=0):!samples.AsSpan().SequenceEqual(audio.Clip(key).Samples.AsSpan(offset*2,samples.Length)))throw new InvalidDataException("Installed movie PCM differs.");pcm++;
            if(game.SuperSaiyanNeedsConfirmation)
            {
                for(var i=0;i<12;i++){game.TickBattlePresentation();copy.TickBattlePresentation();held++;}
                if(game.Save()!=saved||copy.Save()!=saved)throw new InvalidDataException("Installed movie skipped an input gate.");
                game.ConfirmSuperSaiyanCaption();copy.ConfirmSuperSaiyanCaption();confirmations++;
            }
            game.TickBattlePresentation();copy.TickBattlePresentation();ticks++;
            if(game.Save()!=copy.Save())throw new InvalidDataException("Installed movie saved future differs.");futures++;
        }
        if(!bytes.SequenceEqual(File.ReadAllBytes(input)))throw new InvalidDataException("Installed movie test changed its input.");
        File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,Mode="independent-pc-super-saiyan",RuntimeVersion=Version(),MoviePlayer=data.Player,KnockoutMask=data.KnockoutMask,MovieTicks=ticks,HeldTicks=held,Confirmations=confirmations,ExactSavedFutures=futures,PcmSegments=pcm,MovieCompleted=true,SourceSaveReadOnly=true,Assemblies=Inspect(),NoRomRequired=true,NoEmulatorCore=true,NoGameWindow=true,NoAudioDevice=true,NoPlayerFilesChanged=true,CampaignComplete=false,OriginalArbitraryWaitIdleQualified=false}));
    }
    private static string[] Inspect()
    {
        var names=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetName().Name??"").ToArray();
        if(names.Any(n=>n is "RemakeGame" or "RemakeDesktop"))throw new InvalidDataException("Reference runtime loaded in PC installation.");
        var forbidden=Directory.GetFiles(AppContext.BaseDirectory,"*",SearchOption.AllDirectories).Where(p=>Path.GetExtension(p).ToLowerInvariant() is ".smc" or ".sfc" or ".spc"||Path.GetFileName(p).ToLowerInvariant() is "lotss_cpu.dll" or "lotss_apu.dll" or "lotss_spc.dll" or "remakegame.dll" or "remakedesktop.dll").ToArray();
        if(forbidden.Length!=0)throw new InvalidDataException("Reference assets/runtime leaked into independent installation.");return names;
    }
    internal static void Porunga(PcContent content,string partialInput,string choiceInput,string report)
    {
        var before=new[]{partialInput,choiceInput}.Select(p=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p)))).ToArray();
        var game=PcSession.LoadSave(content,File.ReadAllText(partialInput));var futures=0;var ticks=0;var pages=0;
        void Step(Action<PcSession> action)
        {
            var saved=game.Save();var copy=PcSession.Restore(content,saved);if(copy.Save()!=saved)throw new InvalidDataException("Installed Porunga save differs.");
            action(game);action(copy);if(game.Save()!=copy.Save())throw new InvalidDataException("Installed Porunga saved future differs.");
            _=PcSession.Restore(content,game.Save());futures++;
        }
        if(game.State.Phase!=PcPhase.Battle||game.State.Inventory[0].Porunga!=new PcPorungaStock(100,128)||
            !game.AvailablePorungaWishes(0).SequenceEqual(new[]{PcPorungaWish.Level,PcPorungaWish.EnemyHp}))throw new InvalidDataException("Expected the read-only partial Porunga battle fixture.");
        var stock=game.State.Inventory.Count;var level=game.State.Party[0].Level;
        Step(g=>g.UsePorunga(0,PcPorungaWish.Level,0));
        if(game.State.Inventory[0].Porunga!=new PcPorungaStock(50,192)||game.State.Party[0].Level!=level+1)throw new InvalidDataException("Installed second wish did not retain its last use.");
        Step(g=>g.UsePorunga(0,PcPorungaWish.EnemyHp));
        if(game.State.Inventory.Count!=stock-1||game.State.Inventory[0].Porunga is not null||game.AvailablePorungaWishes(0).Count!=3)throw new InvalidDataException("Installed last wish consumed the wrong card.");
        game=PcSession.LoadSave(content,File.ReadAllText(choiceInput));stock=game.State.Inventory.Count;
        if(!game.PorungaRewardChoosing)throw new InvalidDataException("Expected the unresolved Porunga reward fixture.");
        Step(g=>g.SelectPorungaReward(20));var picture=PcDendeRenderer.Render(game);
        if(game.PorungaRewardItem!=20||picture.Length!=256*224*4)throw new InvalidDataException("Installed Moon choice drawing differs.");
        Step(g=>g.ContinueNamekStoryPage());
        while(game.State.Story is not null)
        {
            if(++ticks>1600)throw new InvalidDataException("Installed Porunga did not return Namek control.");
            if(game.State.Dialogue is not null){Step(g=>g.AdvanceDialogue());pages++;}
            else if(game.NamekStoryConfirmation){Step(g=>g.ContinueNamekStoryPage());pages++;}
            else if(ticks%64==0)Step(g=>g.TickStory());else game.TickStory();
        }
        if(game.State.Map!=22||game.State.Inventory.Count!=stock+1||game.State.Inventory[^1].Id!=20)throw new InvalidDataException("Installed Moon reward/field handoff differs.");
        if(!new[]{partialInput,choiceInput}.Select(p=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p)))).SequenceEqual(before))throw new InvalidDataException("Installed Porunga inputs changed.");
        File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,Mode="independent-pc-porunga",RuntimeVersion=Version(),PartialCardWishes=2,LastWishConsumesOnlySelectedCard=true,MoonRewardChoice=true,MoonRewardGranted=true,NamekFieldReturn=true,StoryTicks=ticks,Pages=pages,ExactSavedFutures=futures,SourceSaveReadOnly=true,Assemblies=Inspect(),NoRomRequired=true,NoEmulatorCore=true,NoGameWindow=true,NoAudioDevice=true,NoPlayerFilesChanged=true,CampaignComplete=false}));
    }
    internal static void Startup(PcContent content,string report)
    {
        var game=PcSession.New(content);var canonical=game.Save();if(PcSession.Restore(content,canonical).Save()!=canonical)throw new InvalidDataException("Installed new game is not canonical.");
        var pages=0;var openingTicks=0;
        while(game.OpeningActive||game.State.Dialogue is not null)
        {
            if(game.CanAdvanceOpening||!game.OpeningActive&&game.State.Dialogue is not null){game.AdvanceDialogue();if(++pages>20)throw new InvalidDataException("Installed opening text stalled.");}
            if(game.OpeningActive){game.TickStory();if(++openingTicks>16384)throw new InvalidDataException("Installed opening scene stalled.");}
        }
        if(game.State.Phase!=PcPhase.Field||game.State.Map!=0||game.State.Story is not null)throw new InvalidDataException("Installed opening lost first-map control.");
        var pixels=PcFieldRenderer.Render(game,256,239);if(pixels.Length!=256*239*4||pixels.Where((_,i)=>(i&3)!=3).All(b=>b==0))throw new InvalidDataException("Installed field artwork is missing.");
        File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,Mode="independent-pc-startup",OpeningPages=pages,OpeningTicks=openingTicks,Map=game.State.Map,ContentIdentity=content.Identity,ImageCount=content.Data.Images.Count,Assemblies=Inspect(),RuntimeVersion=Version(),NoGameWindow=true,NoAudioDevice=true,NoPlayerFilesChanged=true,NoRomRequired=true,NoEmulatorCore=true,CampaignComplete=false}));
    }
    internal static void HumanTraining(PcContent content,string input,string report)
    {
        var digest=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input)));var game=PcSession.LoadSave(content,File.ReadAllText(input));
        if(!game.HumanTrainingActive||game.State.Story!.Scene!.HumanTraining is not{Phase:0,Clock:27,TextSpeed:0,Audio.ClockParity:0})throw new InvalidDataException("Expected the assisted training frame27 release fixture.");
        var owner=game.State.Story.Scene.HumanTraining;var audio=new PcAudioBank(Path.Combine(AppContext.BaseDirectory,"content","audio.pcaudio"));PcHumanTrainingAudio.ValidateBank(content.Data,audio);PcNamekGuardAudio.ValidateBank(content.Data,audio);PcFriezaReinforcementAudio.ValidateBank(content.Data,audio);PcEndingAudio.ValidateBank(content.Data,audio);PcNamekCutawayAudio.ValidateBank(content.Data,audio);PcGiantPhysicalAudio.ValidateBank(content.Data,audio);PcJumpTrainingAudio.ValidateBank(content.Data,audio);PcSolarFlareAudio.ValidateBank(content.Data,audio);PcMoonPresentationAudio.ValidateBank(content.Data,audio);PcMoonPhysicalAudio.ValidateBank(content.Data,audio);PcGroupedKiAudio.ValidateBank(content.Data,audio);PcNormalMenuSkillAudio.ValidateBank(content.Data,audio);PcCopyPresentationAudio.ValidateBank(content.Data,audio);PcOrdinaryBarrageAudio.ValidateBank(content.Data,audio);PcTimeFreezeAudio.ValidateBank(content.Data,audio);PcPsychoBeamAudio.ValidateBank(content.Data,audio);PcSyougekihaAudio.ValidateBank(content.Data,audio);
        var ticks=0;var pcmChecks=0;var futures=0;var rasters=0;var inputGates=0;
        string Resources()=>JsonSerializer.Serialize(new{game.State.Party,game.State.StoredParty,game.State.Inventory,game.State.Zeni,game.State.AttackRandom,game.State.DefenseRandom});
        var resources=Resources();
        void Canonical()
        {
            var saved=game.Save();var copy=PcSession.Restore(content,saved);if(copy.Save()!=saved)throw new InvalidDataException("Installed training save is not canonical.");
            var pixels=PcEarlyStoryRenderer.Render(game);if(pixels.Length!=256*239*4||!pixels.AsSpan().SequenceEqual(PcEarlyStoryRenderer.Render(copy)))throw new InvalidDataException("Installed training saved drawing differs.");rasters++;futures++;
        }
        void Pcm(string cue,int frame)
        {
            var mixer=new PcAudioMixer(audio){Volume=1};var playback=new PcBattleAudioPlayback(audio,mixer);playback.Synchronize(game);var cursor=frame*PcAudioBank.SampleRate/60;
            if(playback.ActiveCue!=cue||playback.SamplePosition!=cursor)throw new InvalidDataException("Installed training PCM selection/position differs.");
            var samples=new short[1024];mixer.Mix(samples);if(!samples.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(cursor*2,1024)))throw new InvalidDataException("Installed training PCM differs from converted samples.");pcmChecks+=2;
        }
        Canonical();Pcm("training-phrase-0-0",27);
        while(owner.Clock<42){game.TickStory();ticks++;}
        if(!game.ConfirmHumanTrainingDialogue())throw new InvalidDataException("Installed training acknowledgement is unavailable.");game.TickStory();ticks++;inputGates++;
        Canonical();Pcm("training-phrase-0-0-confirm-43",43);
        var held=0;
        while(game.HumanTrainingActive)
        {
            if(ticks>4096)throw new InvalidDataException("Installed training scene did not finish.");
            if(game.CanAdvanceHumanTraining){if(++held==8){if(!game.ConfirmHumanTrainingDialogue())throw new InvalidDataException("Installed training input failed.");inputGates++;held=0;}}else held=0;
            if((ticks&31)==0)Canonical();game.TickStory();ticks++;
            if(Resources()!=resources)throw new InvalidDataException("Installed training changed earned records or gameplay resources.");
        }
        if(owner.Confirmations!=4||inputGates!=4||owner.Audio!.Events.Count!=27||game.State.Story?.Scene is not{Kind:PcEarlySceneKind.Caption,Step:4})throw new InvalidDataException("Installed training lost a gate, sound event or caption handoff.");
        var pages=0;while(game.State.Dialogue is not null&&pages++<20)game.AdvanceDialogue();
        if(game.State.Story is not null||game.State.Map!=3||game.State.Party.Single().Curve!=1||game.State.Party[0].Level!=5)throw new InvalidDataException("Installed training did not restore Gohan field control.");
        var resultSave=game.Save();if(PcSession.Restore(content,resultSave).Save()!=resultSave)throw new InvalidDataException("Installed Gohan field save differs.");
        if(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input)))!=digest)throw new InvalidDataException("Installed training check changed the fixture.");
        File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,Mode="independent-pc-installed-human-training",InputSha256=digest,SceneTicks=ticks,InputGates=inputGates,SourceSoundEvents=owner.Audio.Events.Count,SavedPcmChecks=pcmChecks,SavedFutures=futures,RasterChecks=rasters,Map=game.State.Map,Level=game.State.Party[0].Level,RuntimeVersion=Version(),Assemblies=Inspect(),SourceSaveReadOnly=true,AssistedSceneFixture=true,NoGameWindow=true,NoAudioDevice=true,NoPlayerFilesChanged=true,NoRomRequired=true,NoEmulatorCore=true,WholeDspMixParityProven=false,CampaignComplete=false}));
    }
    internal static void Saved(PcContent content,string input,string report)
    {
        var source=File.ReadAllText(input);var digest=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input)));var game=PcSession.LoadSave(content,source);Canonical();
        if(game.NativeKiTrainingActive){SavedNativeKi(content,game,input,digest,report);return;}
        var savedPcmChecks=0;var transformation=game.ActiveTransformation;var savedOwner=game.State.Battle?.Presentation;var arrival=game.LateGokuMovieActive&&!game.NativeGokuReturnActive;var intro=game.FinalFriezaIntroActive||game.FinalApproachAudioFrame is not null;
        if(savedOwner?.SyougekihaResultCaption is not null)
        {
            // This saved owner is past the qualified movie's completion.
            // Its held final picture is not a request to restart that phrase.
            var audio=new PcAudioBank(Path.Combine(AppContext.BaseDirectory,"content","audio.pcaudio"));
            var mixer=new PcAudioMixer(audio){Volume=1};
            var playback=new PcBattleAudioPlayback(audio,mixer);
            playback.Synchronize(game);
            if(playback.ActiveCue is not null||playback.SamplePosition is not null)
                throw new InvalidDataException("Installed saved result caption replayed its completed movie sound.");
            var releaseCue=game.MotionAudioReleaseCue;
            var releasePosition=game.MotionAudioReleasePosition;
            if(releaseCue is not null&&mixer.EffectPosition(releaseCue)!=releasePosition)
                throw new InvalidDataException("Installed saved result sound tail did not resume its exact PCM cursor.");
            if(mixer.EffectVoices!=(releaseCue is null?0:1))
                throw new InvalidDataException("Installed saved result caption started an extra movie sound voice.");
            savedPcmChecks++;
            var samples=new short[512];
            mixer.Mix(samples);
            for(var sample=0;sample<samples.Length;sample++)
            {
                var expected=0;
                if(releaseCue is not null)
                {
                    var sourceSamples=audio.Clip(releaseCue).Samples;
                    var position=releasePosition!.Value*2+sample;
                    if(position<sourceSamples.Length)expected=sourceSamples[position];
                }
                if(samples[sample]!=(short)expected)
                    throw new InvalidDataException(releaseCue is null?
                        "Installed saved result caption replayed sound after its movie ended.":
                        "Installed saved result sound tail differs from bundled source samples.");
            }
            savedPcmChecks++;
        }
        else if(transformation is{From:30}||game.DendeDeathActive||transformation is not null&&game.State.NativeEffectAudioHistory is not null)
        {
            var audio=new PcAudioBank(Path.Combine(AppContext.BaseDirectory,"content","audio.pcaudio"),deferSamples:true);
            var copy=PcSession.Restore(content,game.Save());var mixer=new PcAudioMixer(audio){Volume=1};var restoredMixer=new PcAudioMixer(audio){Volume=1};
            new PcBattleAudioPlayback(audio,mixer).Synchronize(game);new PcBattleAudioPlayback(audio,restoredMixer).Synchronize(copy);
            if(game.State.NativeEffectAudioHistory is{} history&&(history.Plan().MissingCommands.Count!=0||mixer.NativeEffectPosition!=PcNativeEffectAudioPlan.SampleAt(history.Frame)||restoredMixer.NativeEffectPosition!=mixer.NativeEffectPosition))
                throw new InvalidDataException("Installed Namek component PCM lost its saved source clock.");
            if(transformation is{From:not 30} timed)
            {
                var clip=content.Data.BattleArtwork!.Skills!.Clips[timed.Clip].Motion;
                var key=PcBattleAudioPlayback.Key(clip);var position=checked((int)((long)(timed.FullFrame??timed.Frame)*PcAudioBank.SampleRate/60));
                var expected=position<audio.Clip(key).Frames?(int?)position:null;
                if(mixer.EffectPosition(key)!=expected||restoredMixer.EffectPosition(key)!=expected)
                    throw new InvalidDataException("Installed transformation mixed phrase lost its saved PCM cursor.");
                savedPcmChecks++;
            }
            var actual=new short[256];var restored=new short[256];mixer.Mix(actual);restoredMixer.Mix(restored);
            if(!actual.SequenceEqual(restored))throw new InvalidDataException("Installed Namek saved component PCM differs.");savedPcmChecks++;
        }
        else if((savedOwner is not null||transformation is not null||arrival||intro)&&content.Data.BattleArtwork is{} art)
        {
            var motion=arrival||intro?null:game.ActiveSuperSaiyan is{} super?art.Skills!.Clips[super.Clip].Motion:transformation is{} scene?art.Skills!.Clips[scene.Clip].Motion:savedOwner!.SkillClip is{} skill?art.Skills?.Clips[skill].Motion:savedOwner.MotionClip is{} physical?art.Motion?.Clips[physical]:null;
            if(arrival||intro||motion is{Cues.Length:>0})
            {
                var audio=new PcAudioBank(Path.Combine(AppContext.BaseDirectory,"content","audio.pcaudio"));var mixer=new PcAudioMixer(audio){Volume=1};var playback=new PcBattleAudioPlayback(audio,mixer);playback.Synchronize(game);
                var key=intro?PcFinalFriezaIntro.AudioCue:arrival?content.Data.LateGoku!.AudioCue:PcBattleAudioPlayback.Key(motion!);
                var frame=intro?(game.FinalApproachAudioFrame??game.State.Story!.FinalFrieza!.IntroFrame!.Value):arrival?game.State.Story!.ThirdFrieza!.ArrivalFrame!.Value:transformation?.FullFrame??transformation?.Frame??savedOwner!.Frame;
                if(game.ActiveSuperSaiyan is{} movie&&movie.Gates.Any(g=>g.Frame==frame))frame++;
                var cursor=checked((int)((long)frame*PcAudioBank.SampleRate/60));
                var audible=cursor<audio.Clip(key).Frames;
                if(audible?(playback.ActiveCue!=key||mixer.EffectPosition(key)!=cursor):(playback.ActiveCue is not null||mixer.EffectPosition(key) is not null))
                    throw new InvalidDataException("Installed saved battle did not resume its exact PCM cursor.");savedPcmChecks++;
                var expectedVoices = new List<(string Cue, int Position)>();
                if (audible&&!game.SuperSaiyanNeedsConfirmation) expectedVoices.Add((key, cursor));
                if (game.MotionAudioReleaseCue is { } releaseCue)
                {
                    var releasePosition = game.MotionAudioReleasePosition!.Value;
                    if (releaseCue != key && mixer.EffectPosition(releaseCue) != releasePosition)
                        throw new InvalidDataException("Installed saved sound tail did not resume its exact PCM cursor.");
                    expectedVoices.Add((releaseCue, releasePosition));
                }
                var samples = new short[512];
                mixer.Mix(samples);
                for (var sample = 0; sample < samples.Length; sample++)
                {
                    var expected = 0;
                    foreach (var voice in expectedVoices)
                    {
                        var sourceSamples = audio.Clip(voice.Cue).Samples;
                        var position = voice.Position * 2 + sample;
                        if (position < sourceSamples.Length) expected += sourceSamples[position];
                    }
                    if (samples[sample] != (short)Math.Clamp(expected, short.MinValue, short.MaxValue))
                        throw new InvalidDataException("Installed saved battle PCM differs from bundled source samples.");
                }
                savedPcmChecks++;
            }
        }

        var radarTicks=0;while(game.RadarActive&&(!game.RadarNeedsInput||game.State.Radar is{Drawn:false})&&radarTicks<8){game.TickRadar();radarTicks++;Canonical();}
        if(game.RadarActive&&!game.RadarNeedsInput)throw new InvalidDataException("Saved Radar failed to reach input.");
        var utilityTicks=0;while(game.CardUtilityActive&&!game.CardUtilityNeedsConfirmation&&utilityTicks<1024){game.TickCardUtility();utilityTicks++;if((utilityTicks&31)==0)Canonical();}
        if(game.CardUtilityActive&&!game.CardUtilityNeedsConfirmation)throw new InvalidDataException("Saved utility card did not complete.");
        // Match the actual host: a saved reward caption owns input and must
        // finish before the ship/Piccolo return story is allowed to advance.
        var rewardTicks=0;
        while(game.VictoryPresentationActive&&game.VictoryCaptionGate is not{Kind:DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Page or DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Confirmation}&&rewardTicks<8192)
        {game.TickVictoryPresentation();rewardTicks++;if((rewardTicks&31)==0)Canonical();}
        if(game.VictoryPresentationActive&&rewardTicks==8192)throw new InvalidDataException("Saved reward caption exceeded bounded continuation.");
        var from=game.ActiveEnding?.Phase;var ticks=0;var rounds=0;var scouterTicks=0;
        while(game.ScouterScanning&&game.State.Dialogue is null&&scouterTicks<16384)
        {if(game.State.Battle!.ScouterScan!.Phase==PcScouterPhase.Broken)game.ConfirmBrokenScouter();else game.TickScouter();scouterTicks++;if((scouterTicks&31)==0)Canonical();}
        if(game.ScouterScanning&&game.State.Dialogue is null)throw new InvalidDataException("Installed Scouter scan exceeded bounded continuation.");
        while(!game.SaiyanArrivalWaiting&&!game.EarthDragonWaiting&&!game.DendeDeathNeedsConfirmation&&!game.GokuReturnNeedsConfirmation&&!game.FinalApproachNeedsConfirmation&&!game.VictoryPresentationActive&&!(game.AnimatesDialogueStory&&game.State.Dialogue is not null)&&game.StoryNeedsTicks&&!game.NamekCaveBoulderActive&&!game.CanAdvanceOpening&&!game.CanAdvanceHumanTraining&&ticks<16384){game.TickStory();ticks++;if((ticks&255)==0)Canonical();}
        if(!game.SaiyanArrivalWaiting&&!game.EarthDragonWaiting&&!game.DendeDeathNeedsConfirmation&&!game.GokuReturnNeedsConfirmation&&!game.FinalApproachNeedsConfirmation&&!game.VictoryPresentationActive&&!(game.AnimatesDialogueStory&&game.State.Dialogue is not null)&&game.StoryNeedsTicks&&!game.NamekCaveBoulderActive&&!game.CanAdvanceOpening&&!game.CanAdvanceHumanTraining)throw new InvalidDataException("Installed saved story exceeded bounded ending continuation.");
        var revealTicks=0;var revealBefore=game.State.Dialogue?.Reveal?.Cursor;
        while(game.DialogueTextRevealing&&revealTicks<8192){game.TickDialogueText();revealTicks++;if((revealTicks&31)==0)Canonical();}
        if(game.DialogueTextRevealing)throw new InvalidDataException("Installed text reveal exceeded its bounded continuation.");
        if(game.State.Phase==PcPhase.Battle&&game.State.Battle?.SpiritBomb is{Charge:>=128} spirit&&game.AvailableSkills(spirit.Owner,-1).Contains(PcSession.KeepSpiritBomb))
        {
            var target=game.State.Battle.Enemies.FindIndex(e=>e.Hp>0&&!e.Unavailable&&e.BattlePresent);game.CommitRound(new[]{new PcOrder(spirit.Owner,-1,PcSession.KeepSpiritBomb,target)});rounds++;
            while(game.State.Battle is{} b&&b.EventCursor<b.Events.Count){if(game.BattlePresentationActive)game.TickBattlePresentation();else game.AdvanceEvent();}Canonical();
        }
        var planningTicks=0;while(game.FinalPlanningActive&&planningTicks<54){game.TickFinalPlanning();planningTicks++;Canonical();}
        if(game.FinalPlanningActive)throw new InvalidDataException("Saved final battle planning exceeded its entrance.");
        bool CometFrame()=>game.State.Battle is{Presentation:{} p,NativeSkills:{} skills}&&skills.GetValueOrDefault(p.Event)?.Action==41;
        bool TrainingCaptionFrame()=>game.State.Battle?.Presentation?.TrainingCaption is not null;
        var battleTicks=0;while(game.BattlePresentationActive&&game.State.Battle?.Presentation?.NativeResult?.CardRefusal!=true&&!CometFrame()&&!TrainingCaptionFrame()&&battleTicks<32){PcBattleRenderer.Render(game);game.TickBattlePresentation();battleTicks++;Canonical();}
        var battleFrame=game.State.Phase==PcPhase.Battle&&game.State.Battle?.Presentation is not null;
        var nativeDialogue = PcDialogueRenderer.Available(game);
        var refusalFrame=game.State.Battle?.Presentation?.NativeResult?.CardRefusal==true;var cometFrame=CometFrame();var trainingCaptionFrame=TrainingCaptionFrame();
        byte[] pixels = game.BattleRecoveryActive ? PcFieldMenuRenderer.RenderBattleRecovery(game,new(PcBattleUiMode.Commands,0,0,0,0,0,[]))
            : refusalFrame||cometFrame||trainingCaptionFrame ? PcBattleUiRenderer.Render(game,new(PcBattleUiMode.Playback,0,0,0,0,0,[]))
            : game.VictoryPresentationActive ? game.RenderVictoryPresentation()!
            : game.TransformationActive ? PcTransformationRenderer.Render(game)
            : game.State.Phase==PcPhase.Battle&&!battleFrame ? PcBattleUiRenderer.Render(game,new(PcBattleUiMode.Commands,0,0,0,0,0,[]))
            : battleFrame ? PcBattleRenderer.Render(game)
            : game.State.Story?.Scene is not null ? PcEarlyStoryRenderer.Render(game)
            : PcFieldRenderer.Render(game, 256, nativeDialogue||game.State.ChaseField?.IslandArrival is not null ? 239 : 224);
        pixels = PcDialogueRenderer.Compose(game, pixels, displayFrame: 0);
        var nativeSecondEnding=game.ActiveEnding is{Second.Native:not null,Phase:PcEndingPhase.SecondCredits or PcEndingPhase.EndReveal or PcEndingPhase.EndCard};
        var nativeFirstEnding=game.ActiveEnding is{FirstCredits:not null,Phase:PcEndingPhase.FirstCredits or PcEndingPhase.EndReveal or PcEndingPhase.EndCard};
        var porungaFullFrame=game.State.Story?.Dende is not null&&content.Data.Dende.MovieFooters is not null;
        var expectedHeight = porungaFullFrame||refusalFrame||cometFrame||trainingCaptionFrame||nativeFirstEnding||nativeSecondEnding||game.State.Phase==PcPhase.Battle&&!battleFrame||game.NativeFinalApproachActive||game.DendeDeathActive||game.ActiveTransformation?.FullFrame is not null||game.State.Story?.Chase?.Island is not null||game.State.Story?.ThirdFrieza?.Island is not null||game.State.ChaseField?.IslandArrival is not null||game.State.Story?.Chase is{RepeatMovie:true}||game.EarthDragonActive||game.SaiyanArrivalActive||game.State.Story?.Guards is{FullMovie:true} or{RunnerEntryFrame:not null} or{EscapeEntryFrame:not null} or{EscapeReturnFrame:not null} ? 239 : game.VictoryPresentationActive ? PcBattleUiRenderer.Height : nativeDialogue ? 239
            : battleFrame ? PcBattleRenderer.Height
            : game.OpeningActive ? game.OpeningFrameHeight
            : game.LateGokuMovieActive || game.HumanTrainingActive ? 239 : 224;
        if (pixels.Length != 256 * expectedHeight * 4)
            throw new InvalidDataException("Installed saved renderer lost its frame.");
        if(game.ActiveEnding?.Phase==PcEndingPhase.EndCard)
        {
            var endCard=content.Pixels(content.Data.Ending.EndCard);
            if(nativeFirstEnding||nativeSecondEnding)
            {
                var fullCard=new byte[256*239*4];for(var at=3;at<fullCard.Length;at+=4)fullCard[at]=255;endCard.CopyTo(fullCard,0);
                if(!pixels.SequenceEqual(fullCard))throw new InvalidDataException("Installed full-viewport END card differs from bundled artwork.");
            }
            else if(!pixels.SequenceEqual(endCard))throw new InvalidDataException("Installed END card differs from bundled artwork.");
        }
        Canonical();if(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input)))!=digest)throw new InvalidDataException("Installed verification changed its input save.");
        File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,Mode="independent-pc-saved-continuation",InputSha256=digest,LegacyImported=game.State.LegacyImport is not null,LegacySourceSha256=game.State.LegacyImport?.SourceSha256,PiccoloBattleEligible=game.State.PiccoloField is null?(bool?)null:game.PlanningPlayers.Contains(0),ContentIdentity=content.Identity,RadarTicks=radarTicks,RadarAwaitingInput=game.RadarNeedsInput,SearchEffectPhase=game.State.Story?.Search?.Effect?.Phase,CardUtilityTicks=utilityTicks,UtilityAwaitingInput=game.CardUtilityNeedsConfirmation,RewardCaptionTicks=rewardTicks,RewardCaptionOpen=game.VictoryPresentationActive,StoryTicks=ticks,TextSpeed=game.TextSpeed,TextRevealTicks=revealTicks,TextRevealBefore=revealBefore,DialogueChoice=game.State.Dialogue?.Choice,Zeni=game.State.Zeni,TrainingSessions=game.State.TrainingAllowance?.Remaining,TextRevealAfter=game.State.Dialogue?.Reveal?.Cursor,OpeningAwaitingInput=game.CanAdvanceOpening,CaveBoulderAwaitingInput=game.NamekCaveBoulderActive,ScouterTicks=scouterTicks,ActualBattleRounds=rounds,SavedBattlePcmChecks=savedPcmChecks,SavedTransformationFrom=transformation?.From,SavedTransformationPlayer=transformation?.Player,FinalPlanningTicks=planningTicks,BattlePresentationTicks=battleTicks,BattleFrameRendered=battleFrame,BattleRecoveryFrameRendered=game.BattleRecoveryActive,NativeRefusalFrameRendered=refusalFrame,PurpleCometFrameRendered=cometFrame,TrainingCaptionFrameRendered=trainingCaptionFrame,PorungaFullFrameRendered=porungaFullFrame,EnemyBattlePower=game.State.Battle?.Enemies.Select(e=>new{e.Id,e.Bp}).ToArray(),NativeFieldDialogue=nativeDialogue,EndingBefore=from,EndingAfter=game.ActiveEnding?.Phase,EarlyFriezaOrigin=game.State.Story?.ThirdFrieza?.Ending is not null,FinalFriezaOrigin=game.State.Story?.FinalFrieza?.Ending is not null,Phase=game.State.Phase,Encounter=game.State.Battle?.Encounter,Story=game.State.Story?.Stage,CuiContact=game.State.Story?.Cui?.Contact,PendingFieldScript=game.State.PendingFieldScript,FrameSha256=Convert.ToHexString(SHA256.HashData(pixels)),RuntimeVersion=Version(),Assemblies=Inspect(),AssistedSavedFixture=true,SourceSaveReadOnly=true,NoGameWindow=true,NoAudioDevice=true,NoPlayerFilesChanged=true,NoRomRequired=true,NoEmulatorCore=true,CampaignComplete=false}));
        void Canonical(){var saved=game.Save();if(PcSession.Restore(content,saved).Save()!=saved)throw new InvalidDataException("Installed saved future is not canonical.");}
    }
    private static string Version()=>typeof(PcSession).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute),false).Cast<System.Reflection.AssemblyInformationalVersionAttribute>().Single().InformationalVersion;
}
