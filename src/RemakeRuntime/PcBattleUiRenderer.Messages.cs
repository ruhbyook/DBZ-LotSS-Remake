namespace DbzLotss.RemakeRuntime;

public static partial class PcBattleUiRenderer
{
    public static byte[] ComposeSourceMessage(PcSession game, byte[] frame, int script)
    {
        var art = game.Data.BattleUi ?? throw new InvalidOperationException("Original battle messages are unavailable.");
        if (!art.MessageTiles.TryGetValue(script, out var words))
            throw new InvalidDataException("Missing converted original battle message.");
        var result = frame.ToArray();
        Rasterize(art, words, result);
        return result;
    }
    // Completed Run message13/14 cursors from the original caption owner.
    // IDA01:D1DC stamps2929/292A using elapsed clock4F, not resettable51.
    public static byte[] ComposeRunResult(PcSession game, byte[] frame, int script)
    {
        var destination = script switch
        {
            13 => 0x5E8,
            14 => 0x66C,
            _ => throw new ArgumentOutOfRangeException(nameof(script))
        };
        var result = ComposeSourceMessage(game, frame, script);
        RasterizeContinuation(game, result, destination);
        return result;
    }

    internal static void RasterizeContinuation(PcSession game, byte[] frame, int destination, long? displayClock = null)
    {
        var tiles = new ushort[1024];
        tiles[destination / 2] = (ushort)(((displayClock ?? game.State.Ticks) & 8) == 0 ? 0x2929 : 0x292A);
        Rasterize(game.Data.BattleUi!, tiles, frame);
    }
}
