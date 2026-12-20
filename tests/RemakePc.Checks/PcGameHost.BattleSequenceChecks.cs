using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    internal static object VerifyBattleSequence(PcContent content, string audioPath, string fixture, string output)
    {
        if (Directory.Exists(output)) throw new IOException("Choose fresh complete battle evidence.");
        Directory.CreateDirectory(output);
        var bank = LoadAudioBank(content, audioPath, deferSamples: true);
        var checks = 0; var savedStages = 0;
        var cases = new List<object>();
        void Check(bool value, string message) { checks++; if (!value) throw new InvalidDataException(message); }
        string Resources(PcSession game) => JsonSerializer.Serialize(new { game.State.Party, game.State.StoredParty,
            game.State.Inventory, game.State.Hand, game.State.AttackRandom, game.State.DefenseRandom, game.State.Zeni });
        foreach (var scenario in new[] { "air", "ground", "levels-no-drop" })
        {
            using var host = new PcGameHost(content, string.Empty);
            host.title = false;
            host.session = PcSession.LoadSave(content, File.ReadAllText(fixture));
            var game = host.session;
            game.State.TestAssisted = true;
            game.State.Flying = scenario != "ground";
            if (!game.State.Flying) game.State.FlightMotion = null;
            if (scenario == "levels-no-drop")
            {
                while (game.State.Inventory.Count < 24) game.State.Inventory.Add(new(0, 0));
                foreach (var player in game.State.Party)
                    player.Experience = game.Data.Curves.Single(curve => curve.Id == player.Curve).Levels
                        .Single(level => level.Level == player.Level + 1).Experience - 1;
            }
            host.sound = new(bank); host.battleSound = new(bank, host.sound);
            var ticks = 0; var results = 0; var items = 0; var levels = 0; var xp = 0;
            var sampled = new HashSet<string>();
            var sharedSoundMovies = new HashSet<int>();
            var visibleHeaders = new HashSet<int>();
            var captured = new List<object>();
            var beforeLevels = game.State.Party.Select(player => player.Level).ToArray();
            PcSession? expected = null;
            void SaveStage(string key)
            {
                if (!sampled.Add(key)) return;
                var saved = game.Save();
                var restored = PcSession.Restore(content, saved);
                Check(saved == restored.Save(), "Every new battle/reward owner restores canonically.");
                var picture = game.RenderVictoryPresentation() ?? PcBattleUiRenderer.Render(game, host.OriginalBattleSelection());
                var restoredPicture = restored.RenderVictoryPresentation() ?? PcBattleUiRenderer.Render(restored, host.OriginalBattleSelection());
                Check(picture.SequenceEqual(restoredPicture), "Saved battle/reward owners retain the complete239-row picture.");
                Check(saved == game.Save(), "Drawing the complete battle is read-only.");
                File.WriteAllText(Path.Combine(output, scenario + "-" + key + ".pcsave.json"), saved);
                File.WriteAllBytes(Path.Combine(output, scenario + "-" + key + ".rgba"), picture);
                captured.Add(new { Stage = key, Frame = ticks }); savedStages++;
            }
            void Tick()
            {
                Check(++ticks < 12000, "The full battle and reward flow completes naturally.");
                if (game.VictoryPresentationActive)
                {
                    var page = game.State.VictoryPresentation!.Page;
                    if (page == PcVictoryPage.Experience) xp = 1;
                    if (page == PcVictoryPage.Item) items = Math.Max(items, game.State.Battle!.RewardReceipt!.Cursor);
                    if (page == PcVictoryPage.Level) levels = Math.Max(levels, game.State.VictoryPresentation.LevelCursor + 1);
                    SaveStage("reward-" + page + "-" + game.State.VictoryPresentation.LevelCursor);
                    if (game.VictoryCaptionGate is { Kind: EffectCaptionGateKind.Confirmation or EffectCaptionGateKind.Page }) { SaveStage("reward-gate-" + page + "-" + game.State.VictoryPresentation.LevelCursor); game.ConfirmVictoryPresentation(); }
                    game.TickMotionAudioRelease(); game.TickVictoryPresentation();
                }
                else if (game.State.Battle is { } battle && battle.EventCursor < battle.Events.Count)
                {
                    if (!game.BattlePresentationActive) game.BeginBattlePresentation();
                    if (battle.Presentation?.NativeHeader is { Steps: >= 32, SharedZoom: null } header &&
                        visibleHeaders.Add(battle.EventCursor))
                    {
                        // Check displayed fighter pixels, not just populated OAM or pose records.
                        // The regression retained both records while portrait uploads erased their tiles.
                        var current = header.Current;
                        var video = new EffectVideoMemory(current.Vram, current.Cgram, current.Oam);
                        var objects = EffectMode0Renderer.Render(video, new EffectMode0Frame(
                            Enumerable.Repeat(new EffectMode0Layer(0, 0), 4).ToArray(),
                            MainScreen: 16, ObjectSelection: current.Memory[0xAE]));
                        int VisibleSide(bool right) => Enumerable.Range(40 * 256, 120 * 256)
                            .Count(pixel => (pixel % 256 >= 128) == right && objects[pixel * 4 + 3] != 0 &&
                                (objects[pixel * 4] | objects[pixel * 4 + 1] | objects[pixel * 4 + 2]) != 0);
                        Check(VisibleSide(false) > 64 && VisibleSide(true) > 64,
                            "Both fighters remain visible during every ordinary attack announcement after portraits refresh.");
                        SaveStage("announcement-" + battle.EventCursor);
                    }
                    if (battle.Presentation?.NativeResult is { } result)
                    {
                        results = Math.Max(results, battle.EventCursor + 1);
                        SaveStage("damage-" + battle.EventCursor);
                    }
                    if (game.NativeSelectionGate is { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation }) { if (battle.Presentation?.NativeResult is not null) SaveStage("damage-gate-" + battle.EventCursor); game.ConfirmNativeSelection(); }
                    host.TickBattlePresentationFromInput();
                    if (battle.Presentation?.NativeSkill is not null)
                    {
                        SaveStage("movie-" + battle.EventCursor);
                        if (scenario == "air" && sharedSoundMovies.Add(battle.EventCursor))
                        {
                            Check(host.battleSound.NativeAudioStatus == "AvailableComponents" &&
                                host.sound.NativeEffectPosition is not null,
                                "Both ordinary attacks retain the encounter's shared sound channels, including a registered finite phrase.");
                        }
                    }
                }
                else
                {
                    if (game.State.Phase == PcPhase.Battle) game.TickBattleClock();
                    game.TickMotionAudioRelease();
                }
                host.sound.SetMusic(PcAudioCues.ForSession(game)); host.battleSound.Synchronize(game);
                host.sound.Mix(new short[1068]);
            }
            void Wait(int frames) { for (var i = 0; i < frames; i++) Tick(); }
            void Press(int direction = 0, bool confirm = false, bool cancel = false)
            {
                var before = Resources(game);
                host.UpdateOriginalBattlePlanning(new(Direction: direction, Confirm: confirm, Cancel: cancel));
                if (game.State.Battle!.Events.Count == 0)
                {
                    Check(before == Resources(game), "Planning sound/navigation changes no gameplay resources or RNG.");
                    var command = game.State.NativeEffectAudioHistory!.Runs.Last().Cues.Single().Command;
                    Check(command == (confirm || cancel ? 2 : 1), "Normal host planning dispatches source cursor1 and acknowledgement2.");
                }
                Wait(32);
            }
            Wait(64); Press(confirm: true); Press(cancel: true); Press(confirm: true); Press(confirm: true); Press(confirm: true); Press(confirm: true);
            if (host.originalBattleMode == PcBattleUiMode.AllTargets) Press(confirm: true);
            if (host.originalBattleMode == PcBattleUiMode.Skills) Press(confirm: true);
            if (host.originalBattleMode == PcBattleUiMode.Targets) Press(confirm: true);
            Press(confirm: true);
            while (host.originalBattleMode == PcBattleUiMode.Cards && host.selectedCard != 4) Press(1);
            Press(confirm: true);
            if (host.originalBattleMode == PcBattleUiMode.AllTargets) Press(confirm: true);
            if (host.originalBattleMode == PcBattleUiMode.Skills) Press(confirm: true);
            if (host.originalBattleMode == PcBattleUiMode.Targets) Press(confirm: true);
            Check(game.State.Battle!.Events.Count >= 2, "The actual host commits both selected physical cards.");
            while (game.State.Battle.EventCursor < game.State.Battle.Events.Count) Tick();
            Check(game.State.Phase == PcPhase.Victory && results >= 2, "Both attacks include their result captions before victory.");
            SaveStage("victory");
            expected = PcSession.Restore(content, game.Save());
            expected.CompleteVictory();
            while (expected.State.Battle?.RewardReceipt is not null) expected.AdvanceEvent();
            Check(visibleHeaders.Count == 2,
                "The complete battle checks both the first and subsequent fighter announcements.");
            var resourcesBeforeRewards = Resources(game);
            Check(game.BeginVictoryPresentation(), "The normal win begins its actual XP acknowledgement flow.");
            Check(resourcesBeforeRewards == Resources(game), "Opening the XP page consumes or awards no resources.");
            while (game.VictoryPresentationActive) Tick();
            Check(xp == 1 && game.State.Phase == PcPhase.Field && game.State.Battle is null,
                "XP and subsequent receipts release control to the field.");
            Check(Resources(game) == Resources(expected), "Reward captions preserve the exact pre-existing atomic reward transaction.");
            if (scenario == "levels-no-drop")
            {
                Check(items == 0 && levels == game.State.Party.Count, "A full bag skips drops and both actual level-ups have pages.");
                Check(game.State.Party.Select(player => player.Level).SequenceEqual(beforeLevels.Select(level => level + 1)),
                    "Both players receive exactly their earned level.");
            }
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "Completed field saves remain canonical.");
            cases.Add(new { Name = scenario, Ticks = ticks, DamageCaptions = results, XpPages = xp, ItemPages = items, LevelPages = levels,
                Damage = expected.State.Party.Select(player => player.Experience).ToArray(), Captures = captured });
        }
        // Exercise the normal campaign's scripted boss boundary through its public entry.
        var storyGame = PcSession.New(content, skipOpening: true);
        storyGame.State.TestAssisted = true;
        var raditz = storyGame.VisibleNpcs.Single(npc => npc.TriggerScript == 1);
        storyGame.State.X = raditz.X;
        storyGame.State.Y = raditz.Y + raditz.HalfHeight + 7;
        storyGame.Move(0, -1);
        void RaditzDialogue()
        {
            for(var i=0;storyGame.RaditzDialogueActive;i++)
            {Check(i<6000,"Original Raditz caption closes before its gameplay successor.");if(storyGame.RaditzDialogueReady)storyGame.ConfirmRaditzDialogue();storyGame.TickRaditzDialogue();}
        }
        void DrainRaditzRound()
        {
            RaditzDialogue();while(storyGame.AdvanceEvent() is not null){}
        }
        RaditzDialogue();
        storyGame.State.TestAssisted=true;
        foreach(var player in storyGame.State.Party){player.Hp=player.MaxHp=60000;player.Ki=player.MaxKi=1000;}
        storyGame.State.Inventory.Add(new(26, 132));
        storyGame.UseBattleItem(storyGame.State.Inventory.Count - 1, -1);
        storyGame.State.Hand[0] = new(8, 8, 1);
        storyGame.State.Hand[1] = new(1, 1, 2);
        storyGame.State.Battle!.Enemies[0].Attack = 2;
        storyGame.State.Battle.Enemies[0].Defense = 2;
        storyGame.State.Battle.Enemies[0].Style = 3;
        // This block checks rewards; complete intervention film is covered
        // separately by VerifyRaditzPresentation. Retain its explicit turn gate.
        storyGame.State.Hand[0]=new(2,8,0);storyGame.State.Hand[1]=new(2,8,0);
        storyGame.CommitRound([new(0,0,0,0),new(1,1,0,0)]);DrainRaditzRound();
        storyGame.CommitRound([new(0,-1,PcSession.GrabSkill,0)]);DrainRaditzRound();
        storyGame.State.Hand[0] = new(8, 8, 5);
        storyGame.CommitRound([new(1, 0, 4, 0)]);DrainRaditzRound();
        File.WriteAllText(Path.Combine(output, "campaign-victory.pcsave.json"), storyGame.Save());
        Check(storyGame.State.Phase == PcPhase.Victory && storyGame.BeginVictoryPresentation(),
            "The public Raditz campaign victory uses the same XP acknowledgement flow.");
        var storyTicks = 0;
        while (storyGame.VictoryPresentationActive)
        {
            Check(++storyTicks < 1000, "Campaign rewards release the aftermath naturally.");
            var saved = storyGame.Save();
            Check(PcSession.Restore(content, saved).Save() == saved, "Campaign reward stages retain their story owner.");
            if (storyGame.VictoryCaptionGate is { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation })
            {
                var picture = storyGame.RenderVictoryPresentation()!;
                File.WriteAllBytes(Path.Combine(output, "campaign-reward.rgba"), picture);
                Check(Enumerable.Range(0, 256 * 167).Select(pixel => BitConverter.ToInt32(picture, pixel * 4) & 0xFFFFFF)
                    .Distinct().Take(8).Count() == 8, "Legacy skill reward pages retain their full arena background.");
                Check(storyGame.Save() == saved, "Drawing campaign rewards changes no state.");
                storyGame.ConfirmVictoryPresentation();
            }
            storyGame.TickMotionAudioRelease();
            storyGame.TickVictoryPresentation();
        }
        Check(storyGame.State.Story?.Stage == PcStoryStage.RaditzAftermath,
            "Reward confirmation releases the original campaign aftermath.");
        Check(PcSession.Restore(content, storyGame.Save()).Save() == storyGame.Save(),
            "The campaign aftermath save stays canonical after reward confirmation.");
        cases.Add(new { Name = "campaign-raditz-rewards", Ticks = storyTicks, PublicEntry = true });
        return new { Passed = true, Checks = checks, SavedStages = savedStages, Cases = cases,
            AssistedMatchingFixture = true, PhysicalDeviceOpened = false, PlayerSaveWritten = false };
    }
}
