using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;
internal static class PcFinalIntroChecks
{
    internal static void Run(PcContent content,byte[] rom,string inputPath,string audioPath,string output)
    {
        var checks=0;var rasters=0;var futures=0;var guards=0;var pcm=0;var pages=0;
        void Check(bool value,string why){checks++;if(!value)throw new Exception(why);}
        var input=JsonDocument.Parse(File.ReadAllText(inputPath)).RootElement;var path=input.GetProperty("Introduction").GetString()!;var original=File.ReadAllBytes(path);
        string Json(object v)=>JsonSerializer.Serialize(v);
        void Step(PcSession s,Action<PcSession> action)
        {
            var save=s.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Canonical final-camera save");action(s);action(copy);
            Check(s.Save()==copy.Save(),"Final camera saved continuation matches");Check(PcSession.Restore(content,s.Save()).Save()==s.Save(),"Final camera future validates");futures++;
        }
        void Reject(PcSession s,Action<PcSave> edit)
        {
            var d=JsonSerializer.Deserialize<PcSave>(s.Save())!;edit(d);try{PcSession.Restore(content,Json(d));}catch(InvalidDataException){guards++;return;}throw new Exception("Malformed final camera accepted");
        }
        string Resources(PcSession s)=>Json(new{s.State.Party,s.State.StoredParty,s.State.Inventory,s.State.Hand,s.State.Zeni,s.State.AttackRandom,s.State.DefenseRandom,s.State.LateFriezaField,s.State.StoredGravityWins});
        var legacy=PcSession.Restore(content,System.Text.Encoding.UTF8.GetString(original));
        Check(!legacy.FinalFriezaIntroActive&&legacy.State.Story!.FinalFrieza is{Remaining:16,IntroFrame:null},"Old in-progress delay is not rewound to replay the new camera");
        for(var i=0;i<16;i++)Step(legacy,s=>s.TickStory());Check(legacy.State.Dialogue?.Script==282,"Legacy16-tick continuation preserved");
        // Reuse the retained contact's exact field/resources in a private test
        // fixture. No route, statistics, training or player files are replayed.
        var state=JsonSerializer.Deserialize<PcSave>(System.Text.Encoding.UTF8.GetString(original))!;state.Story=null;state.TestAssisted=true;
        var game=PcSession.Restore(content,Json(state));Step(game,s=>s.Move(0,-1));
        Check(game.FinalFriezaIntroActive&&game.State.Battle is null&&game.State.Story!.FinalFrieza is{IntroFrame:0,Remaining:16},"Actual retained NPC contact starts the noncombat camera");
        var resources=Resources(game);var reference=new PcFinalFriezaIntroReference(rom,content);
        Check(reference.Views.Length==PcFinalFriezaIntro.FrameCount&&reference.SoundFrame==PcFinalFriezaIntro.SoundFrame,"Native finite camera and cue match the source class-two curve");
        var outputDir=Path.GetDirectoryName(Path.GetFullPath(output))!;var captures=PcCapturePaths.Root(content,outputDir);
        File.WriteAllText(PcCapturePaths.State(content,outputDir,"final-camera-start"),game.Save());
        Reject(game,s=>s.Story!.FinalFrieza!.IntroFrame=-1);Reject(game,s=>s.Story!.FinalFrieza!.IntroFrame=PcFinalFriezaIntro.FrameCount);
        Reject(game,s=>s.Story!.FinalFrieza!.Remaining=15);Reject(game,s=>s.Story!.FinalFrieza!.Phase=PcFinalFriezaPhase.Introduction);
        var bank=new PcAudioBank(audioPath);PcAudioCues.ValidateGameBank(bank);var mixer=new PcAudioMixer(bank){Volume=1};var sound=new PcBattleAudioPlayback(bank,mixer);
        for(var frame=0;frame<PcFinalFriezaIntro.FrameCount;frame++)
        {
            Check(game.State.Story!.FinalFrieza!.IntroFrame==frame&&game.FinalFriezaIntroActive,"Saved camera cursor follows native ticks");
            Check(reference.Views[frame]==PcFinalFriezaIntro.View(frame),"Exact source camera coefficients/scroll");
            var pixels=PcEarlyStoryRenderer.Render(game);Check(pixels.SequenceEqual(reference.Render(frame)),"Native reused RGBA portrait matches original tile renderer");rasters++;
            Check(Resources(game)==resources&&game.State.Dialogue is null&&game.State.Battle is null,"Camera cannot resolve combat,heal,spend or alter waiting records");
            Check(!game.CanOpenCharacterTools&&!game.CanReorderParty&&PcAudioCues.ForSession(game)=="music-0-0C","Camera owns input and retains field score");
            sound.Synchronize(game);Check(sound.ActiveCue==PcFinalFriezaIntro.AudioCue&&mixer.EffectVoices==1,"One persistent camera sound voice");
            if(frame is 0 or 1 or 32 or 33 or 43||frame==PcFinalFriezaIntro.FrameCount-1)
            {
                var restored=PcSession.Restore(content,game.Save());var m=new PcAudioMixer(bank){Volume=1};var playback=new PcBattleAudioPlayback(bank,m);playback.Synchronize(restored);
                var cursor=frame*PcAudioBank.SampleRate/60;Check(playback.SamplePosition==cursor,"Saved camera resumes exact PCM cursor");var samples=new short[512];m.Mix(samples);
                Check(samples.SequenceEqual(bank.Clip(PcFinalFriezaIntro.AudioCue).Samples.AsSpan(cursor*2,512).ToArray()),"Saved camera samples match converted sound");pcm++;
                if(frame is 0 or 43||frame==PcFinalFriezaIntro.FrameCount-1)File.WriteAllBytes(Path.Combine(captures,$"final-camera-{frame}.rgba"),pixels);
                if(frame==43)File.WriteAllText(PcCapturePaths.State(content,outputDir,"final-camera-middle"),game.Save());
                Step(game,s=>s.TickStory());
            }
            else game.TickStory();
        }
        Check(!game.FinalFriezaIntroActive&&game.State.Story!.FinalFrieza is{IntroFrame:null,Remaining:16},"Camera completes before the original wait");
        Check(PcAudioCues.ForSession(game)=="music-2-06","Battle-scene score follows the field-camera handoff");
        for(var i=0;i<16;i++)Step(game,s=>s.TickStory());Check(game.State.Dialogue?.Script==282&&Resources(game)==resources,"Original introduction pages start after camera and16 ticks without resource grants");
        while(game.State.Dialogue is not null)
        {
            for(var i=0;game.DialogueTextRevealing&&i<4096;i++)game.TickDialogueText();
            Step(game,s=>s.AdvanceDialogue());if(++pages>8)throw new Exception("Unbounded final dialogue");
        }
        Check(pages==5&&game.State.Battle is{Encounter:86,Round:3,Enemies.Count:1}&&game.State.Battle.Enemies[0].Id==56,"Five original pages restore final Frieza at the existing starting round");
        var battle=game.State.Battle!;var cached=game.State.LateFriezaField!;
        Check(battle.Enemies[0].Hp==cached.Opponent.Hp&&battle.Enemies[0].MaxHp==cached.Opponent.MaxHp,"Final Frieza retains the cached real HP/maxHP");
        Check(game.State.Party.Select(p=>p.RosterIdentity??p.Curve).SequenceEqual(new[]{(int?)0}.Concat(cached.ReadyOrder.Select(i=>(int?)i))),"Waiting roster order is retained");
        File.WriteAllText(PcCapturePaths.State(content,outputDir,"final-camera-battle"),game.Save());
        game.State.Hand[0]=new(8,8,0);Step(game,s=>s.CommitRound([new(0,0,0,0)]));
        Check(game.State.Battle!.Events.Count>0,"Following actual final-battle round executes");
        while(game.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(game,s=>s.AdvanceEvent());
        Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).Equals(input.GetProperty("Sha256").GetString(),StringComparison.OrdinalIgnoreCase),"Retained input save unchanged");
        var report=new{Passed=true,Checks=checks,MovieFrames=PcFinalFriezaIntro.FrameCount,ExactSourceRasters=rasters,SavedFutures=futures,MalformedRejected=guards,ExactSavedPcm=pcm,OriginalDialoguePages=pages,ActualFollowingRounds=1,LegacyContinuationPreserved=true,ReusedPortraitSha256=reference.TextureSha256,NewImages=0,ContentIdentity=content.Identity,CaptureDirectory=captures,OriginalCpuExecuted=false,GameWindowOpened=false,AudioDeviceOpened=false,PlayerFilesTouched=false,HumanKiSessionsUsed=0,CampaignComplete=false};
        File.WriteAllText(output,Json(report));Console.WriteLine("PASS final Frieza introduction: "+Json(report));
    }
}
