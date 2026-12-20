using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    internal static object VerifyBattleRasterRestores(PcContent content, string output)
    {
        var checks = 0;
        var cases = new List<object>();
        void Check(bool value, string reason)
        {
            checks++;
            if (!value) throw new InvalidDataException(reason);
        }
        var module = content.NativeBattleGraphics!;
        var scratch = new EffectVmMemory(new byte[0x20000]);
        new EffectGraphicsResourceLoader(module.Data, scratch).LoadPlanar(0x08EB84, 0x9000);
        var fixedSprites = scratch.Bytes.Slice(0x9000, scratch.ReadWord(0x89)).ToArray();
        foreach (var attack in new byte[] { 1, 5, 8 })
        foreach (var air in new[] { false, true })
        {
            using var host = new PcGameHost(content, string.Empty);
            host.title = false;
            // Retain this fixture's originally qualified pre-opening-hand RNG.
            host.session = PcSession.New(content, 0x1234, skipOpening: true);
            var game = host.session;
            game.State.TestAssisted = true;
            foreach (var fighter in game.State.Party)
            {
                fighter.Hp = fighter.MaxHp = 500;
                fighter.Ki = fighter.MaxKi = 100;
                fighter.Bp = 1000;
            }
            if (air) Check(game.ToggleFlight(), "Raster restoration fixture can take off normally.");
            game.BeginBattle(0);
            game.State.Battle!.Enemies[0] = PcFighter.Create(game.Data, 4);
            var opponent = game.State.Battle.Enemies[0];
            opponent.FormationSlot = 0;
            opponent.Hp = opponent.MaxHp = 4000;
            opponent.Bp = 1000;
            game.State.EnemyCardIdentities[0] = 4;
            game.State.Hand[0] = new(5, 8, 0);
            game.State.Hand[1] = new(attack, 8, 5);
            game.CommitRound([new(0, 0, 0, 0), new(1, 1, 1, 0)]);
            var battle = game.State.Battle!;
            string Resources() => JsonSerializer.Serialize(new { game.State.Party, battle.Enemies,
                game.State.Inventory, game.State.Hand, game.State.AttackRandom, game.State.DefenseRandom });
            var resources = Resources();
            File.WriteAllText(Path.Combine(output,$"raster-{attack}-{air}-resolved.json"),game.Save());
            var physicalFrames=new Dictionary<int,string>();
            var checkedBodies = new HashSet<int>();
            var checkedContinuations = new HashSet<int>();
            var ticks = 0;
            while (battle.EventCursor < battle.Events.Count)
            {
                Check(++ticks < 8000, "The multi-action raster restoration battle finishes naturally.");
                if (!game.BattlePresentationActive) game.BeginBattlePresentation();
                var presentation = battle.Presentation!;
                if(battle.NativeSkills?.GetValueOrDefault(presentation.Event)?.PhysicalEntry is{} entryKind)
                    physicalFrames[presentation.Event]=$"{entryKind.Kind}:{presentation.Frame}/{presentation.Frames}:native={presentation.NativeSkill is not null}";
                if (presentation.NativeSkill is not null && presentation.NativeGraphics is { } owned &&
                    checkedBodies.Add(presentation.Event))
                {
                    Check(owned.Entry.Vram.AsSpan(0x1EE0, fixedSprites.Length).SequenceEqual(fixedSprites) &&
                        owned.Entry.Vram.AsSpan(0x3EE0, fixedSprites.Length).SequenceEqual(fixedSprites),
                        "Actor loading preserves the original hit-marker and ground-shadow tiles after arena restoration.");
                }
                if (presentation.Frame >= 80 && presentation.NativeSkill is not null &&
                    battle.NativeSkills?.GetValueOrDefault(presentation.Event)?.PhysicalEntry is not null &&
                    presentation.NativeGraphics is { } shadow && checkedContinuations.Add(presentation.Event))
                {
                    var entry = shadow.Entry;
                    var graphics = new EffectBattleGraphicsResidency(entry.Memory, entry.Vram, entry.Cgram, entry.Oam,
                        entry.VramControl, entry.VramAddress, entry.HdmaEnable, entry.OamPorts, entry.Screens, entry.Tiles);
                    var request = battle.NativeSkills![presentation.Event];
                    var reference = PcNativeSelectedSkillMovie.PrepareInitialized(module, request, graphics, 1800, sourceFrameCommit: true).Movie!;
                    var expected = reference.RenderFull(presentation.Frame).Pixels;
                    var saved = game.Save();
                    var picture = PcBattleUiRenderer.Render(game, host.OriginalBattleSelection(), "Synthetic notice");
                    Check(picture.SequenceEqual(expected),
                        "Follow-up/counter actors, camera, upper background and lower HUD match the retained source drawing.");
                    var restored = PcSession.Restore(content, saved);
                    Check(restored.Save() == saved && picture.SequenceEqual(PcBattleUiRenderer.Render(restored, host.OriginalBattleSelection())),
                        "A saved continuation restores its complete source frame without a synthetic caption.");
                    Check(game.Save() == saved, "Full continuation drawing is read-only.");
                    var label = "raster-" + attack + "-" + air + "-" + presentation.Event;
                    File.WriteAllBytes(Path.Combine(output, label + ".rgba"), picture);
                    File.WriteAllText(Path.Combine(output, label + ".pcsave.json"), saved);
                }
                if (game.NativeSelectionGate is { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation })
                    game.ConfirmNativeSelection();
                host.TickBattlePresentationFromInput();
            }
            Check(checkedBodies.Count > 0 && checkedContinuations.Count > 0,
                "The fixture exercises both restored bodies and complete follow-up/counter frames: "+string.Join(";",physicalFrames.Select(pair=>$"{pair.Key}={pair.Value}")));

            Check(resources == Resources(), "Raster restoration changes no damage, Ki, cards, inventory or RNG.");
            cases.Add(new { Attack = attack, Air = air, Ticks = ticks,
                Bodies = checkedBodies.Count, Continuations = checkedContinuations.Count });
        }
        return new { Passed = true, Checks = checks, Cases = cases, AssistedFixtures = true };
    }
}
