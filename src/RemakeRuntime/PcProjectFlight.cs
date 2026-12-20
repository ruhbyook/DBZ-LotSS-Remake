namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // Custom field art is anchored at the leader. The native transition
    // already supplies the full vertical displacement, including on landing.
    private int ProjectLift => State.FieldFlight?.Transition.Offset ??
        (State.Flying ? 24 - (int)((State.Ticks >> 3) & 1) : 0);

    private bool ProjectGliding => State.Flying && !FieldFlightActive &&
        !(State.FlightMotion?.Stopped ?? State.LastMovedTick != State.Ticks);

    private static void FlightPixel(byte[] pixels,int width,int height,int x,int y,int rgb,byte[]? priority)
    {
        if ((uint)x >= width || (uint)y >= height) return;
        int at = y * width + x;
        if (priority != null) priority[at] = 12;
        pixels[at*4] = (byte)(rgb >> 16);
        pixels[at*4+1] = (byte)(rgb >> 8);
        pixels[at*4+2] = (byte)rgb;
        pixels[at*4+3] = 255;
    }

    private static void DrawFlightShadow(byte[] pixels, int width, int height, int x, int y, byte[]? priority = null)
    {
        for (int row = -2; row <= 2; row++)
        {
            int radius = 8 - row * row;
            for (int i = -radius; i <= radius; i++)
                FlightPixel(pixels,width,height,x+i,y+row+4,0x292439,priority);
        }
    }

    private void DrawFlightWake(byte[] pixels, int width, int height, int x, int y, byte[]? priority = null)
    {
        if (!ProjectGliding) return;
        bool fast = State.FlightMotion?.Turbo ?? State.FastFlightTick == State.Ticks;
        var (dx, dy) = State.Facing switch { 0 => (0,1), 1 => (0,-1), 2 => (-1,0), _ => (1,0) };
        // Offset the two sides in time. Keep every streak behind the pose.
        int phase = (int)(State.Ticks & 7);
        for (int side = -1; side <= 1; side += 2)
        {
            int step = (phase + (side < 0 ? 4 : 0)) & 7;
            int start = 6 + step;
            for (int i = 0; i < (fast ? 15 : 5); i++)
            {
                int offset = side * (fast ? 10 : 8);
                FlightPixel(pixels,width,height,x-dx*(start+i)+dy*offset,y-dy*(start+i)+dx*offset,
                    i < (fast ? 9 : 3) ? 0xfffbee : 0xbfeaff,priority);
            }
            if (!fast) continue;
            for (int i = 0; i < 10; i++)
                FlightPixel(pixels,width,height,x-dx*(16+step+i)+dy*side*4,y-dy*(16+step+i)+dx*side*4,
                    0xfffbee,priority);
        }
    }
}
