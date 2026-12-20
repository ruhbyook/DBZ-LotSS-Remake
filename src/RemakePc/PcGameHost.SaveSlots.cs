using DbzLotss.RemakeRuntime;
using Raylib_cs;
using System.Globalization;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private sealed record SlotInfo(PcSlotRow Row, bool Occupied, DateTime Modified);
    private sealed class SlotMenu(bool saving, SlotInfo[] entries, int cursor)
    {
        internal readonly bool Saving = saving;
        internal readonly SlotInfo[] Entries = entries;
        internal int Cursor = cursor;
        internal bool Confirming, Accept;
        internal PcPlayerSaveStore? Campaign;
        internal bool ShowEndings;
        internal byte[]? Picture;
    }

    private SlotMenu? slots;
    private int? lastSlot;

    private SlotInfo InspectSlot(int number, PcPlayerSaveStore? endings = null)
    {
        var store = (endings ?? playerSaves).Slot(number);
        if (!store.HasSave) return new(new("Empty", "", ""), false, default);
        try
        {
            var saved = store.Read(content, out var backup);
            if (endings != null && !saved.CanContinueAfterNamek)
                return new(new("No END card", "", ""), true, default);
            var modified = File.GetLastWriteTimeUtc(backup ? store.PreviousPath : store.LatestPath);
            var leader = saved.State.Party.FirstOrDefault();
            var name = leader is null ? "" : saved.FighterLabel(leader);
            if (name.Length > 10) name = name[..10];
            string summary = leader is null ? "Saved game" : $"{name} Lv {leader.Level}";
            string status = backup ? "Backup" : endings != null ? "END" : saved.State.Phase == PcPhase.TrainingTimeout
                ? "Training" : saved.State.Phase.ToString();
            return new(new(summary, modified.ToLocalTime().ToString("yyyy-MM-dd HH'h'mm", CultureInfo.InvariantCulture), status), true, modified);
        }
        catch (Exception error) when (RecoverableSaveFileError(error))
        {
            return new(new(endings == null ? "Unreadable" : "No END card", "", ""), true, default);
        }
    }

    private void OpenSlots(bool saving)
    {
        if (saving && title) return;
        var campaign = !saving && content.Mod is {} mod && content.ModStory?.Events.ContainsKey(PcModStoryBook.Ending) == true
            ? playerSaves.CampaignFor(mod.Id) : null;
        slots = SlotPage(saving, campaign, false);
        saveConfirmationUntil = default;
        SuspendForSlots();
    }

    private SlotMenu SlotPage(bool saving, PcPlayerSaveStore? campaign, bool showEndings)
    {
        var entries = Enumerable.Range(1, PcPlayerSaveStore.SlotCount)
            .Select(i => InspectSlot(i, showEndings ? campaign : null)).ToArray();
        int cursor = !showEndings && lastSlot is int current ? current - 1 : Array.IndexOf(entries, entries.MaxBy(e => e.Modified));
        return new(saving, entries, cursor) { Campaign = campaign, ShowEndings = showEndings };
    }

    private void LoadEnding(PcPlayerSaveStore campaign, int number)
    {
        // Import a completed original slot into the live mod session. Saving
        // always uses playerSaves. Never rotate or overwrite the source slot.
        try
        {
            var loaded = campaign.Slot(number).Read(content, out _);
            if (!loaded.CanContinueAfterNamek) throw new InvalidDataException("This slot has no END card.");
            loaded.ContinueAfterNamek();
            loaded.State.AudioPlayback = null;
            InstallLoadedSession(loaded);
            lastSlot = null;
            notice = "Continued from Namek. Your campaign save is unchanged.";
        }
        catch (Exception error) when (RecoverableSaveFileError(error))
        {
            notice = "Could not continue from this slot. Save on the END card in the original campaign.";
            paused = !title;
        }
        finally { SuspendForSlots(); }
    }

    private void SuspendForSlots()
    {
        controllerInput.Suspend();
        debt = battleClockDebt = 0;
    }

    private void HandleSlots(PcFieldMenuInput input)
    {
        var menu = slots!;
        menu.Picture = null;
        if (input.Cancel)
        {
            if (menu.Confirming) menu.Confirming = false;
            else { slots = null; SuspendForSlots(); }
            return;
        }
        int number = menu.Cursor + 1;
        if (menu.Confirming)
        {
            if (input.Left || input.Right || input.Up || input.Down) menu.Accept = !menu.Accept;
            if (!input.Confirm) return;
            if (!menu.Accept) { menu.Confirming = false; return; }
        }
        else
        {
            if (menu.Campaign != null && (input.Left || input.Right))
            {
                slots = SlotPage(false, menu.Campaign, !menu.ShowEndings);
                return;
            }
            if (input.Up || input.Down)
            {
                int count = menu.Entries.Length;
                menu.Cursor = (menu.Cursor + (input.Up ? -1 : 1) + count) % count;
                return;
            }
            if (!input.Confirm) return;
            var entry = menu.Entries[menu.Cursor];
            if (!menu.Saving && entry.Modified == default) return;
            if (menu.Saving ? entry.Occupied || playerSaves.Slot(number).HasSave : !title)
            {
                menu.Confirming = true;
                menu.Accept = false;
                return;
            }
        }
        slots = null;
        if (menu.Saving) Save(number);
        else if (menu.ShowEndings && menu.Campaign != null) LoadEnding(menu.Campaign, number);
        else LoadManagedSave(number);
    }

    private void UpdateSlots()
    {
        SampleController();
#if !LOTSS_MCP
        if (!Raylib.IsWindowFocused()) return;
#endif
        var menu = slots!;
        if (!menu.Confirming && (Raylib.IsKeyDown(KeyboardKey.LeftShift) || Raylib.IsKeyDown(KeyboardKey.RightShift))
            && Key(menu.Saving ? KeyboardKey.F5 : KeyboardKey.F9))
        {
            slots = null;
            if (menu.Saving) ExportSave(); else Load(import: true);
            return;
        }
        if (Raylib.IsMouseButtonPressed(MouseButton.Left))
        {
            var mouse = ui.ToLogical(Raylib.GetMousePosition());
            var tile = PcDisplay.SlotTile(GamePicture(239), mouse);
            float x = tile.X, y = tile.Y;
            if (!PcDisplay.Fullscreen && mouse.X >= 1080 && mouse.X < 1200 && mouse.Y >= 24 && mouse.Y < 64)
            { HandleSlots(new(Cancel: true)); return; }
            if (x < 1 || x >= 31) return;
            if (menu.Confirming)
            {
                if (y < 26.75f || y >= 28.5f || x < 6 || x >= 26) return;
                menu.Accept = x >= 16;
            }
            else
            {
                if (menu.Campaign != null && (y is >= 1 and < 4 || y is >= 26 and < 29))
                { HandleSlots(new(Right: true)); return; }
                if (y < PcFieldMenuRenderer.SlotListTop || y >= PcFieldMenuRenderer.SlotPromptTop) return;
                menu.Cursor = ((int)y - PcFieldMenuRenderer.SlotListTop) / PcFieldMenuRenderer.SlotRowHeight;
            }
            HandleSlots(new(Confirm: true));
            return;
        }
        var input = new PcFieldMenuInput(
            Up: Key(KeyboardKey.Up) || Key(KeyboardKey.W), Down: Key(KeyboardKey.Down) || Key(KeyboardKey.S),
            Left: Key(KeyboardKey.Left) || Key(KeyboardKey.A), Right: Key(KeyboardKey.Right) || Key(KeyboardKey.D),
            Confirm: Key(KeyboardKey.H) || Key(KeyboardKey.Enter),
            Cancel: Key(KeyboardKey.G) || Key(KeyboardKey.Escape) || Raylib.IsMouseButtonPressed(MouseButton.Right));
        if (input != default) HandleSlots(input);
    }

    private byte[] SlotPicture()
    {
        var menu = slots!;
        var current = menu.Entries[menu.Cursor];
        var hint = menu.Saving ? "Choose a save slot." :
            menu.ShowEndings ? current.Modified != default ? "Continue after Namek." : "Save at the END card." :
            current.Modified != default ? "Choose a game to load."
            : current.Occupied ? "Cannot read this save." : "This slot is empty.";
        return menu.Picture ??= PcFieldMenuRenderer.RenderSlots(session, menu.Entries.Select(e => e.Row).ToArray(),
            menu.Cursor, menu.Saving, menu.Confirming, menu.Accept, hint,
            menu.Campaign == null ? null : menu.ShowEndings);
    }

    private void DrawSlots()
    {
        if (PcDisplay.Fullscreen) { DrawGameScreen(SlotPicture()); return; }
        Text(content.Mod?.Name ?? "Campaign", 30, 22, 24, Accent);
        Text("Arrows to choose    Enter to confirm    Esc to go back", 30, 57, 16);
        Button("Back", 1080, 24, 120);
        DrawGameScreen(SlotPicture());
    }
}
