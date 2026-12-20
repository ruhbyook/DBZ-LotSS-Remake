using DbzLotss.RemakeRuntime;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private byte pendingFlightDirections;
    private bool pendingFlightStop;
    private bool pendingFlightFast;
    private bool pendingFlightSlow;
    private bool pendingFlightToggle;

    private byte FieldDirectionButtons(bool pressed)
    {
        bool Read(KeyboardKey key) => pressed ? FieldDirectionPressed(key) : Held(key);
        return (byte)((Read(KeyboardKey.Right) || Read(KeyboardKey.D) ? 1 : 0) |
            (Read(KeyboardKey.Left) || Read(KeyboardKey.A) ? 2 : 0) |
            (Read(KeyboardKey.Down) || Read(KeyboardKey.S) ? 4 : 0) |
            (Read(KeyboardKey.Up) || Read(KeyboardKey.W) ? 8 : 0));
    }

    private bool FieldDirectionPressed(KeyboardKey key)
    {
        if (KeyboardPressed(key)) return true;
        var button = key switch
        {
            KeyboardKey.Right => PcControllerButton.Right,
            KeyboardKey.Left => PcControllerButton.Left,
            KeyboardKey.Down => PcControllerButton.Down,
            KeyboardKey.Up => PcControllerButton.Up,
            _ => PcControllerButton.None
        };
        // Flight direction uses a physical edge, without menu-key repeat.
        return button != PcControllerButton.None && (controllerInput.Pressed & button) != 0;
    }

    private bool TickFieldMovementFromInput(byte heldDirections, byte pressedDirections,
        bool fastFlight, bool stopFlight, bool slowFlight = false, bool toggleFlight = false)
    {
        if (session.FieldCommandMenuActive || OriginalFieldMenuActive) return false;
        if (toggleFlight && session.State.Flying)
        {
            var turbo = session.State.FlightMotion?.Turbo ?? session.State.FastFlightTick == session.State.Ticks;
            fastFlight = !turbo && !slowFlight;
            slowFlight |= turbo;
        }
        return session.MoveFromFieldInput(session.State.Flying ? pressedDirections : heldDirections,
            fastFlight, stopFlight, slowFlight);
    }

    private void ClearPendingFieldMovement()
    {
        pendingFlightDirections = 0;
        pendingFlightStop = false;
        pendingFlightFast = false;
        pendingFlightSlow = false;
        pendingFlightToggle = false;
    }
}
