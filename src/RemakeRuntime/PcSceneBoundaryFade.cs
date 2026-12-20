namespace DbzLotss.RemakeRuntime;

// Native presentation counterpart of OriginalFrameServices.ExecuteScreenFade.
// Scene dispatch and gameplay remain owned by the caller.
public sealed class PcSceneBoundaryFade
{
    public byte Command { get; private set; }
    public byte Phase { get; private set; }
    public byte Delay { get; private set; }
    public byte Brightness { get; private set; }
    public int MosaicSize => (Command & 32) != 0 ? 16 - Brightness : 1;
    public bool Completed => Command == 0;

    public PcSceneBoundaryFade(byte command, byte brightness)
    {
        if (command is not (0xA1 or 0x81 or 0x41 or 0x61) || brightness > 15)
            throw new ArgumentOutOfRangeException(nameof(command));
        Command = command;
        Brightness = brightness;
    }

    public void Advance()
    {
        if (Completed) return;
        switch (Phase)
        {
            case 0:
                Delay = (byte)(Command & 31);
                Phase = Command < 128 ? (byte)1 : (byte)2;
                break;
            case 1:
                Delay = unchecked((byte)(Delay - 1));
                if (Delay != 0) break;
                Brightness++;
                Delay = (byte)(Command & 31);
                if (Brightness >= 15) { Phase = 3; Delay = 16; }
                break;
            case 2:
                Delay = unchecked((byte)(Delay - 1));
                if (Delay != 0) break;
                Brightness--;
                Delay = (byte)(Command & 31);
                if (Brightness == 0) { Phase = 3; Delay = 16; }
                break;
            case 3:
                Delay = unchecked((byte)(Delay - 1));
                if (Delay < 128) break;
                Command = Phase = Delay = 0;
                break;
        }
    }

    public byte[] Render(ReadOnlySpan<byte> picture, int width = 256)
    {
        if (width <= 0 || picture.Length == 0 || picture.Length % (width * 4) != 0)
            throw new ArgumentException("Invalid scene transition surface.", nameof(picture));
        var height = picture.Length / (width * 4);
        var result = new byte[picture.Length];
        var size = MosaicSize;
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var source = ((y - y % size) * width + x - x % size) * 4;
            var target = (y * width + x) * 4;
            for (var channel = 0; channel < 3; channel++)
                result[target + channel] = (byte)(picture[source + channel] * Brightness / 15);
            result[target + 3] = picture[source + 3];
        }
        return result;
    }
}
