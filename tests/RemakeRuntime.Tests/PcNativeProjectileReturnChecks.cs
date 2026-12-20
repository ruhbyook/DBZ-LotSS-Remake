using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcNativeProjectileReturnChecks
{
    private static string Domain(PcSession game)
    {
        var node = JsonNode.Parse(game.Save())!.AsObject();
        foreach (var field in new[] { "Content", "Ticks", "FrameCounterOffset", "MotionAudioRelease",
            "NativeFiniteAudioReleases", "NativeEffectAudioHistory" }) node.Remove(field);
        if (node["Battle"] is JsonObject battle)
            foreach (var field in new[] { "NativeSkills", "NativeActionCompletions", "Presentation",
                "NativeGraphicsResidency", "NativeGraphicsResidencyUnavailable" }) battle.Remove(field);
        return node.ToJsonString();
    }

    public static object Run(PcContent content, PcContent parent, string inputs, string outputDirectory)
    {
        if (Directory.Exists(outputDirectory)) throw new IOException("Use a fresh returning-disc proof directory.");
        var checks = 0;
        var futures = 0;
        var returns = 0;
        var staticReturns = 0;
        var samples = new List<object>();
        var contexts = JsonDocument.Parse(File.ReadAllText(inputs)).RootElement;
        Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(contexts.GetProperty("FinalBattle").GetString()!))) ==
            "182600FA99C1780D4237C5BEFFE29F40F794F95B61E4D31B868D804C66CDD0A2",
            "Reuse the exact retained final-battle predecessor from projectile13324.");
        Check(content.NativeBattleGraphics is not null && parent.NativeBattleGraphics is null,
            "Compare real native graphics ownership with a module-absent gameplay control.");
        Directory.CreateDirectory(outputDirectory);

        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException(message);
            checks++;
        }
        void Tick(PcSession game)
        {
            if (game.NativeSelectionGate is { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation })
                game.ConfirmNativeSelection();
            game.TickBattleClock();
            game.TickMotionAudioRelease();
            game.TickBattlePresentation();
        }
        void Sample(PcSession game, string label)
        {
            var saved = game.Save();
            var pixels = PcBattleRenderer.Render(game, includeTerrain: true);
            Check(game.Save() == saved, "Rendering the real returning disc preserves its graphics and gameplay state.");
            var left = PcSession.Restore(content, saved);
            var right = PcSession.Restore(content, saved);
            Check(left.Save() == saved && PcBattleRenderer.Render(left, includeTerrain: true)
                .AsSpan().SequenceEqual(pixels), "The returning disc restores its actual initialized source picture.");
            Tick(left);
            Tick(right);
            Check(left.Save() == right.Save(), "The saved return has an exact next source-frame future.");
            futures++;
            File.WriteAllText(Path.Combine(outputDirectory, label + ".pcsave.json"), saved);
        }

        // The established projectile13324 kinds0/1/3 cover23/24/50. These
        // are declared component fixtures, with their original frozen seeds.
        foreach (var kind in new[] { 0, 1, 3 })
        {
            var seed = kind < 2 ? 0 : 1;
            var (game, orders) = global::PcProjectileChecks.Fixture(content, contexts, kind, seed);
            var (control, controlOrders) = global::PcProjectileChecks.Fixture(parent, contexts, kind, seed);
            Check(orders.SequenceEqual(controlOrders) && orders.All(order =>
                game.AvailableSkills(order.Player, order.Card).Contains(order.Skill) &&
                game.BattleOrderTargets(order.Player, order.Card, order.Skill).Contains(order.Target)),
                "Both established component copies accept the same actual public order.");
            game.CommitRound(orders);
            control.CommitRound(controlOrders);
            Check(Domain(game) == Domain(control), "Capturing the real disc return preserves mechanics, resources and RNG.");
            var battle = game.State.Battle!;
            var action = kind == 0 ? 23 : kind == 1 ? 24 : 50;
            var expectedReturns = battle.Events.Count(value => value.Kind == PcBattleEventKind.FollowUp && value.Action == action);
            Check(expectedReturns > 0, "The unchanged earlier fixture still reaches its original returning-disc decision.");
            while (battle.EventCursor < battle.Events.Count)
            {
                var index = battle.EventCursor;
                var request = battle.NativeSkills?.GetValueOrDefault(index);
                var returned = request?.ProjectileReturn;
                var prior = returned is null ? null : battle.NativeGraphicsResidency?.Memory.ToArray();
                if (battle.Events[index] is { Kind: PcBattleEventKind.FollowUp } value && value.Action == action)
                    Check(returned is not null && prior is not null,
                        "The real return has its captured gate/result and completed predecessor graphics.");
                if (returned is not null)
                    File.WriteAllText(Path.Combine(outputDirectory, $"kind-{kind}-event-{index}-before-return.pcsave.json"), game.Save());
                game.BeginBattlePresentation();
                var presentation = battle.Presentation;
                if (returned is not null)
                {
                    Check(presentation is { NativeHeader: null, NativeGraphics: { Exit: not null } },
                        "The immediate source return retains its preferred artwork and a naturally completed native exit.");
                    var entry = presentation!.NativeGraphics!.Entry.Memory;
                    Check(entry[0xB7] == request!.Effect && entry[0xB6] == 2 && entry[0xAB] == 8 && entry[0xAC] == 0 &&
                        entry[0x14C2] == returned.SourceMode14C2 && entry[0x14C7] == request.Result.Flow &&
                        (entry[0x1527] | entry[0x1528] << 8) == returned.SourceFlags1527,
                        "The actual mapped return effect starts in its original side, mode, flow and phase.");
                    Check(entry.AsSpan(0x1420, 8).SequenceEqual(prior!.AsSpan(0x1420, 8)) &&
                        entry.AsSpan(0x1460, 8).SequenceEqual(prior.AsSpan(0x1460, 8)) &&
                        entry.AsSpan(0x17D7, 16).SequenceEqual(prior.AsSpan(0x17D7, 16)),
                        "The return retains source body poses/positions and all four live scroll pairs.");
                    Check(presentation.SkillClip is not null && battle.SkillVisuals?.GetValueOrDefault(index)?.Scene == 8,
                        "The qualified returning-disc static artwork retains its existing priority.");
                    staticReturns++;
                    Sample(game, $"kind-{kind}-event-{index}-entry");
                    returns++;
                }
                var steps = 0;
                while (battle.Presentation is { } active)
                {
                    Check(++steps < 20000, "The source entry and effect reach natural completion.");
                    if (returned is not null && active.NativeHeader is null && active.Frame == active.Frames / 2)
                        Sample(game, $"kind-{kind}-event-{index}-middle");
                    Tick(game);
                }
                while (control.State.Battle!.EventCursor < battle.EventCursor) control.AdvanceEvent();
                Check(Domain(game) == Domain(control), "The real presentation leaves the round's gameplay and RNG unchanged.");
                if (returned is not null)
                {
                    Check(battle.NativeGraphicsResidency is not null && battle.NativeGraphicsResidencyUnavailable is null,
                        "The next real action inherits the naturally completed returning-disc exit.");
                    var retired = game.Save();
                    Check(PcSession.Restore(content, retired).Save() == retired,
                        "The historical return/journal remains valid after event retirement.");
                }
            }
            Check(battle.Hud is null, "The complete actual round retires its immutable HUD.");
            var next = (from fighter in Enumerable.Range(0, game.State.Party.Count)
                        from card in Enumerable.Range(0, game.State.Hand.Count)
                        where game.AvailableSkills(fighter, card).Contains(0)
                        from target in game.BattleOrderTargets(fighter, card, 0)
                        select new PcOrder(fighter, card, 0, target)).FirstOrDefault();
            Check(next is not null && control.AvailableSkills(next.Player, next.Card).Contains(next.Skill) &&
                control.BattleOrderTargets(next.Player, next.Card, next.Skill).Contains(next.Target),
                "Both copies accept a next legal physical order after the return chain.");
            control.State.Ticks = game.State.Ticks;
            control.State.FrameCounterOffset = game.State.FrameCounterOffset;
            var beforeNext = game.Save();
            game.CommitRound([next!]);
            control.CommitRound([next!]);
            Check(Domain(game) == Domain(control), "Returning-disc presentation preserves the next round's actual outcomes and RNG.");
            var restoredNext = PcSession.Restore(content, beforeNext);
            restoredNext.CommitRound([next!]);
            Check(restoredNext.Save() == game.Save(), "The retired return has an exact next-order saved future.");
            futures++;
            samples.Add(new { Kind = kind, Seed = seed, Action = action, ActualReturns = expectedReturns,
                NativeGraphicsAvailableAtRoundEnd = battle.NativeGraphicsResidency is not null });
        }
        Check(returns >= 3 && staticReturns == returns, "All three actual projectile actions preserve static priority and native continuity.");
        File.WriteAllText(Path.Combine(outputDirectory, "cases.json"), JsonSerializer.Serialize(samples));
        return new { Passed = true, Checks = checks, PublicRounds = 6, ActualReturns = returns,
            StaticReturns = staticReturns, SavedFutures = futures,
            Assistance = "Exact existing PcProjectileChecks kinds0/1/3 and frozen seeds0/0/1. Original component roster/stat/card/random setup. No event/result/pose injection. EarnedCampaign=false." };
    }
}
