using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcBattleResultPlaybackChecks
{
    public static object Run(PcContent content, string rom, string checkpoint, string outputDirectory)
    {
        if (Directory.Exists(outputDirectory)) throw new IOException("Choose fresh completed-battle evidence.");
        Directory.CreateDirectory(outputDirectory);
        var source = new OriginalEffectData(File.ReadAllBytes(rom));
        var checks = 0; var futures = 0; var rounds = 0; var sourcePixels = 0;
        var cases = new List<object>();
        var dropCacheCases = new List<object>();
        void Check(bool condition, string message)
        { checks++; if (!condition) throw new InvalidDataException(message); }
        for (var variant = 0; variant < 2; variant++)
        {
            var game = checkpoint == "-" ? PcSession.New(content, skipOpening: true)
                : PcSession.LoadSave(content, File.ReadAllText(checkpoint));
            if (checkpoint == "-") { game.State.TestAssisted = true; game.BeginBattle(0); }
            Check(game.State.Phase == PcPhase.Battle && game.PlanningPlayers.Count >= 2,
                "Use a real planning checkpoint with at least two available fighters.");
            // Declared picture component. Orders, hit outcomes, RNG, cards and
            // reward choices still pass through their normal public owners.
            game.State.TestAssisted = true;
            foreach (var member in game.State.Party)
            { member.Hp = member.MaxHp = 60000; member.Bp = 60000; }
            foreach (var enemy in game.State.Battle!.Enemies) enemy.Hp = 1;
            var prefix = Path.Combine(outputDirectory, "case-" + variant);
            File.WriteAllText(prefix + "-before.pcsave.json", game.Save());
            for (var round = 0; game.State.Phase == PcPhase.Battle && round < 8; round++)
            {
                var orders = Orders(game, variant);
                var direct = PcSession.Restore(content, game.Save());
                game.CommitRound(orders); direct.CommitRound(orders); rounds++;
                Check(game.Save() == direct.Save(), "The real public orders resolve exactly like the control.");
                File.WriteAllText(prefix + "-round-" + round + "-orders.json", JsonSerializer.Serialize(orders));
                while (game.State.Battle!.EventCursor < game.State.Battle.Events.Count)
                {
                    var index = game.State.Battle.EventCursor;
                    game.BeginBattlePresentation();
                    var ticks = 0;
                    while (game.BattlePresentationActive)
                    {
                        Check(++ticks <= 20000, "The real presentation reaches its natural event boundary.");
                        if (game.NativeSelectionGate is { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation })
                            game.ConfirmNativeSelection();
                        if (game.SuperSaiyanNeedsConfirmation) game.ConfirmSuperSaiyanCaption();
                        if (game.State.Phase == PcPhase.Battle) game.TickBattleClock();
                        game.TickMotionAudioRelease(); game.TickBattlePresentation();
                    }
                    Check(game.State.Battle.EventCursor > index, "The event retires through the public playback path.");
                    while (direct.State.Battle!.EventCursor < game.State.Battle.EventCursor) direct.AdvanceEvent();
                    Check(Resources(game) == Resources(direct), "Playback preserves actual party, enemies, RNG, stock and money.");
                }
            }
            Check(game.State.Phase == PcPhase.Victory, "The bounded legal component round actually wins.");
            Check(game.State.Battle!.NativeGraphicsResidency is not null, "The completed real movie retained its private exit picture.");
            var view = new PcBattleUiSelection(PcBattleUiMode.Playback, 0, 0, 0, 0, 0, []);
            var before = game.Save();
            var frame = PcBattleUiRenderer.Render(game, view, "Victory. H/Enter: collect experience and return to the field.");
            Check(before == game.Save(), "The entire completed picture preserves the exact public save.");
            Check(frame.AsSpan().SequenceEqual(PcBattleUiRenderer.Render(game, view, "different synthetic notice")),
                "Source result text is independent of synthetic host notices.");
            var original = SourceResult(content, source, game);
            File.WriteAllBytes(prefix + "-result-native.rgba", frame);
            File.WriteAllBytes(prefix + "-result-source.rgba", original);
            File.WriteAllText(prefix + "-result.pcsave.json", before);
            for (var pixel = 0; pixel < 256 * 239; pixel++)
            {
                sourcePixels++;
                if (!frame.AsSpan(pixel * 4, 4).SequenceEqual(original.AsSpan(pixel * 4, 4)))
                    throw new InvalidDataException($"Completed result differs at {pixel % 256},{pixel / 256}.");
            }
            var restored = PcSession.Restore(content, before);
            Check(restored.Save() == before, "The actual completed checkpoint remains canonical.");
            Check(PcBattleUiRenderer.Render(restored, view).AsSpan().SequenceEqual(frame),
                "Restoring the real completed checkpoint preserves its entire picture."); futures++;
            if (variant == 0) VerifySameCursorDrop(before, prefix);
            var directReward = PcSession.Restore(content, before);
            game.CompleteVictory(); directReward.CompleteVictory();
            Check(game.Save() == directReward.Save(), "Confirming the result preserves the existing reward transaction.");
            while (game.State.Battle?.RewardReceipt is not null)
            {
                var saved = game.Save(); var receiptFrame = PcBattleUiRenderer.Render(game, view);
                var receiptCopy = PcSession.Restore(content, saved);
                Check(receiptCopy.Save() == saved && PcBattleUiRenderer.Render(receiptCopy, view).AsSpan().SequenceEqual(receiptFrame),
                    "The actual item receipt has a canonical identical source picture."); futures++;
                game.AdvanceEvent(); directReward.AdvanceEvent();
                Check(game.Save() == directReward.Save(), "Receipt confirmation preserves the actual items and experience.");
            }
            Check(game.State.Phase == PcPhase.Field && game.Save() == directReward.Save(),
                "The real completed result returns to the field with identical resources and RNG.");
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "The returned field checkpoint is canonical."); futures++;
            File.WriteAllText(prefix + "-after.pcsave.json", game.Save());
            cases.Add(new { Variant = variant, ResultSha256 = Sha(frame), FullSourceEqual = true });
        }
        return new { Passed = true, Checks = checks, PublicRounds = rounds, SavedFutures = futures,
            FullSourcePixels = sourcePixels, Cases = cases, DropCacheCases = dropCacheCases, NewSourceFilms = 0,
            DeclaredAssistance = "party HP/maxHP/BP60000; enemy HP1; real combat orders with untouched RNG/hand/items/results; detached completed-win dropcache copy explicitly assists only AttackRandom low4bits",
            InputSha256 = checkpoint == "-" ? null : Sha(File.ReadAllBytes(checkpoint)) };

        void VerifySameCursorDrop(string completed, string prefix)
        {
            var copy = PcSession.Restore(content, completed);
            var battle = copy.State.Battle!;
            var capacity = 24 - copy.State.Inventory.Count;
            Check(capacity > 0, "The completed component has space for a real source drop.");
            var choices = content.Data.BattleDropChoices[battle.Encounter];
            var roll = Enumerable.Range(0,16).FirstOrDefault(candidate => choices[candidate].Length > 0, -1);
            Check(roll >= 0, "The unchanged encounter has a nonempty original drop choice.");
            var oldRandom = copy.State.AttackRandom;
            // Explicit RNG-only assistance in a detached completed-save copy.
            // All combat outcomes, records, clocks, stock and private movies
            // remain the original actual public round.
            copy.State.AttackRandom = (ushort)((oldRandom & 0xFFF0) | roll);
            var assisted = copy.Save();
            var restored = PcSession.Restore(content, assisted);
            Check(restored.Save() == assisted, "The RNG-only drop copy is a legal canonical completed checkpoint.");
            File.WriteAllText(prefix + "-drop-assisted-before.pcsave.json", assisted);
            var view = new PcBattleUiSelection(PcBattleUiMode.Playback,0,0,0,0,0,[]);
            var victory = PcBattleUiRenderer.Render(copy,view);
            var priorCursor = battle.EventCursor; var priorEvents = battle.Events.Count;
            var inventory = copy.State.Inventory.ToArray();
            var experience = copy.State.Party.Select(member => member.Experience).ToArray();
            var expectedDrops = choices[roll].Take(capacity).ToArray();
            var direct = PcSession.Restore(content, assisted);
            copy.CompleteVictory(); direct.CompleteVictory();
            Check(copy.Save() == direct.Save(), "The assisted roll uses the exact existing public reward transaction.");
            Check(ReferenceEquals(copy.State.Battle,battle) && battle.RewardReceipt is { Cursor:1 } &&
                battle.EventCursor == priorCursor && battle.Events.Count == priorEvents + 1 &&
                battle.Events[priorCursor].Kind == PcBattleEventKind.ItemDrop,
                "The first real item receipt keeps the cached victory cursor while appending one event.");
            Check(copy.State.Inventory.Count == inventory.Length + 1 &&
                copy.State.Inventory.Take(inventory.Length).SequenceEqual(inventory) &&
                copy.State.Inventory[^1] == new PcInventoryItem(expectedDrops[0],0) &&
                copy.State.Party.Select(member => member.Experience).SequenceEqual(experience),
                "The first source receipt grants exactly its item and defers XP to the unchanged reward owner.");
            var receipt = PcBattleUiRenderer.Render(copy,view);
            Check(!receipt.AsSpan().SequenceEqual(victory), "The same-cursor item64 picture replaces the cached victory5F/60 picture.");
            File.WriteAllBytes(prefix + "-drop-victory.rgba", victory);
            File.WriteAllBytes(prefix + "-drop-first-receipt.rgba", receipt);
            var receipts = 0;
            while(copy.State.Battle?.RewardReceipt is not null)
            {
                var saved = copy.Save(); var pixels = PcBattleUiRenderer.Render(copy,view);
                var fresh = PcSession.Restore(content,saved);
                Check(fresh.Save() == saved && PcBattleUiRenderer.Render(fresh,view).AsSpan().SequenceEqual(pixels),
                    "Every actual source item receipt matches a fresh saved-state render and canonical future.");
                futures++; receipts++;
                copy.AdvanceEvent(); direct.AdvanceEvent();
                Check(copy.Save() == direct.Save(), "Receipt confirmation keeps all stock, XP, clocks and RNG equal to the public control.");
            }
            var expectedFieldInventory = inventory.Concat(expectedDrops.Select(item => new PcInventoryItem(item, 0)))
                .Select(item =>
                {
                    var attributes = content.Data.Items.Single(definition => definition.Id == item.Id).Attributes;
                    return item with { Attributes = (byte)(attributes | ((attributes & 0xC0) == 0x80 ? 1 : 0)) };
                }).ToArray();
            Check(receipts == expectedDrops.Length && copy.State.Phase == PcPhase.Field &&
                copy.State.Inventory.SequenceEqual(expectedFieldInventory),
                "All original selected drops are granted once and the actual reward transaction returns to the field.");
            Check(PcSession.Restore(content,copy.Save()).Save() == copy.Save(), "The drop-assisted returned-field save is canonical.");
            futures++;
            File.WriteAllText(prefix + "-drop-after.pcsave.json",copy.Save());
            dropCacheCases.Add(new { Encounter=battle.Encounter, OriginalAttackRandom=oldRandom,
                AssistedAttackRandom=(ushort)((oldRandom & 0xFFF0)|roll), LowNibbleAssistanceOnly=true,
                Roll=roll, ExpectedDrops=expectedDrops, Receipts=receipts, SameCursorTransition=true,
                VictorySha256=Sha(victory), ReceiptSha256=Sha(receipt), RealPublicRewardControlEqual=true });
        }
    }

    private static PcOrder[] Orders(PcSession game, int variant)
    {
        var orders = new List<PcOrder>(); var used = new HashSet<int>();
        var players = variant == 0 ? game.PlanningPlayers.ToArray() : game.PlanningPlayers.AsEnumerable().Reverse().ToArray();
        foreach (var player in players)
        foreach (var card in Enumerable.Range(0, game.State.Hand.Count))
        {
            if (used.Contains(card) || !game.AvailableSkills(player, card).Contains(0)) continue;
            var targets = game.BattleOrderTargets(player, card, 0).Where(target => target >= 0).ToArray();
            if (targets.Length == 0) continue;
            orders.Add(new(player, card, 0, targets[(orders.Count + variant) % targets.Length]));
            used.Add(card); break;
        }
        if (orders.Count == 0) throw new InvalidDataException("The retained hand has no legal physical order.");
        return orders.ToArray();
    }

    private static byte[] SourceResult(PcContent content, OriginalEffectData source, PcSession game)
    {
        var resident = game.State.Battle!.NativeGraphicsResidency!;
        var memory = new EffectVmMemory(resident.Memory.ToArray());
        foreach (var address in new[] { 0x1420, 0x1460, 0x1421, 0x1461 }) memory.WriteByte(address, 0x80);
        memory.WriteByte(0x1570, 0); memory.WriteByte(0xB7, 0);
        memory.WriteByte(0xB6, 3); memory.WriteByte(0xAC, 0);
        memory.WriteByte(0xAB, 0x13); memory.WriteByte(0xAD, 0x13); memory.WriteByte(0x14C2, 0);
        memory.WriteByte(0x71B, 0); memory.WriteByte(0x72E, 0); memory.WriteByte(0x47, 0); memory.WriteByte(0x48, 0);
        var script = new OriginalBattleVisualScript(source, memory);
        script.InitializeBattleTable();
        var count = new OriginalBattleRoster(source, memory).CountEligible(0xB00, 0);
        script.StartSelected(count < 2 ? 0x5F : 0x60);
        new OriginalBattleResultNumber(memory).FormatValue(game.State.Battle.Enemies.Where(enemy => !enemy.Unavailable)
            .Sum(enemy => content.Data.Actor(game.State.EnemyCardIdentities[enemy.FormationSlot]).Experience));
        memory.WriteByte(0x1D0, 0);
        var messages = new PcCaptionMessageReference(source, memory, null, _ => { }, true);
        for (var step = 0; memory.ReadByte(0x71B) >= 0x80 && (memory.ReadByte(0x71B) & 15) is not (2 or 3); step++)
        { if (step >= 65536) throw new InvalidDataException("Source result caption did not finish drawing."); messages.ExecuteTick(); }
        new OriginalBattleHud(source, memory).ExecuteTick();
        // Shared private body/object drawing is already source-qualified. This
        // oracle independently supplies result text, HUD, portrait OAM and raster.
        var module = content.NativeBattleGraphics!;
        var video = new EffectVideoMemory(resident.Vram, resident.Cgram, resident.Oam);
        var player = module.CreatePlayer(new EffectActorAnimationSeed(memory.Bytes.Span), video,
            new EffectActorPresentationServices(module.Data, _ => throw new InvalidDataException("Unexpected source result actor callback.")));
        var writes = Enumerable.Range(0,4).Select(index => new EffectVideoWrite(0x2107+index,resident.Screens[index])).ToList();
        writes.Add(new(0x210B,(byte)(resident.Tiles[0]|resident.Tiles[1]<<4)));
        writes.Add(new(0x210C,(byte)(resident.Tiles[2]|resident.Tiles[3]<<4))); player.ApplyWrites(writes);
        var draw = player.DrawOnly(render:false); memory = player.Memory;
        var backgrounds = draw.Settings.Backgrounds.Select(layer => new OriginalMode0Layer(layer.Screen,layer.TileBase,
            layer.ScrollX,layer.ScrollY,layer.LargeTiles)).ToArray();
        var originalVideo = new OriginalVideoMemory(video.Vram.ToArray(),video.Cgram.ToArray(),video.Oam.ToArray());
        var upper = OriginalMode0Renderer.Render(originalVideo, backgrounds,(byte)memory.ReadByte(0xB0),
            (byte)memory.ReadByte(0xAE),true,draw.Settings.FixedSubtract,draw.Settings.FixedSubtractLayers,
            draw.Settings.FixedAdd,draw.Settings.FixedAddLayers);
        // The runtime binds the qualified A6 UI portrait, whose texture is
        // outside the private skill renderer's owned arena residency. Rebuild
        // that UI resource exactly as the existing whole-HUD/portrait oracle.
        memory.WriteByte(0xD86,128);
        new OriginalBattlePortrait(source,memory).RefreshSelected(0,memory.ReadByte(0xD01));
        var vram=video.Vram.ToArray();
        foreach(var queue in new[]{0x800,0x808})
            memory.Bytes.Slice(memory.ReadWord(queue+3),memory.ReadWord(queue+6))
                .CopyTo(vram.AsMemory(memory.ReadWord(queue+1)*2));
        memory.WriteWord(0x55,0); new OriginalUiPortraits(source,memory).AppendObjects();
        for(var cursor=memory.ReadWord(0x55);cursor<512;cursor+=4) memory.WriteByte(0x401+cursor,240);
        content.Data.BattleUi!.Font.CopyTo(vram,0x4000);
        memory.Bytes.Span.Slice(0x3000,2048).CopyTo(vram.AsSpan(0x7800));
        originalVideo=new(vram,memory.Bytes.Slice(0x200,512).ToArray(),memory.Bytes.Slice(0x400,544).ToArray());
        var result=OriginalTiledBackgroundRenderer.Render(originalVideo,
            [new(0x3C,2,0,8),new(0,0),new(0,0),new(0,0)],17,1,true,renderHeight:239);
        upper.AsSpan(0,167*256*4).CopyTo(result); return result;
    }

    private static string Resources(PcSession game) => JsonSerializer.Serialize(new
    { game.State.Party,game.State.StoredParty,game.State.Hand,game.State.Inventory,game.State.AttackRandom,
        game.State.DefenseRandom,game.State.Zeni,game.State.Battle!.Enemies });
    private static string Sha(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
}
