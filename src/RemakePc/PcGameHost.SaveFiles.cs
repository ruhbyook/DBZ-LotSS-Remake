using System;
using System.IO;
using System.Security;
using System.Text.Json;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private readonly PcPlayerSaveStore playerSaves = new(saveDirectory ?? PcPlayerSaveStore.DefaultDirectory);
    private DateTime saveConfirmationUntil;
    private string SaveButtonLabel => DateTime.UtcNow < saveConfirmationUntil ? "Saved" : "Save";
    // The same confirmation is composited inside the game viewport, including
    // the native menu and fullscreen where the top-bar label may not be visible.
    private byte[] ComposeSaveFeedback(byte[] pixels, DateTime? now = null) =>
        (now ?? DateTime.UtcNow) < saveConfirmationUntil
            ? PcFieldMenuRenderer.ComposeSaveConfirmation(session, pixels) : pixels;
    private static bool RecoverableSaveFileError(Exception error) => PcPlayerSaveStore.Recoverable(error);
    private void SaveToFile(string path)
    {
        PcAudioPlaybackState? playback;
        lock (soundGate) playback = battleSound?.CapturePlayback(session);
        PcSaveFiles.Write(session, path, playback, null, CaptureBattlePlanning());
    }

    private void InstallLoadedSession(PcSession loaded)
    {
        var planning = loaded.TakeLoadedBattlePlanning();
        planning?.Validate(loaded);
        restartPoint=null; inspecting=false;
        session = loaded; title = false; paused = false; saveConfirmationUntil = default;
        ResetAudio(); ResetOrders();
        RestoreBattlePlanning(planning);
        lock (soundGate)
        {
            sound?.SetMusic(PcAudioCues.ForSession(session));
            battleSound?.Synchronize(session);
            if (session.State.AudioPlayback is { } playback && battleSound is not null)
            {
                try { battleSound.RestorePlayback(session, playback); }
                catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException)
                { ResetAudioPlayback(); }
            }
            session.State.AudioPlayback = null;
        }
    }

    private void Save(int slot = 1)
    {
        if (title) { notice = "Start or load a game before saving."; return; }
        controllerInput.Suspend(); debt = battleClockDebt = 0;
        try
        {
            PcAudioPlaybackState? playback;
            lock (soundGate) playback = battleSound?.CapturePlayback(session);
            playerSaves.Slot(slot).Write(session, playback, CaptureBattlePlanning());
            lastSlot = slot;
            notice = "Game saved.";
            saveConfirmationUntil = DateTime.UtcNow.AddSeconds(3);
        }
        catch (Exception error) when (RecoverableSaveFileError(error))
        {
            paused = true; saveConfirmationUntil = default;
            notice = "Save failed. Your previous save is unchanged. Retry Save, or Shift+F5 to save a copy.";
        }
        finally { debt = battleClockDebt = 0; controllerInput.Suspend(); }
    }

    private unsafe void ExportSave()
    {
        if (title) return;
        controllerInput.Suspend(); debt = battleClockDebt = 0;
        try
        {
            using var dialog = new SaveFileDialog { Filter = "PC game save|*.pcsave.json", FileName = "lotss.pcsave.json" };
            if (dialog.ShowDialog(new WindowOwner((IntPtr)Raylib.GetWindowHandle())) != DialogResult.OK) return;
            SaveToFile(dialog.FileName); notice = "Save copy created.";
            saveConfirmationUntil = DateTime.UtcNow.AddSeconds(3);
        }
        catch (Exception error) when (RecoverableSaveFileError(error))
        { paused = true; notice = "Could not save a copy. Your game is still open. Try another location with Shift+F5."; }
        finally { debt = battleClockDebt = 0; controllerInput.Suspend(); }
    }

    private void LoadManagedSave(int slot = 1)
    {
        controllerInput.Suspend(); debt = battleClockDebt = 0;
        try
        {
            var loaded = playerSaves.Slot(slot).Read(content, out var previous);
            InstallLoadedSession(loaded);
            lastSlot = slot;
            paused = previous;
            notice = previous ? "Loaded the previous save; the latest save was unavailable." : "Game loaded.";
        }
        catch (Exception error) when (RecoverableSaveFileError(error))
        { paused = true; notice = "Load failed. Your current game is unchanged. Shift+F9: open another save."; }
        finally { debt = battleClockDebt = 0; controllerInput.Suspend(); }
    }

    private unsafe void Load(bool import = false)
    {
        if (!import) { OpenSlots(saving: false); return; }
        controllerInput.Suspend();debt=battleClockDebt=0;
        try
        {
            using var dialog=new OpenFileDialog{Filter="Game saves|*.json;*.srm;*.sav;*.sram|PC game saves|*.json|Original cartridge saves|*.srm;*.sav;*.sram"};
            if(dialog.ShowDialog(new WindowOwner((IntPtr)Raylib.GetWindowHandle()))!=DialogResult.OK)return;
            // Construct/validate the whole successor before replacing the
            // live session. A failed load leaves it and UI drafts available.
            PcSession loaded;
            var extension=Path.GetExtension(dialog.FileName);
            if(extension.Equals(".srm",StringComparison.OrdinalIgnoreCase)||extension.Equals(".sav",StringComparison.OrdinalIgnoreCase)||extension.Equals(".sram",StringComparison.OrdinalIgnoreCase))
            {
                var image=PcCartridgeSlots.Decode(File.ReadAllBytes(dialog.FileName));
                using var slots=new PcCartridgeLoadDialog(content,image);
                if(slots.ShowDialog(new WindowOwner((IntPtr)Raylib.GetWindowHandle()))!=DialogResult.OK||slots.SelectedSession is null)return;
                loaded=slots.SelectedSession;
            }
            else loaded=PcSaveFiles.Read(content,dialog.FileName);
            InstallLoadedSession(loaded);
            notice="Game loaded.";
        }
        catch(Exception error)when(RecoverableSaveFileError(error))
        {paused=true;notice="Load failed. Your current game is unchanged. Choose another save (Load/F9).";}
        finally{debt=battleClockDebt=0;controllerInput.Suspend();}
    }
}
