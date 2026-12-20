using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcFriezaMusicChecks
{
    internal static object Run(PcContent content,string introFixture,string legacyPath,string audioPath)
    {
        var checks=0;var futures=0;var rounds=0;var movieTicks=0;var pages=0;var samples=0;var cuePolls=0;var restarts=0;
        var bank=new PcAudioBank(audioPath);var score=bank.Clip("music-2-01");
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        string Json(object? value)=>JsonSerializer.Serialize(value);
        string Hash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
        void Step(PcSession g,Action<PcSession> action)
        {
            var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Canonical restored Frieza music owner");
            action(g);action(copy);Check(g.Save()==copy.Save(),"Music routing retains exact saved gameplay continuation");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Frieza music successor remains canonical");futures++;
        }
        void Score(PcSession g,PcAudioMixer mixer,bool restart=false)
        {
            var save=g.Save();var position=mixer.MusicPosition;
            Check(PcAudioCues.ForSession(g)=="music-2-01","Actual restored248/61/movie/271 owner selects source-proved bank2 score1");
            mixer.SetMusic(PcAudioCues.ForSession(g));
            if(restart){Check(mixer.MusicPosition==0,"Victory2 to restored score1 starts a fresh native track once");restarts++;}
            else Check(mixer.MusicPosition==position,"Adjacent restored-score owner phases retain the current native position");
            position=mixer.MusicPosition;for(var i=0;i<3;i++){mixer.SetMusic(PcAudioCues.ForSession(g));cuePolls++;}
            Check(mixer.Music=="music-2-01"&&mixer.MusicPosition==position,"Repeated cue polling never restarts the unchanged score");
            var output=new short[256];Check(position*2+output.Length<=score.Samples.Length,"Test interval remains inside qualified score PCM");
            mixer.Mix(output);Check(output.SequenceEqual(score.Samples.AsSpan(position*2,output.Length).ToArray()),"Native output uses the unchanged qualified score1 PCM exactly");samples+=output.Length/2;
            Check(g.Save()==save&&PcAudioCues.ForSession(PcSession.Restore(content,save))=="music-2-01","Cue selection and PCM mixing do not mutate saves and restored owner chooses the same song");
        }
        PcSession Win(PcSession initial)
        {
            var baseline=initial.Save();
            for(var seed=0;seed<64;seed++)
            {
                var g=PcSession.Restore(content,baseline);g.State.TestAssisted=true;g.State.AttackRandom=(ushort)seed;
                foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Bp=0x700000;p.BattlePowerBackup=p.Bp;p.Status=0;p.BodyFlags=192;}
                var e=g.State.Battle!.Enemies[0];e.Hp=1;e.Bp=1;e.Status=255;e.Attack=e.Defense=1;e.Style=0;e.BodyFlags=64;
                g.State.Hand[0]=new(8,8,0);Step(g,x=>x.CommitRound([new(x.PlanningPlayers.First(),0,0,0)]));rounds++;
                if(g.State.Phase!=PcPhase.Victory)continue;
                while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,x=>x.AdvanceEvent());return g;
            }
            throw new InvalidOperationException("Declared one-HP Frieza component did not reach actual victory");
        }
        var introHash=Hash(introFixture);var legacyHash=Hash(legacyPath);
        var retained=PcSession.Restore(content,File.ReadAllText(introFixture));
        Check(retained.State.Story?.Frieza?.Combat is{Phase:PcFriezaCombatPhase.SecondIntroduction,SuspendedBattle.Encounter:84},"Retained actual native transformation ends at271");
        var firstRequest=PcSession.Restore(content,retained.Save());firstRequest.State.TestAssisted=true;
        firstRequest.State.Dialogue=null;firstRequest.State.Story!.Frieza!.Combat=null;firstRequest.State.Story!.Frieza!.Transformation=null;
        firstRequest.State.Story!.Frieza!.Phase=PcFirstFriezaPhase.NextBattleRequest;firstRequest.State.Story!.Scene=new(){Kind=PcEarlySceneKind.NamekFirstFrieza};
        firstRequest=PcSession.Restore(content,firstRequest.Save());Step(firstRequest,x=>x.TickStory());
        var early=PcSession.LoadSave(content,File.ReadAllText(legacyPath));
        Step(early,x=>x.Move(1,0));Step(early,x=>x.ToggleFlight());
        for(var i=0;early.State.Story is null;i++){Check(i<3,"Actual imported approach reaches source first contact");Step(early,x=>x.Move(0,-1));}
        foreach(var component in new[]{(Game:firstRequest,Early:false),(Game:early,Early:true)})
        {
            var game=Win(component.Game);var mixer=new PcAudioMixer(bank){Volume=1};
            Check(PcAudioCues.ForSession(game)=="music-2-02","Actual victory retains its qualified bank2 victory score before restore41");
            mixer.SetMusic(PcAudioCues.ForSession(game));mixer.Mix(new short[256]);Check(mixer.MusicPosition==128,"Victory voice genuinely advances before the restored-score switch");
            Step(game,x=>x.CompleteVictory());if(component.Early)Step(game,x=>x.TickStory());
            Check(game.State.Dialogue?.Script==65536+248,"Actual original Frieza reward continuation reaches battle-family248");Score(game,mixer,true);
            var saw61=false;var sawMovie=false;var seen271=false;var phases=new HashSet<string>();
            for(var i=0;component.Early?game.State.Story!.Frieza!.Phase!=PcFirstFriezaPhase.CaptionFadeOut:game.State.Phase==PcPhase.Field;i++)
            {
                Check(i<2000,"Actual restore dialogue/transformation/intro completes");
                var owner=game.State.Story!.Frieza!;var phase=component.Early?owner.Phase.ToString():owner.Combat!.Phase.ToString();phases.Add(phase);
                if(game.State.Dialogue?.Script==65536+61)saw61=true;
                if(game.State.Dialogue?.Script==271)seen271=true;
                if(game.TransformationActive){sawMovie=true;movieTicks++;}
                Score(game,mixer);
                if(game.State.Dialogue is not null){Step(game,x=>x.AdvanceDialogue());pages++;}else Step(game,x=>x.TickStory());
            }
            Check(saw61&&sawMovie&&(!component.Early?seen271:!seen271),"Source248→61→movie follows its distinct normal271 or earlyPiccolo route");
            Check(component.Early?PcAudioCues.ForSession(game) is null:PcAudioCues.ForSession(game)=="music-2-01","Correct score ownership ends at the early caption or continues into the actual84 battle");
            if(!component.Early)
            {
                Score(game,mixer);var position=mixer.MusicPosition;mixer.Paused=true;var paused=new short[256];mixer.Mix(paused);
                Check(paused.All(s=>s==0)&&mixer.MusicPosition==position,"Native pause preserves the restored battle music position");mixer.Paused=false;
            }
        }
        var restoredMixer=new PcAudioMixer(bank){Volume=1};Score(retained,restoredMixer);
        Check(restoredMixer.MusicPosition==128,"A fresh native audio host starts its selected271 cue from the existing PCM beginning");
        var neutral=PcSession.New(content,skipOpening:true);Check(PcAudioCues.ForSession(neutral)!="music-2-01","No global40/41 alias changes ordinary field music");
        Check(Hash(introFixture)==introHash&&Hash(legacyPath)==legacyHash,"Both retained inputs remain read-only");
        return new{Passed=true,Checks=checks,ExactSavedFutures=futures,AssistedWinningRounds=rounds,TransformationTicks=movieTicks,DialogueSteps=pages,QualifiedPcmFrames=samples,RepeatedCuePolls=cuePolls,VictoryToScoreRestarts=restarts,
            SourceScore=1,SourceBank=2,ExistingQualifiedPcm=true,Global40Alias=false,Global41Alias=false,NewSaveFields=0,Source41FadeEnvelopeReproduced=false,MusicPhaseSerialized=false,
            AssistedBoundaryAndKoComponents=true,OriginalCpuExecuted=false,SpcExecuted=false,AudioDeviceOpened=false,PlayerFilesTouched=false,EarnedCampaignClaim=false,FullCampaignComplete=false};
    }
}
