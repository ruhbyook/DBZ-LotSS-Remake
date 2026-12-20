using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcFinalSupportHistoryChecks
{
    // A declared nine-person component assembled from the retained original
    // records. Normal campaign reachability of this ready roster remains open.
    internal static object Run(PcContent content, string fixture)
    {
        void Check(bool value, string reason)
        {
            if (!value) throw new InvalidOperationException(reason);
        }
        string Json(object value) => JsonSerializer.Serialize(value);
        int Roster(PcFighter fighter) => fighter.RosterIdentity ?? fighter.Curve ?? -1;

        var futures = 0;
        var guards = 0;
        void Canonical(PcSession play)
        {
            var save = play.Save();
            Check(PcSession.Restore(content, save).Save() == save, "Canonical displaced-Goku history");
            futures++;
        }
        void Step(PcSession play, Action<PcSession> action)
        {
            var copy = PcSession.Restore(content, play.Save());
            action(play);
            action(copy);
            Check(play.Save() == copy.Save(), "Exact saved displaced-Goku future");
            Canonical(play);
        }
        void Drain(PcSession play)
        {
            for (var tick = 0; play.State.Battle is{} battle && battle.EventCursor < battle.Events.Count; tick++)
            {
                Check(tick < 20000, "Finite public battle playback");
                if (play.SuperSaiyanNeedsConfirmation) Step(play, value => value.ConfirmSuperSaiyanCaption());
                else if (play.BattlePresentationActive) Step(play, value => value.TickBattlePresentation());
                else Step(play, value => value.AdvanceEvent());
            }
        }
        void Reject(PcSession play, Action<PcSave> edit)
        {
            var state = JsonSerializer.Deserialize<PcSave>(play.Save())!;
            edit(state);
            try { PcSession.Restore(content, Json(state)); }
            catch (InvalidDataException) { guards++; return; }
            throw new InvalidOperationException("Malformed displacement history accepted");
        }
        var fixtureBytes = File.ReadAllBytes(fixture);
        var game = PcSession.Restore(content, System.Text.Encoding.UTF8.GetString(fixtureBytes));
        Check(game.State.Phase == PcPhase.Battle && game.State.Battle?.Encounter == 86 &&
              game.State.Story?.FinalFrieza is { Transformed: true, Phase: PcFinalFriezaPhase.Battle },
              "Expected the retained final battle after its actual Super Saiyan callback.");
        while (game.State.Battle!.EventCursor < game.State.Battle.Events.Count)
            game.AdvanceEvent();

        var startingParty = Json(game.State.Party);
        var originalInventory = Json(game.State.Inventory);
        var added = new List<object>();
        var addedRoster = new List<int>();
        foreach (var roster in new[] { 1, 2, 3, 4, 5, 6, 7, 11 })
        {
            if (game.State.Party.Any(fighter => Roster(fighter) == roster)) continue;
            var stored = game.State.StoredParty.Single(fighter => Roster(fighter) == roster);
            var before = Json(stored);
            var fighter = JsonSerializer.Deserialize<PcFighter>(before)!;
            fighter.Hp = fighter.MaxHp;
            fighter.Unavailable = false;
            fighter.BodyFlags = (byte)((fighter.ToRecord(content.Data).SlotFlags & 0x3F) | 0xC0);
            // The assisted scenario says this record was ready at the earlier
            // cached lineup. Keep that stored prefix consistent with the setup.
            stored.Hp = fighter.Hp;
            stored.Unavailable = fighter.Unavailable;
            stored.BodyFlags = fighter.BodyFlags;
            game.State.Party.Add(fighter);
            addedRoster.Add(roster);
            added.Add(new { Roster = roster, Before = before, After = Json(fighter) });
        }
        Check(game.State.Party.Count == 9 && addedRoster.Count == 4,
              "This component expects the retained five-person lineup and four original stored allies.");
        game.State.TestAssisted = true;
        game.State.LateFriezaField!.ReadyOrder = game.State.LateFriezaField.ReadyOrder.Concat(addedRoster).ToArray();
        game.State.Story!.FinalFrieza!.InitialPartyCount = 9;
        Check(game.State.LateFriezaField.ReadyOrder.Length == 8 &&
              game.State.LateFriezaField.ReadyOrder.Distinct().Count() == 8,
              "Assisted final setup must retain eight distinct original waiting records.");
        game = PcSession.Restore(content, game.Save());

        var goku = game.State.Party.FindIndex(fighter => Roster(fighter) == 0);
        Check(goku >= 0 && game.State.Party[goku] is { Id: 59, Level: 48 },
              "The actual transformed Goku remains present before the public reorder.");
        var gokuBefore = Json(game.State.Party[goku]);
        var order = Enumerable.Range(0, 9).Where(index => index != goku).Append(goku).ToArray();
        Check(game.CanReorderParty, "The public battle status boundary must permit this reorder.");
        game.ReorderParty(order);
        Check(Roster(game.State.Party[8]) == 0 && Json(game.State.Party[8]) == gokuBefore,
              "Public reorder moves the whole original Goku record to physical slot nine.");
        Check(game.State.Party.Take(8).All(fighter => fighter.ToRecord(content.Data).SlotFlags >= 128),
              "The source constructor must scan eight occupied physical rows before slot nine.");
        var slot = game.State.Inventory.FindIndex(item => item.Id == 19);
        Check(slot >= 0 && game.CanUseVegetaSupport(slot), "Use the existing held Vegeta card.");
        Check(!game.Save().Contains("\"SupportDisplacedGoku\""),
              "Default history is omitted from compatible pre-support saves.");
        Reject(game, state => state.Story!.FinalFrieza!.SupportDisplacedGoku = true);
        Reject(game, state => state.Party.RemoveAll(fighter => Roster(fighter) == 0));
        var beforeSupport = game.Save();
        var hand = Json(game.State.Hand);
        var enemies = Json(game.State.Battle!.Enemies);
        var random = (game.State.AttackRandom, game.State.DefenseRandom);
        var stockBefore = game.State.Inventory.Count(item => item.Id == 19);
        var round = game.State.Battle.Round;
        game.UseBattleItem(slot, -1);
        Check(game.State.Party.Count == 9 && game.State.Party[8].Id == 74 &&
              game.State.Party.All(fighter => Roster(fighter) != 0) &&
              game.State.Story!.FinalFrieza!.Transformed && game.State.Battle!.VegetaSupportUsed,
              "The public card constructor replaces ninth-slot Goku with its temporary helper.");
        Check(game.State.Inventory.Count(item => item.Id == 19) == stockBefore - 1 &&
              Json(game.State.Hand) == hand && Json(game.State.Battle.Enemies) == enemies &&
              (game.State.AttackRandom, game.State.DefenseRandom) == random && game.State.Battle.Round == round + 1,
              "The public support action preserves the hand, enemies and random state and spends its existing card.");
        Check(game.State.Battle.SuperSaiyanVisuals is null,
              "This distinct component must reach history validation after old presentation metadata has retired.");

        Check(game.State.Story.FinalFrieza.SupportDisplacedGoku,
              "The real source constructor records the displaced original Goku.");
        Canonical(game);
        Reject(game, state => state.Story!.FinalFrieza!.SupportDisplacedGoku = false);
        Reject(game, state => state.Story!.FinalFrieza!.Transformed = false);
        Reject(game, state => state.Story!.FinalFrieza!.InitialPartyCount = 8);
        Reject(game, state => state.Battle!.VegetaSupportUsed = false);
        Reject(game, state => state.Party[8] = JsonSerializer.Deserialize<PcFighter>(gokuBefore)!);
        var afterSupport = game.Save();
        Drain(game);

        // Explicit assisted terminal component. Preserve the original body,
        // roster identities, held inventory and transformation callback while
        // buffering HP and suppressing enemy actions for one ordinary round.
        var terminalAssistanceBefore = game.Save();
        foreach (var fighter in game.State.Party)
        {
            fighter.Hp = fighter.MaxHp = 60000;
            fighter.Bp = 1;
            fighter.Status = 0x81;
            fighter.Unavailable = false;
            fighter.BodyFlags = (byte)(fighter.ToRecord(content.Data).SlotFlags | 0xC0);
        }
        var actor = game.State.Party.FindIndex(fighter => Roster(fighter) == 1);
        Check(actor >= 0, "Retained Gohan receives the ordinary public order.");
        game.State.Party[actor].Status = 0;
        var foe = game.State.Battle!.Enemies.Single();
        foe.Hp = foe.MaxHp = 60000;
        foe.Bp = 0xFFFFFF;
        foe.Status = 0x81;
        foe.Ki = 0;
        foe.Style = 0;
        game.State.Hand[0] = new(8, 8, 0);
        Canonical(game);
        var terminalAssistanceAfter = game.Save();
        var nextRound = game.State.Battle.Round;
        Step(game, value => value.CommitRound([new(actor, 0, 0, 0)]));
        Drain(game);
        Check(game.State.Phase == PcPhase.Battle && game.State.Battle!.Round == nextRound + 1,
              "Displaced history survives a subsequent public round.");
        Check(game.State.Party.All(fighter => Roster(fighter) != 0),
              "The subsequent round creates no replacement original Goku.");

        // A declared 1HP/1BP terminal opponent lets the real combat, reward,
        // helper retirement and ending initializer own the remaining path.
        game.State.Party[actor].Bp = 0x700000;
        foe = game.State.Battle!.Enemies.Single();
        foe.Hp = 1;
        foe.Bp = 1;
        foe.Status = 0x81;
        foe.Ki = 0;
        foe.Style = 0;
        game.State.Hand[0] = new(8, 8, 0);
        Canonical(game);
        for (var roundIndex = 0; game.State.Phase == PcPhase.Battle; roundIndex++)
        {
            Check(roundIndex < 8, "Assisted final opponent reaches an actual public outcome.");
            Step(game, value => value.CommitRound([new(actor, 0, 0, 0)]));
            Drain(game);
        }
        Check(game.State.Phase == PcPhase.Victory && game.State.Battle!.Enemies.Single().Hp == 0,
              "Actual final victory retains displaced-Goku provenance.");
        Step(game, value => value.CompleteVictory());
        for (var page = 0; game.State.Dialogue is not null; page++)
        {
            Check(page < 16, "Final reward receipt is finite.");
            Step(game, value => value.AdvanceDialogue());
        }
        Check(game.State.Battle is null && game.State.Party.Count == 8 &&
              game.State.Party.All(fighter => fighter.Id != 74 && Roster(fighter) != 0) &&
              game.State.Story!.FinalFrieza is { Phase: PcFinalFriezaPhase.EndingRequest, Rewarded: true,
                  Transformed: true, SupportDisplacedGoku: true },
              "Public rewards retire only the temporary helper and retain source displacement.");
        Reject(game, state => state.Story!.FinalFrieza!.SupportDisplacedGoku = false);
        Step(game, value => value.TickStory());
        Check(game.ActiveEnding is { Phase: PcEndingPhase.FirstCredits } ending && (ending.Mask & 129) == 0,
              "Missing original Goku disables the optional Vegeta branch in the source ending initializer.");
        for (var tick = 0; tick < 16; tick++) Step(game, value => value.TickStory());
        Reject(game, state => state.Story!.FinalFrieza!.SupportDisplacedGoku = false);
        Reject(game, state => state.Story!.FinalFrieza!.Ending!.Mask |= 128);
        var endingCopy = PcSession.Restore(content, game.Save());
        var endingTicks = 0;
        while (game.ActiveEnding!.Phase != PcEndingPhase.EndCard)
        {
            Check(endingTicks++ < PcEndingRules.NormalEnd + PcEndingRules.RevealTicks,
                  "The actual normal ending reaches its native END state.");
            game.TickStory();
            endingCopy.TickStory();
            if ((endingTicks & 255) == 0)
            {
                Check(game.Save() == endingCopy.Save(), "Normal ending saved history advances identically.");
                Canonical(game);
            }
        }
        Check(game.Save() == endingCopy.Save() && game.ActiveEnding is
              { Phase: PcEndingPhase.EndCard, Counter: PcEndingRules.RevealTicks, Second: null } &&
              game.State.StoryFlags.Contains("campaign:first-ending"),
              "The displaced-Goku path reaches the source normal END without an optional battle.");
        Canonical(game);
        Reject(game, state => state.Story!.FinalFrieza!.SupportDisplacedGoku = false);
        Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(fixture))) ==
              Convert.ToHexString(SHA256.HashData(fixtureBytes)), "The retained fixture remains read-only.");
        return new
        {
            Passed = true,
            IntendedNegative = false,
            SavedFutures = futures,
            MalformedStatesRejected = guards,
            Fixture = fixture,
            FixtureSha256 = Convert.ToHexString(SHA256.HashData(fixtureBytes)),
            AssistedRosterSetup = true,
            AddedOriginalRosterRecords = added,
            AddedRoster = addedRoster,
            StartingParty = startingParty,
            OriginalInventory = originalInventory,
            ItemInjected = false,
            SourceOccupiedScanRows = 8,
            PublicReorder = order,
            DisplacedPhysicalIndex = 8,
            DisplacedGoku = gokuBefore,
            PublicCardUse = true,
            StockBefore = stockBefore,
            StockAfter = stockBefore - 1,
            BeforeSupportSha256 = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(beforeSupport))),
            AfterSupportSha256 = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(afterSupport))),
            SavedHistory = game.State.Story!.FinalFrieza!.SupportDisplacedGoku,
            TerminalStatsAndHandAssistance = true,
            TerminalAssistanceBefore = terminalAssistanceBefore,
            TerminalAssistanceAfter = terminalAssistanceAfter,
            PublicSubsequentRound = true,
            PublicVictoryAndGuestCleanup = true,
            SourceNormalEndingOrigin = true,
            NaturalNineReadyCampaignReachabilityVerified = false,
            LaterKnockoutAndEndingOriginVerified = true,
            NormalEndCard = true,
            EndingTicks = endingTicks,
            EndingCatalogueRendered = false,
            ProductionFixIncluded = true
        };
    }
}
