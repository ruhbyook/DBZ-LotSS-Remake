using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcNativeGroupedLargeChecks
{
    private const string MoonSha = "4D08E07815AFD2CBD8EE2054CA71BF0FBDA5C9FF2B1D6BBC5543DD41B3FBE449";
    private const string NappaSha = "0F363DFAA153F41B54E2330CF2282AB9123FC67B047D60B93C7773673B3D4D75";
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

    public static object Run(PcContent content, PcContent parent, string moonCheckpoint,
        string nappaCheckpoint, string outputDirectory)
    {
        if (Directory.Exists(outputDirectory)) throw new IOException("Choose a fresh large group proof directory.");
        Directory.CreateDirectory(outputDirectory);
        var checks = 0;
        var futures = 0;
        var rounds = 0;
        var nativeGroups = 0;
        var pictures = 0;
        var legacyRefusals = 0;
        var contacts = new List<object>();
        void Check(bool value, string message)
        {
            checks++;
            if (!value) throw new InvalidDataException(message);
        }
        var moon = File.ReadAllBytes(moonCheckpoint);
        var nappa = File.ReadAllBytes(nappaCheckpoint);
        Check(Sha(moon) == MoonSha && Sha(nappa) == NappaSha, "Use the exact retained public Moon and Nappa components.");
        string Rebind(byte[] bytes, PcContent target)
        {
            var node = JsonNode.Parse(bytes)!.AsObject();
            node["Content"] = target.Identity;
            return node.ToJsonString();
        }
        var fixture = JsonSerializer.Deserialize<PcSave>(nappa)!;
        var game = PcSession.Restore(content, Rebind(moon, content));
        var control = PcSession.Restore(parent, Rebind(moon, parent));
        Check(game.State.TestAssisted && game.State.Story is null &&
            game.State.Party.Select(fighter => fighter.Id).SequenceEqual(new[] { 16, 1 }) &&
            (game.State.Party[0].ToRecord(game.Data).SlotFlags & 2) != 0,
            "The predecessor already contains its actual public Moon-created giant.");
        foreach (var owner in new[] { game, control })
        {
            while (owner.State.Battle!.EventCursor < owner.State.Battle.Events.Count) owner.AdvanceEvent();
            // Existing source-qualified giant Run component uses roll17 from0.
            // This is declared setup, separate from the later observed group result.
            owner.State.AttackRandom = 0;
            Check(owner.CanAttemptRun && owner.TryRun() && owner.State.Phase == PcPhase.Field &&
                owner.State.Party[0].Id == 16, "Public Run retains the existing giant form without rewards.");
            owner.State.Map = fixture.Map;
            owner.State.X = fixture.X;
            owner.State.Y = fixture.Y;
            owner.State.Flying = fixture.Flying;
            owner.State.WorldPlayerGroup = fixture.WorldPlayerGroup;
            owner.BeginBattle(20);
            var enemy = owner.State.Battle!.Enemies.Single();
            var reference = fixture.Battle!.Enemies.Single();
            Check(enemy.Id == reference.Id && enemy.Id == 14, "The real encounter creates Nappa without enemy replacement.");
            enemy.Hp = reference.Hp;
            enemy.MaxHp = reference.MaxHp;
            enemy.Bp = reference.Bp;
            enemy.Ki = reference.Ki;
            enemy.MaxKi = reference.MaxKi;
            enemy.Attack = reference.Attack;
            enemy.Defense = reference.Defense;
            enemy.Style = reference.Style;
            enemy.Status = reference.Status;
            enemy.ActionCursor = reference.ActionCursor;
            owner.State.Hand = fixture.Hand.ToList();
            owner.State.AttackRandom = fixture.AttackRandom;
        }
        Check(Domain(game) == Domain(control) && game.State.Battle!.NativeGraphicsResidency is null &&
            game.State.Battle.NativeGraphicsResidencyUnavailable is null,
            "Both fresh battles share the declared source component and start with no borrowed graphics buffers.");
        for (var round = 0; round < 3 && nativeGroups == 0; round++)
        {
            PcOrder[] orders = [new(0, 0, 0, 0), new(1, 1, 0, 0)];
            foreach (var owner in new[] { game, control })
                Check(orders.All(order => owner.AvailableSkills(order.Player, order.Card).Contains(order.Skill) &&
                    owner.BattleOrderTargets(order.Player, order.Card, order.Skill).Contains(order.Target)),
                    "Both real party forms have legal distinct-card public physical orders.");
            control.State.Ticks = game.State.Ticks;
            control.State.FrameCounterOffset = game.State.FrameCounterOffset;
            var before = game.Save();
            var beforeKi = game.State.Battle!.Enemies[0].Ki;
            game.CommitRound(orders);
            control.CommitRound(orders);
            rounds++;
            var restored = PcSession.Restore(content, before);
            restored.CommitRound(orders);
            Check(restored.Save() == game.Save() && Domain(game) == Domain(control),
                "The actual public round preserves mechanics, random streams, resources and its saved future.");
            futures++;
            var battle = game.State.Battle!;
            var largeEvents = battle.Events.Select((value, index) => (value, index)).Where(pair =>
                pair.value is { Kind: PcBattleEventKind.Damage, Action: 28, EnemyActor: true, Target: 0 } &&
                pair.index > 0 && battle.Events[pair.index - 1] is
                    { Kind: PcBattleEventKind.GroupAttack, Action: 28, EnemyActor: true }).ToArray();
            File.WriteAllText(Path.Combine(outputDirectory, $"round-{round + 1}.pcsave.json"), game.Save());
            foreach (var pair in largeEvents)
            {
                if (battle.NativeSkills?.GetValueOrDefault(pair.index) is not { Group: { }, OwnsGraphicsEntry: true } request)
                    return new { Passed = false, Stage = "MissingOwnedLargeGroupRequest", Checks = checks,
                        ActualRounds = rounds, Event = pair.index, Contact = pair.value, Party = battle.Hud!.Frames[pair.index].Party,
                        MoonInputSha256 = MoonSha, NappaInputSha256 = NappaSha };
                Check(request.Party.Single(row => row.Index == request.Player).Record.CardId == 16 &&
                    request.Group.Count == 2 && request.Group.Ordinal == 0,
                    "The actual group captures the historical giant in its real physical slot.");
                Check(battle.Enemies[0].Ki == beforeKi - 8,
                    "The observed two-target group debits Nappa's eight Ki once.");
                var unowned = PcSession.Restore(content, game.Save());
                unowned.State.Battle!.NativeSkills![pair.index] = request with { OwnsGraphicsEntry = false };
                var rejected = false;
                try { _ = PcSession.Restore(content, unowned.Save()); }
                catch (InvalidDataException) { rejected = true; }
                Check(rejected, "A headerless legacy large group cannot claim an absent owned entry.");
                legacyRefusals++;
            }
            while (battle.EventCursor < battle.Events.Count)
            {
                var index = battle.EventCursor;
                game.BeginBattlePresentation();
                var steps = 0;
                var observedLarge = false;
                while (battle.Presentation is { } presentation && presentation.Event == index)
                {
                    Check(++steps <= 20000, "The actual entry and effect finish within the focused public budget.");
                    if (presentation.NativeHeader is not null && game.NativeSelectionGate is
                        { Kind: DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Page or
                            DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Confirmation })
                        game.ConfirmNativeSelection();
                    if (presentation.NativeHeader is null && largeEvents.Any(pair => pair.index == index))
                    {
                        if (presentation.Frame == 0)
                            File.WriteAllText(Path.Combine(outputDirectory, "large-playback-entry.pcsave.json"), game.Save());
                        Check(presentation.NativeSkill is not null && presentation.NativeGraphics is not null &&
                            presentation.PlayerIdentity == 16 && presentation.EnemyIdentity == 14 &&
                            game.NativeGraphicsUnavailableReason is null,
                            "The public large contact uses the shared native program and owned initialized entry. " + game.NativeGraphicsUnavailableReason + " / " + battle.NativeGraphicsResidencyUnavailable);
                        if (presentation.Frame is 0 or 10 || presentation.Frame == presentation.Frames - 1)
                        {
                            var saved = game.Save();
                            var pixels = PcBattleRenderer.Render(game, includeTerrain: true);
                            var copy = PcSession.Restore(content, saved);
                            Check(game.Save() == saved && copy.Save() == saved &&
                                PcBattleRenderer.Render(copy, includeTerrain: true).AsSpan().SequenceEqual(pixels),
                                "Large grouped pictures and actual historical identities restore canonically.");
                            pictures++;
                            futures++;
                        }
                        observedLarge = true;
                    }
                    game.TickBattleClock();
                    game.TickMotionAudioRelease();
                    game.TickBattlePresentation();
                }
                if (largeEvents.Any(pair => pair.index == index))
                {
                    Check(observedLarge && battle.NativeGraphicsResidency is not null &&
                        battle.NativeGraphicsResidencyUnavailable is null,
                        "Natural large-group completion retains its real graphics exit for the following target.");
                    nativeGroups++;
                    contacts.Add(new { Event = index, Steps = steps, Request = battle.NativeSkills![index],
                        ResidencyModule = battle.NativeGraphicsResidency!.ModuleSha256 });
                }
                while (control.State.Battle!.EventCursor < battle.EventCursor) control.AdvanceEvent();
                Check(Domain(game) == Domain(control), "Graphics ownership leaves the complete gameplay transaction unchanged.");
            }
            Check(battle.Hud is null && PcSession.Restore(content, game.Save()).Save() == game.Save(),
                "Retired large historical requests remain canonical after HUD release.");
        }
        Check(nativeGroups > 0 && pictures >= 3, "A real public grouped cast reaches the existing giant through its shared owner.");
        Check(Sha(File.ReadAllBytes(moonCheckpoint)) == MoonSha && Sha(File.ReadAllBytes(nappaCheckpoint)) == NappaSha,
            "Both retained source fixtures remain unchanged.");
        return new { Passed = true, Checks = checks, ActualRounds = rounds, SavedFutures = futures,
            PublicPictures = pictures, LargeGroupContacts = nativeGroups, LegacyUnownedRefusals = legacyRefusals, Contacts = contacts,
            Assistance = new { EarnedCampaign = false, RetainedActualPublicMoonForm = true,
                ContentIdentityReboundOnlyOnImportedSave = true, SourceQualifiedRunSeed = 0,
                VenueAndNappaStatsFromRetained14669 = true, HandAndFirstRoundAttackSeedFrom14669 = true,
                NewDamageOrRankEdits = false, CanonicalPosePreload = false, BorrowedVideoSeed = false } };
    }
}
