using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    internal static object VerifyBattleBoundaries(PcContent content, string checkpoint, string output)
    {
        if (Directory.Exists(output)) throw new IOException("Choose fresh battle boundary evidence.");
        Directory.CreateDirectory(output);
        using var host = new PcGameHost(content, string.Empty);
        host.title = false;
        host.session = checkpoint == "-" ? PcSession.New(content, skipOpening: true)
            : PcSession.LoadSave(content, File.ReadAllText(checkpoint));
        var game = host.session;
        if (checkpoint == "-") { game.State.TestAssisted = true; game.BeginBattle(1); }
        var checks = 0; var starts = 0; var ticks = 0; var pictures = 0;
        var sampled = new HashSet<string>();
        void Check(bool value, string why)
        { checks++; if (!value) throw new InvalidDataException(why); }
        var orders = game.PlanningPlayers.SelectMany(player => Enumerable.Range(0, game.State.Hand.Count)
            .Where(card => game.AvailableSkills(player, card).Contains(0))
            .SelectMany(card => game.BattleOrderTargets(player, card, 0)
                .Select(target => new PcOrder(player, card, 0, target)))).Take(1).ToArray();
        Check(orders.Length == 1, "The retained input has a legal physical order.");
        game.CommitRound(orders);
        var resolved = game.Save();
        File.WriteAllText(Path.Combine(output, "resolved.pcsave.json"), resolved);
        var source = PcSession.Restore(content, resolved);
        source.BeginBattlePresentation();
        var clock = game.State.Ticks;
        host.PrepareBattlePresentationForDraw();
        Check(game.Save() == source.Save() && game.State.Ticks == clock,
            "The actual draw boundary starts the first source owner without a clock or action-resolution tick.");
        while (game.State.Battle is { } battle && battle.EventCursor < battle.Events.Count)
        {
            Check(game.BattlePresentationActive, "Every visible pending event has its real presentation owner.");
            var current = battle.Presentation!;
            if ((current.NativeHeader is not null || current.Frame == 0 || current.Frame == current.Frames / 2 || current.Frame == current.Frames - 1) &&
                sampled.Add(current.Event + (current.NativeHeader is not null ? "-header" : "-movie-" + current.Frame)))
            {
                var save = game.Save();
                var view = new PcBattleUiSelection(PcBattleUiMode.Commands, 0, 0, 0, 0, 0, []);
                var frame = PcBattleUiRenderer.Render(game, view);
                if (current.NativeHeader is null && current.NativeSkill is null && current.NativeResult is null)
                {
                    if (current.NativeGraphics is { Exit: not null } retained && retained.NativeFrames == current.Frames)
                    {
                        var entry = retained.Entry;
                        var graphics = new EffectBattleGraphicsResidency(entry.Memory, entry.Vram, entry.Cgram, entry.Oam,
                            entry.VramControl, entry.VramAddress, entry.HdmaEnable, entry.OamPorts, entry.Screens, entry.Tiles);
                        var request = battle.NativeSkills![current.Event];
                        var movie = PcNativeSelectedSkillMovie.PrepareInitialized(content.NativeBattleGraphics!, request, graphics, 1800).Movie!;
                        Check(frame.AsSpan(0, 40 * 256 * 4).SequenceEqual(movie.RenderFull(current.Frame).Pixels.AsSpan(0, 40 * 256 * 4)),
                            "The upper battle band matches its retained source background.");
                    }
                    else if (PcBattleRenderer.RenderContinuationUpper(game) is { } upper)
                        Check(frame.AsSpan(0, upper.Length).SequenceEqual(upper),
                            "The finite continuation displays its converted upper background.");
                }
                var copy = PcSession.Restore(content, save);
                Check(copy.Save() == save && frame.AsSpan().SequenceEqual(PcBattleUiRenderer.Render(copy, view)),
                    "The source entry picture and private camera survive an exact saved round trip.");
                File.WriteAllBytes(Path.Combine(output, "entry-" + starts + ".rgba"), frame);
                File.WriteAllText(Path.Combine(output, "entry-" + starts + ".pcsave.json"), save);
                starts++; pictures++;
            }
            if (game.NativeSelectionGate is { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation })
                game.ConfirmNativeSelection();
            if (game.SuperSaiyanNeedsConfirmation) game.ConfirmSuperSaiyanCaption();
            host.TickBattlePresentationFromInput();
            Check(++ticks < 10000, "The real public round retires naturally.");
            if (!game.BattlePresentationActive)
            {
                var before = game.State.Ticks;
                host.PrepareBattlePresentationForDraw();
                Check(game.State.Ticks == before, "Preparing the next display consumes no extra gameplay clock.");
            }
        }
        Check(starts > 0 && PcSession.Restore(content, game.Save()).Save() == game.Save(),
            "The completed public round retains its canonical future.");
        return new { Passed = true, Checks = checks, Starts = starts, Ticks = ticks, Pictures = pictures,
            ActualPublicRounds = 1, ExtraDrawTicks = 0, Fixture = checkpoint,
            NoGameWindow = true, NoAudioDevice = true, PlayerFilesChanged = false };
    }
}
