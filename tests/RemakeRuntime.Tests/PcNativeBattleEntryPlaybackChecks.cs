using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcNativeBattleEntryPlaybackChecks
{
    private const string FixtureSha = "0F363DFAA153F41B54E2330CF2282AB9123FC67B047D60B93C7773673B3D4D75";
    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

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

    private static byte[] HeaderSounds(PcSession game, PcNativeHeaderPlayback saved)
    {
        var request = game.State.Battle!.NativeSkills![game.State.Battle.Presentation!.Event];
        var captured = request.Header!;
        var selected = request with
        {
            Party = captured.Party ?? request.Party,
            Enemies = captured.Enemies ?? request.Enemies
        };
        var current = saved.Current;
        var residency = new EffectBattleGraphicsResidency(current.Memory, current.Vram, current.Cgram,
            current.Oam, current.VramControl, current.VramAddress, current.HdmaEnable,
            current.OamPorts, current.Screens, current.Tiles);
        var sounds = new List<byte>();
        var module = game.Content.NativeBattleGraphics!;
        if (!saved.ModuleSha256.Equals(game.Data.NativeBattleGraphics!.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The focused witness must use its current captured module.");
        var callbacks = new EffectActorPresentationServices(module.Data, _ => { },
            sound => sounds.Add(sound.Sound),
            _ => throw new NotSupportedException("The focused header witness does not stage Copy."));
        var header = new EffectBattleSelectionHeader(captured.VisualId, saved.EntryClock4F, saved.EntryClock51,
            captured.Modifier, captured.AttackSeed, captured.DefenseSeed,
            captured.FormattedValue, captured.SuperSaiyan, captured.KnockoutMask);
        var lifecycle = module.RestoreSelection(selected.Input(saved.EntryClock4F, saved.EntryClock51),
            residency, header, callbacks, sounds.Add);
        lifecycle.Advance(saved.Confirm, saved.Cancel, render: false);
        return sounds.ToArray();
    }

    public static object Run(PcContent content, PcContent parent, string retainedFixture, string outputDirectory,
        PcAudioBank? audio = null)
    {
        if (Directory.Exists(outputDirectory)) throw new IOException("Use a fresh header proof directory.");
        var checks = 0;
        var futures = 0;
        var pictures = 0;
        var headers = 0;
        var headerSteps = 0;
        var confirmations = 0;
        var staticShadows = 0;
        var initializedNative = 0;
        var staticThenNative = false;
        var committedExits = 0;
        var samples = new List<object>();
        var headerSoundRequests = 0;
        var headerQueueChecks = 0;
        var headerAudioSamples = 0;
        if (audio is not null) PcNativeEffectAudioData.ValidateBank(content.Data, audio);
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException(message);
            checks++;
        }
        var bytes = File.ReadAllBytes(retainedFixture);
        Check(Sha(bytes) == FixtureSha, "Use the exact retained assisted Nappa predecessor from the earlier public witness.");
        Check(content.NativeBattleGraphics is not null && parent.NativeBattleGraphics is null,
            "Compare the integrated native module with its module-absent gameplay control.");
        Directory.CreateDirectory(outputDirectory);
        var game = PcSession.Restore(content, Encoding.UTF8.GetString(bytes));
        var control = PcSession.Restore(parent, Encoding.UTF8.GetString(bytes));
        Check(game.State.TestAssisted && game.State.Story is null && game.State.Map == 5 &&
            game.State.Battle?.Encounter == 20 && game.State.Party.Select(f => f.Id).SequenceEqual(new[] { 9, 1 }) &&
            Domain(game) == Domain(control), "Restore the same declared public battle component.");
        var original = game.State.Hand[0];
        Check(original is { Attack: 1, Defense: 8, Style: 0 }, "Retain the exact earlier fixture's initial card.");
        game.State.Hand[0] = original with { Attack = 5, Style = 5 };
        control.State.Hand[0] = original with { Attack = 5, Style = 5 };

        PcOrder[] Orders(int round)
        {
            var beam = (from card in Enumerable.Range(0, game.State.Hand.Count)
                        from slot in game.AvailableSkills(1, card)
                        let action = game.Data.ResolveAction(1, slot, game.State.Hand[card].Attack).ActionId
                        where round == 0 ? action == 7 : action != 0 &&
                            EffectOrdinarySkillInitializer.SupportsEntry(checked((byte)(action + 31)), 0x80,
                                (byte)(0x40 | (action is 3 or 7 or 15 or 55 ? 2 : 0)), 0)
                        from target in game.BattleOrderTargets(1, card, slot)
                        select new PcOrder(1, card, slot, target)).FirstOrDefault();
            Check(beam is not null, "Piccolo retains the required legal ordinary skill on the held hand.");
            var physical = (from card in Enumerable.Range(0, game.State.Hand.Count)
                            where card != beam!.Card && game.AvailableSkills(0, card).Contains(0)
                            from target in game.BattleOrderTargets(0, card, 0)
                            select new PcOrder(0, card, 0, target)).FirstOrDefault();
            Check(physical is not null, "Gohan retains a legal distinct-card physical order.");
            return [beam!, physical!];
        }

        void Confirm(PcSession owner)
        {
            if (owner.NativeSelectionGate is { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation })
                owner.ConfirmNativeSelection();
            if (owner.SuperSaiyanNeedsConfirmation) owner.ConfirmSuperSaiyanCaption();
        }
        void Tick(PcSession owner)
        {
            Confirm(owner);
            var header = owner.State.Battle?.Presentation?.NativeHeader;
            if (header is not null && owner.State.Battle!.NativeSkills![owner.State.Battle.Presentation!.Event].Header is null)
                header = null;
            byte[] sounds = audio is not null && header is not null ? HeaderSounds(owner, header) : [];
            var history = owner.State.NativeEffectAudioHistory;
            var priorRuns = history?.Runs.Count ?? 0;
            owner.TickBattleClock();
            owner.TickMotionAudioRelease();
            owner.TickBattlePresentation();
            if (audio is null || header is null) return;
            var after = owner.State.NativeEffectAudioHistory;
            PcNativeEffectAudioRun[] added = after is null ? [] : after.Runs.Skip(ReferenceEquals(history, after) ? priorRuns : 0).ToArray();
            Check(added.Length >= sounds.Length && added.Take(sounds.Length).SelectMany(run => run.Cues)
                .Select(cue => cue.Command).SequenceEqual(sounds.Select(sound => (int)sound)),
                "The live header captures all source sound callbacks once in their exact call order.");
            Check(added.Take(sounds.Length).All(run => run.MovieFrames == 1 && run.Cues.Length == 1 &&
                run.Cues[0].Frame == 0 && run.StartFrame == after!.Frame),
                "Live header requests use the current persisted PC queue clock.");
            if (owner.State.Battle?.Presentation?.NativeHeader is not null)
                Check(added.Length == sounds.Length, "Preview or restore emits no extra live header sounds.");
            after?.Validate(owner.Data.NativeEffectAudio);
            headerSoundRequests += sounds.Length;
            headerQueueChecks++;
        }
        void Sample(string label, bool fork)
        {
            var saved = game.Save();
            var hud = JsonSerializer.Serialize(game.BattleHud);
            var pixels = PcBattleRenderer.Render(game, includeTerrain: true);
            var caption = game.NativeBattleCaption();
            Check(game.Save() == saved && JsonSerializer.Serialize(game.BattleHud) == hud,
                "Arena/caption rendering leaves private checkpoints, gameplay, HUD and source queues unchanged.");
            var restored = PcSession.Restore(content, saved);
            Check(restored.Save() == saved &&
                PcBattleRenderer.Render(restored, includeTerrain: true).AsSpan().SequenceEqual(pixels) &&
                ((caption is null && restored.NativeBattleCaption() is null) ||
                 caption is not null && restored.NativeBattleCaption() is { } restoredCaption &&
                 caption.AsSpan().SequenceEqual(restoredCaption)),
                "The real header/effect picture restores canonically from its owned memory and video.");
            pictures++;
            if (audio is not null && game.State.Battle!.Presentation?.NativeHeader is not null)
            {
                var mixer = new PcAudioMixer(audio) { Volume = 1 };
                var playback = new PcBattleAudioPlayback(audio, mixer);
                playback.Synchronize(restored);
                if (restored.State.NativeEffectAudioHistory is { } history)
                {
                    history.Validate(content.Data.NativeEffectAudio);
                    Check(playback.NativeAudioStatus == (history.Plan().MissingCommands.Count == 0
                            ? "AvailableHeaderComponents" : "PartialHeaderComponents"),
                        "Saved header audio exposes the converted queue's actual availability.");
                    var expected = PcNativeGroupedSkillPlaybackChecks.ComponentSamples(audio, history, 32, null, 0);
                    var output = new short[expected.Length];
                    mixer.Mix(output);
                    Check(output.AsSpan().SequenceEqual(expected),
                        "A saved header seeks directly into its retained component PCM and loop offsets.");
                    headerAudioSamples += output.Length / 2;
                }
                else
                    Check(playback.NativeAudioStatus == "Silent" && mixer.NativeEffectPosition is null,
                        "A header with no emitted sound requests stays silent.");
                Check(restored.Save() == saved, "Header audio synchronization does not mutate its saved queue.");
            }
            if (fork)
            {
                var left = PcSession.Restore(content, saved);
                Tick(left);
                var right = PcSession.Restore(content, saved);
                Tick(right);
                Check(left.Save() == right.Save(), "The saved header/effect has one exact source-tick future.");
                futures++;
            }
            samples.Add(new { Label = label, Event = game.State.Battle!.EventCursor,
                HeaderStep = game.State.Battle.Presentation?.NativeHeader?.Steps,
                Frame = game.State.Battle.Presentation?.Frame, SaveSha256 = Sha(Encoding.UTF8.GetBytes(saved)),
                ArenaSha256 = Sha(pixels), CaptionSha256 = caption is null ? null : Sha(caption) });
        }

        for (var round = 0; round < 2; round++)
        {
            var orders = Orders(round);
            Check(orders.All(order => control.AvailableSkills(order.Player, order.Card).Contains(order.Skill) &&
                control.BattleOrderTargets(order.Player, order.Card, order.Skill).Contains(order.Target)),
                "The gameplay control accepts the identical legal orders.");
            // These are explicit clock-only control assignments. Graphics duration
            // has elapsed in the presented session while the control skips movies.
            control.State.Ticks = game.State.Ticks;
            control.State.FrameCounterOffset = game.State.FrameCounterOffset;
            var before = game.Save();
            game.CommitRound(orders);
            control.CommitRound(orders);
            Check(Domain(game) == Domain(control) && game.State.Ticks == control.State.Ticks &&
                game.FrameCounter == control.FrameCounter,
                "CommitRound preserves every gameplay field, card, resource, status, clock and RNG value.");
            var restoredRound = PcSession.Restore(content, before);
            restoredRound.CommitRound(orders);
            Check(restoredRound.Save() == game.Save(), "The complete actual round has an exact saved future.");
            futures++;
            File.WriteAllText(Path.Combine(outputDirectory, $"round-{round + 1}-pending.pcsave.json"), game.Save());
            var battle = game.State.Battle!;
            while (battle.EventCursor < battle.Events.Count)
            {
                var start = battle.EventCursor;
                game.BeginBattlePresentation();
                var headerSeen = false;
                var effectSeen = false;
                var exitExpected = false;
                var steps = 0;
                while (battle.Presentation is { } presentation)
                {
                    Check(++steps <= 20000, "The observed event completes within the focused test's finite budget.");
                    if (presentation.NativeHeader is { } header)
                    {
                        if (!headerSeen)
                        {
                            headers++;
                            headerSeen = true;
                            var request = battle.NativeSkills![presentation.Event];
                            Check(header.RequestSha256 == request.Identity() &&
                                (request.Header is not null || request.PhysicalEntry is not null) &&
                                header.Current.Memory[0x1D0] == request.CaptionSpeed,
                                "The public header binds preheader typed input and actual configured caption speed.");
                        }
                        headerSteps++;
                        if (header.Steps < 16 || game.NativeSelectionGate is
                            { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation })
                            Sample($"round-{round + 1}-event-{start}-header-{header.Steps}", header.Steps is 0 or 10);
                        if (game.NativeSelectionGate is
                            { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation }) confirmations++;
                    }
                    else
                    {
                        if (!effectSeen)
                        {
                            effectSeen = true;
                            if (presentation.NativeSkill is { } native)
                            {
                                Check(presentation.NativeGraphics is { } graphics &&
                                    native.InitializedEntrySha256 == Sha(JsonSerializer.SerializeToUtf8Bytes(graphics.Entry)),
                                    "The native movie starts from its actual initialized source entry.");
                                initializedNative++;
                                staticThenNative |= staticShadows > 0;
                                exitExpected = true;
                            }
                            else if (presentation.NativeGraphics is { Exit: not null } shadow)
                            {
                                Check(presentation.SkillClip is not null || presentation.MotionClip is not null,
                                    "Qualified static artwork retains priority while native execution owns its real exit.");
                                staticShadows++;
                                exitExpected = true;
                                Check(shadow.NativeFrames > 0, "The static shadow completed a real finite graphics program.");
                            }
                            if (exitExpected) Sample($"round-{round + 1}-event-{start}-effect-entry", true);
                        }
                        if (exitExpected && (presentation.Frame == 10 || presentation.Frame == presentation.Frames - 1))
                            Sample($"round-{round + 1}-event-{start}-effect-{presentation.Frame}", true);
                    }
                    Tick(game);
                }
                while (control.State.Battle!.EventCursor < battle.EventCursor) control.AdvanceEvent();
                Check(Domain(game) == Domain(control), "Presenting the actual event changes only clocks and graphics/audio state.");
                if (exitExpected)
                {
                    Check(battle.NativeGraphicsResidency is not null && battle.NativeGraphicsResidencyUnavailable is null,
                        "Natural completion retains the true private graphics exit for the next action.");
                    committedExits++;
                }
                var retired = game.Save();
                Check(PcSession.Restore(content, retired).Save() == retired,
                    "The retired action journal and current residency remain canonical.");
                Check(battle.EventCursor > start, "The normal event entry point releases the completed event.");
            }
            Check(battle.Hud is null && Domain(game) == Domain(control),
                "Whole-round HUD retirement preserves the complete gameplay control.");
        }
        Check(headers > 0 && headerSteps >= 16 && staticShadows > 0 && initializedNative > 0 &&
            staticThenNative && committedExits > 1,
            "The actual public sequence covers header, static shadow and a later initialized native action.");
        Check(Sha(File.ReadAllBytes(retainedFixture)) == FixtureSha, "The retained source fixture remains unchanged.");
        File.WriteAllText(Path.Combine(outputDirectory, "samples.json"), JsonSerializer.Serialize(samples));
        return new
        {
            Passed = true, Checks = checks, PublicRounds = 2, SavedFutures = futures, PublicPictures = pictures,
            Headers = headers, HeaderSteps = headerSteps, ActualCaptionConfirmations = confirmations,
            StaticShadows = staticShadows, InitializedNativeMovies = initializedNative,
            StaticThenNative = staticThenNative, NaturallyCommittedExits = committedExits,
            NativeContextSha256 = FixtureSha, ModuleSha256 = content.Data.NativeBattleGraphics!.Sha256,
            HeaderAudioBankProvided = audio is not null, ActualHeaderSoundRequests = headerSoundRequests,
            HeaderQueueChecks = headerQueueChecks, SavedHeaderPcmFrames = headerAudioSamples,
            Assistance = new { RetainedAssistedNappaComponent = true, EarnedCampaign = false,
                AdditionalCardIndex = 0, BeforeCard = original, AfterCard = original with { Attack = 5, Style = 5 },
                NewRosterOrStatEdits = false, NewRandomOrPositionEdits = false,
                ClockOnlyControlSynchronization = true, AllOrdersPublicLegal = true }
        };
    }
}
