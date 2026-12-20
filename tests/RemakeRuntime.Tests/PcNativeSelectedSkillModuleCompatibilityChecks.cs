using System.Security.Cryptography;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcNativeSelectedSkillModuleCompatibilityChecks
{
    internal static object Run(PcContent originalContent, PcContent expandedContent,
        string activeSavePath, string expectedSaveSha256)
    {
        var bytes = File.ReadAllBytes(activeSavePath);
        var inputSha = Convert.ToHexString(SHA256.HashData(bytes));
        if (!inputSha.Equals(expectedSaveSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The retained active native save changed.");
        var json = System.Text.Encoding.UTF8.GetString(bytes);
        var original = PcSession.Restore(originalContent, json);
        var expanded = PcSession.Restore(expandedContent, json);
        var originalOwner = original.State.Battle?.Presentation?.NativeSkill
            ?? throw new InvalidDataException("Expected an active native selected-skill save.");
        var expandedOwner = expanded.State.Battle?.Presentation?.NativeSkill
            ?? throw new InvalidDataException("Expanded content lost the active native selected skill.");
        var checks = 0;
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }
        Check(originalContent.Data.NativeBattleGraphics is { } currentA && currentA.Sha256 == originalOwner.ModuleSha256,
            "Original content must use moduleA.");
        Check(expandedContent.Data.NativeBattleGraphics is { } currentB && currentB.Sha256 != originalOwner.ModuleSha256,
            "Expanded content must declare a different current moduleB.");
        Check(expandedContent.Data.RetainedNativeBattleGraphics?.Any(asset =>
            asset.Sha256 == originalOwner.ModuleSha256) == true, "Expanded content must retain moduleA.");
        Check(originalOwner == expandedOwner, "Restore selected a different native module or timing checkpoint.");
        Check(Domain(original.Save()) == Domain(expanded.Save()), "Retained active state changed during content migration.");
        var initialFrame = original.State.Battle!.Presentation!.Frame;
        var frameCount = originalOwner.Frames;
        var frames = new[] { initialFrame, Math.Min(frameCount - 1, initialFrame + 1),
            Math.Min(frameCount - 1, initialFrame + 13), Math.Max(initialFrame, frameCount / 2), frameCount - 1 }
            .Distinct().Order().ToArray();
        var pictures = new List<object>();
        foreach (var frame in frames)
        {
            var control = PcSession.Restore(originalContent, json);
            var migrated = PcSession.Restore(expandedContent, json);
            Advance(control, frame);
            Advance(migrated, frame);
            var beforeControl = control.Save();
            var beforeMigrated = migrated.Save();
            var expected = PcBattleRenderer.Render(control);
            var actual = PcBattleRenderer.Render(migrated);
            Check(expected.AsSpan().SequenceEqual(actual), "Retained module pictures differ at frame" + frame);
            Check(control.Save() == beforeControl && migrated.Save() == beforeMigrated,
                "Rendering changed saved gameplay or clock state.");
            var future = PcSession.Restore(expandedContent, migrated.Save());
            Check(future.Save() == migrated.Save() && PcBattleRenderer.Render(future).AsSpan().SequenceEqual(actual),
                "Migrated saved future changed at frame" + frame);
            Check(Domain(control.Save()) == Domain(migrated.Save()), "Migrated state changed at frame" + frame);
            Check(migrated.State.Battle!.Presentation!.NativeSkill == originalOwner,
                "An asset update rebound the active native checkpoint.");
            pictures.Add(new { Frame = frame, Sha256 = Convert.ToHexString(SHA256.HashData(actual)) });
        }
        Advance(original, frameCount - 1);
        Advance(expanded, frameCount - 1);
        FinishPicture(original);
        FinishPicture(expanded);
        Check(Domain(original.Save()) == Domain(expanded.Save()),
            "Natural completion changed the current event, source clock transition or gameplay.");
        var completed = PcSession.Restore(expandedContent, expanded.Save());
        Check(completed.Save() == expanded.Save(), "Completed retained native playback lost canonical restore.");
        return new
        {
            Passed = true, Checks = checks, ActiveSave = Path.GetFullPath(activeSavePath),
            ActiveSaveSha256 = inputSha, OriginalContent = originalContent.Identity,
            ExpandedContent = expandedContent.Identity, RetainedModule = originalOwner.ModuleSha256,
            CurrentModule = expandedContent.Data.NativeBattleGraphics!.Sha256,
            FiniteFrames = frameCount, Samples = pictures, SavedFutures = frames.Length + 1,
            CueKey = originalOwner.CueKey, ExistingReleaseAssociation = originalOwner.ReleaseClip,
            ExactActiveModuleRetained = true, NativeFrameRetiming = false,
            ResourceOrRngEdits = false, ExtraPublicCombatRounds = 0,
            OriginalRuntimeOrRomCalls = 0, AudioDeviceOpened = false
        };
    }

    private static void Advance(PcSession game, int targetFrame)
    {
        var eventIndex = game.State.Battle!.Presentation!.Event;
        while (game.State.Battle?.Presentation is { } presentation && presentation.Frame < targetFrame)
        {
            FinishPicture(game);
            if (game.State.Battle?.Presentation?.Event != eventIndex)
                throw new InvalidDataException("Retained native movie ended before the sampled frame.");
        }
    }

    private static void FinishPicture(PcSession game)
    {
        if (game.State.Phase == PcPhase.Battle) game.TickBattleClock();
        game.TickBattlePresentation();
    }

    private static string Domain(string save)
    {
        var json = JsonNode.Parse(save)!.AsObject();
        json.Remove("Content");
        return json.ToJsonString();
    }
}
