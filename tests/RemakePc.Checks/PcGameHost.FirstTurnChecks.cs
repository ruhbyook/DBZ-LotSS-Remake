using System.Text.Json;
using System.Text.Json.Nodes;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyFirstTurn(PcContent content,string fixture,string original,string output)
    {
        if(Directory.Exists(output))throw new IOException("Choose fresh first-turn evidence.");Directory.CreateDirectory(output);
        var checks=0;var ticks=0;var futures=0;var saves=0;var movieEvents=new HashSet<int>();var resultEvents=new HashSet<int>();
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        var reference=File.ReadAllBytes(Path.Combine(original,"frame0270.wram"));
        Check(reference[0x1401]==80&&reference[0xAB]==0x15&&reference[0x14ED]==0x83&&reference[0x14E4]==0xEA,"Actual original emulator reaches Vegeta's EA first-turn caption.");
        var messages=new EffectGraphicsData(content.Data.BattleUi!.Results!.Resources,[new EffectGraphicsReplacement(0x088000,content.Data.BattleUi.Font)]);
        var expected=new EffectBattleCaptionLayer(messages).Render(new EffectVmMemory(reference));
        var sourcePixels=File.ReadAllBytes(Path.Combine(original,"frame0270.argb32"));var glyphs=0;
        for(var i=0;i<144*48;i++)if(expected[i*4+3]!=0){var pixel=((175+i/144)*256+56+i%144)*4;for(var channel=0;channel<3;channel++)Check((expected[i*4+channel]>>3)==(sourcePixels[pixel+2-channel]>>3),"Original font glyphs agree with the actual emulator picture.");glyphs++;}
        using var host=new PcGameHost(content,"",saveDirectory:Path.Combine(output,"isolated profile"));host.title=false;host.session=PcSession.Restore(content,File.ReadAllText(fixture));var g=host.session;var b=g.State.Battle!;
        Check(b.EventCursor==0&&b.Events[0].Kind==PcBattleEventKind.ForcedCardTurn&&b.NativeSkills!.ContainsKey(1),"Retained resolved round begins with a real forced-turn event and captured successor.");
        string Domain()=>JsonSerializer.Serialize(new{g.State.Party,b.Enemies,g.State.Inventory,g.State.Hand,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni,b.Events});var domain=Domain();
        var start=g.Save();g.BeginBattlePresentation();Check(b.Presentation?.NativeHeader is{FirstTurn:true},"First-turn message uses source selection instead of a generic movie.");
        void Tick(PcSession s){if(s.NativeSelectionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})s.ConfirmNativeSelection();s.TickBattlePresentation();}
        void Saved(string name)
        {
            var raw=g.Save();var copy=PcSession.Restore(content,raw);Check(copy.Save()==raw,"First-turn and following attacks restore canonically.");
            var view=new PcBattleUiSelection(PcBattleUiMode.Playback,0,0,0,0,0,[]);var pixels=PcBattleUiRenderer.Render(g,view);
            Check(pixels.SequenceEqual(PcBattleUiRenderer.Render(copy,view)),"Saved first-turn/attack resumes identical rendered pixels.");
            File.WriteAllText(Path.Combine(output,name+".json"),raw);File.WriteAllBytes(Path.Combine(output,name+".rgba"),pixels);
            Tick(g);Tick(copy);Check(g.Save()==copy.Save(),"Resumed first-turn and successor have an exact next frame.");futures++;
        }
        Saved("notice-start");bool exact=false;int firstTicks=1;
        while(b.EventCursor==0&&firstTicks++<1000)
        {
            Check(b.Presentation?.NativeHeader?.FirstTurn==true,"Timed source EA owns the event until its real completion.");
            if(g.NativeBattleCaption()?.SequenceEqual(expected)==true&&!exact){exact=true;Saved("notice-visible");host.Save();Check(host.playerSaves.Read(content,out var fallback).Save()==g.Save()&&!fallback,"Managed save keeps the source first-turn owner.");saves++;}
            else Tick(g);
            Check(Domain()==domain,"First-turn playback cannot reroll combat or spend resources.");
        }
        Check(firstTicks<1000&&exact&&b.EventCursor==1&&b.Presentation is null,"EA fully reveals then returns to the same selected action.");
        Check(b.NativeGraphicsResidency?.Memory[0xAB]==0x82&&b.NativeGraphicsResidencyUnavailable is null,"Original90CC selection82 retains its complete graphics context.");
        var malformed=JsonNode.Parse(File.ReadAllText(Path.Combine(output,"notice-start.json")))!;malformed["Battle"]!["Events"]![0]!["Kind"]=(int)PcBattleEventKind.Damage;var refused=false;try{PcSession.Restore(content,malformed.ToJsonString());}catch(InvalidDataException){refused=true;}Check(refused,"An orphaned first-turn owner is rejected.");
        var seen=new HashSet<string>();while(b.EventCursor<b.Events.Count)
        {
            Check(ticks++<16000,"All following physical, Ki, follow-up and counter movies complete.");
            if(!g.BattlePresentationActive)g.BeginBattlePresentation();if(b.Presentation is{} p)
            {
                if(p.NativeSkill is not null)movieEvents.Add(p.Event);if(p.NativeResult is not null)resultEvents.Add(p.Event);
                var stage=p.Event+"-"+(p.NativeHeader is not null?"header":p.NativeSkill is not null?"movie":p.NativeResult is not null?"result":"other");
                if(seen.Add(stage)){Saved(stage);continue;}
                Check(b.NativeGraphicsResidencyUnavailable is null,"Following attacks retain their source graphics and avoid isolated fallback.");Tick(g);
            }
            else g.AdvanceEvent();
        }
        Check(movieEvents.Contains(2)&&resultEvents.Contains(2),"The retained SS Goku basic Ki attack has its live source movie and damage result.");Check(Domain()==domain,"Complete replay preserves committed damage, resources, cards and RNG.");host.Save();Check(host.playerSaves.Read(content,out var backup).Save()==g.Save()&&!backup,"Managed save retains the completed round.");saves++;
        // The predecessor really wrote this active generic first-turn save.
        // Keep already-running legacy movies intact; the new owner applies
        // only when beginning a pending event.
        var legacyPath=Path.Combine(Path.GetDirectoryName(fixture)!,"False-event0-1.json");
        var legacyRaw=File.ReadAllText(legacyPath);var legacy=PcSession.Restore(content,legacyRaw);
        Check(legacy.Save()==legacyRaw&&legacy.State.Battle!.Presentation is{NativeHeader:null},"An actual older active generic movie keeps its canonical state.");
        var legacyFrames=0;while(legacy.State.Battle!.EventCursor==0&&legacyFrames++<1000)Tick(legacy);
        Check(legacyFrames==42&&legacy.State.Battle!.EventCursor==1,"The previous build's active generic movie completes without replacement or repeated mechanics.");
        var publicCases=new List<object>();
        foreach(var grouped in new[]{false,true})
        {
            var scenario=PcSession.New(content,skipOpening:true);scenario.State.TestAssisted=true;scenario.State.Party.Clear();
            var vegeta=PcFighter.Create(content.Data,80,7,44);vegeta.Hp=vegeta.MaxHp=60000;vegeta.Ki=vegeta.MaxKi=1000;vegeta.Bp=1000;scenario.State.Party.Add(vegeta);scenario.BeginBattle(0);
            var fight=scenario.State.Battle!;fight.Enemies[0].Hp=fight.Enemies[0].MaxHp=60000;fight.Enemies[0].Bp=1000;
            if(grouped)for(var index=1;index<3;index++){var foe=PcFighter.Create(content.Data,4);foe.FormationSlot=index;foe.Hp=foe.MaxHp=60000;foe.Bp=1000;fight.Enemies.Add(foe);scenario.State.EnemyCardIdentities[index]=4;}
            scenario.State.Hand[0]=new(4,8,(byte)(grouped?3:0));scenario.State.Ticks=2;
            var target=scenario.BattleOrderTargets(0,0,0).First();scenario.CommitRound([new(0,0,0,target)]);fight=scenario.State.Battle!;
            Check(fight.Events[0].Kind==PcBattleEventKind.ForcedCardTurn,"Public assigned orders produce the original forced-first branch.");
            scenario.BeginBattlePresentation();Check(fight.Presentation?.NativeHeader is{FirstTurn:true},"Both individual and favorite-card group first turns use source EA.");
            int clock=0;bool movie=false;while(fight.EventCursor<fight.Events.Count&&clock++<16000){
                if(!scenario.BattlePresentationActive)scenario.BeginBattlePresentation();
                if(fight.Presentation is{} active){movie|=active.NativeSkill is not null;Tick(scenario);}else scenario.AdvanceEvent();
            }
            Check(clock<16000&&movie&&fight.NativeGraphicsResidencyUnavailable is null,"Public single/group rounds retain live source movies to completion.");
            Check(PcSession.Restore(content,scenario.Save()).Save()==scenario.Save(),"Completed public first-turn round has a canonical saved successor.");
            publicCases.Add(new{Grouped=grouped,Ticks=clock,Events=fight.Events.Count});
        }
        return new{Passed=true,PublicCases=publicCases,RetainedLegacyActiveMovieTicks=legacyFrames,Checks=checks,FirstTurnTicks=firstTicks,FollowingPlaybackTicks=ticks,ExactOriginalCaptionGlyphPixels=glyphs,ExactSavedFrameFutures=futures,ManagedSaves=saves,MovieEvents=movieEvents.Order().ToArray(),ResultEvents=resultEvents.Order().ToArray(),ActualOriginalEmulatorReference=true,OriginalHadDeclaredOneByteControlAssistance=true,SourceReferenceSha256=Convert.ToHexString(SHA256.HashData(reference)),RetainedResolvedVisualReplay=true,GameWindowOpened=false,AudioDeviceOpened=false,PlayerFilesTouched=false,FullOriginalFilmParity=false};
    }
}
