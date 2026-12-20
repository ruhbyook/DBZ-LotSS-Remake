using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

// Ctrl+C and Ctrl+V for map events and steps.
internal sealed partial class PcMapEditor
{
    internal void VerifyClipboard(Action<bool, string> check, Action<string> capture)
    {
        int initial = cursor;
        // Steps hold arrays, so compare what they save rather than record equality.
        static string Saved(object value) => JsonSerializer.Serialize(value, PcModFiles.Json);
        Navigate("@rook");
        var rook = CurrentEvent!;
        check(Copy() && StudioClipboard.Get(StudioClipboard.EventFormat)?.Contains("\"rook\"") == true, "Ctrl+C did not copy the rook event.");

        // Pasting places a copy with a new ID on the tile under the pointer, or the nearest free one.
        Navigate("relay");
        int target = 3 * Columns + 3;
        hover = target;
        check(Paste(), "Ctrl+V did not paste the event.");
        var first = CurrentEvent!;
        check(cursor == initial + 1 && first.Id == "rook-copy" && first.Location == "relay" && OnMap(first) &&
            Saved(first.Steps) == Saved(rook.Steps) && first.Image == rook.Image && first.Trigger == rook.Trigger,
            $"The pasted event is wrong: {first.Id} at {first.Location}.");
        check(FreeTileNear(target) != target, "The pasted event left its tile free.");
        capture("event-paste");
        hover = target;
        Paste();
        var second = CurrentEvent!;
        check(second.Id == "rook-copy-2" && (second.X, second.Y) != (first.X, first.Y),
            $"A second paste reused {first.Id} or its tile: {second.Id} at {second.X}, {second.Y}.");
        check(Copy() && Paste() && CurrentEvent!.Id == "rook-copy-3", "Copying a copy did not number the next copy.");
        Undo(false); Undo(false); Undo(false);
        check(cursor == initial && story.Field.All(e => !e.Id.StartsWith("rook-copy")), "Undo did not remove the pasted events.");

        // A campaign map takes the copy without its custom-map location.
        Navigate("@rook");
        Copy();
        Navigate("@the-pod");
        hover = -1;
        Paste();
        var campaign = CurrentEvent!;
        check(campaign.Location == null && campaign.Map == Field!.Id && campaign.Route == null && OnMap(campaign) &&
            (EventSprites.Contains(campaign.Image) || campaign.Image == "story/departure/pod"), $"The campaign paste kept custom-map settings: {campaign.Location} {campaign.Image}.");
        Undo(false);

        // A copied step goes after the selected step of another event.
        Navigate("@rook");
        steps.SelectedIndex = 0;
        var step = Sequence[0];
        check(CopyStep() && StudioClipboard.Get(StudioClipboard.EventFormat) == null, "Copying a step did not replace the copied event.");
        Navigate("@receiver");
        int count = Sequence.Length;
        steps.SelectedIndex = 0;
        check(Paste() && Sequence.Length == count + 1 && Saved(Sequence[1]) == Saved(step) && steps.SelectedIndex == 1 && cursor == initial + 1,
            "Ctrl+V did not insert the step after the selected one.");
        capture("step-paste");
        Undo(false);
        check(Sequence.Length == count && cursor == initial, "Undo did not remove the pasted step.");
        hover = -1;
        Navigate("@rook");
    }
}
