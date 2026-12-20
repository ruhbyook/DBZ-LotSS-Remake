using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcThirdFriezaMusicChecks
{
    internal static object Run(PcContent content,string input,string sourceDirectory,string audioPath,string report)
    {
        var checks=0;var futures=0;var pages=0;var pictures=0;var sourceStates=new List<object>();
        void Check(bool value,string why){checks++;if(!value)throw new InvalidOperationException(why);}
        string Hash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
        string Json(object? value)=>JsonSerializer.Serialize(value);
        // Reuse the qualified1598 entry endpoints and terminal, without running
        // the original CPU, replaying the campaign or opening an audio device.
        foreach(var name in new[]{"frame1.state.json","frame33.state.json","source-last.state.json"})
        {
            var path=Path.Combine(sourceDirectory,name);using var source=JsonDocument.Parse(File.ReadAllText(path));
            var memory=Convert.FromBase64String(source.RootElement.GetProperty("Memory").GetString()!);
            Check(memory[0xEA3]==85&&memory[0x72C]+256*memory[0x72D]==280,"Retained original encounter85/message280 context");
            Check(memory[0x1303]==2&&memory[0x1307]==1&&memory[0x1306]==0,"Retained original introduction keeps program2/score1");
            sourceStates.Add(new{File=name,Sha256=Hash(path),Owner=memory[0x25],Bank=memory[0x1303],Music=memory[0x1307]});
        }
        var sourceReport=Path.Combine(sourceDirectory,"report.json");using(var source=JsonDocument.Parse(File.ReadAllText(sourceReport)))
        {
            Check(source.RootElement.GetProperty("fullOriginalEveryFrameMemoryHardwareImageWrites").GetBoolean()&&source.RootElement.GetProperty("coldDiskExact").GetBoolean()&&source.RootElement.GetProperty("frames").GetInt32()==33,"Existing source/native entry qualification retained");
        }
        var inputHash=Hash(input);var game=PcSession.Restore(content,File.ReadAllText(input));
        Check(game.State.Story?.ThirdFrieza is{Phase:PcThirdFriezaPhase.Introduction,SuspendedBattle.Encounter:85}&&game.State.Dialogue?.Script==280,"Retained native request enters actual third-Frieza introduction");
        var start=game.Save();var bank=new PcAudioBank(audioPath);var clip=bank.Clip("music-2-01");
        Check(clip.LoopStart is not null&&clip.Samples.Any(s=>s!=0),"Existing qualified battle PCM supplies a nonempty source loop");
        void Presentation(PcSession play,int damaged)
        {
            var saved=play.Save();var hud=play.ThirdFriezaIntroductionHud??throw new InvalidOperationException("Missing third-Frieza introduction HUD.");
            Check(play.ThirdFriezaIntroductionActive,"Message280 owns a suspended battle presentation");
            Check(hud.Party.Select(p=>(p.Id,p.Hp,p.Ki,p.Bp)).SequenceEqual(play.State.Party.Select(p=>(p.Id,p.Hp,p.Ki,p.Bp)))&&hud.Enemies.Select(p=>(p.Id,p.Hp,p.Ki,p.Bp)).SequenceEqual(play.State.Story!.ThirdFrieza!.SuspendedBattle!.Enemies.Select(p=>(p.Id,p.Hp,p.Ki,p.Bp))),"Introduction HUD uses live party and actual retained enemy values");
            Check(hud.Enemies is[{Id:55,Hp:500,Ki:400}],"Actual third-form opponent is displayed before planning");
            if(damaged>=0)Check(hud.Party[damaged] is{Hp:1,Ki:0},"Damaged party remains damaged in the live presentation");
            // Isolated presentation comparison, with no action or earned result.
            // Normal battles keep their existing public rendering behavior.
            var state=JsonSerializer.Deserialize<PcSave>(saved)!;state.TestAssisted=true;state.Phase=PcPhase.Battle;state.Story!.Scene=null;state.Dialogue=null;
            state.Battle=state.Story.ThirdFrieza!.SuspendedBattle;state.Story.ThirdFrieza.SuspendedBattle=null;state.Story.ThirdFrieza.Phase=PcThirdFriezaPhase.ThirdBattle;
            var normal=PcSession.Restore(content,Json(state));var normalSaved=normal.Save();var arena=PcBattleRenderer.Render(normal);
            var expected=new byte[256*224*4];for(var i=3;i<expected.Length;i+=4)expected[i]=255;arena.CopyTo(expected,256*PcBattleRenderer.FirstRow*4);
            Check(PcEarlyStoryRenderer.Render(play).SequenceEqual(expected)&&PcEarlyStoryRenderer.Render(play).SequenceEqual(expected),"Message280 renders the existing battle arena and actors instead of the overworld");
            Check(play.Save()==saved&&normal.Save()==normalSaved,"Suspended and ordinary battle rendering are read-only");pictures++;
        }
        for(var variant=0;variant<2;variant++)
        {
            game=PcSession.Restore(content,start);var damaged=-1;
            if(variant==1)
            {
                var state=JsonSerializer.Deserialize<PcSave>(game.Save())!;state.TestAssisted=true;damaged=state.Party.FindIndex(p=>p.Hp>0);state.Party[damaged].Hp=1;state.Party[damaged].Ki=0;game=PcSession.Restore(content,Json(state));
            }
            var battle=Json(game.State.Story!.ThirdFrieza!.SuspendedBattle);
            string Resources()=>Json(new{game.State.Party,game.State.StoredParty,game.State.Inventory,game.State.Hand,game.State.Zeni,game.State.AttackRandom,game.State.DefenseRandom});
            var resources=Resources();var mixer=new PcAudioMixer(bank){Volume=1};var routePages=0;
            while(game.State.Dialogue is not null)
            {
                Check(routePages<32,"Bounded real introduction dialogue");var saved=game.Save();var copy=PcSession.Restore(content,saved);
                Check(copy.Save()==saved&&PcAudioCues.ForSession(game)=="music-2-01"&&PcAudioCues.ForSession(copy)=="music-2-01","Every saved introduction page keeps the captured source score");futures++;Presentation(game,damaged);Presentation(copy,damaged);
                mixer.SetMusic(PcAudioCues.ForSession(game));var position=mixer.MusicPosition;
                var samples=new short[2048];mixer.Mix(samples);
                Check(samples.SequenceEqual(clip.Samples.AsSpan(position*2,samples.Length).ToArray()),"Waiting page plays the existing exact PCM samples");
                var after=mixer.MusicPosition;mixer.SetMusic(PcAudioCues.ForSession(game));
                Check(after==position+1024&&mixer.MusicPosition==after&&game.Save()==saved,"A player-held page continues music without restarting or changing gameplay");
                game.AdvanceDialogue();copy.AdvanceDialogue();Check(game.Save()==copy.Save(),"Real acknowledgement has an exact saved future");pages++;routePages++;
                Check(Resources()==resources,"Introduction presentation grants no stats, healing, cards, rewards or random changes");
            }
            Check(!game.ThirdFriezaIntroductionActive&&game.ThirdFriezaIntroductionHud is null&&game.State.Story?.ThirdFrieza is{Phase:PcThirdFriezaPhase.ThirdBattle,SuspendedBattle:null}&&game.State.Battle is{Encounter:85,Round:1},"Actual acknowledgement releases the retained battle planning owner");
            Check(Json(game.State.Battle)==battle,"Actual enemy and suspended planning state survive the dialogue");
            var prior=mixer.MusicPosition;mixer.SetMusic(PcAudioCues.ForSession(game));
            Check(mixer.Music=="music-2-01"&&mixer.MusicPosition==prior,"Dialogue-to-battle score remains continuous");
            Check(PcSession.Restore(content,game.Save()).Save()==game.Save(),"Final planning save is canonical");
        }
        Check(Hash(input)==inputHash,"Retained native fixture is read-only");
        var result=new{Passed=true,Checks=checks,CanonicalFutures=futures,RealAcknowledgements=pages,ReadOnlyPresentationContexts=pictures,DamagedPartyComponent=true,LivePartyEnemyHud=true,SourceStates=sourceStates,SourceQualificationSha256=Hash(sourceReport),NativeInputSha256=inputHash,Music="music-2-01",ExistingPcmReused=true,ExistingBattleArtworkReused=true,CampaignReplay=false,OriginalCpuExecuted=false,GameWindowOpened=false,AudioDeviceOpened=false,PlayerFilesTouched=false,CampaignComplete=false};
        File.WriteAllText(report,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
