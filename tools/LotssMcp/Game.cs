using System.Diagnostics;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private readonly HashSet<KeyboardKey> automationKeys = [];
    private bool automationPress;
    private int remaining, frames, samples;
    private double peakMs, totalMs;
    private long started;
    private byte[]? lastImage;
    private string? frameError;

    private object AutomationState()
    {
        var s = session.State;
        object Stats(PcFighter f) => new { f.Id, name = f.ZoneEnemy ?? (f.Kaioken is { Active: true } ? "Goku (Kaio-Ken)" : session.Data.Actor(f.Id).Name), f.Level, f.Hp, f.MaxHp, f.Ki, f.MaxKi, f.Bp, f.Experience };
        return new {
            project = content.Mod?.Id, frames, title, paused, s.TestAssisted, phase = s.Phase.ToString(),
            stage = s.Story?.Stage.ToString(), s.Map, location = s.ModLocation?.Id, s.RoomDoor,
            s.X, s.Y, s.Facing, s.Flying, dialogue = session.CurrentDialoguePage?.Text,
            choice = s.Dialogue?.Choice, selectedChoice = s.Dialogue?.SelectedChoice,
            party = s.Party.Select(Stats), s.Inventory, flags = s.StoryFlags.Order(),
            s.Hand, enemies = s.Battle?.Enemies.Select(Stats), encounter = s.Battle?.Encounter,
            activePlayer, selectedCard, selectedTarget, fieldItemsOpen, battleItemsOpen,
            slots = slots == null ? null : new { slots.Saving, slots.Cursor, slots.Confirming, slots.Accept,
                occupied = slots.Entries.Select(e => e.Occupied) },
            notice, frameError, timing = new { samples, meanMs = Math.Round(totalMs / Math.Max(1, samples), 2), peakMs = Math.Round(peakMs, 2) }
        };
    }

    private bool BeginAutomationFrame()
    {
        if (remaining > 0) { automationPress = false; started = Stopwatch.GetTimestamp(); return true; }
        while (true)
        {
            if (!Worker.Requests.TryTake(out var request, 25)) { Raylib.PollInputEvents(); continue; }
            try
            {
                switch (request.GetProperty("cmd").GetString())
                {
                    case "state": Worker.Send(AutomationState()); continue;
                    case "capture": Worker.Send(new { png = lastImage ?? throw new InvalidOperationException("Advance one frame first.") }); continue;
                    case "trial":
                        if (!StudioTest || !title) throw new InvalidOperationException("Trial requires a new Studio playtest.");
                        StartTrial(request.GetProperty("trial").Deserialize<PcModTrial>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!);
                        Worker.Send(new { started = true });
                        continue;
                    case "step":
                        int count = request.GetProperty("frames").GetInt32();
                        if (count is < 1 or > 600) throw new ArgumentException("Expected 1-600 frames.");
                        automationKeys.Clear();
                        foreach (var k in request.GetProperty("keys").EnumerateArray())
                        {
                            if (!Enum.TryParse<KeyboardKey>(k.GetString(), true, out var key) || !Enum.IsDefined(key))
                                throw new ArgumentException("Unknown key.");
                            automationKeys.Add(key);
                        }
                        // Refresh the frame clock after waiting for the client.
                        for (int i = 0; i < 2; i++)
                        {
                            Raylib.BeginDrawing();
                            Raylib.EndDrawing();
                        }
                        automationPress = true;
                        remaining = count;
                        samples = 0;
                        peakMs = totalMs = 0;
                        frameError = null;
                        started = Stopwatch.GetTimestamp();
                        return true;
                    default: throw new ArgumentException("Unknown game command.");
                }
            }
            catch (Exception e) { Worker.Fail(e); }
        }
    }

    private unsafe void CaptureAutomationFrame()
    {
        // Time CPU update and drawing, excluding PNG readback, client and frame limiter.
        double elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        totalMs += elapsed;
        peakMs = Math.Max(peakMs, elapsed);
        samples++;
        if (remaining != 1) return;
        Rlgl.DrawRenderBatchActive();
        var image = Raylib.LoadImageFromScreen();
        try
        {
            int length;
            fixed (byte* type = ".png\0"u8)
            {
                var png = Raylib.ExportImageToMemory(image, (sbyte*)type, &length);
                if (png == null) throw new IOException("Game frame capture failed.");
                try { lastImage = new ReadOnlySpan<byte>(png, length).ToArray(); }
                finally { Raylib.MemFree(png); }
            }
        }
        finally { Raylib.UnloadImage(image); }
    }

    private void FinishAutomationFrame()
    {
        frames++;
        if (--remaining == 0) Worker.Send(AutomationState());
    }
}
