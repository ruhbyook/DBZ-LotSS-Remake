using System.Text.Json.Serialization;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Battle;

namespace DbzLotss.RemakeRuntime;

public enum PcVictoryPage { Experience, Item, Level, TrainingResult }
public enum PcTrainingRewardKind { KingKai, ShipGravity, Piccolo }
public sealed class PcVictoryPresentation
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcTrainingRewardKind? Training {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int? TrainingBeforeExperience {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int? GuardWave {get;set;}
    public PcVictoryPage Page { get; set; }
    public int Experience { get; set; }
    public int[] BeforeLevels { get; set; } = [];
    public int?[] BeforeCurves { get; set; } = [];
    public int[] LevelPlayers { get; set; } = [];
    public int LevelCursor { get; set; }
    public PcNativeResultPlayback Caption { get; set; } = null!;
}

public sealed partial class PcSave
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcVictoryPresentation? VictoryPresentation { get; set; }
}

public sealed partial class PcSession
{
    public bool VictoryPresentationActive => State.VictoryPresentation is not null;
    public EffectCaptionGate? VictoryCaptionGate => State.VictoryPresentation is { } outcome
        ? ResultPlayer(outcome.Caption).Messages.PendingGate : null;
    public string? VictoryMusic => State.VictoryPresentation?.Page == PcVictoryPage.Level ? "music-2-03" : "music-2-02";

    public bool BeginVictoryPresentation()
    {
        if (State.VictoryPresentation is not null) return true;
        if(InKingKaiTraining||InGravityTraining||InPiccoloTraining)return BeginTrainingRewardPresentation();
        var battle = State.Battle;
        var scriptedRewards = InBountyCourse || InKingKaiTraining || InGravityTraining || InPiccoloTraining ||
            State.Story?.Frieza?.Phase == PcFirstFriezaPhase.Battle || InFinalFrieza || InThirdFrieza ||
            InNamekChase || InNamekGuards&&State.Story!.Guards!.Phase!=PcNamekGuardPhase.Soldiers || InFriezaCombat || InNailBattle;
        if (State.Phase != PcPhase.Victory || State.Dialogue is not null || scriptedRewards || battle is null ||
            battle.Presentation is not null || battle.EventCursor != battle.Events.Count || battle.RewardReceipt is not null ||
            Data.BattleUi?.Results is null || Content.NativeBattleGraphics is null)
            return false;
        var experience = OrdinaryReward(Data, State, battle);
        if (experience == 0) return false;
        var resident = battle.NativeGraphicsResidency;
        if (resident is null)
        {
            var request = battle.NativeSkills?.OrderBy(pair => pair.Key).LastOrDefault().Value;
            var module = Content.NativeBattleGraphics;
            var input = request?.Input(unchecked((ushort)State.Ticks), FrameCounter) ?? VictoryGraphicsInput(battle);
            var graphics = EffectBattleEntryInitializer.Initialize(module.Data, input);
            var memory = graphics.CreateMemory();
            // This entry begins directly at rewards, after the encounter fade.
            memory.WriteByte(0xB0, 0x1C);
            // The empty battle bootstrap masks its hidden body to portrait0.
            // Rewards retain the last physical participant, not absent Goku.
            memory.WriteByte(0xD01, State.Party[VictoryPlayerIndex(battle)].Id);
            resident = PcBattleGraphicsResidency.Capture(Data.NativeBattleGraphics!.Sha256,
                new(memory.Bytes.Span, graphics.CreateVideo(), graphics.CopyScreens(), graphics.CopyTiles()));
        }
        State.VictoryPresentation = new()
        {
            GuardWave=InNamekGuards?State.Story!.Guards!.Wave:null,
            Page = PcVictoryPage.Experience, Experience = experience,
            BeforeLevels = State.Party.Select(player => player.Level).ToArray(),
            BeforeCurves = State.Party.Select(player => player.Curve).ToArray(), Caption = new(resident)
        };
        StartVictoryCaption(battle.Encounter is 0x53 or 0x54 ? 0x13F : 0x61, experience);
        return true;
    }

    private EffectOrdinarySkillInput VictoryGraphicsInput(PcBattleState battle,bool training=false)
    {
        var terrain = BattleTerrain;
        var art = Data.BattleArtwork!;
        var environment = new EffectOrdinarySkillEnvironment(checked((byte)State.Map), BattleVisualFlags,
            checked((byte)battle.Encounter), CombatBackgroundIndex(terrain,training),
            checked((byte)terrain), State.Flying, unchecked((ushort)State.Ticks), FrameCounter, false);
        var last = battle.Events.LastOrDefault(value => value.Kind == PcBattleEventKind.Damage);
        var player = VictoryPlayerIndex(battle);
        var enemy = last is null ? 0 : last.EnemyActor ? last.Actor : last.Target;
        return new(State.Party.Select((fighter, index) => new EffectSelectedSkillRecord(index, index,
                BattleRecordSnapshot.FromRecord(fighter.ToRecord(Data)))),
            battle.Enemies.Select((fighter, index) => new EffectSelectedSkillRecord(index, fighter.FormationSlot,
                BattleRecordSnapshot.FromRecord(fighter.ToRecord(Data)))),
            player, enemy, false, 0, 0, new(new(0, 0, 0, 0), 0, 0, 0, 0, 1), environment);
    }

    // The last normal strike can precede a different fighter's counter.
    // Drop receipts also append events with a placeholder player index.
    private int? ProjectFinisher(PcBattleState battle)
    {
        var hit = battle.Events.LastOrDefault(e => e.Ko && !e.Missed && !e.EnemyActor &&
            e.Kind is PcBattleEventKind.Damage or PcBattleEventKind.Counterattack or
                PcBattleEventKind.FollowUp or PcBattleEventKind.Pursuit or
                PcBattleEventKind.SpiritThrow or PcBattleEventKind.HpDrain);
        return hit != null && (uint)hit.Actor < State.Party.Count ? hit.Actor : null;
    }

    private int VictoryPlayerIndex(PcBattleState battle)
    {
        if (CustomParty && ProjectFinisher(battle) is int winner) return winner;
        var last=battle.Events.LastOrDefault(e=>e.Kind==PcBattleEventKind.Damage);
        return Math.Clamp(last is null?0:last.EnemyActor?last.Target:last.Actor,0,State.Party.Count-1);
    }

    public void ConfirmVictoryPresentation()
    {
        var outcome = State.VictoryPresentation ?? throw new InvalidOperationException("No battle reward caption is active.");
        outcome.Caption = outcome.Caption with { Confirm = 128 };
    }

    private void StartVictoryCaption(int visual, int number, int? identity = null, int? item = null)
    {
        var outcome = State.VictoryPresentation!;
        var graphics = outcome.Caption.Current.Graphics();
        var memory = graphics.CreateMemory();
        foreach (var address in new[] { 0x1420, 0x1460, 0x1421, 0x1461, 0x1480, 0x14A0 }) memory.WriteByte(address, 0x80);
        memory.WriteByte(0x1570, 0); memory.WriteByte(0xB7, 0); memory.WriteByte(0xB6, 3);
        memory.WriteByte(0xAB, 0x13); memory.WriteByte(0xAD, 0x13); memory.WriteByte(0xAC, 0);
        memory.WriteByte(0x71B, 0); memory.WriteByte(0x72E, 0); memory.WriteByte(0x14C2, 0);
        memory.WriteByte(0x1D0, State.TextSpeed ?? 2);
        if (identity is { } actor)
        {
            memory.WriteByte(0x1401, actor); memory.WriteByte(0xD01, actor);
        }
        var data = BattleResultMessageData();
        var script = new EffectBattleVisualScript(data, memory);
        script.InitializeBattleTable(); script.StartSelected(visual);
        new EffectBattleResultNumber(memory).FormatValue(number);
        if (item is { } card) { memory.WriteByte(0x1640, card); memory.WriteByte(0x1641, 0x40); }
        var current = new EffectBattleGraphicsResidency(memory.Bytes.Span, graphics.CreateVideo(), graphics.CopyScreens(), graphics.CopyTiles());
        outcome.Caption = new(PcBattleGraphicsResidency.Capture(outcome.Caption.Current.ModuleSha256, current));
    }

    public void TickVictoryPresentation()
    {
        var outcome = State.VictoryPresentation ?? throw new InvalidOperationException("No battle reward caption is active.");
        var saved = outcome.Caption;
        var sounds = new List<byte>();
        var (player, messages) = ResultPlayer(saved, sounds.Add);
        messages.ExecuteTick();
        new EffectBattleHud(Content.ResolveNativeBattleGraphics(saved.Current.ModuleSha256).Data, player.Memory).ExecuteTick();
        player.DrawOnly(render: false);
        player.Memory.WriteWord(0x4F, player.Memory.ReadWord(0x4F) + 1);
        player.Memory.WriteWord(0x51, player.Memory.ReadWord(0x51) + 1);
        RegisterNativeSelectionSounds(sounds);
        outcome.Caption = new(PcBattleGraphicsResidency.Capture(saved.Current.ModuleSha256, player.CaptureResidency()), checked(saved.Steps + 1));
        if (messages.Active) return;
        if(outcome.Page==PcVictoryPage.TrainingResult)
        {outcome.Page=PcVictoryPage.Experience;StartVictoryCaption(0x61,outcome.Experience,State.Party[0].Id);return;}
        if (outcome.Page == PcVictoryPage.Experience)
        {
            if(outcome.Training is not null)CompleteTrainingReward(outcome.Training.Value);
            else CompleteVictory();
            if(outcome.GuardWave is not null&&State.Story?.Guards is{Phase:PcNamekGuardPhase.DropReceipt,Drop:{} drop})
            {outcome.Page=PcVictoryPage.Item;StartVictoryCaption(0x64,outcome.Experience,item:drop);QueueBattleMenuSound(15);return;}
            if (State.Battle?.RewardReceipt is not null) { StartVictoryItem(); return; }
            StartVictoryLevels(); return;
        }
        if (outcome.Page == PcVictoryPage.Item)
        {
            if(outcome.GuardWave is not null){FinishGuardReward();StartVictoryLevels();return;}
            AdvanceEvent();
            if (State.Battle?.RewardReceipt is not null) { StartVictoryItem(); return; }
            StartVictoryLevels(); return;
        }
        outcome.LevelCursor++;
        StartNextVictoryLevel();
    }

    private void StartVictoryItem()
    {
        var outcome = State.VictoryPresentation!;
        outcome.Page = PcVictoryPage.Item;
        var item = State.Battle!.Events[State.Battle.EventCursor].Damage;
        StartVictoryCaption(0x64, outcome.Experience, item: item);
        QueueBattleMenuSound(15);
    }

    private void StartVictoryLevels()
    {
        var outcome = State.VictoryPresentation!;
        outcome.LevelPlayers = Enumerable.Range(0, State.Party.Count)
            .Where(index =>
            {
                var before = Array.IndexOf(outcome.BeforeCurves, State.Party[index].Curve);
                return before >= 0 && State.Party[index].Curve is not null &&
                    State.Party[index].Level > outcome.BeforeLevels[before];
            }).ToArray();
        outcome.Page = PcVictoryPage.Level;
        StartNextVictoryLevel();
    }

    private void StartNextVictoryLevel()
    {
        var outcome = State.VictoryPresentation!;
        if (outcome.LevelCursor == outcome.LevelPlayers.Length)
        {
            RetainBoboExitCaption(outcome.Caption);
            RetainCopyFriezaExitCaption(outcome.Caption);
            RetainGuardExitCaption(outcome.Caption);
            State.VictoryPresentation = null;
            if (State.ModEvent is { Won: true } progress) NextModStep(progress);
            return;
        }
        var player = State.Party[outcome.LevelPlayers[outcome.LevelCursor]];
        StartVictoryCaption(0x65, player.Level, player.Id);
    }

    public byte[]? RenderVictoryPresentation()
    {
        if (State.VictoryPresentation is not { } outcome) return null;
        // Old finite-only victories saved the bootstrap's default portrait0.
        // Correct their display without restarting or rewriting the saved writer.
        int? portrait=outcome.Training is null&&outcome.Page is PcVictoryPage.Experience or PcVictoryPage.Item&&
            State.Battle is{NativeGraphicsResidency:null} battle&&outcome.Caption.Current.Memory[0xD01]==0
            ?State.Party[VictoryPlayerIndex(battle)].Id:null;
        int? victor = outcome.Training == null && CustomParty && State.Battle is {} fight &&
            outcome.Page is PcVictoryPage.Experience or PcVictoryPage.Item ? VictoryPlayerIndex(fight) : null;
        if (victor is int winner) portrait = State.Party[winner].Id;
        var pixels = RenderResultCaption(outcome.Caption,portraitIdentity:portrait);
        if (outcome.Training == null && ProjectArena is {} arena &&
            (outcome.Page != PcVictoryPage.Level || ModHero(outcome.LevelPlayers[outcome.LevelCursor]) != null))
            arena.AsSpan(0, 167 * 256 * 4).CopyTo(pixels);
        if (victor is int indexOfWinner)
        {
            DrawModPortrait(pixels, indexOfWinner, 16, 175);
            // This single-line receipt is centered on the second row.
            if (outcome.Page == PcVictoryPage.Item && PcBattleUiRenderer.ModCaptionVisible(pixels, textTop: 199))
                DrawProjectItemText(pixels, State.Battle!);
        }
        if (outcome.Page == PcVictoryPage.Level && outcome.LevelCursor < outcome.LevelPlayers.Length)
        {
            int index = outcome.LevelPlayers[outcome.LevelCursor];
            if (ModHero(index) is {} hero)
            {
                DrawModPortrait(pixels, index, 16, 175);
                int pose = hero.Sheet.Index("idle");
                DrawSprite(pixels, hero.Sheet.Pixels[pose].Value, hero.Sheet.Images[pose], 128, 104, false, false);
            }
        }
        if (outcome.Page == PcVictoryPage.Level && outcome.LevelCursor < outcome.LevelPlayers.Length &&
            State.Party[outcome.LevelPlayers[outcome.LevelCursor]] is { Curve: >= 128 } member &&
            PcBattleUiRenderer.ModCaptionVisible(pixels))
        {
            // The converted caption uses a body ID. New roster members can
            // share that body, so draw their own name in the existing window.
            DrawProjectResultText(pixels, $"{FighterLabel(member)} reached\nlevel {member.Level}!");
        }
        return pixels;
    }

    private void DrawProjectItemText(byte[] pixels, PcBattleState battle)
    {
        if (battle.EventCursor < battle.Events.Count &&
            battle.Events[battle.EventCursor] is { Kind: PcBattleEventKind.ItemDrop } drop &&
            Data.Items.FirstOrDefault(card => card.Id == drop.Damage) is { } item)
            DrawProjectResultText(pixels, $"Received a card!\n{item.Name}");
    }

    private void DrawProjectResultText(byte[] pixels, string message)
    {
        var art = Data.BattleUi!;
        var tiles = new ushort[1024];
        var lines = message.Split('\n');
        for (int row = 0; row < 3; row++)
        {
            int start = (0x610 + row * 0x80) / 2;
            Array.Fill(tiles, (ushort)0x2801, start, 16);
            if (row >= lines.Length) continue;
            for (int i = 0; i < Math.Min(16, lines[row].Length); i++)
                tiles[start + i] = (ushort)(0x2400 | art.Glyphs.GetValueOrDefault(lines[row][i].ToString(), art.Glyphs["?"]));
        }
        PcBattleUiRenderer.Rasterize(art, tiles, pixels, 8, 0, 166, mode0: true);
    }

    internal byte[] RenderResultCaption(PcNativeResultPlayback caption,bool showPortrait=true,int? portraitIdentity=null)
    {
        var (player, messages) = ResultPlayer(caption);
        messages.ExecuteTick();
        new EffectBattleHud(Content.ResolveNativeBattleGraphics(caption.Current.ModuleSha256).Data, player.Memory).ExecuteTick();
        // Native12 clears the retained portrait OBJ record before rebuilding the map.
        if(!showPortrait)player.Memory.WriteByte(0xD00,0);
        var drawing = player.DrawOnly(render: true);
        var pixels = drawing.FullRaster!.Pixels;
        // Portrait pixels use the same converted resources as the normal UI.
        if (showPortrait && Data.BattleUi!.LeftPortraits.TryGetValue(portraitIdentity??player.Memory.ReadByte(0xD01), out var portrait))
            OverlayBattlePortrait(pixels, portrait, 32, 191);
        return pixels;
    }

    internal static void OverlayBattlePortrait(byte[] pixels, PcBattleUiSprite portrait, int x, int y)
    {
        for (var row = 0; row < portrait.Height; row++)
        for (var column = 0; column < portrait.Width; column++)
        {
            var dx = x + portrait.OriginX + column; var dy = y + portrait.OriginY + row;
            var source = (row * portrait.Width + column) * 4;
            if ((uint)dx >= 256 || (uint)dy >= PcBattleUiRenderer.Height || portrait.Pixels[source + 3] == 0) continue;
            portrait.Pixels.AsSpan(source, 4).CopyTo(pixels.AsSpan((dy * 256 + dx) * 4, 4));
        }
    }

    // The first Zarbon victory constructs his transformed encounter before
    // its level captions finish. The host keeps those captions above the new
    // battle and blocks planning until they are dismissed.
    private static bool ZarbonLevelRewardHandoff(PcSave state)
        => state.Phase == PcPhase.Battle && state.Dialogue is null &&
            state.Story is { Stage: PcStoryStage.NamekZarbon, Zarbon: { Phase: PcZarbonPhase.SecondBattle, Victories: 1 } } &&
            state.Battle is { Encounter: 57, Round: 1, EventCursor: 0, Presentation: null, RewardReceipt: null, RewardsGranted: false } battle &&
            battle.Events.Count == 0;

    private static void ValidateVictoryPresentation(PcContent content, PcSave state)
    {
        if (state.VictoryPresentation is not { } outcome) return;
        if(outcome.Training is not null){if(outcome.GuardWave is not null)throw new InvalidDataException("Conflicting victory owners.");ValidateTrainingRewardPresentation(content,state,outcome);return;}
        if(outcome.GuardWave is not null){ValidateGuardVictoryPresentation(content,state,outcome);return;}
        if(outcome.TrainingBeforeExperience is not null)throw new InvalidDataException("Orphaned training reward metadata.");
        if (!Enum.IsDefined(outcome.Page) || outcome.Page==PcVictoryPage.TrainingResult || outcome.Experience <= 0 || outcome.BeforeLevels is null ||
            outcome.BeforeLevels.Length is < 1 or > 9 || outcome.BeforeCurves is null ||
            outcome.BeforeCurves.Length != outcome.BeforeLevels.Length || outcome.BeforeLevels.Any(level => level is < 0 or > 255) ||
            outcome.LevelPlayers is null || outcome.LevelPlayers.Any(index => (uint)index >= state.Party.Count) ||
            outcome.LevelPlayers.Distinct().Count() != outcome.LevelPlayers.Length || outcome.LevelCursor < 0 ||
            outcome.LevelCursor > outcome.LevelPlayers.Length || outcome.Caption is null || outcome.Caption.Steps < 0 ||
            outcome.Page == PcVictoryPage.Experience && (state.Phase != PcPhase.Victory || state.Battle is not { RewardReceipt: null, Presentation: null } battle || battle.EventCursor != battle.Events.Count) ||
            outcome.Page == PcVictoryPage.Item && state.Battle?.RewardReceipt is null ||
            outcome.Page == PcVictoryPage.Level && (state.Phase != PcPhase.Field && !ZarbonLevelRewardHandoff(state) || outcome.LevelCursor == outcome.LevelPlayers.Length))
            throw new InvalidDataException("Invalid saved victory caption flow.");
        _ = content.ResolveNativeBattleGraphics(outcome.Caption.Current.ModuleSha256);
        _ = outcome.Caption.Current.Graphics();
    }
}

public sealed partial class PcBattleAudioPlayback
{
    private PcVictoryPresentation? victoryMusicOwner;
    private int victoryMusicLevel = -1;

    private void SynchronizeVictoryMusic(PcSession game)
    {
        var outcome = game.State.VictoryPresentation;
        if (outcome?.Page == PcVictoryPage.Level &&
            (!ReferenceEquals(victoryMusicOwner, outcome) || victoryMusicLevel != outcome.LevelCursor))
            mixer.SetMusic(game.VictoryMusic, restart: true);
        victoryMusicOwner = outcome;
        victoryMusicLevel = outcome?.Page == PcVictoryPage.Level ? outcome.LevelCursor : -1;
    }
}
