using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

// UI resources supplement the retained graphics module without replacing its
// saved program identity or any private battle checkpoint.
public sealed record PcBattleResultArtwork(EffectGraphicsResource[] Resources)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool CardRefusal { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool JumpTraining { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool TrainingRewards {get;init;}
}

public sealed partial class PcSession
{
    private PcBattleState? resultPictureBattle;
    private PcBattleGraphicsResidency? resultPictureResident;
    private int resultPictureCursor = -1;
    private int resultPictureEvents = -1;
    private int resultPictureReceipt = -1;
    private PcPhase resultPicturePhase;
    private byte[]? resultPicture;

    internal byte[]? RenderOriginalBattleResult()
    {
        var battle = State.Battle;
        if (battle is null || State.Phase is not (PcPhase.Victory or PcPhase.Defeat or PcPhase.TrainingTimeout) ||
            battle.Presentation is not null ||
            Data.BattleUi?.Results is not { } artwork) return null;
        var itemReceipt = battle.EventCursor < battle.Events.Count &&
            battle.Events[battle.EventCursor].Kind == PcBattleEventKind.ItemDrop;
        if (battle.EventCursor < battle.Events.Count && !itemReceipt) return null;
        if (ReferenceEquals(resultPictureBattle, battle) &&
            ReferenceEquals(resultPictureResident, battle.NativeGraphicsResidency) &&
            resultPictureCursor == battle.EventCursor && resultPictureEvents == battle.Events.Count &&
            resultPictureReceipt == (battle.RewardReceipt?.Cursor ?? -1) &&
            resultPicturePhase == State.Phase && resultPicture is not null)
            return resultPicture.ToArray();
        resultPicture = BuildOriginalBattleResult(battle, artwork, itemReceipt);
        resultPictureBattle = battle;
        resultPictureResident = battle.NativeGraphicsResidency;
        resultPictureCursor = battle.EventCursor;
        resultPictureEvents = battle.Events.Count;
        resultPictureReceipt = battle.RewardReceipt?.Cursor ?? -1;
        resultPicturePhase = State.Phase;
        return resultPicture.ToArray();
    }

    private byte[] BuildOriginalBattleResult(PcBattleState battle, PcBattleResultArtwork artwork, bool itemReceipt)
    {
        var art = Data.BattleUi!;
        var data = new EffectGraphicsData(artwork.Resources,
            new[] { new EffectGraphicsReplacement(0x088000, art.Font) });
        var resident = battle.NativeGraphicsResidency;
        var memory = resident?.Graphics().CreateMemory() ?? new EffectVmMemory(new byte[0x20000]);
        if (resident is null)
        {
            for (var i = 0; i < art.CombatTiles.Length; i++) memory.WriteWord(0x3000 + i * 2, art.CombatTiles[i]);
            memory.WriteByte(0x1401, State.Party[0].Id);
            memory.WriteByte(0x1441, battle.Enemies[0].Id);
            memory.WriteByte(0xD01, State.Party[0].Id);
        }
        // 05:9FA8/A011 hides both working displays before ordinary exit80.
        // Only the private picture is prepared. Rewards and input remain owned
        // by CompleteVictory/AdvanceEvent and their existing save transactions.
        foreach (var address in new[] { 0x1420, 0x1460, 0x1421, 0x1461 }) memory.WriteByte(address, 0x80);
        memory.WriteByte(0x1570, 0); memory.WriteByte(0xB7, 0);
        var ordinaryWin = State.Phase == PcPhase.Victory &&
            !InKingKaiTraining && !InGravityTraining && !InPiccoloTraining;
        memory.WriteByte(0xB6, ordinaryWin ? 3 : 5); memory.WriteByte(0xAC, 0);
        memory.WriteByte(0xAB, 0x13); memory.WriteByte(0xAD, 0x13);
        memory.WriteByte(0x14C2, 0);
        memory.WriteByte(0x71B, 0); memory.WriteByte(0x72E, 0);
        memory.WriteByte(0x47, 0); memory.WriteByte(0x48, 0);
        var script = new EffectBattleVisualScript(data, memory);
        script.InitializeBattleTable();
        var eligible = resident is null
            ? State.Party.Count(member => member.Hp > 0 && !member.Unavailable && member.BattlePresent)
            : Enumerable.Range(0, 9).Count(index =>
                (memory.ReadByte(0xB00 + index * 32) & 0x40) != 0 &&
                memory.ReadByte(0xB18 + index * 32) >= 0x80);
        var visual = eligible < 2 ? 0x5F : 0x60;
        if (battle.Encounter is 0x38 or 0x53 or 0x54 or 0x55)
            visual = battle.Encounter is 0x53 or 0x54 ? 0x13F : 0x61;
        if (itemReceipt) visual = 0x64;
        if (ordinaryWin) script.StartSelected(visual);
        else
        {
            // Specialized training handlers retain their existing completion.
            // B6=5 is the shared source end-decision before a result caption.
            for (var row = 0; row < 6; row++)
            for (var column = 0; column < 18; column++) memory.WriteWord(0x35CE + row * 64 + column * 2, 1);
        }
        new EffectBattleResultNumber(memory).FormatValue(battle.RewardReceipt?.Experience ??
            battle.Enemies.Where(enemy => !enemy.Unavailable)
                .Sum(enemy => Data.ZoneOpponent(enemy)?.Actor.Experience ?? Data.Actor(State.EnemyCardIdentities[enemy.FormationSlot]).Experience));
        if (itemReceipt)
        {
            memory.WriteByte(0x1640, battle.Events[battle.EventCursor].Damage);
            memory.WriteByte(0x1641, 0x40);
        }
        // This is a mature read-only caption view, matching the existing native
        // menu caption exports. It consumes no confirm/cancel or live ticks.
        memory.WriteByte(0x1D0, 0);
        var messages = new EffectBattleMessages(data, memory, sound: _ => { });
        for (var steps = 0; messages.Active && messages.PendingGate is null; steps++)
        {
            if (steps == 65536) throw new InvalidDataException("Battle result caption did not reach its source gate.");
            messages.ExecuteTick();
        }
        if (messages.PendingGate is { Kind: not (EffectCaptionGateKind.Confirmation or EffectCaptionGateKind.Page) })
            throw new InvalidDataException("Battle result caption requires an unsupported source event.");
        var pixels = new byte[256 * PcBattleUiRenderer.Height * 4];
        for (var i = 3; i < pixels.Length; i += 4) pixels[i] = 255;
        if (resident is not null)
        {
            var graphics = resident.Graphics();
            var module = Content.ResolveNativeBattleGraphics(resident.ModuleSha256);
            var player = module.CreatePlayer(new EffectActorAnimationSeed(memory.Bytes.Span), graphics.CreateVideo(),
                new EffectActorPresentationServices(module.Data,
                    _ => throw new InvalidOperationException("A result picture cannot execute actor messages.")));
            player.ApplyWrites(graphics.SettingsWrites());
            new EffectBattleHud(module.Data, player.Memory).ExecuteTick();
            var drawing = player.DrawOnly(render: false);
            var full = EffectBattleRaster.Capture(player.Video, player.Memory, drawing.Settings);
            full.Pixels.AsSpan(0, 167 * 256 * 4).CopyTo(pixels);
            memory = player.Memory;
        }
        else
        {
            var bank = Data.BattleArtwork!;
            var background = CombatBackgroundIndex(BattleTerrain);
            Content.Pixels(bank.Backgrounds[background]).AsSpan(0, 167 * 256 * 4).CopyTo(pixels);
        }
        var words = new ushort[1024];
        for (var i = 0; i < words.Length; i++) words[i] = (ushort)memory.ReadWord(0x3000 + i * 2);
        var priorities = new byte[256 * PcBattleUiRenderer.Height];
        PcBattleUiRenderer.Rasterize(art, words, pixels, 8, 0, 166, pixelPriorities: priorities, mode0: true);
        // 1D:82B3 B6=3 selects A600, so only the left source portrait remains.
        if (ordinaryWin && art.LeftPortraits.TryGetValue(memory.ReadByte(0xD01), out var portrait))
        {
            var left = 32 + portrait.OriginX; var top = 191 + portrait.OriginY;
            for (var y = 0; y < portrait.Height; y++)
            for (var x = 0; x < portrait.Width; x++)
            {
                var dx = left + x; var dy = top + y; var source = y * portrait.Width + x;
                if (dx < 0 || dx >= 256 || dy < 167 || dy >= PcBattleUiRenderer.Height || portrait.Pixels[source * 4 + 3] == 0) continue;
                var destination = dy * 256 + dx;
                if ((portrait.Priority?[source] ?? 12) <= priorities[destination]) continue;
                portrait.Pixels.AsSpan(source * 4, 4).CopyTo(pixels.AsSpan(destination * 4, 4));
            }
        }
        if (ordinaryWin && ProjectBackdrop is { } arena)
            arena.AsSpan(0, 167 * 256 * 4).CopyTo(pixels);
        if (ordinaryWin && CustomParty)
        {
            int? finisher = ProjectFinisher(battle);
            int index = finisher ?? VictoryPlayerIndex(battle);
            DrawModPortrait(pixels, index, 16, 175);
            if (itemReceipt) DrawProjectItemText(pixels, battle);
            else
            {
                string message = battle.MissionComplete && battle.Enemies.Any(e => e.Hp > 0)
                    ? "Objective met!" : finisher is null ? "Victory!"
                    : $"{FighterLabel(State.Party[index])} beats\nthe final enemy";
                DrawProjectResultText(pixels, message);
            }
        }
        return pixels;
    }
}
