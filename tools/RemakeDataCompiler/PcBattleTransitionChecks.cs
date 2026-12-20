using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcBattleTransitionChecks
{
    public static object Run(PcContent content, string checkpoint, string legacyActive, string outputDirectory)
    {
        if(Directory.Exists(outputDirectory)) throw new IOException("Choose fresh battle transition evidence.");
        Directory.CreateDirectory(outputDirectory);
        var game=PcSession.LoadSave(content,File.ReadAllText(checkpoint));
        var checks=0;var pictures=0;var futures=0;var headers=0;var movies=0;var promotions=0;var differentDurations=0;
        var rounds=0;
        var evidence=new List<object>();
        void Check(bool condition,string message)
        {checks++;if(!condition)throw new InvalidDataException(message);}
        Check(game.State.Phase==PcPhase.Battle && game.State.Party.Count>=2 && game.State.Battle is {Presentation:null},
            "Use an existing ordinary two-fighter planning checkpoint.");
        var view=new PcBattleUiSelection(PcBattleUiMode.Playback,0,0,0,0,0,[]);
        PcBattleGraphicsResidency? previous=null;
        for(var round=0;round<2 && game.State.Phase==PcPhase.Battle;round++)
        {
            Check(game.State.Phase==PcPhase.Battle && game.PlanningPlayers.Count>0,
                "The unchanged retained battle permits its next normal turn.");
            var before=game.Save();var control=PcSession.Restore(content,before);
            var orders=Orders(game);
            File.WriteAllText(Path.Combine(outputDirectory,$"round-{round}-before.pcsave.json"),before);
            File.WriteAllText(Path.Combine(outputDirectory,$"round-{round}-orders.json"),JsonSerializer.Serialize(orders));
            game.CommitRound(orders);control.CommitRound(orders);rounds++;
            Check(game.Save()==control.Save(),"The public combat result, RNG, resources and journal match the control exactly.");
            var battle=game.State.Battle!;
            while(battle.EventCursor<battle.Events.Count)
            {
                var index=battle.EventCursor;
                previous=battle.NativeGraphicsResidency;
                game.BeginBattlePresentation();
                if(battle.Presentation?.NativeHeader is { } header)
                {
                    headers++;
                    if(previous is not null)
                    {
                        Check(header.EntryClock4F==Word(previous.Memory,0x4F) && header.EntryClock51==Word(previous.Memory,0x51),
                            "The next actual header inherits both source clocks from the preceding private graphics exit.");
                    }
                }
                PcNativeSelectedSkillMovie? movie=null;
                PcBattlePresentation? sampled=null;
                var ticks=0;
                while(battle.Presentation is { } presentation)
                {
                    Check(++ticks<=20000,"The actual source entry and effect complete through normal public ticks.");
                    if(presentation.NativeSkill is { } native && !ReferenceEquals(sampled,presentation))
                    {
                        sampled=presentation;movies++;
                        Check(presentation.NativeGraphics is not null && presentation.SkillClip is null &&
                            presentation.MotionClip is null && !presentation.PoseTimeline &&
                            presentation.PalettePhase is null && presentation.EffectPalettePhase is null,
                            "The initialized native owner has one complete graphics and clock representation.");
                        var request=battle.NativeSkills![index];
                        var entry=Graphics(presentation.NativeGraphics!.Entry);
                        var build=PcNativeSelectedSkillMovie.PrepareInitialized(content.NativeBattleGraphics!,request,entry,1800);
                        movie=build.Movie;
                        Check(movie is not null,"The actual typed source entry independently recreates its full native movie.");
                        movie!.ValidateCheckpoint(native,native.ModuleSha256);
                        Check(movie.Frames==presentation.Frames && movie.CueKey==native.CueKey,
                            "The presented source duration and ordered audio cue schedule match the captured private movie.");
                        var legacyFrames=LegacyFrames(content.Data,battle,index);
                        if(legacyFrames is not null){promotions++;if(legacyFrames!=movie.Frames)differentDurations++;}
                        evidence.Add(new{Round=round,Event=index,request.Action,request.Player,request.Enemy,
                            SourceFrames=movie.Frames,LegacyFrames=legacyFrames,native.CueKey,
                            Entry4F=native.EntryClock4F,Entry51=native.EntryClock51});
                    }
                    if(movie is not null && presentation.NativeSkill is not null &&
                        (presentation.Frame==0 || presentation.Frame==presentation.Frames/2 || presentation.Frame==presentation.Frames-1))
                    {
                        var saved=game.Save();var pixels=PcBattleUiRenderer.Render(game,view);
                        var source=movie.RenderFull(presentation.Frame);
                        Check(pixels.AsSpan(0,167*256*4).SequenceEqual(source.Pixels.AsSpan(0,167*256*4)),
                            "Every upper source row, body, camera and background belongs to the same actual movie frame.");
                        Check(saved==game.Save(),"Drawing the complete transition preserves the exact saved world and private input.");
                        var restored=PcSession.Restore(content,saved);
                        Check(restored.Save()==saved && PcBattleUiRenderer.Render(restored,view).AsSpan().SequenceEqual(pixels),
                            "Entry, mid-movie and final pictures retain exact canonical source futures.");
                        var future=PcSession.Restore(content,saved);Tick(restored);Tick(future);
                        Check(restored.Save()==future.Save(),"A restored source frame advances to the exact same next public state.");
                        var label=$"round-{round}-event-{index}-frame-{presentation.Frame}";
                        File.WriteAllText(Path.Combine(outputDirectory,label+".pcsave.json"),saved);
                        File.WriteAllBytes(Path.Combine(outputDirectory,label+".rgba"),pixels);pictures++;futures++;
                    }
                    Tick(game);
                }
                Check(battle.EventCursor>index,"The full native owner retires its actual event once.");
                while(control.State.Battle!.EventCursor<battle.EventCursor)control.AdvanceEvent();
                Check(Resources(game)==Resources(control),"Actual playback preserves party, enemy, inventory, hand and both RNG streams.");
            }
            var retired=game.Save();Check(PcSession.Restore(content,retired).Save()==retired,"The retired round remains canonical.");futures++;
            File.WriteAllText(Path.Combine(outputDirectory,$"round-{round}-after.pcsave.json"),retired);
        }
        Check(headers>=2 && movies>=2 && promotions>=1,
            "The retained normal input exercises consecutive actual headers and promotes an existing legacy movie owner.");
        var old=PcSession.LoadSave(content,File.ReadAllText(legacyActive));
        var legacy=old.State.Battle!.Presentation!;
        Check(legacy.NativeSkill is null && (legacy.SkillClip is not null || legacy.MotionClip is not null),
            "The compatibility input is an already-active older static movie.");
        var oldFrame=legacy.Frame;var oldDuration=legacy.Frames;var oldClip=(legacy.SkillClip,legacy.MotionClip);
        var oldPicture=PcBattleUiRenderer.Render(old,view);
        // Existing evidence names use *.pcsave.json and matching *.rgba.
        var retainedPicture=legacyActive[..^".pcsave.json".Length]+".rgba";
        Check(File.Exists(retainedPicture) && File.ReadAllBytes(retainedPicture).AsSpan(40*256*4).SequenceEqual(oldPicture.AsSpan(40*256*4)),
            "The pre-existing static checkpoint retains its qualified arena and lower caption byte for byte after the top HUD correction.");
        var oldSaved=old.Save();var oldCopy=PcSession.Restore(content,oldSaved);
        Check(oldCopy.Save()==oldSaved && oldCopy.State.Battle!.Presentation!.Frame==oldFrame &&
            oldCopy.State.Battle.Presentation.Frames==oldDuration &&
            (oldCopy.State.Battle.Presentation.SkillClip,oldCopy.State.Battle.Presentation.MotionClip)==oldClip,
            "An already-active old clip retains its exact frame, duration and owner after canonical restore.");
        Tick(old);Tick(oldCopy);Check(old.Save()==oldCopy.Save(),"The old static saved continuation remains exact.");futures++;
        return new{Passed=true,Checks=checks,PublicRounds=rounds,CompletedPhase=game.State.Phase,Headers=headers,NativeMovies=movies,PromotedLegacyOwners=promotions,
            DifferentDurationLegacyOwners=differentDurations,SavedFutures=futures,Pictures=pictures,Movies=evidence,
            InputSha256=Sha(File.ReadAllBytes(checkpoint)),LegacySaveSha256=Sha(File.ReadAllBytes(legacyActive)),
            AdditionalFixtureEdits=false,NewSourceFilms=0,NewAssets=0,
            SourceScope="Actual typed private movie replay with existing source-qualified Core graphics; no new source-film claim."};
    }

    private static int? LegacyFrames(PcGameData data,PcBattleState battle,int index)
    {
        var ev=battle.Events[index];var art=data.BattleArtwork!;
        if(battle.PhysicalVisuals?.GetValueOrDefault(index) is { } physical &&
            art.Motion?.Find(physical.Effect,physical.Air,ev.EnemyActor,physical.Flags,physical.Strong,physical.Result) is { } clip)
            return art.Motion.Clips[clip].Frames.Length;
        if(battle.SkillVisuals?.GetValueOrDefault(index) is not { } visual)return null;
        var target=visual.Scene is 5 or 12 or 13 or 14 or 15 or 16 or 17 or 18 or 19 or 23 && ev.EnemyActor
            ? visual.PlayerIdentity:visual.EnemyIdentity;
        var skill=art.Skills?.Find(ev.EnemyActor?visual.EnemyIdentity:visual.PlayerIdentity,visual.Action,
            ev.EnemyActor,visual.Air,visual.Flags,visual.Result,visual.Context,visual.Scene,target);
        return skill is { } id?art.Skills!.Clips[id].Motion.Frames.Length:null;
    }
    private static PcOrder[] Orders(PcSession game)
    {
        var orders=new List<PcOrder>();var cards=new HashSet<int>();
        foreach(var player in game.PlanningPlayers)
        foreach(var card in Enumerable.Range(0,game.State.Hand.Count))
        {
            if(cards.Contains(card)||!game.AvailableSkills(player,card).Contains(0))continue;
            var targets=game.BattleOrderTargets(player,card,0);if(targets.Count==0)continue;
            orders.Add(new(player,card,0,targets[orders.Count%targets.Count]));cards.Add(card);break;
        }
        if(orders.Count==0)throw new InvalidDataException("The retained normal hand has no legal physical order.");
        return orders.ToArray();
    }
    private static EffectBattleGraphicsResidency Graphics(PcBattleGraphicsResidency saved)
        =>new(saved.Memory,saved.Vram,saved.Cgram,saved.Oam,saved.VramControl,saved.VramAddress,
            saved.HdmaEnable,saved.OamPorts,saved.Screens,saved.Tiles);
    private static int Word(byte[] memory,int at)=>memory[at]|memory[at+1]<<8;
    private static void Tick(PcSession game)
    {
        if(game.NativeSelectionGate is {Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})game.ConfirmNativeSelection();
        if(game.SuperSaiyanNeedsConfirmation)game.ConfirmSuperSaiyanCaption();
        if(game.State.Phase==PcPhase.Battle)game.TickBattleClock();game.TickMotionAudioRelease();game.TickBattlePresentation();
    }
    private static string Resources(PcSession game)=>JsonSerializer.Serialize(new{game.State.Party,game.State.StoredParty,
        game.State.Hand,game.State.Inventory,game.State.AttackRandom,game.State.DefenseRandom,game.State.Zeni,game.State.Battle!.Enemies});
    private static string Sha(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
}
