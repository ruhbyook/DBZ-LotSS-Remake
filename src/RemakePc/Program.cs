using System.Text.Json;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal static partial class Program
{
    // The folder holding content and mods: the game's own folder.
    internal static string GameDirectory { get; private set; } = AppContext.BaseDirectory;
    private static (int CardsUsed,int Pages,PcSession Game) VerifyKingKai(PcContent content,PcSession game)
    {
        // Explicitly assisted component fixture in the installed PC executable.
        // It is not evidence of earned campaign completion or full presentation.
        var goku=game.State.Party.Single();goku.Bp=100000;goku.Hp=goku.MaxHp=1000;
        var npc=game.VisibleNpcs.Single(n=>n.Id==103);game.State.X=npc.X;game.State.Y=npc.Y+npc.HalfHeight+7;game.State.Facing=1;
        var pages=0;
        void Conversation()
        {
            game.Talk();var count=0;
            while(game.State.Dialogue is not null&&game.State.Story?.Stage!=PcStoryStage.EarthReturn)
            {game.AdvanceDialogue();pages++;if(++count>25)throw new InvalidDataException("Installed King Kai dialogue stalled.");}
        }
        void CheckSave()
        {var saved=game.Save();game=PcSession.Restore(content,saved);if(game.Save()!=saved)throw new InvalidDataException("Installed King Kai save failed.");}
        for(var stage=0;stage<3;stage++)
        {
            Conversation();if(!game.InKingKaiTraining)throw new InvalidDataException("Installed King Kai training did not start.");
            for(var round=0;game.State.Phase==PcPhase.Battle&&round<10;round++)
            {
                game.ChooseKingKaiCommand(0);var card=Enumerable.Range(0,5).First(i=>!game.State.Battle!.UsedCards.Contains(i));
                game.CommitKingKaiCard(card);while(game.AdvanceEvent()is not null){}CheckSave();
            }
            if(game.State.Phase!=PcPhase.Victory)throw new InvalidDataException("Installed isolated gravity training victory failed.");
            game.CompleteVictory();while(game.State.Battle?.RewardReceipt is not null)game.AdvanceEvent();CheckSave();if(game.State.KingKaiStage!=stage+1)throw new InvalidDataException("Installed training stage did not advance.");
        }
        Conversation();if(game.State.Battle?.Encounter!=27)throw new InvalidDataException("Installed Kai duel did not start.");
        for(var round=0;game.State.Phase==PcPhase.Battle&&round<20;round++)
        {game.State.Hand[0]=new(8,8,1);game.CommitRound([new(0,0,0,game.BattleOrderTargets(0,0,0)[0])]);while(game.AdvanceEvent()is not null){}CheckSave();}
        if(game.State.Phase!=PcPhase.Victory)throw new InvalidDataException("Installed isolated Kai duel failed.");
        game.CompleteVictory();while(game.State.Battle?.RewardReceipt is not null)game.AdvanceEvent();CheckSave();Conversation();CheckSave();
        if(game.State.Party[0].Id!=0x39||game.State.Story?.Stage!=PcStoryStage.EarthReturn)
            throw new InvalidDataException("Installed Kaio-Ken/departure handoff failed.");
        return(game.State.KingKaiCardsUsed,pages,game);
    }

    private static (int Pages,int PartyCount,PcSession Game) VerifyEarthParty(PcContent content,PcSession game)
    {
        var pages=0;var ticks=0;
        while(game.State.Story is not null&&ticks++<3000)
        {
            if(game.State.Dialogue is not null){game.AdvanceDialogue();pages++;}
            else if(game.EarthDragonWaiting)game.ConfirmEarthDragon();
            else if(game.SaiyanArrivalWaiting)game.ConfirmSaiyanArrival();
            else if(game.StoryNeedsTicks)game.TickStory();
            else throw new InvalidDataException("Installed Earth story lost its continuation.");
        }
        if(game.State.Story is not null||game.State.Map!=5||game.State.PendingFieldScript is not null||
            game.State.WorldPlayerGroup!=0||!game.State.Party.Any(p=>p.Curve==0))
            throw new InvalidDataException($"Installed revival/Earth/Goku handoff failed at {game.State.Map}, {game.State.Story?.Scene?.Kind}, {game.State.KingKaiCardsUsed} cards.");
        foreach(var id in new[]{51,53,50})
        {
            var npc=game.VisibleNpcs.Single(n=>n.Id==id);game.State.X=npc.X;game.State.Y=npc.Y+npc.HalfHeight+7;game.State.Facing=1;
            game.Talk();var count=0;
            while(game.State.Dialogue is not null)
            {game.AdvanceDialogue();pages++;if(++count>25)throw new InvalidDataException("Installed recruit dialogue stalled.");}
            var saved=game.Save();game=PcSession.Restore(content,saved);if(game.Save()!=saved)throw new InvalidDataException("Installed Earth party save failed.");
        }
        if(game.State.Party.Count!=7||game.State.Party.Select(p=>p.Curve).Distinct().Count()!=7||
            !new[]{4,7,22}.All(item=>game.State.Inventory.Any(i=>i.Id==item&&i.Attributes==content.Data.Items.Single(definition=>definition.Id==item).Attributes)))
            throw new InvalidDataException("Installed paired recruitment/rewards failed.");
        return(pages,game.State.Party.Count,game);
    }

    private static (int Pages,int[] Actions,PcSession Game) VerifySaiyan(PcContent content,PcSession game)
    {
        // Installed component fixture: deliberate positions/stats/results below
        // are assisted and establish no earned full-campaign acceptance.
        var pages=0;var actions=new HashSet<int>();
        void SaveCheck(){var saved=game.Save();game=PcSession.Restore(content,saved);if(game.Save()!=saved)throw new InvalidDataException("Installed Saiyan save changed.");}
        void Conversation(){var ticks=0;while(game.State.Dialogue is not null){game.AdvanceDialogue();pages++;SaveCheck();if(++ticks>30)throw new InvalidDataException("Installed Saiyan dialogue stalled.");}}
        void Win(){foreach(var e in game.State.Battle!.Enemies)e.Hp=0;game.State.Battle.Events.Clear();game.State.Battle.EventCursor=0;game.State.Phase=PcPhase.Victory;game.CompleteVictory();while(game.State.Battle?.RewardReceipt is not null)game.AdvanceEvent();SaveCheck();}
        var npc=game.VisibleNpcs.First(n=>n.TriggerScript==73);game.State.X=npc.X-npc.HalfWidth+4;game.State.Y=npc.Y+npc.HalfHeight+16;game.State.Flying=false;
        // Use the previously checked walking approach, including terrain probes
        // beside the actor; its exact center is not a valid one-step fixture.
        for(var move=0;game.State.Story is null&&move<24;move++)game.Move(0,-1);
        for(int i=0;game.SaiyanAmbushActive;i++)
        {
            if(i>12000)throw new InvalidDataException("Ambush stalled.");
            if(game.SaiyanAmbushCaptionReady || game.SaiyanAmbushGate!=null)game.ConfirmSaiyanAmbush();
            game.TickSaiyanAmbush();
        }
        Conversation();if(game.State.Battle?.Encounter!=18)throw new InvalidDataException($"Installed solo Saibaman handoff failed: {game.State.X}/{game.State.Y}/{game.State.Phase}/{game.State.PendingFieldScript}.");Win();
        if(game.State.Battle?.Encounter!=19)throw new InvalidDataException("Installed five-Saibaman handoff failed.");Win();
        for(var i=0;game.StoryNeedsTicks&&i<50;i++){game.TickStory();SaveCheck();}
        if(game.State.Story?.Saiyan?.Phase!=PcSaiyanPhase.NappaBattle||game.State.Battle?.Encounter!=20)
            throw new InvalidDataException("Installed Nappa handoff failed.");
        for(var latch=0;latch<2;latch++)
        {
            foreach(var p in game.State.Party){p.Hp=p.MaxHp=60000;p.Bp=100;}
            var enemy=game.State.Battle!.Enemies.Single();enemy.Hp=enemy.MaxHp=60000;enemy.Bp=100;enemy.Ki=enemy.MaxKi=65;enemy.Style=5;enemy.Attack=8;enemy.Defense=8;
            game.State.Hand[0]=new(1,8,0);game.State.AttackRandom=(ushort)latch;
            game.CommitRound([new(0,0,0,game.BattleOrderTargets(0,0,0)[0])]);SaveCheck();foreach(var hit in game.State.Battle!.Events.Where(e=>e.EnemyActor))actions.Add(hit.Action);
            while(game.State.Battle.EventCursor<game.State.Battle.Events.Count){game.AdvanceEvent();SaveCheck();}
            if(game.State.Phase!=PcPhase.Battle)throw new InvalidDataException("Installed isolated Nappa round did not release planning.");
        }
        if(!actions.Contains(28)||!actions.Any(a=>a is 2 or 3 or 10))throw new InvalidDataException("Installed Nappa action branches failed.");
        // Resolve the finishing hit so the campaign queues Piccolo's sacrifice.
        game.State.Battle!.Enemies.Single().Hp=1;
        game.State.Party[0].Bp=2000000;
        game.State.Hand[0]=new(8,8,0);
        game.CommitRound([new(0,0,0,game.BattleOrderTargets(0,0,0)[0])]);
        if(game.State.Phase!=PcPhase.Victory || game.State.Battle!.Events.Last().Kind!=PcBattleEventKind.NappaSacrifice)
            throw new InvalidDataException("Installed Nappa sacrifice failed.");
        while(game.AdvanceEvent()!=null){}
        game.CompleteVictory();
        while(game.State.Battle?.RewardReceipt is not null)game.AdvanceEvent();
        SaveCheck();
        for(var i=0;game.StoryNeedsTicks&&i<30;i++){game.TickStory();SaveCheck();}Conversation();
        if(game.State.Story?.Saiyan?.Phase!=PcSaiyanPhase.NappaAftermathBoundary||!game.QuestFlag(7))
            throw new InvalidDataException("Installed Nappa aftermath owner failed.");
        return(pages,actions.Order().ToArray(),game);
    }

    private static (int Pages,int Ticks,PcSession Game) VerifyVegeta(PcContent content,PcSession game)
    {
        // Continue the same installed fixture from Nappa, without another
        // opening/Earth replay. All supplied stats/outcomes remain assisted.
        var pages=0;var ticks=0;
        void SaveCheck(){var saved=game.Save();game=PcSession.Restore(content,saved);var current=game.Save();
            if(current!=saved)
            {
                int at=0;
                while(at<Math.Min(current.Length,saved.Length) && saved[at]==current[at])at++;
                string Around(string s)=>s[Math.Max(0,at-45)..Math.Min(s.Length,at+50)];
                throw new InvalidDataException($"Installed Vegeta save changed at {game.State.Story?.Saiyan?.Phase}, tick {ticks}. {Around(saved)} -> {Around(current)}");
            }}
        void Conversation(){var count=0;while(game.State.Dialogue is not null){game.AdvanceDialogue();pages++;SaveCheck();if(++count>30)throw new InvalidDataException("Installed Vegeta conversation stalled.");}}
        void Tick(){game.TickStory();ticks++;SaveCheck();}
        for(var i=0;game.State.Battle is null&&i<1000;i++)
        {if(game.State.Dialogue is not null)Conversation();else if(game.StoryNeedsTicks)Tick();else throw new InvalidDataException("Installed Vegeta relocation lost control.");}
        if(game.State.Story?.Saiyan?.Phase!=PcSaiyanPhase.VegetaSoloBattle)throw new InvalidDataException("Installed Vegeta solo entry failed.");
        var player=game.State.Party.Single();player.Hp=player.MaxHp=60000;player.Bp=100;
        var enemy=game.State.Battle!.Enemies.Single();enemy.Hp=enemy.MaxHp=60000;enemy.Bp=100;enemy.Style=0;enemy.Attack=1;enemy.Defense=8;
        game.State.Hand[0]=new(1,8,0);game.CommitRound([new(0,0,0,game.BattleOrderTargets(0,0,0)[0])]);
        while(game.State.Battle is {} battle&&battle.EventCursor<battle.Events.Count){game.AdvanceEvent();SaveCheck();}
        if(game.State.Story?.Saiyan?.Phase!=PcSaiyanPhase.VegetaSoloReturnBoundary)throw new InvalidDataException("Installed Vegeta retained round failed.");
        Tick();Conversation();
        if(game.State.SaiyanField is null||game.State.Story is not null)throw new InvalidDataException("Installed survivor field return failed.");
        var retainedHp=game.State.SaiyanField!.Vegeta!.RetainedBattle!.Enemies.Single().Hp;
        var npc=game.VisibleNpcs.Single(n=>n.Id==57);game.State.X=npc.X;game.State.Y=npc.Y;game.Talk();SaveCheck();
        if(game.State.Story?.Saiyan?.Phase!=PcSaiyanPhase.VegetaRejoinedBattle||game.State.Battle?.Enemies.Single().Hp!=retainedHp)throw new InvalidDataException($"Installed retained Vegeta rejoin failed: phase{game.State.Story?.Saiyan?.Phase},field{game.State.SaiyanField?.Phase},hp{game.State.Battle?.Enemies.Single().Hp}/{retainedHp},npc{string.Join(";",game.VisibleNpcs.Take(2).Select(n=>$"{n.Id}:{n.X}/{n.Y}"))}.");
        var moonBefore=game.State.Inventory.Count(i=>i.Id==20);game.State.Inventory.Add(new(20,64));
        foreach(var e in game.State.Battle!.Enemies)e.Hp=0;game.State.Battle.Events.Clear();game.State.Battle.EventCursor=0;game.State.Phase=PcPhase.Victory;game.CompleteVictory();while(game.State.Battle?.RewardReceipt is not null)game.AdvanceEvent();SaveCheck();
        var party=JsonSerializer.Serialize(game.State.Party);var rasters=new HashSet<string>();
        for(var i=0;game.State.Story?.Saiyan?.Phase!=PcSaiyanPhase.NamekDepartureBoundary&&i<1500;i++)
        {
            if(game.State.Dialogue is not null)Conversation();else if(game.StoryNeedsTicks)Tick();else throw new InvalidDataException("Installed Vegeta departure lost control.");
            if(game.State.Story?.Scene is {Kind:PcEarlySceneKind.VegetaDeparture} scene&&scene.Frames%53==0)
                rasters.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(PcEarlyStoryRenderer.Render(game))));
        }
        if(game.State.Story?.Saiyan?.Phase!=PcSaiyanPhase.NamekDepartureBoundary||game.State.Inventory.Count(i=>i.Id==20)!=moonBefore||JsonSerializer.Serialize(game.State.Party)!=party||rasters.Count<3)
            throw new InvalidDataException("Installed Vegeta/King Kai/Namek caption handoff failed.");
        return(pages,ticks,game);
    }

    private static (int Pages,int Ticks,int PartyCount) VerifyNamek(PcContent content,PcSession game)
    {
        // Continue the same assisted installed-game fixture after Vegeta.
        var pages=0;var ticks=0;var goku=JsonSerializer.Serialize(game.State.Party.Single(p=>p.Curve==0));
        var order=game.State.Story!.Saiyan!.OriginalOrder.Where(c=>c!=0).ToArray();
        void SaveCheck(){var saved=game.Save();game=PcSession.Restore(content,saved);if(game.Save()!=saved)throw new InvalidDataException("Installed Namek save changed.");}
        for(var i=0;game.State.Story is not null&&i<4000;i++)
        {
            if(game.State.Dialogue is {} dialogue)
            {
                if(dialogue.PendingGift is not null)game.ReplaceForGift(0);
                else
                {
                    if(game.AnimatesDialogueStory){for(var frame=0;frame<3;frame++){game.TickStory();ticks++;}}
                    game.AdvanceDialogue();pages++;
                }
            }
            else if(game.StoryNeedsTicks){game.TickStory();ticks++;}
            else throw new InvalidDataException("Installed Namek journey lost control.");
            SaveCheck();
        }
        if(game.State.Story is not null||game.State.Map!=9||game.State.Party.Any(p=>p.Curve==0)||!game.State.Party.Select(p=>p.Curve!.Value).SequenceEqual(order)||
            JsonSerializer.Serialize(game.State.StoredParty.Single(p=>p.Curve==0))!=goku||!game.State.Inventory.Any(i=>i.Id==23&&i.Attributes==80))
            throw new InvalidDataException("Installed Namek party/Scouter handoff failed.");
        if(!game.ToggleFlight())throw new InvalidDataException("Installed Namek field flight unavailable.");
        var before=game.State.X;for(var i=0;i<4;i++)game.Move(1,0,true);SaveCheck();
        if(game.State.X!=before+16||PcFieldRenderer.Render(game).Length!=256*224*4)throw new InvalidDataException("Installed Namek field movement/render failed.");
        return(pages,ticks,game.State.Party.Count);
    }

    internal static PcContent LoadGameContent(string path)
        => LoadGameContent(path, null);

    internal static PcContent LoadGameContent(string path, Action<PcContentStage>? report)
        => new(path, 0, validateImagePixels: false, deferAnimations: true, report: report);

    [STAThread]
    private static void Main(string[] args)
    {
#if LOTSS_CHECKS
        // The checks build runs against a game folder: --game <folder> <check> ...
        if (args is ["--game", var gameFolder, ..]) { GameDirectory = Path.GetFullPath(gameFolder); args = args[2..]; }
#endif
        if (args.Length == 3 && args[0] is "--pack-audio" or "--pack-game")
        {
            try
            {
                if (args[0] == "--pack-game") PcContent.PackCompact(args[1], args[2]);
                else PcAudioBank.PackPhrases(args[1], args[2]);
            }
            catch (Exception e) { Console.Error.WriteLine(e); Environment.ExitCode = 1; }
            return;
        }

        try
        {
            var contentPath = Path.Combine(GameDirectory, "content", "game.pcdata");
            if (args is ["--bundle-projects", var destination, ..] && args.Length <= 3)
            {
                try
                {
                    using var content = LoadGameContent(contentPath);
                    PcStudioTutorial.Install(content, destination, args.Length == 3 ? args[2] : null);
                }
                catch (Exception ex) { Console.Error.WriteLine(ex); Environment.ExitCode = 1; }
                return;
            }
#if LOTSS_CHECKS
            if (RunChecks(args, contentPath)) return;
#endif
            using var startup = new PcLauncherStartup(contentPath);
            bool launcher = args.Length == 0 || args is ["--launcher"];
            if (launcher || args is ["--studio"] or ["--studio", _])
            {
                Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
                Application.EnableVisualStyles();
            }
            if (launcher)
            {
                using var menu = new PcLauncher(PcModTools.ModsDirectory, PcDisplay.Read());
                menu.Shown += (_, _) => startup.Start();
                if (menu.ShowDialog() != DialogResult.OK) return;
                args = menu.Arguments;
                if (args is not (["--studio"] or ["--studio", _])) PcDisplay.LauncherChoice = menu.StartFullscreen;
            }
            if (args is ["--studio"] or ["--studio", _])
            {
                PcStudioLoading.Open(contentPath, startup: startup, initial: args.Length == 2 ? args[1] : null);
                return;
            }
            PcModTrial? trial=null;
            if (args is ["--playtest",var folderId,var trialData])
            {
                trial=JsonSerializer.Deserialize<PcModTrial>(Convert.FromBase64String(trialData)) ?? throw new InvalidDataException("Invalid test settings.");
                args=["--playtest",folderId];
            }
            bool playtest=args is ["--playtest",_];
            string? selectedMod = null;
            var noMods = false;
            if (args.Length == 2 && (playtest || args[0] == "--mod")) { selectedMod = args[1]; args = []; }
            else if (args.Length == 1 && args[0] == "--no-mods") { noMods = true; args = []; }
            if (args.Length is 3 or 4 && args[0] == "--verify-content-example")
            { PcContentExampleVerification.Run(contentPath, args[1], args[^1], args.Length == 4 ? args[2] : null); return; }
            if (args.Length == 2 && args[0] == "--create-content-example")
            { using var content = LoadGameContent(contentPath); PcModTools.CreateContentExample(content, args[1]); return; }
            if (args.Length == 3 && args[0] == "--verify-mod")
            { PcModVerification.Run(contentPath, args[1], args[2]); return; }
            if (args.Length == 2 && args[0] == "--create-example-mod")
            { using var content = LoadGameContent(contentPath); PcModTools.CreateExample(content, args[1]); return; }
            if (args.Length == 2 && args[0] == "--export-mod-catalog")
            { using var content = LoadGameContent(contentPath); PcModTools.ExportCatalog(content, args[1]); return; }
            if (args.Length == 3 && args[0] == "--export-mod-sprite")
            { using var content = LoadGameContent(contentPath); PcModTools.ExportSprite(content, args[1], args[2]); return; }

            if (args.Length == 2 && args[0] == "--verify-intro")
            {
                File.WriteAllText(args[1], JsonSerializer.Serialize(PcGameHost.CheckIntro(contentPath)));
                return;
            }
            if(args.Length==2&&args[0]=="--verify-startup")
            {
                var timer = System.Diagnostics.Stopwatch.StartNew();
                long contentMilliseconds = 0;
                var loadedAssets = PcStartupScreen.LoadAssets(contentPath, null, true,
                    () => contentMilliseconds = timer.ElapsedMilliseconds);
                using var startupContent = loadedAssets.Content;
                var audio = loadedAssets.Audio ?? throw new InvalidDataException("Missing or invalid startup audio.");
                // Time spent waiting for audio after game content became ready.
                var audioMilliseconds = timer.ElapsedMilliseconds - contentMilliseconds;
                var game = PcSession.New(startupContent);
                var sessionMilliseconds = timer.ElapsedMilliseconds;
                _ = PcFieldRenderer.Render(game);
                File.WriteAllText(args[1], JsonSerializer.Serialize(new { Passed = true,
                    ContentMilliseconds = contentMilliseconds, AudioMilliseconds = audioMilliseconds,
                    SessionReadyMilliseconds = sessionMilliseconds,
                    TotalMilliseconds = timer.ElapsedMilliseconds, startupContent.Identity,
                    AudioClips = audio.Ids.Count, NoGameWindow = true, NoAudioDevice = true,
                    NoRomRequired = true, NoEmulatorCore = true }));
                return;
            }
            if(args.Length==3&&args[0]=="--verify-startup-save")
            {
                using var startupContent = LoadGameContent(contentPath);
                PcInstallVerification.Saved(startupContent,args[1],args[2]);return;
            }
            if(args.Length==2&&args[0]=="--verify-audio")
            {PcAudioVerification.Run(contentPath,args[1]);return;}
            if(args.Length==2&&args[0]=="--verify-install")
            {using var content=new PcContent(contentPath);PcInstallVerification.Startup(content,args[1]);return;}
            if(args.Length==3&&args[0]=="--verify-guard-cinematic")
            {using var content=new PcContent(contentPath);PcInstallVerification.GuardCinematic(content,args[1],args[2]);return;}
            if(args.Length==3&&args[0]=="--verify-super-saiyan")
            {using var content=new PcContent(contentPath);PcInstallVerification.SuperSaiyan(content,args[1],args[2]);return;}
            if(args.Length==4&&args[0]=="--verify-porunga")
            {using var content=new PcContent(contentPath);PcInstallVerification.Porunga(content,args[1],args[2],args[3]);return;}
            if(args.Length==3&&args[0]=="--verify-human-training")
            {using var content=new PcContent(contentPath);PcInstallVerification.HumanTraining(content,args[1],args[2]);return;}
            if(args.Length==3&&args[0]=="--verify-save")
            {using var content=new PcContent(contentPath);PcInstallVerification.Saved(content,args[1],args[2]);return;}
            if (args.Length == 2 && args[0] == "--verify-route-install")
            {
                using var content = new PcContent(contentPath);
                var game = PcSession.New(content); var before = game.Save();
                var restored = PcSession.Restore(content, before);
                if (restored.Save() != before) throw new InvalidDataException("PC save failed to roundtrip.");
                var openingPages=0;
                var openingTicks=0;
                while(game.OpeningActive||game.State.Dialogue is not null)
                {
                    if(game.CanAdvanceOpening||!game.OpeningActive&&game.State.Dialogue is not null){game.AdvanceDialogue();if(++openingPages>20)throw new InvalidDataException("Opening text did not finish.");}
                    if(game.OpeningActive){game.TickStory();if(++openingTicks>16384)throw new InvalidDataException("Opening scene did not finish.");}
                }
                for(var i=0;i<4;i++)game.Move(0,1);
                for(var i=0;i<24;i++)game.Move(1,0);
                for(var i=0;i<24&&game.State.RoomDoor is null;i++)game.Move(0,-1);
                if(game.State.RoomDoor!=0)throw new InvalidDataException("PC room entry failed.");
                for(var i=0;i<9;i++)game.Move(-1,0);
                for(var i=0;i<30;i++)if(!game.Move(0,-1))break;
                game.Talk();var pages=0;
                while(game.State.Dialogue is not null)
                { game.AdvanceDialogue(); if(++pages>20)throw new InvalidDataException("NPC conversation did not finish."); }
                if(game.State.Inventory.Count!=1||game.State.Inventory[0].Id!=0x19)throw new InvalidDataException("PC first gift failed.");
                var saved=game.Save();if(PcSession.Restore(content,saved).Save()!=saved)throw new InvalidDataException("PC room save failed.");
                var field = PcFieldRenderer.Render(game);
                // Isolated installed-executable fixture: no cartridge, developer
                // compiler, old assembly, actual player save or audio device.
                var raditz = PcSession.New(content, skipOpening: true);
                var contact = raditz.VisibleNpcs.Single(n => n.TriggerScript == 1);
                raditz.State.X = contact.X; raditz.State.Y = contact.Y + contact.HalfHeight + 7; raditz.Move(0, -1);
                void SettleRound()
                {
                    for(int i=0;raditz.RaditzDialogueActive;i++)
                    {
                        if(i>6000)throw new InvalidDataException("Raditz dialogue stalled.");
                        if(raditz.RaditzDialogueReady)raditz.ConfirmRaditzDialogue();
                        raditz.TickRaditzDialogue();
                    }
                    while(raditz.AdvanceEvent()!=null){}
                }
                SettleRound();
                raditz.State.TestAssisted=true;
                foreach(var member in raditz.State.Party){member.Hp=member.MaxHp=60000;member.Ki=member.MaxKi=1000;}
                raditz.State.Inventory.Add(new(26,content.Data.Items.Single(i=>i.Id==26).Attributes));
                raditz.UseBattleItem(raditz.State.Inventory.Count-1,-1);
                raditz.State.Hand[0]=new(2,8,0);raditz.State.Hand[1]=new(2,8,0);
                raditz.CommitRound([new(0,0,0,0),new(1,1,0,0)]);SettleRound();
                raditz.CommitRound([new(0,-1,PcSession.GrabSkill,0)]);SettleRound();
                if (raditz.State.Battle!.RaditzStage != PcRaditzStage.Held) throw new InvalidDataException("Installed Raditz grab failed.");
                raditz = PcSession.Restore(content, raditz.Save()); raditz.State.Hand[0] = new(8, 8, 5);
                raditz.CommitRound([new(1, 0, 4, 0)]);SettleRound();
                if (raditz.State.Phase != PcPhase.Victory || raditz.State.Party[0].Hp != 0 || raditz.State.Party[1].Hp == 0)
                    throw new InvalidDataException("Installed Raditz beam/sacrifice failed.");
                raditz.CompleteVictory();while(raditz.State.Battle?.RewardReceipt is not null)raditz.AdvanceEvent();
                if (!raditz.State.StoryFlags.Contains("raditz:goku-sacrificed")) throw new InvalidDataException("Installed Raditz reward handoff failed.");
                var earlyPages=0;var earlyTicks=0;
                while(raditz.State.Story?.Stage==PcStoryStage.RaditzAftermath&&earlyTicks++<3000)
                {
                    if(raditz.State.Dialogue is not null || raditz.CanAdvanceHumanTraining){raditz.AdvanceDialogue();earlyPages++;}
                    else raditz.TickStory();
                }
                if(raditz.State.Map!=3||raditz.State.Story is not null||raditz.State.Party.Single().Curve!=1||raditz.State.StoredParty.Single(p=>p.Curve==2).Hp<=0)
                    throw new InvalidDataException("Installed aftermath/training-field entry failed.");
                if(PcSession.Restore(content,raditz.Save()).Save()!=raditz.Save())throw new InvalidDataException("Installed Gohan roster save failed.");
                var gohan=raditz.State.Party.Single();gohan.Bp=100000;gohan.MaxHp=gohan.Hp=1000;
                var trainingNpc=raditz.VisibleNpcs.Single(n=>n.Id==56);raditz.State.X=trainingNpc.X;raditz.State.Y=trainingNpc.Y+trainingNpc.HalfHeight+7;raditz.State.Facing=1;
                raditz.Talk();while(raditz.State.Dialogue is not null)raditz.AdvanceDialogue();
                while(raditz.StoryNeedsTicks)raditz.TickStory();
                for(var round=0;raditz.State.Phase==PcPhase.Battle&&round<30;round++)
                {raditz.State.Hand[0]=new(8,8,1);raditz.CommitRound([new(0,0,0,0)]);while(raditz.AdvanceEvent()is not null){}}
                if(raditz.State.Phase!=PcPhase.Victory)throw new InvalidDataException("Installed isolated Piccolo victory failed.");
                raditz.CompleteVictory();while(raditz.State.Battle?.RewardReceipt is not null)raditz.AdvanceEvent();var journeyPages=0;var journeyTicks=0;
                while(raditz.State.Story is not null&&journeyTicks++<2000)
                {if(raditz.State.Dialogue is not null){raditz.AdvanceDialogue();journeyPages++;}else raditz.TickStory();}
                if(raditz.State.Map!=7||raditz.State.Story is not null||raditz.State.Party.Single().Curve!=0||!raditz.State.Inventory.Any(i=>i.Id==0x1D)||!raditz.State.StoredParty.Any(p=>p.Curve==1))
                    throw new InvalidDataException("Installed training-to-King-Kai handoff failed.");
                if(PcSession.Restore(content,raditz.Save()).Save()!=raditz.Save())throw new InvalidDataException("Installed King Kai roster save failed.");
                var kingKai = VerifyKingKai(content,raditz);
                var earthParty = VerifyEarthParty(content,kingKai.Game);
                var saiyan=VerifySaiyan(content,earthParty.Game);
                var vegeta=VerifyVegeta(content,saiyan.Game);
                var namek=VerifyNamek(content,vegeta.Game);
                var assemblies = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name).ToArray();
                if (assemblies.Any(a => a is "RemakeGame" or "RemakeDesktop")) throw new InvalidOperationException("Original runtime was loaded.");
                var forbidden = Directory.GetFiles(AppContext.BaseDirectory, "*", SearchOption.AllDirectories)
                    .Where(p => Path.GetExtension(p).ToLowerInvariant() is ".smc" or ".sfc" or ".spc" ||
                        Path.GetFileName(p).ToLowerInvariant() is "lotss_cpu.dll" or "lotss_apu.dll" or "lotss_spc.dll" or "remakegame.dll" or "remakedesktop.dll").ToArray();
                if (forbidden.Length != 0) throw new InvalidDataException("Emulator/ROM files present in PC installation.");
                File.WriteAllText(args[1], JsonSerializer.Serialize(new { Passed = true, Mode = "independent-pc",
                    Actors = content.Data.Actors.Count, Maps = content.Data.Maps.Count, Pixels = field.Length, OpeningPages = openingPages, RoomDoor = game.State.RoomDoor, Gifts = game.State.Inventory.Count,
                    EarlyStoryPages = earlyPages, GohanTrainingMap = 3, KingKaiFieldMap = raditz.State.Map, TrainingJourneyPages = journeyPages, KingKaiStages = 3, KingKaiCardsUsed = kingKai.CardsUsed, KingKaiDialoguePages = kingKai.Pages, KingKaiDuelAndKaioKen = true, EarthPartyMap = 5, EarthGokuArrival = true, EarthPartyMembers = earthParty.PartyCount, EarthPartyPages = earthParty.Pages, SaiyanPages=saiyan.Pages, SaiyanEncounters=new[]{18,19,20}, NappaActions=saiyan.Actions, NappaAftermath=true, VegetaSoloRoundAndRejoin=true, VegetaDeparture=true, NamekDepartureCaptions=true, VegetaPages=vegeta.Pages, VegetaTicks=vegeta.Ticks, AssistedVegetaFixture=true, NamekFieldMap=9, NamekPartyMembers=namek.PartyCount, NamekPages=namek.Pages, NamekTicks=namek.Ticks, NamekScouterAndFastFlight=true, AssistedNamekFixture=true, RuntimeVersion=typeof(PcSession).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute),false).Cast<System.Reflection.AssemblyInformationalVersionAttribute>().Single().InformationalVersion, AssistedSaiyanFixture=true, AssistedTrainingFixture = true, RaditzGrabBeamSacrifice = true, IsolatedCombatFixture = true, Assemblies = assemblies, CampaignComplete = game.CampaignPortComplete }));
                return;
            }
            if (!launcher) Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            if (!playtest && PcGameHost.TryIntro(contentPath, selectedMod, noMods, startup)) return;
            var loaded = PcStartupScreen.Load(contentPath, selectedMod, noMods);
            if (loaded is null) return;
            using var gameContent = loaded.Value.Content;
            using var host = new PcGameHost(gameContent, contentPath, loaded.Value.Audio, playtest
                ? PcModTools.SaveDirectory(gameContent.Mod!.Id, test: true)
                : PcModTools.SaveDirectory(gameContent));
            host.StudioTest=playtest;
            if (trial!=null) host.StartTrial(trial);
            host.Run();
        }
        catch (Exception error)
        {
            if(args is ["--studio-chapter",_])
            {Console.Error.WriteLine(error);Environment.ExitCode=1;return;}
            if(args.Length>=2&&args[0] is "--verify-intro" or "--verify-content-example" or "--verify-mod" or "--verify-title-audio" or "--verify-dende-continuation" or "--verify-final-form-controls" or "--verify-island-controls" or "--verify-repeat-escape-controls" or "--verify-guard-escape-controls" or "--verify-guard-film-controls" or "--verify-ginyu-waits" or "--verify-ginyu-victory-waits" or "--verify-namek-visuals" or "--verify-namek-npc-animations" or "--verify-namek-alternates" or "--verify-boss-threshold" or "--verify-goku-walk" or "--verify-namek-logic" or "--verify-dodoria-ship" or "--verify-survivors" or "--verify-power-count" or "--verify-vegeta-bp" or "--verify-cave-impact" or "--verify-village-audio" or "--verify-training-refill" or "--verify-battle-dialogue" or "--verify-namek-story" or "--verify-vegeta-story" or "--verify-nappa-finale" or "--verify-vegeta-dialogue" or "--verify-training-window" or "--verify-rest-bubble" or "--verify-raditz-continuity" or "--verify-early-combat" or "--verify-saiyan-arrival" or "--verify-earth-dragon" or "--verify-training-rewards" or "--verify-training-controls" or "--verify-legacy-shockwave" or "--verify-first-turn" or "--verify-legacy-battle-sound-contexts" or "--verify-scripted-save-repair" or "--verify-scripted-backgrounds" or "--verify-raditz-presentation" or "--verify-battle-sound-contexts" or "--verify-cave-save-repair" or "--verify-npc-battle-accuracy" or "--verify-campaign-triggers" or "--verify-raditz-level" or "--verify-namek-fusion-menu" or "--verify-guard-controls" or "--verify-gravity-selector" or "--verify-crank-choices" or "--verify-crank-choices-baseline" or "--verify-cave-choices" or "--verify-cave-search" or "--verify-managed-saves" or "--verify-field-entrances" or "--verify-battle-raster" or "--verify-beam-reactions" or "--verify-card-hand" or "--verify-favorite-card-targets" or "--verify-mini-boss-visuals" or "--verify-shop-ui" or "--verify-enemy-formations" or "--verify-install" or "--verify-super-saiyan" or "--verify-save" or "--verify-human-training" or "--verify-guard-cinematic" or "--verify-porunga" or "--verify-route-install" or "--verify-audio" or "--verify-host-controls" or "--verify-startup" or "--verify-startup-save" or "--verify-flight-controls" or "--verify-battle-ui-controls" or "--verify-original-field-menu" or "--verify-original-field-recovery" or "--verify-scouter-ui" or "--verify-battle-menu" or "--verify-battle-item-controls" or "--verify-training-menu" or "--verify-battle-audio-timing" or "--verify-flight-motion" or "--verify-audio-callback" or "--verify-battle-boundaries" or "--verify-smashdown" or "--verify-smashdown-recovery" or "--verify-flight-turbo" or "--verify-flight-battle-entry" or "--verify-battle-boundary" or "--verify-battle-sequence" or "--verify-beam-results")
            {File.WriteAllText(args[^1],JsonSerializer.Serialize(new{Passed=false,Error=error.ToString()}));Environment.ExitCode=1;}
            else if (args.Length > 0 && args[0] is "--create-content-example" or "--create-example-mod" or "--export-mod-catalog" or "--export-mod-sprite")
            { System.Console.Error.WriteLine(error.Message); Environment.ExitCode = 1; }
            else MessageBox.Show(error.Message,"DBZ PC remake",MessageBoxButtons.OK,MessageBoxIcon.Error);
        }
    }
}
