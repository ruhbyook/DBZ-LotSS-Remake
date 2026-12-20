using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyLegacyShockwave(PcContent content,string audioPath,string fixtures,string original,string output)
    {
        if(Directory.Exists(output))throw new IOException("Choose fresh legacy shockwave evidence.");Directory.CreateDirectory(output);
        var checks=0;var frames=0;var futures=0;var saves=0;var pcmWindows=0;double maxControlMilliseconds=0;var cases=new List<object>();
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        var bank=LoadAudioBank(content,audioPath,deferSamples:true);
        var resources=new EffectGraphicsData(content.Data.BattleUi!.Results!.Resources,[new EffectGraphicsReplacement(0x088000,content.Data.BattleUi.Font)]);
        var font=new EffectBattleCaptionLayer(resources);
        var references=Directory.GetFiles(original,"frame*.wram").Order().Select(file=>new{File=file,Memory=File.ReadAllBytes(file)}).ToArray();
        var attack=references.Last(r=>r.Memory[0xB7]==0x20&&r.Memory[0x14E4]==6);
        var knockout=references.Last(r=>r.Memory[0xB7]==0x1E&&r.Memory[0x14E4]==0x67&&r.Memory[0x71B]!=0);
        Check(attack.Memory[0x1401]==80&&attack.Memory[0x14CC]==3&&attack.Memory[0x14CD]==4&&knockout.Memory[0x1443]==0&&
            (knockout.Memory[0x1440]&64)==0,"Actual original basic Ki attack has three hits/rank4 and source1E/67 knockout.");
        var expectedResult=font.Render(new EffectVmMemory(knockout.Memory));
        var originalPixels=File.ReadAllBytes(Path.ChangeExtension(knockout.File,"argb32"));
        for(var i=0;i<144*48;i++)if(expectedResult[i*4+3]!=0)for(var channel=0;channel<3;channel++)
            Check((expectedResult[i*4+channel]>>3)==(originalPixels[((175+i/144)*256+56+i%144)*4+2-channel]>>3),"Original knockout caption glyphs agree with its actual emulator picture.");
        var originalUpper=references.Where(r=>r.Memory[0xB7]==0x1E&&r.Memory[0x14E4]==0x67)
            .Select(r=>File.ReadAllBytes(Path.ChangeExtension(r.File,"argb32"))).ToArray();
        foreach(var label in new[]{"goku","vegeta"})
        {
            var baseline=Path.Combine(fixtures,"old-public-ko-"+label+(label=="vegeta"?"-source-aligned-film":"-film"));var old=JsonDocument.Parse(File.ReadAllText(Path.Combine(baseline,"report.json"))).RootElement;
            Check(!old.GetProperty("SourceCaption").GetBoolean()&&!old.GetProperty("SourceResult").GetBoolean(),"Actual previous-runtime public orders omitted both source captions.");
            var film=JsonDocument.Parse(File.ReadAllText(Path.Combine(baseline,"film.json"))).RootElement;
            using var host=new PcGameHost(content,"",saveDirectory:Path.Combine(output,label+" profile"));host.title=false;
            var game=host.session=PcSession.Restore(content,File.ReadAllText(Path.Combine(baseline,"resolved.json")));var battle=game.State.Battle!;
            host.sound=new(bank);host.battleSound=new(bank,host.sound);
            Check(battle.Events is[{Ko:true,Action:1,EnemyActor:false}]&&battle.SkillVisuals![0].Scene==22,"Public-order fixture is an actual resolved legacy finite knockout.");
            string Domain()=>JsonSerializer.Serialize(new{game.State.Party,battle.Enemies,game.State.Inventory,game.State.Hand,game.State.AttackRandom,game.State.DefenseRandom,game.State.Zeni,battle.Events});
            var committed=Domain();int movieFrames=0;int resultTicks=0;bool result=false;bool exactCaption=false;bool sourceUpper=false;bool liveHud=false;var sampled=new HashSet<string>();
            void Tick(PcSession g)
            {
                var start=System.Diagnostics.Stopwatch.GetTimestamp();
                if(g.NativeSelectionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})g.ConfirmNativeSelection();
                g.TickMotionAudioRelease();g.TickBattlePresentation();
                maxControlMilliseconds=Math.Max(maxControlMilliseconds,System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            }
            void SaveStage(string stage)
            {
                if(!sampled.Add(stage))return;var raw=game.Save();var copy=PcSession.Restore(content,raw);Check(copy.Save()==raw,"Legacy movie and reconstructed knockout restore canonically.");
                var view=new PcBattleUiSelection(PcBattleUiMode.Playback,0,0,0,0,0,[]);var pixels=PcBattleUiRenderer.Render(game,view);
                Check(pixels.SequenceEqual(PcBattleUiRenderer.Render(copy,view))&&game.Save()==raw,"Complete source knockout picture restores exactly and drawing is read-only.");
                File.WriteAllText(Path.Combine(output,label+"-"+stage+".json"),raw);File.WriteAllBytes(Path.Combine(output,label+"-"+stage+".rgba"),pixels);
                host.sound!.SetMusic(PcAudioCues.ForSession(game));host.battleSound!.Synchronize(game);var audio=host.battleSound.CapturePlayback(game)!;
                var mixer=new PcAudioMixer(bank);var playback=new PcBattleAudioPlayback(bank,mixer);mixer.SetMusic(PcAudioCues.ForSession(copy));playback.Synchronize(copy);playback.RestorePlayback(copy,audio);
                var expected=new short[2048];var actual=new short[2048];host.sound.Mix(expected);mixer.Mix(actual);Check(expected.SequenceEqual(actual),"Actual mixer samples continue exactly after saving the legacy knockout.");host.battleSound.RestorePlayback(game,audio);pcmWindows++;
                Tick(game);Tick(copy);Check(game.Save()==copy.Save(),"Knockout resumes on the exact next saved frame without rerolling combat.");futures++;
            }
            game.BeginBattlePresentation();Check(game.State.Battle!.Presentation?.SkillClip is not null,"Existing finite movie ownership is preserved.");
            while(battle.EventCursor<battle.Events.Count)
            {
                Check(frames++<12000,"Complete legacy movie and knockout result finish.");var p=battle.Presentation!;
                if(p.SkillClip is not null)
                {
                    var row=film[movieFrames];Check(row.GetProperty("Frame").GetInt32()==p.Frame&&Hash(PcBattleRenderer.Render(game))==row.GetProperty("LowerSha").GetString()&&
                        Hash(PcBattleRenderer.RenderContinuationUpper(game)!)==row.GetProperty("UpperSha").GetString(),"Every upper and lower attack frame stays byte-identical to the previous playable.");movieFrames++;
                    Check(game.NativeBattleCaption() is not null,"Source action-name caption remains throughout a finite knockout movie.");
                    liveHud|=p.NativeGraphics is{Exit:not null};
                    if(label=="vegeta"&&p.Frame==0)
                    {
                        var reference=File.ReadAllBytes(Path.Combine(original,"frame0333.argb32"));
                        var opening=PcBattleUiRenderer.Render(game,new(PcBattleUiMode.Playback,0,0,0,0,0,[]));
                        foreach(var box in new[]{(X:40,Y:95,W:56,H:56),(X:160,Y:95,W:56,H:56),(X:0,Y:167,W:256,H:72)})
                            Check(Enumerable.Range(0,box.W*box.H).All(i=>Enumerable.Range(0,3).All(ch=>
                                (opening[((box.Y+i/box.W)*256+box.X+i%box.W)*4+ch]>>3)==
                                (reference[((box.Y+i/box.W)*256+box.X+i%box.W)*4+2-ch]>>3))),
                                "The setup frame retains both actual original fighter regions and the complete source HUD.");
                    }
                    if(label=="vegeta"&&p.Frame is 120 or 279)
                    {
                        var matched=p.Frame==120?527:687;var reference=File.ReadAllBytes(Path.Combine(original,"frame"+matched.ToString("D4")+".argb32"));
                        var actual=PcBattleUiRenderer.Render(game,new(PcBattleUiMode.Playback,0,0,0,0,0,[]));
                        Check(Enumerable.Range(0,256*239).All(i=>Enumerable.Range(0,3).All(ch=>(actual[i*4+ch]>>3)==(reference[i*4+2-ch]>>3))),"Matched complete shockwave frame, HUD and hurt pose equal the actual emulator at15-bit color.");
                    }
                }
                if(p.NativeResult is{} native)
                {
                    result=true;resultTicks++;var m=native.Current.Memory;
                    Check(m[0xB7]==0x1E&&m[0x14E4]==0x67&&m[0x1443]==0&&(m[0x1440]&64)==0,"The shared original knockout owner uses1E/67 and retires the enemy record.");
                    if(game.NativeBattleCaption()!.SequenceEqual(expectedResult))
                    {
                        exactCaption=true;
                        if(!sampled.Contains("knockout-visible")){SaveStage("knockout-visible");continue;}
                    }
                    if(label=="vegeta"&&resultTicks%8==0)
                    {
                        var picture=PcBattleUiRenderer.Render(game,new(PcBattleUiMode.Playback,0,0,0,0,0,[]));
                        sourceUpper|=originalUpper.Any(source=>Enumerable.Range(0,256*167).All(i=>Enumerable.Range(0,3).All(ch=>(picture[i*4+ch]>>3)==(source[i*4+2-ch]>>3))));
                    }
                }
                if(p.SkillClip is not null&&(p.Frame is 0 or 120||p.Frame==p.Frames-1)){SaveStage("movie-"+p.Frame);continue;}
                if(p.NativeResult is not null&&resultTicks==1){SaveStage("knockout-start");continue;}
                Tick(game);Check(Domain()==committed,"Playback never repeats damage, Ki, card use or RNG.");host.sound.Mix(new short[1068]);
            }
            Check(liveHud,"Legacy finite attacks reconstruct the complete source stat/card interface.");
            Check(result&&exactCaption&&movieFrames==film.GetArrayLength(),"All old attack frames lead to the actual original defeated caption and event completion.");
            Check(Domain()==committed&&battle.NativeGraphicsResidencyUnavailable is null,"Knockout retains a valid native exit and unchanged committed gameplay.");
            if(label=="vegeta")Check(sourceUpper,"The knockout's empty battle viewport matches the actual original disappearance.");
            var oldActive=PcSession.Restore(content,File.ReadAllText(Path.Combine(baseline,"active.json")));
            Check(oldActive.State.Battle!.Presentation is{SkillClip:not null,NativeGraphics:null},"The previous runtime actually wrote this active finite knockout.");
            Tick(oldActive);Check(oldActive.State.Battle!.Presentation?.NativeResult is not null,"An old active movie restores the source result at its exact next completion tick.");
            Check(PcSession.Restore(content,oldActive.Save()).Save()==oldActive.Save(),"An old active movie's repaired result is canonically savable.");
            host.Save();var saved=host.playerSaves.Read(content,out var fallback);
            Check(!fallback&&saved.State.AudioPlayback is not null,"Managed save retains the actual completed knockout audio state.");
            var managedAudio=saved.State.AudioPlayback!;saved.State.AudioPlayback=null;
            Check(saved.Save()==game.Save(),"Managed save retains the completed repaired gameplay and source exit.");
            var managedMixer=new PcAudioMixer(bank);var managedPlayback=new PcBattleAudioPlayback(bank,managedMixer);managedMixer.SetMusic(PcAudioCues.ForSession(saved));managedPlayback.Synchronize(saved);managedPlayback.RestorePlayback(saved,managedAudio);
            var livePcm=new short[2048];var managedPcm=new short[2048];host.sound.Mix(livePcm);managedMixer.Mix(managedPcm);
            Check(livePcm.SequenceEqual(managedPcm),"The actual managed save resumes identical sound samples.");pcmWindows++;saves++;
            cases.Add(new{Label=label,MovieFrames=movieFrames,ResultTicks=resultTicks,MatchedOriginalCaption=exactCaption,MatchedOriginalUpper=sourceUpper,LiveSourceHud=liveHud});
        }
        // Retain the exact earlier non-KO case as a control for the shared HUD
        // repair. It must finish with damage73, not a knockout or extra roll.
        var alive=PcSession.Restore(content,File.ReadAllText(Path.Combine(fixtures,"legacy-non-ko.json")));var ab=alive.State.Battle!;var ai=ab.EventCursor;
        var aliveDomain=JsonSerializer.Serialize(new{alive.State.Party,ab.Enemies,alive.State.Inventory,alive.State.Hand,alive.State.AttackRandom,alive.State.DefenseRandom});
        var expectedAlive=File.ReadAllBytes(Path.Combine(fixtures,"legacy-alive-caption.rgba"));var aliveCaption=false;var aliveResult=false;var aliveTicks=0;
        while(ab.EventCursor==ai&&aliveTicks++<3000)
        {
            if(alive.NativeSelectionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})alive.ConfirmNativeSelection();
            if(ab.Presentation?.NativeResult is not null){aliveResult=true;aliveCaption|=alive.NativeBattleCaption()!.SequenceEqual(expectedAlive);}
            alive.TickBattlePresentation();
        }
        Check(aliveTicks<3000&&aliveResult&&aliveCaption&&ab.EventCursor==ai+1,"The retained nonlethal shockwave keeps its qualified damage73 caption and completes once.");
        Check(aliveDomain==JsonSerializer.Serialize(new{alive.State.Party,ab.Enemies,alive.State.Inventory,alive.State.Hand,alive.State.AttackRandom,alive.State.DefenseRandom}),"Shared HUD/result recovery cannot alter a surviving hit's gameplay.");
        Check(PcSession.Restore(content,alive.Save()).Save()==alive.Save(),"The surviving-hit control restores canonically after native completion.");
        return new{Passed=true,AliveControlTicks=aliveTicks,ActualOriginalFullFramesMatched=2,ActualOriginalOpeningActorAndHudRegionsMatched=3,Checks=checks,PlaybackTicks=frames,MaxControlTickMilliseconds=maxControlMilliseconds,ExactSavedFutures=futures,ManagedSaves=saves,ExactPcmWindows=pcmWindows,Cases=cases,
            ActualOriginalEmulator=true,OriginalHadDeclaredCombatAssistance=true,AssistedLegacyPublicOrders=true,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,FullOriginalFilmOrWaveformParity=false};
    }
}
