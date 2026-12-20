using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcNailWarningChecks
{
    private const string FixtureSha256 =
        "1AC2FC609CF490A4D94EBF56455DD4CCADBBFE5F33AD45A4DAD0886A3C105D7A";

    internal static object Run(PcContent content, string fixturePath, string destination,
        bool baseline = false, string? stoppedPath = null)
    {
        var checks = 0;
        var futures = 0;
        var rasters = 0;
        void Check(bool value, string reason)
        {
            checks++;
            if (!value) throw new InvalidOperationException(reason);
        }
        var input = File.ReadAllBytes(fixturePath);
        Check(Hash(input) == FixtureSha256, "Expected the exact newly emitted Nail-to-Dende continuation.");
        if (Directory.Exists(destination)) throw new IOException("Choose a fresh Nail warning evidence directory.");
        Directory.CreateDirectory(destination);
        var saves = new List<string>();
        string WriteSave(PcSession session, string name)
        {
            var path = Path.Combine(destination, name + ".pcsave.json");
            PcSaveFiles.Write(session, path);
            saves.Add(path);
            return path;
        }
        void Step(PcSession session, Action<PcSession> action)
        {
            var before = session.Save();
            var copy = PcSession.Restore(content, before);
            Check(copy.Save() == before, "The public action starts from canonical state.");
            action(session);
            action(copy);
            Check(copy.Save() == session.Save(), "The public action preserves the exact saved future.");
            Check(PcSession.Restore(content, session.Save()).Save() == session.Save(), "The resulting save restores canonically.");
            Check(PcFieldRenderer.Render(session).AsSpan().SequenceEqual(PcFieldRenderer.Render(copy)),
                "The saved continuation renders the same native field.");
            futures++;
            rasters++;
        }
        object Result(bool passed, string stage, string? error = null) => new
        {
            Passed = passed, Baseline = baseline, Stage = stage, Error = error,
            Checks = checks, SavedFutures = futures, NativeRasterComparisons = rasters,
            SourceFixture = Path.GetFullPath(fixturePath), FixtureSha256,
            RuntimeSha256 = Hash(File.ReadAllBytes(typeof(PcSession).Assembly.Location)),
            Checkpoints = saves, AssistedAncestor = true,
            Assistance = "Player position/facing and TestAssisted label only after public Dende completion. Actual NPC92, party, stock, flags and RNG retained.",
            WholeCampaignAccepted = false
        };
        var game = PcSession.Restore(content, System.Text.Encoding.UTF8.GetString(input));
        Check(game.State.Story?.Dende is { Phase: PcDendePhase.CaptionFadeOut }, "The retained save begins at actual Dende entry.");
        for (var i = 0; game.State.Story is not null; i++)
        {
            Check(i < 4000, "Dende's public story must finish within its finite bound.");
            if (game.State.Dialogue?.PendingGift is not null)
                throw new InvalidOperationException("This exact input should retain enough space for its existing Porunga reward.");
            if (game.State.Dialogue is { WaitTicks: > 0 }) game.TickDialogue();
            else if (game.State.Dialogue is not null) game.AdvanceDialogue();
            else if (game.NamekStoryConfirmation) game.ContinueNamekStoryPage();
            else game.TickStory();
        }
        Check(game.State is { Map: 22, X: 1136, Y: 2480, Flying: false,
            Phase: PcPhase.Field, RoomDoor: null, Battle: null, Dialogue: null,
            Story: null, PendingFieldScript: null, FirstFriezaField: null },
            "Dende must release the ordinary pre-Piccolo map22 field.");
        Check(!game.QuestFlag(1) && !game.QuestFlag(28) && !game.QuestFlag(29) &&
              game.State.Party.All(p => (p.RosterIdentity ?? p.Curve) != 2),
            "The actual returned party has no occupied Piccolo or first-Frieza contact.");
        WriteSave(game, "dende-returned-field");
        var resourceState = Resources(game);
        // A declared local position-only component avoids unrelated travel and
        // random encounters. The actor and every progression/resource field
        // remain the actual Dende return, including the original encounter delay.
        game.State.TestAssisted = true;
        game.State.X = 632;
        game.State.Y = 1138;
        game.State.Facing = 1;
        game = PcSession.Restore(content, game.Save());
        var npc = game.VisibleNpcs.Single(n => n.Id == 92);
        Check(npc is { X: 632, Y: 1120, Type: 40, HalfWidth: 12, HalfHeight: 8,
            TriggerCondition: 254, TriggerScript: 55, HiddenFlag: 28 },
            "The public map contains Nail with the actual source bounds and Talk-only script37.");
        Step(game, session => Check(session.Move(0, -1), "The first legal public walking step succeeds."));
        Step(game, session => Check(session.Move(0, -1), "The second legal walking step reaches Nail's contact edge."));
        Check(game.State is { X: 632, Y: 1136, Facing: 1, Dialogue: null, Story: null },
            "Walking reaches the real conversation boundary without starting a battle.");
        Check(Resources(game) == resourceState, "Position setup and walking preserve party, stored rows, stock, hand, flags, money and RNG.");
        var beforeTalk = game.Save();
        WriteSave(game, "before-talk");
        string? talkError = null;
        try { game.Talk(); }
        catch (InvalidOperationException error) when (baseline) { talkError = error.Message; }
        if (baseline)
        {
            Check(talkError == "Piccolo's returned field is required." &&
                  game.State is { PendingFieldScript: 55, FirstFriezaField: null, Story: null, Dialogue: null },
                "The previous runtime must reproduce the public Talk exception and orphaned request55.");
            var blocked = game.Save();
            Check(!game.Move(0, 1) && !game.ToggleFlight() && !game.CanOpenFieldItems && game.Save() == blocked,
                "The queued request blocks ordinary movement, flight and field menus.");
            var stopped = WriteSave(game, "blocked-after-talk");
            Check(PcSaveFiles.Read(content, stopped).Save() == blocked,
                "The previous file-save API accepts and restores the stranded state unchanged.");
            var manifest = new
            {
                FixtureSha256, BeforeTalkSha256 = Hash(System.Text.Encoding.UTF8.GetBytes(beforeTalk)),
                StoppedSha256 = Hash(File.ReadAllBytes(stopped)), StoppedPath = Path.GetFullPath(stopped),
                RuntimeSha256 = Hash(File.ReadAllBytes(typeof(PcSession).Assembly.Location))
            };
            File.WriteAllText(Path.Combine(destination, "baseline-manifest.json"), JsonSerializer.Serialize(manifest));
            Check(File.ReadAllBytes(fixturePath).AsSpan().SequenceEqual(input), "The original input remains byte-identical.");
            return Result(false, "PrePiccoloNailTalk", talkError);
        }
        Check(talkError is null && game.State is { PendingFieldScript: null, Story: null,
            FirstFriezaField: null, Battle: null, Phase: PcPhase.Field, Dialogue.Script: 253 },
            "Nail's original warning opens without manufacturing a first-Frieza owner.");
        var warning = game.Save();
        WriteSave(game, "warning-active");
        Check(Resources(game) == resourceState, "The warning grants no quest, fusion, growth, healing or stock change.");
        if (stoppedPath is null) throw new InvalidOperationException("Supply the exact stopped file emitted by the preserved baseline run.");
        var stoppedBytes = File.ReadAllBytes(stoppedPath);
        using var baselineManifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(stoppedPath)!, "baseline-manifest.json")));
        var proof = baselineManifest.RootElement;
        Check(proof.GetProperty("FixtureSha256").GetString() == FixtureSha256 &&
              proof.GetProperty("BeforeTalkSha256").GetString() == Hash(System.Text.Encoding.UTF8.GetBytes(beforeTalk)) &&
              proof.GetProperty("StoppedSha256").GetString() == Hash(stoppedBytes),
            "Recovery uses the exact baseline-emitted file and its same pre-Talk boundary.");
        var expectedStopped = JsonNode.Parse(beforeTalk)!;
        expectedStopped["PendingFieldScript"] = 55;
        Check(JsonNode.DeepEquals(expectedStopped, JsonNode.Parse(stoppedBytes)),
            "The historical stranded state differs from the public contact boundary only by request55.");
        var recovered = PcSaveFiles.Read(content, stoppedPath);
        Check(recovered.Save() == warning && recovered.State.Story is null && recovered.State.FirstFriezaField is null,
            "Loading the stranded file starts exactly one plain warning and retains the real field records.");
        Check(PcSession.Restore(content, recovered.Save()).Save() == warning,
            "Loading an active warning preserves its existing page and never restarts the script.");
        WriteSave(recovered, "recovered-warning");
        for (var i = 0; game.State.Dialogue is not null; i++)
        {
            Check(i < 8 && game.State.Dialogue.Script == 253, "Only the finite original warning pages are displayed.");
            Step(game, session => session.AdvanceDialogue());
            recovered.AdvanceDialogue();
            Check(recovered.Save() == game.Save(), "The recovered warning has the same close-page future.");
        }
        Check(game.Save() == beforeTalk && game.CanOpenFieldItems && recovered.CanOpenFieldItems,
            "Closing warning253 restores the exact pre-Talk state and free field menus.");
        WriteSave(game, "warning-closed");
        Step(game, session => Check(session.Move(0, 1), "Normal walking works after closing the warning."));
        Step(game, session => Check(session.ToggleFlight(), "Normal flight starts after closing the warning."));
        Step(game, session => Check(session.ToggleFlight(), "Normal landing remains available."));
        Check(Resources(game) == resourceState && game.State.FirstFriezaField is null && game.State.Story is null &&
              game.State.PendingFieldScript is null && !game.QuestFlag(1) && !game.QuestFlag(28) && !game.QuestFlag(29),
            "Free controls preserve the actual pre-first-contact story and all resources.");
        WriteSave(game, "free-field-controls");
        Check(File.ReadAllBytes(fixturePath).AsSpan().SequenceEqual(input) && Hash(File.ReadAllBytes(stoppedPath)) == Hash(stoppedBytes),
            "Both the source input and old stranded save remain byte-identical.");
        return Result(true, "PrePiccoloNailTalk");
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    private static string Resources(PcSession game) => JsonSerializer.Serialize(new
    {
        game.State.Party, game.State.StoredParty, game.State.Inventory, game.State.Hand,
        game.State.StoryFlags, game.State.Zeni, game.State.AttackRandom, game.State.DefenseRandom,
        game.State.TrainingAllowance, game.State.StoredGravityWins
    });
}
