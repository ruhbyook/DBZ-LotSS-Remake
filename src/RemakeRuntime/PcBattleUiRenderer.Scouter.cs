namespace DbzLotss.RemakeRuntime;

public static partial class PcBattleUiRenderer
{
    private static (int X, int Y) ScouterScroll(PcSession game)
    {
        var scan = game.State.Battle!.ScouterScan!;
        var art = game.Data.BattleUi!.Scouter!;
        var target = scan.Targets.Count > 0 ? scan.Targets[scan.Cursor] :
            game.State.Battle.Enemies.Where(enemy => enemy.Hp > 0 && !enemy.Unavailable && enemy.BattlePresent)
                .OrderBy(enemy => enemy.FormationSlot).Select(enemy =>
                    new PcScouterTarget(enemy.FormationSlot, enemy.Id, enemy.Bp)).FirstOrDefault();
        if (target is null) return (0, 0);
        var table = target.Slot >= 3 ? art.SmallScroll : art.MainScroll;
        if (!table.TryGetValue(target.Identity, out var value))
            throw new InvalidDataException("Missing source Scouter scroll row.");
        return (unchecked((sbyte)value), unchecked((sbyte)(value >> 8)));
    }

    // 01:F455 selects subtractive colour math on BG2. Planning BG3/OAM
    // actors and the original message layer are composed afterwards.
    private static void TintScouterBackground(byte[] pixels)
    {
        int[] fixedColor = [18, 14, 29];
        for (var y = 0; y < 175; y++)
        for (var x = 0; x < Width; x++)
        for (var channel = 0; channel < 3; channel++)
        {
            var at = (y * Width + x) * 4 + channel;
            var value = Math.Max(0, (pixels[at] >> 3) - fixedColor[channel]);
            pixels[at] = (byte)(value << 3 | value >> 2);
        }
        // The source's lower band belongs to the message display.
        pixels.AsSpan(175 * Width * 4).Clear();
        for (var at = 175 * Width * 4 + 3; at < pixels.Length; at += 4) pixels[at] = 255;
    }

    private static void ApplyScouter(PcSession game, ushort[] tiles, byte[] pixels)
    {
        var scan = game.State.Battle!.ScouterScan!;
        var art = game.Data.BattleUi!.Scouter!;
        if (scan.Phase == PcScouterPhase.Broken)
        {
            // E83A selects the message-only display and white backdrop.
            // Existing native Broken confirmation/timing is retained.
            Array.Fill(pixels, (byte)255);
            art.Broken.CopyTo(tiles, 0);
            return;
        }
        art.Analyzing.CopyTo(tiles, 0);
        if (scan.Targets.Count == 0) return;
        var target = scan.Targets[scan.Cursor];
        if (!game.Data.BattleUi.PlanningPositions.TryGetValue(target.Identity, out var positions))
            throw new InvalidDataException("Missing Scouter target planning position.");
        var x = positions[target.Slot * 2];
        var y = positions[target.Slot * 2 + 1];
        // 01:FC00 and E716 use the physical record's unscrolled position.
        var anchor = ((y & 248) * 8 + ((((x + 4) & 255) >> 2) & 254) - 0xC6 +
            (target.Slot >= 3 ? 2 : 0)) & 65535;
        var phase = (game.FrameCounter & 12) >> 2;
        Stamp(art.Markers[0x3A], anchor);
        Stamp(art.Markers[0x3C], anchor - 0x78);
        if (phase != 0) Stamp(art.Markers[0x3B], anchor);
        Write(anchor - 0x140, 0x3133);
        Write(anchor - 0x13E, 0x3134);
        var number = scan.Reading.ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
        if (number.Length != 6) throw new InvalidDataException("Scouter counter exceeds its source six-digit display.");
        for (var index = 0; index < 6; index++)
            Write(anchor - 0x100 + index * 2, (ushort)(0x3135 + number[index] - '0'));
        for (var column = 0; column < 3; column++)
            Write(anchor + 0x180 + column * 2, art.BarPatterns[phase * 3 + column]);

        void Stamp(PcScouterTile[] source, int destination)
        {
            foreach (var tile in source) Write(destination + tile.Offset, tile.Word);
        }
        void Write(int destination, ushort word)
        {
            if ((uint)destination < 2048 && (destination & 1) == 0) tiles[destination / 2] = word;
        }
    }
}
