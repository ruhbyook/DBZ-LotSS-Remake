using DbzLotss.RemakeCore.Content.Effects;
using System.Text.Json;

using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

// Installed, headless acceptance: real loader, world movement, quest, combat,
// renderer and save restoration. No ROM, game window or audio device.
internal static class PcContentExampleVerification
{
    internal static void Run(string contentPath, string modDirectory, string reportPath, string? endingFixture = null)
    {
        reportPath = Path.GetFullPath(reportPath);
        var output = reportPath + ".files";
        if (Directory.Exists(output)) throw new IOException("Choose a fresh verification path.");
        Directory.CreateDirectory(output);
        var checks = 0;
        void Check(bool value, string message) { if (!value) throw new InvalidDataException(message); checks++; }
        using var content = Program.LoadGameContent(contentPath);
        var scratch = Path.Combine(output,"studio-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        try { VerifyTools(contentPath,content,modDirectory,scratch,Check); }
        finally { Directory.Delete(scratch,true); }
        var stock = PcSession.New(content, skipOpening: true);
        string? endCard = null;
        if (endingFixture is not null)
        {
            var end = PcSaveFiles.Read(content, endingFixture);
            for (var i = 0; i < 16000 && end.StoryNeedsTicks; i++) end.TickStory();
            Check(end.ActiveEnding?.Phase == PcEndingPhase.EndCard, "Expected end-card fixture.");
            endCard = end.Save();
        }
        var actors = content.Data.Actors.Count;
        var actions = content.Data.Actions.Count;
        var images = content.Data.Images.Count;
        PcModTools.ApplySelected(content, Path.GetDirectoryName(Path.GetFullPath(modDirectory))!, Path.GetFileName(modDirectory));
        var book = content.ModStory ?? throw new InvalidDataException("Story mod missing.");
        Check(content.Module is null && PcModTools.SaveDirectory(content)!.EndsWith("story-example"), "Wrong mod or save directory.");
        Check(content.Data.Actors.Count == actors && content.Data.Actions.Count == actions && content.Data.Images.Count == images,
            "Story modified the campaign data tables.");
        var game = PcSession.New(content);
        var pod = book.Npcs["the-pod"];
        void Picture(string name)
        {
            var frame = game.State.Battle is not null
                ? PcBattleUiRenderer.Render(game, new(PcBattleUiMode.Commands,0,0,0,0,0,[]))
                : PcDialogueRenderer.Compose(game, PcFieldRenderer.Render(game,256,239));
            PcModTools.WritePng(Path.Combine(output, name + ".png"), frame, 256, 239);
        }
        void Restore()
        {
            var save = game.Save();
            game = PcSession.Restore(content, save);
            Check(game.Save() == save, "Story save changed on restore.");
        }
        void ReadPages(string prefix,int choice=0)
        {
            for (var i = 0; i < 32 && game.State.Dialogue is not null; i++)
            {
                while (game.ModCueActive) game.TickDialogue();
                if (game.ModFilmActive)
                {
                    int ticks = 0;
                    while (game.ModFilmActive && ticks < 300)
                    {
                        if (ticks is 15 or 68)
                        {
                            var pixels = game.RenderModFilm();
                            PcModTools.WritePng(Path.Combine(output, prefix + "-film-" + ticks + ".png"), pixels, 256, 239);
                            Restore();
                            Check(pixels.SequenceEqual(game.RenderModFilm()), "Film changed after restore.");
                        }
                        game.TickModFilm();
                        ticks++;
                    }
                    Check(ticks == (prefix == "guards" ? 80 : 140), "Unexpected shot timing.");
                }
                for (var t = 0; t < 500 && game.DialogueTextRevealing; t++) game.TickDialogueText();
                Picture(prefix + i);
                Restore();
                if (game.State.Dialogue.Choice == 7)
                    game.ChooseDialogue(prefix == "unit" && game.CurrentDialoguePage?.Text.Contains("Krillin?") == true ? 1 : choice);
                else game.AdvanceDialogue();
            }
            Check(game.State.Dialogue is null, "Dialogue did not finish.");
        }
        void WalkAndTalk(PcNpcPlacement npc)
        {
            for (var i = 0; i < 32 && game.Move(0, 1); i++) { }
            Check(game.State.Facing == 0 && game.VisibleNpcs.Contains(npc), "No pod below the player.");
            game.Talk();
            Check(game.State.ModEvent is not null && game.State.Dialogue is not null, $"Talk missed the pod at {game.State.X},{game.State.Y}.");
        }
        ReadPages("intro");
        Picture("field");
        Check(game.State.Hand.SequenceEqual(stock.State.Hand) && JsonSerializer.Serialize(game.State.Party) == JsonSerializer.Serialize(stock.State.Party),
            "The example replaced the party or hand.");
        WalkAndTalk(pod);
        ReadPages("pod");
        Check(game.State is { Phase: PcPhase.Battle, Battle.Encounter: 0 } && game.CanOpenBattleItems, "No campaign encounter.");
        Picture("battle"); Restore();
        var start = game.Save();
        CheckBeam(PcSession.Restore(content, start), Check);
        PcModTools.WritePng(Path.Combine(output, "enemy.png"), PcBattleUiRenderer.Render(game,
            new(PcBattleUiMode.Commands,0,0,0,0,0,[]) { EnemyInfo = true }), 256, 239);
        var level = PcModFiles.Read<PcModStory>(modDirectory, "story.json").Field[0].Steps[0].Level ?? 1;
        if (level == 1)
        {
            CheckPhysical(PcSession.New(content,skipOpening:true), false, Check);
            CheckPhysical(PcSession.New(content,skipOpening:true), true, Check);
        }
        Check(game.Data.Actor(3).Name == "Scout" && game.State.Battle!.Enemies.Single().MaxHp == (level == 2 ? 340 : 290) &&
            content.Data.Actor(3).Name != "Scout" && stock.Data.Actor(3) == content.Data.Actor(3),
            "Scout stats leaked into the campaign or did not load.");
        var frames = new HashSet<int>();
        var clips = new HashSet<string>();
        var audioPath = Path.Combine(Path.GetDirectoryName(contentPath)!, "audio.pcaudio");
        var bank = File.Exists(audioPath) ? new PcAudioBank(audioPath, deferSamples: true) : null;
        var mixer = bank == null ? null : new PcAudioMixer(bank);
        var sound = bank == null ? null : new PcBattleAudioPlayback(bank, mixer!);
        // Force a strong enemy card and BP on a detached copy for the hit test. The unedited
        // route below still has its original cards and rolls.
        for (ushort seed = 0; seed < 16 && frames.Count == 0; seed++)
        {
            game = PcSession.Restore(content, start);
            game.State.Battle!.Enemies[0].Attack = 8;
            game.State.Battle.Enemies[0].Bp = 650;
            game.State.AttackRandom = (ushort)(seed * 3797);
            game.State.DefenseRandom = (ushort)(seed * 2347);
            game.CommitAutomaticRound();
            var b = game.State.Battle!;
            var contact = b.Events.FindIndex(e => e is { EnemyActor: true, Missed: false, Kind: PcBattleEventKind.Damage, Action: 0 });
            if (contact < 0)
            {
                if (seed == 15) throw new InvalidDataException("No attack in " + JsonSerializer.Serialize(b.Events));
                continue;
            }
            var move = level == 2 ? "rush" : "pulse-shot";
            Check(b.ModMoves?.GetValueOrDefault(contact)==move && b.ModTurn>=1,"Wrong AI move.");
            Check(b.Enemies[0].Ki==(level==2?20:16),"Attack KI was not deducted.");
            while (b.EventCursor < contact) game.AdvanceEvent();
            game.BeginBattlePresentation();
            int lastCapture = -1;
            int attackTicks = 0;
            for (int tick = 0; tick < 3000 && b.Presentation != null; tick++)
            {
                sound?.Synchronize(game);
                if (game.ModAttackFrame is int frame)
                {
                    attackTicks++;
                    frames.Add(frame);
                    if (sound?.ActiveCue is {} cue) clips.Add(cue);
                    var selection = new PcBattleUiSelection(PcBattleUiMode.Playback,0,0,0,0,0,[]);
                    var pixels = PcBattleUiRenderer.Render(game, selection);
                    if (frame / 10 != lastCapture)
                    {
                        lastCapture = frame / 10;
                        PcModTools.WritePng(Path.Combine(output, $"attack-{frame}.png"), pixels, 256, 239);
                        var copy = PcSession.Restore(content, game.Save());
                        Check(copy.ModAttackFrame == frame && pixels.SequenceEqual(PcBattleUiRenderer.Render(copy, selection)),
                            "Saved attack frame changed.");
                        copy.State.ModEvent = null;
                        var original = PcBattleUiRenderer.Render(copy, selection);
                        Check(pixels.AsSpan(167*256*4).SequenceEqual(original.AsSpan(167*256*4)),
                            "Custom attack covered the campaign card HUD.");
                    }
                }
                if (game.NativeSelectionGate is { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation })
                    game.ConfirmNativeSelection();
                game.TickMotionAudioRelease();
                game.TickBattleClock();
                game.TickBattlePresentation();
                mixer?.Mix(new short[1068]);
            }
            Check(attackTicks == frames.Count, "Campaign contact timing repeated custom attack frames.");
            Check(frames.Count > 10, $"No Scout attack in {contact}, {JsonSerializer.Serialize(b.Events)}.");
        }
        Check(frames.Count > 10 && (bank == null || clips.SetEquals(["training-impact-1C", "training-impact-1D"])),
            "No visible Scout hit or missing sound cues.");

        // Exhaust KI before selection. The first expensive attack must be skipped.
        game=PcSession.Restore(content,start);
        game.State.Battle!.Enemies[0].Ki=0;
        game.State.Battle.Enemies[0].Bp=650;
        game.State.Battle.Enemies[0].Attack=8;
        game.CommitAutomaticRound();
        Check(game.State.Battle.ModMoves?.Values.Contains("rush")==true,"No free fallback at zero KI.");
        var previewBattle=game.State.Battle;
        var playerHit=previewBattle.Events.FindIndex(e=>!e.EnemyActor && e.Kind==PcBattleEventKind.Damage);
        if(playerHit>=0)
        {
            while(previewBattle.EventCursor<playerHit)game.AdvanceEvent();
            game.BeginBattlePresentation();
            for(int t=0;t<250 && previewBattle.Presentation!=null;t++)
            {
                if(t is 60 or 140 or 240) Picture("defending"+t);
                if(game.NativeSelectionGate is {Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})
                    game.ConfirmNativeSelection();
                game.TickMotionAudioRelease();
                game.TickBattleClock();
                game.TickBattlePresentation();
            }
        }
        // Exercise the real Run roll on a detached fixture, then play the unedited route.
        for (ushort seed = 0; seed < 100; seed++)
        {
            game = PcSession.Restore(content, start);
            game.State.AttackRandom = seed;
            if (game.TryRun()) break;
        }
        Check(game.State.ModEvent is null && game.State.Battle is null && game.VisibleNpcs.Contains(pod), "Run lost the event.");
        Check(game.Data.Actor(3) == content.Data.Actor(3), "Run retained Scout stats.");
        Restore();
        game = PcSession.Restore(content, start);
        var xp = game.State.Party[0].Experience;
        for (var i = 0; i < 24 && game.State.Phase == PcPhase.Battle; i++)
        {
            game.CommitAutomaticRound();
            while (game.State.Battle is {} battle && battle.EventCursor < battle.Events.Count) game.AdvanceEvent();
        }
        Check(game.State.Phase == PcPhase.Victory, "Opening encounter did not reach victory.");
        Restore();
        void ShowRewards()
        {
            Check(game.BeginVictoryPresentation(), "Missing normal rewards.");
            Restore();
            for (var i = 0; i < 4000 && game.VictoryPresentationActive; i++)
            {
                if (game.State.VictoryPresentation is { Page: PcVictoryPage.Level } reward &&
                    game.State.Party[reward.LevelPlayers[reward.LevelCursor]].Curve==128 && game.VictoryCaptionGate!=null)
                    PcModTools.WritePng(Path.Combine(output,"rook-level.png"),game.RenderVictoryPresentation()!,256,239);
                game.ConfirmVictoryPresentation();
                game.TickVictoryPresentation();
            }
        }
        ShowRewards();
        Check(!game.VictoryPresentationActive && game.State.Dialogue is not null && game.State.Party[0].Experience - xp == (level == 2 ? 18 : 12),
            "Follow-up did not wait for campaign rewards.");
        ReadPages("aftermath");
        Restore();
        Check(game.State.ModEvent is null && game.State.Phase == PcPhase.Field && !game.VisibleNpcs.Contains(pod) &&
            game.State.StoryFlags.Contains("mod-event:the-pod"), "Completed event did not retire.");
        Check(book.Events.ContainsKey(PcModStoryBook.Ending) && !game.CanContinueAfterNamek, "Ending chapter fired early.");
        var experience = game.State.Party[0].Experience - xp;
        if (book.Npcs.TryGetValue("hatch",out var hatch))
        {
            var field = game.Save();
            int x = game.State.X, y = game.State.Y;
            game.Talk(); ReadPages("decline",1);
            Check(game.State.ModLocation == null && game.VisibleNpcs.Contains(hatch),"Declining broke the repeat entrance.");
            game.Talk(); ReadPages("travel");
            Restore();
            Check(game.State.ModLocation?.Id == "relay" && game.VisibleNpcs.Count==2,"Map was not entered.");
            Picture("relay");
            var room = PcModFiles.Read<PcModStory>(modDirectory,"story.json").Maps!.Single(m => m.Id == "relay");
            var house = content.Data.Map(content.Data.InitialSpawn.Map).Objects.Single(o => o.Id == 0);
            Check(room.Scenery.Any(o => o.Image == house.Image && o.X == 156 && o.Y == 116),
                "Kame House was dropped on entering the relay.");
            Check(!room.Render(content).SequenceEqual((room with { Scenery = [] }).Render(content)),
                "Relay scenery did not render.");
            CheckTakeoff(PcSession.Restore(content,game.Save()),Check);
            for (int n=0;n<60 && game.Move(0,-1);n++) { }
            game.Talk();
            Check(game.ModCueActive,"Missing arrival cue.");
            Restore();
            for(int t=0;t<25;t++) game.TickDialogue();
            PcModTools.WritePng(Path.Combine(output,"scene.png"),PcFieldRenderer.Render(game,256,239),256,239);
            Restore();
            var before = game.Save();
            ReadPages("unit");
            Restore();
            int unit = game.State.Party.FindIndex(p => p.Curve == 129);
            Check(unit >= 0 && game.State.Battle != null, "Custom guest missing.");
            game.State.Hand[0] = new(8, 8, 5);
            var fighter = game.State.Party[unit];
            int ki = fighter.Ki;
            Check(game.AvailableSkills(unit, 0).SequenceEqual(new[] { 0, 1 }) &&
                game.SkillName(unit, 0, 1) == "Ion Lance" && game.SkillCost(unit, 0, 1) == 8,
                "Fighter did not use the authored skills.");
            fighter.Ki = 7;
            Check(game.AvailableSkills(unit, 0).SequenceEqual(new[] { 0 }), "Special was usable without enough KI.");
            fighter.Ki = ki;
            var menu = new PcBattleUiSelection(PcBattleUiMode.Skills, 0, unit, 0, 1, 0, []);
            PcModTools.WritePng(Path.Combine(output,"rook-skills.png"), PcBattleUiRenderer.Render(game,menu),256,239);
            var unitStart = game.Save();
            // Keep Goku alive (the first map requires him). Give everyone
            // a KI card so a faster ally cannot claim the only one.
            foreach (var cost in new[] { 0, 8 })
            {
                var auto = PcSession.Restore(content, unitStart);
                for (int i=0; i<auto.State.Hand.Count; i++) auto.State.Hand[i] = new(8,8,5);
                auto.State.Battle!.Enemies[0].Hp = auto.State.Battle.Enemies[0].MaxHp = 9000;
                auto.State.Party[unit].Ki = cost;
                auto.CommitAutomaticRound();
                Check(auto.State.Battle!.ModMoves?.ContainsValue(cost == 0 ? "piston" : "ion-lance") == true,
                    $"Auto at {cost} KI failed: {auto.State.Phase} {JsonSerializer.Serialize(auto.State.Battle.ModMoves)}");
            }
            game.CommitRound([new(unit, 0, 1, 0)]);
            var round = game.State.Battle!;
            int hit = round.Events.FindIndex(e => !e.EnemyActor && e.Actor == unit && e.Kind == PcBattleEventKind.Damage);
            Check(hit >= 0 && round.ModMoves?.GetValueOrDefault(hit) == "ion-lance" &&
                game.State.Party[unit].Ki == ki - 8, "Missing custom contact or wrong KI debit.");
            while (round.EventCursor < hit) game.AdvanceEvent();
            game.BeginBattlePresentation();
            var playback = menu with { Mode = PcBattleUiMode.Playback };
            bool captured = false;
            for (int tick = 0; tick < 1500 && round.Presentation != null; tick++)
            {
                var pixels = PcBattleUiRenderer.Render(game,playback);
                if (tick is 0 or 20 or 50 or 80 or 110 or 140 or 175 or 220 or 280)
                    PcModTools.WritePng(Path.Combine(output,$"rook-frame-{tick}.png"),pixels,256,239);
                if (game.ModAttackFrame is >= 25 && !captured)
                {
                    PcModTools.WritePng(Path.Combine(output,"rook-attack.png"),pixels,256,239);
                    var copy = PcSession.Restore(content,game.Save());
                    Check(pixels.SequenceEqual(PcBattleUiRenderer.Render(copy,playback)), "Restored hero attack changed.");
                    captured = true;
                }
                if (game.NativeSelectionGate is { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation })
                    game.ConfirmNativeSelection();
                game.TickMotionAudioRelease();
                game.TickBattleClock();
                game.TickBattlePresentation();
            }
            Check(captured && round.Presentation == null, "Custom move failed to play through.");
            game = PcSession.Restore(content, unitStart);
            game.CommitAutomaticRound([new(unit,0,1,0)]);
            Check(game.State.Battle!.ModMoves?.ContainsValue("ion-lance") == true, "Auto lost the selected move.");
            game = PcSession.Restore(content, before);
            ReadPages("backup");
            Restore();
            Check(game.State.Party.Any(p=>p.Id==10 && p.Curve==3) && game.State.Battle?.Enemies[0].MaxHp==340,
                "Ally or second-level opponent missing.");
            var guest = game.Save();
            // Finish the receiver encounter as well as trying the escape branch.
            for (int i=0; i<24 && game.State.Phase == PcPhase.Battle; i++)
            {
                game.CommitAutomaticRound();
                while (game.State.Battle is {} battle && battle.EventCursor < battle.Events.Count) game.AdvanceEvent();
            }
            Check(game.State.Phase == PcPhase.Victory, "Receiver encounter did not reach victory.");
            ShowRewards();
            ReadPages("receiver-done");
            Restore();
            Check(game.VisibleNpcs.Count==1 && game.State.Party.Count==2, "Receiver or guest remained after victory.");
            // Walk above the roof and face east, as in the reported menu.
            for (int step=0; step<30; step++) game.Move(1,0);
            Check(game.State.X==158 && game.State.Y==101, "Could not reach the north side of the house.");
            Picture("receiver-cleared");
            CheckTakeoff(PcSession.Restore(content,game.Save()),Check);
            for(ushort seed=0;seed<100;seed++)
            {
                game=PcSession.Restore(content,guest);
                game.State.AttackRandom=seed;
                if(game.TryRun())break;
            }
            Check(game.State.ModEvent==null && game.State.Party.Count==2,"Guest leaked on escape.");
            CheckTakeoff(PcSession.Restore(content,game.Save()),Check);
            game=PcSession.Restore(content,before);
            ReadPages("stay",1);
            CheckTakeoff(PcSession.Restore(content,game.Save()),Check);
            for (int n=0;n<90 && game.State.Dialogue==null;n++) game.Move(0,1);
            Check(game.State.ModEvent?.Id=="exit","Step trigger failed.");
            ReadPages("leave");
            Restore();
            Check(game.State.ModLocation==null && x==game.State.X && y==game.State.Y,"Wrong campaign return point.");
            game=PcSession.Restore(content,field);
        }
        if (endCard is not null)
        {
            game = PcSession.Restore(content, endCard);
            Check(game.CanContinueAfterNamek, "END card did not offer the next chapter.");
            var players = JsonSerializer.Serialize(game.State.Party);
            var hand = game.State.Hand.ToArray();
            var inventory = game.State.Inventory.ToArray();
            var oldForm=game.State.Party.FirstOrDefault(p=>p.Curve==0)?.Id;
            game.ContinueAfterNamek();
            Restore();
            Check(JsonSerializer.Serialize(game.State.Party) == players && hand.SequenceEqual(game.State.Hand) &&
                inventory.SequenceEqual(game.State.Inventory), "Post-Namek handoff changed the party.");
            ReadPages("earth");
            Check(game.State.Party.Any(p => p.Curve==0 && p.Id==59), "Chapter form missing.");
            Check(game.State.Battle?.Encounter == 75, "Wrong epilogue encounter.");
            Picture("epilogue-battle"); Restore();
            for (var i = 0; i < 24 && game.State.Phase == PcPhase.Battle; i++)
            {
                game.CommitAutomaticRound();
                while (game.State.Battle is {} battle && battle.EventCursor < battle.Events.Count) game.AdvanceEvent();
            }
            Check(game.State.Phase == PcPhase.Victory, "Epilogue encounter did not reach victory.");
            ShowRewards();
            var fork = game.Save();
            ReadPages("decline-radio", 1);
            Check(game.ActiveEnding?.Phase == PcEndingPhase.EndCard && !game.CanContinueAfterNamek, "End card did not resume.");
            game = PcSession.Restore(content, fork);
            ReadPages("epilogue");
            Restore();
            Check(game.State.Party.FirstOrDefault(p=>p.Curve==0)?.Id==oldForm,"Chapter form leaked.");
            Check(game.State.ModChapter=="signal" && game.State.ModLocation?.Id=="ridge" && game.State.ModEvent==null,
                "Chapter did not release field control.");
            Picture("ridge");
            var ridgeSave=game.Save();
            // The same cave without backup must lead to the alarm encounter.
            for (int i=0;i<430 && game.State.Dialogue==null;i++) game.Move(1,0);
            ReadPages("solo-entry");
            for (int i=0;i<60 && game.Move(0,-1);i++) { }
            game.Talk(); ReadPages("alarm"); Restore();
            Check(game.State.Battle?.Enemies[0].MaxHp==340,"Solo branch did not raise the alarm.");
            game=PcSession.Restore(content,ridgeSave);
            for (int i=0;i<16 && game.Move(0,-1);i++) { }
            game.Talk(); ReadPages("rook");
            Restore();
            Check(game.HasModFlag("backup") && game.CharacterTestInfo.Any(p=>p.Name=="Rook"), "Recruitment failed.");
            var recruit = game.Save();
            var rook = game.State.Party.Single(p => p.Curve == 128);
            game.State.Party.Remove(rook);
            game.State.Party.Insert(0, rook);
            Picture("rook-leading");
            game = PcSession.Restore(content, recruit);
            PcModTools.WritePng(Path.Combine(output,"rook-status.png"),
                PcFieldMenuRenderer.Compose(game,PcFieldRenderer.RenderMenu(game),
                    new(PcFieldMenuPage.StatusDetail) { Actor=game.State.Party.FindIndex(p=>p.Curve==128) },0),256,239);
            while (game.State.Y<136) Check(game.Move(0,1),"Walk back to road failed.");
            void FlyOrLand()
            {
                Check(game.BeginFieldFlight(),"Flight request failed.");
                game.TickFieldFlight();
                Restore();
                while (game.FieldFlightActive) game.TickFieldFlight();
            }
            FlyOrLand();
            for (int i=0;i<100;i++) Check(game.Move(1,0,true), "Flight blocked.");
            Restore(); Picture("flight");
            var airSave=game.Save();
            for (int i=0;i<10;i++) game.Move(0,-1,true);
            Restore();
            Check(!game.BeginFieldFlight() && game.State.Flying, "Landed on a blocked cell.");
            game=PcSession.Restore(content,airSave);
            Check(PcFieldRenderer.Camera(game).X>0 && game.State.X==504 && game.State.Flying,"Camera did not follow.");
            FlyOrLand();
            for (int i=0;i<16 && game.State.Dialogue==null;i++) game.Move(1,0);
            ReadPages("tunnel");
            Check(game.State.ModLocation?.Id=="station" && !game.FieldCommands.Contains(PcFieldCommand.Fly),"Cave entry failed.");
            for (int i=0;i<60 && game.Move(0,-1);i++) { }
            game.Talk(); ReadPages("guards");
            Check(game.State.Battle?.Encounter==103, "The backup branch did not bypass the scout.");
            Picture("guards"); Restore();
            for (int i=0;i<24 && game.State.Phase==PcPhase.Battle;i++)
            {
                game.CommitAutomaticRound();
                while (game.State.Battle is {} battle && battle.EventCursor<battle.Events.Count) game.AdvanceEvent();
            }
            Check(game.State.Phase==PcPhase.Victory,"Guard fight failed.");
            ShowRewards(); ReadPages("radio");
            Restore();
            Check(game.State.ModChapter=="watch" && game.State.ModReserve?.Any(p=>p.Curve==128 && p.Level==2)==true,
                "Reserve lost earned level.");
            for (int i=0;i<50 && game.State.Dialogue==null;i++) game.Move(-1,0);
            ReadPages("home"); Picture("home");
            for (int i=0;i<48 && game.Move(0,-1);i++) { }
            game.Talk(); ReadPages("watch");
            Restore();
            Check(game.State.ModLocation?.Id=="shelter" && game.State.Party.Any(p=>p.Curve==128 && p.Level==2) &&
                !game.HasModFlag("backup"), "Rejoining reset earned stats.");
        }
        File.WriteAllText(reportPath, JsonSerializer.Serialize(new { Passed = true, Assertions = checks,
            AttackFrames = frames.Count, AttackCues = clips, NoRom = true, NoGameWindow = true, NoAudioDevice = true, CampaignExperience = experience, EndingFixture = endCard is not null,
            Pod = pod, Pictures = output }, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void CheckPhysical(PcSession game, bool dodge, Action<bool,string> check)
    {
        // Reproduce two follow-up actions without a full-screen snapshot.
        game.State.TestAssisted = true;
        while (game.State.Dialogue != null) game.AdvanceDialogue();
        for (int step=0; step<32 && game.Move(0,1); step++) { }
        game.Talk();
        while (game.State.Dialogue != null) game.AdvanceDialogue();
        game.State.Hand[0] = new((byte)(dodge ? 1 : 4),5,0);
        game.State.Party[0].Hp = game.State.Party[0].MaxHp = 400;
        var enemy = game.State.Battle!.Enemies[0];
        enemy.Hp = enemy.MaxHp = 1200;
        game.State.AttackRandom = (ushort)(dodge ? 0 : 11391);
        game.State.DefenseRandom = (ushort)(dodge ? 0 : 7041);
        game.CommitAutomaticRound([new(0,0,0,0)]);
        var battle = game.State.Battle!;
        int index = battle.Events.FindIndex(e => e.EnemyActor == dodge && e.Action == 0 &&
            e.Kind == PcBattleEventKind.Damage && e.Missed == dodge);
        check(index>0, "Missing follow-up attack.");
        while (battle.EventCursor < index) game.AdvanceEvent();
        game.BeginBattlePresentation();
        check(battle.Presentation is { MotionClip: not null, NativeGraphics:null }, "Expected a finite physical attack.");
        var selection = new PcBattleUiSelection(PcBattleUiMode.Playback,0,0,0,0,0,[]);
        int messages = 0, compared = 0;
        for (int tick=0; tick<800 && battle.Presentation is {} stage; tick++)
        {
            var pixels = PcBattleUiRenderer.Render(game,selection);
            if (stage.SyougekihaResultCaption is { Memory: not null })
            {
                messages++;
                // The right edge of the field menu used to overwrite the
                // first three columns of the text while the message closed.
                for (int y=175; y<223; y++)
                for (int x=56; x<80; x++)
                {
                    int at = (y*256+x)*4;
                    if (pixels[at]>120 && pixels[at+1]<100 && pixels[at+2]<50)
                        throw new InvalidDataException($"Interior border at tick {tick}, {x},{y}.");
                }
                if (messages==30)
                {
                    var legacy = PcSession.Restore(game.Content,game.Save());
                    legacy.State.Battle!.Presentation!.SyougekihaResultCaption!.Memory![0xD66] = 0;
                    var restored = PcSession.Restore(game.Content,legacy.Save());
                    check(pixels.SequenceEqual(PcBattleUiRenderer.Render(restored,selection)),
                        "Restoring a legacy caption changed the message.");
                }
            }
            else if (dodge)
            {
                // Use the identical event, cards, camera and clock without the mod.
                var owner = game.State.ModEvent;
                game.State.ModEvent = null;
                var original = PcBattleUiRenderer.Render(game,selection);
                game.State.ModEvent = owner;
                check(game.ModAttackFrame == null && pixels.AsSpan(0,167*256*4).SequenceEqual(original.AsSpan(0,167*256*4)),
                    $"Scout changed the campaign dodge at frame {tick}.");
                compared++;
            }
            else if (tick<=120 && tick%20==0)
                check(Enumerable.Range(0,256*40).Any(i=>pixels[i*4+2]!=0), "Kick lost the upper sky.");
            game.TickMotionAudioRelease();
            game.TickBattleClock();
            game.TickBattlePresentation();
        }
        check(messages>=30 && battle.Presentation==null && (!dodge || compared==99),
            "Incomplete physical action or result caption.");
    }

    private static void CheckTakeoff(PcSession game, Action<bool,string> check)
    {
        int x = game.State.X, y = game.State.Y;
        var menu = new PcFieldMenuController(game);
        menu.Update(new(Down:true));
        menu.Update(new(Down:true));
        check(game.FieldCommands[menu.Cursor] == PcFieldCommand.Fly, "Fly missing from the island.");
        menu.Update(new(Confirm:true));
        check(!menu.Active && game.FieldFlightActive && game.State.ModLocation == null &&
            game.State.X == x + 2032 && game.State.Y == y + 2560, "Takeoff did not preserve the world position.");
        game = PcSession.Restore(game.Content, game.Save());
        for (int tick=0; tick<300 && game.FieldFlightActive; tick++) game.TickFieldFlight();
        check(game.State.Flying && game.Move(1,0) && game.FieldCommands[0] == PcFieldCommand.Land,
            "No world flight after leaving the island.");
        // Fly back above the clear entry tile. The shoreline is not landable.
        for (int step=0; step<40 && (game.State.X!=2162 || game.State.Y<2688); step++)
        {
            int dx = Math.Sign(2162-game.State.X);
            int dy = dx==0 ? 1 : 0;
            if (!game.Move(dx,dy)) break;
        }
        check(game.BeginFieldFlight(), $"Could not land at {game.State.X},{game.State.Y} in {game.State.Phase}.");
        for (int tick=0; tick<300 && game.FieldFlightActive; tick++) game.TickFieldFlight();
        check(!game.State.Flying && !game.FieldFlightActive, "Landing did not complete.");
    }

    // Compare the same action with and without the mod renderer. Keep the
    // selected cards, enemy stats, random rolls and presentation clock identical.
    private static void CheckBeam(PcSession game, Action<bool,string> check)
    {
        game.State.TestAssisted = true;
        game.State.Hand[0] = new(8,8,5);
        var goku = game.State.Party[0];
        goku.Bp = 1000;
        goku.Hp = goku.MaxHp = 400;
        var enemy = game.State.Battle!.Enemies[0];
        enemy.Hp = enemy.MaxHp = 1200;
        enemy.Bp = 650;
        enemy.Attack = 8;
        game.State.AttackRandom = game.State.DefenseRandom = 0;
        game.CommitAutomaticRound([new(0,0,5,0)]);
        var battle = game.State.Battle!;
        check(battle.Events[0] is { EnemyActor:false, Action:5, Missed:false }, "Expected a Kamehameha hit.");
        var selection = new PcBattleUiSelection(PcBattleUiMode.Playback,0,0,0,0,0,[]);
        game.BeginBattlePresentation();
        bool header = false, impact = false;
        int resultTicks = 0;
        for (int tick = 0; tick < 1600 && battle.Presentation is {} stage; tick++)
        {
            if (stage.NativeHeader != null && tick == 60 || stage.NativeResult != null && ++resultTicks == 40)
            {
                var pixels = PcBattleUiRenderer.Render(game, selection);
                var original = PcSession.Restore(game.Content, game.Save());
                original.State.ModEvent = null;
                var reference = PcBattleUiRenderer.Render(original, selection);
                if (stage.NativeHeader != null)
                {
                    check(pixels.SequenceEqual(reference), "Scout replaced the Kamehameha introduction.");
                    header = true;
                }
                else
                {
                    check(pixels.AsSpan(0,167*256*4).SequenceEqual(reference.AsSpan(0,167*256*4)),
                        "Scout cut the beam reaction short.");
                    impact = true;
                    break;
                }
            }
            if (game.NativeSelectionGate is { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation })
                game.ConfirmNativeSelection();
            game.TickMotionAudioRelease();
            game.TickBattleClock();
            game.TickBattlePresentation();
        }
        check(header && impact, "Missing beam introduction or reaction.");
    }

    // Build the README quest without copying any bundled mod data.
    private static void VerifyStarterStory(string contentPath, PcModLibrary library, string output,
        Action<bool,string> check)
    {
        var source = Path.Combine(output, "rescue");
        Directory.CreateDirectory(source);
        foreach (var name in new[] { "stats", "dialogue", "sprites" })
            File.WriteAllText(Path.Combine(source, name + ".json"), "{}");
        File.WriteAllText(Path.Combine(source, "mod.json"), """
            {"id":"rescue","name":"Rescue","skipOpening":true,"story":"story.json"}
            """);
        File.WriteAllText(Path.Combine(source, "story.json"), """
            {
              "field": [{
                "id": "distress-call", "map": 0, "x": 2160, "y": 2704,
                "image": "story/departure/pod",
                "steps": [
                  { "pages": ["Something jumped out!"], "encounter": 0 },
                  { "pages": ["The pilot is safe."] }
                ]
              }],
              "afterNamek": []
            }
            """);
        var archive = Path.Combine(output, "rescue.zip");
        System.IO.Compression.ZipFile.CreateFromDirectory(source, archive);
        // Same folder name, different ID. The original folder must survive.
        var existing = library.DirectoryFor("rescue");
        Directory.CreateDirectory(existing);
        File.WriteAllText(Path.Combine(existing, "keep.txt"), "keep");
        var installed = library.Install(archive);
        check(installed != "rescue" && File.ReadAllText(Path.Combine(existing, "keep.txt")) == "keep",
            "A mod replaced an existing folder.");
        using var content = Program.LoadGameContent(contentPath);
        content.ApplyMod(library.DirectoryFor(installed), PcModTools.ReadPng);
        check(content.Mod?.Id == "rescue", "The install folder changed the save ID.");
        var game = PcSession.New(content);
        for (int i=0; i<32 && game.Move(0,1); i++) { }
        game.Talk();
        check(game.State.ModEvent?.Id == "distress-call", "Starter quest was unreachable.");
        game.AdvanceDialogue();
        check(game.State.Battle?.Encounter == 0, "Starter quest battle did not start.");
        game = PcSession.Restore(content, game.Save());
        for (int i=0; i<24 && game.State.Phase == PcPhase.Battle; i++)
        {
            game.CommitAutomaticRound();
            while (game.State.Battle is {} battle && battle.EventCursor < battle.Events.Count) game.AdvanceEvent();
        }
        check(game.State.Phase == PcPhase.Victory && game.BeginVictoryPresentation(), "Missing starter quest rewards.");
        for (int i=0; i<4000 && game.VictoryPresentationActive; i++)
        {
            game.ConfirmVictoryPresentation();
            game.TickVictoryPresentation();
        }
        check(game.CurrentDialoguePage?.Text == "The pilot is safe.", "Starter quest lost its final line.");
        game.AdvanceDialogue();
        game = PcSession.Restore(content, game.Save());
        check(game.State.ModEvent == null && !game.VisibleNpcs.Contains(content.ModStory!.Npcs["distress-call"]),
            "Completed starter quest reappeared.");
    }

    private static void VerifyTools(string contentPath,PcContent content,string source,string output,Action<bool,string> check)
    {
        var mods=Path.Combine(output,"library");
        var library=new PcModLibrary(mods,content.Data);
        void Reject(Action action)
        {
            try { action(); }
            catch(InvalidDataException) { check(true,"Rejected invalid edit.");return; }
            throw new InvalidDataException("Unsafe package or invalid edit accepted.");
        }
        VerifyStarterStory(contentPath, library, output, check);
        var zip=Path.Combine(output,"example.zip");
        System.IO.Compression.ZipFile.CreateFromDirectory(source,zip);
        var folder=library.Install(zip);
        var dir=library.DirectoryFor(folder);
        library.Activate(folder);
        check(library.List().Single(entry => entry.Folder == folder).Id==folder && PcModFiles.Select(mods)==dir,"Mod install/enable failed.");
        Reject(()=>library.Install(zip));
        using(var archive=System.IO.Compression.ZipFile.Open(zip,System.IO.Compression.ZipArchiveMode.Update))
            archive.CreateEntry("../escape.json");
        Reject(()=>library.Install(zip));
        check(!File.Exists(Path.Combine(mods,"escape.json")),"Package wrote outside staging.");
        library.Activate(null);
        check(PcModFiles.Select(mods)==null,"Disable failed.");

        var story=PcModFiles.Read<PcModStory>(dir,"story.json");
        Reject(() => library.SaveStory(dir, "story.json", story with {
            Heroes = [story.Heroes[0] with { Fighter = "missing" }]
        }));
        Reject(() => library.SaveStory(dir, "story.json", story with {
            Films = [story.Films[0] with { Shots = [new("ridge", 10, [new(["fighter/rook/missing"],0,0)])] }, story.Films[1]]
        }));
        var characters=PcModFiles.Read<PcModCharacter[]>(dir,"characters.json");
        var moves=PcModFiles.Read<PcModAnimation[]>(dir,"animations.json");
        moves[0]=moves[0] with { DamagePercent=141, KiCost=6 };
        library.SaveMoves(dir,"animations.json",moves);
        var preview=new PcModPreview(dir,characters[0],moves[0],PcModTools.ReadPng);
        check(preview.Frames>1 && !preview.Render(content,0).SequenceEqual(preview.Render(content,preview.Frames/2)),
            "No preview motion.");
        var shot=new PcModShot("idle",60,104,60,104);
        var beam=new PcModAnimation("trail",[new("idle",2,194,104,Projectile:shot)]);
        foreach(bool left in new[]{false,true})
        {
            var view=new PcModPreview(dir,characters[0],beam,PcModTools.ReadPng,left);
            var plain=view.Render(content,1);
            view.Refresh(beam with {Keys=[beam.Keys[0] with {Projectile=shot with {Trail="idle"}}]});
            var joined=view.Render(content,1);
            check(Enumerable.Range(84,40).Any(y=>!plain.AsSpan((y*256+112)*4,32*4)
                  .SequenceEqual(joined.AsSpan((y*256+112)*4,32*4))),"No trail between the fighter and shot.");
            Reject(()=>view.Refresh(beam with {Keys=[beam.Keys[0] with {Projectile=shot with {Trail="bad-trail"}}]}));
        }
        moves[0]=moves[0] with { DamagePercent=0 };
        Reject(()=>library.SaveMoves(dir,"animations.json",moves));
        check(PcModFiles.Read<PcModAnimation[]>(dir,"animations.json")[0].DamagePercent==141,"Rejected move persisted.");
        if(story.Maps.FirstOrDefault() is {} map)
        {
            map.Blocked[0]=true;
            library.SaveStory(dir,"story.json",story);
            map.Blocked[map.StartY/16*16+map.StartX/16]=true;
            Reject(()=>library.SaveStory(dir,"story.json",story));
            check(PcModFiles.Read<PcModStory>(dir,"story.json").Maps[0].Blocked[0],"Map edit lost.");
        }
        library.Validate(dir);
        // Exercise all three dispatch modes in an isolated copy. Door 4
        // normally hands field control to the Popo introduction (script 0).
        library.SaveStory(dir,"story.json",PcModFiles.Read<PcModStory>(dir,"story.json") with {
            Films = [..story.Films, new("popo-shot", [new("relay", 5, [])], BeforePage: new(24)),
                new("pod-shot", story.Films[0].Shots, ReplaceScene: new("SaiyanPods", 10))],
            Campaign = [
            new("preface",0,"before",[new(["Before."])],IfFlag:"preface"),
            new("alternate",0,"replace",[new(["Instead."]) { SetFlag="alternate-done" }],IfFlag:"alternate",SetQuest:3),
            new("omit",0,"skip",[],IfFlag:"omit",SetQuest:3)
        ] });
        using var sample=Program.LoadGameContent(contentPath);
        sample.ApplyMod(dir,PcModTools.ReadPng);
        var previewer = PcSession.New(content, skipOpening: true);
        var sceneCheck = PcSession.New(sample);
        sceneCheck.State.Story = new() { Scene = new() { Kind = PcEarlySceneKind.SaiyanPods } };
        foreach (var frame in new[] { 0, 15, 59, 60, 75, 139 })
        {
            sceneCheck.State.Story.Scene.Frames = 10 + frame;
            check(PcEarlyStoryRenderer.Render(sceneCheck).SequenceEqual(
                previewer.PreviewFilm(sample.ModStory!, "pod-shot", frame)), "Scene replacement differs from preview.");
        }
        foreach (var key in new[]{"preface","alternate","omit","unchanged"})
        {
            var play=PcSession.New(sample);
            while (play.State.Dialogue!=null) play.AdvanceDialogue();
            play.State.StoryFlags.Add("mod-flag:"+key);
            play.EnterRoom(4);
            if (key is "preface" or "alternate")
            {
                check(play.State.ModEvent?.Id==key,"Field hook did not run.");
                play=PcSession.Restore(sample,play.Save());
                play.AdvanceDialogue();
            }
            if (key is "preface" or "unchanged")
            {
                check(play.ModFilmActive, "Native page hook missing.");
                for (int i=0; i<5; i++) play.TickModFilm();
                play = PcSession.Restore(sample,play.Save());
                check(!play.ModFilmActive && play.State.Dialogue?.Script == 24, "Page hook consumed or restarted the dialogue.");
            }
            check(play.State.ModEvent==null && play.State.PendingFieldScript==null &&
                (key is "preface" or "unchanged" ? play.State.Story?.Stage==PcStoryStage.PopoIntroduction :
                play.State.Story==null && play.QuestFlag(3) && play.HasModFlag("alternate-done")== (key=="alternate")),
                "Incorrect native event handoff for "+key);
        }

    }
}
