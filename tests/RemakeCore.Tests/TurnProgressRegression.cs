using DbzLotss.RemakeCore.Battle;

internal static class TurnProgressRegression
{
    public static void ProfilesAndGates()
    {
        byte[] table = [0x70,0x70,0x70,0x70, 0x70,0x70,0x70,0x70, 0x70,0x40,0x70,0x40,
            0x40,0x40,0x40,0x40, 0x70,0x40,0x30,0x30, 0x70,0x70,0x40,0x40];
        var actor = new BattleRecord();
        for (byte profile = 0; profile < 6; profile++)
            for (byte roll = 0; roll < 4; roll++)
                Equal(table[profile * 4 + roll], TurnProgression.ResolveDelta(actor, true, 0, 0, 0, roll, profile, table));
        actor.StatusCounter = 0x81;
        Equal(0x70, TurnProgression.ResolveDelta(actor, true, 0, 0, 0, 2, 4, table));
        actor.StatusCounter = 0;
        foreach (byte guard in new byte[] { 1, 4, 8 })
            Equal(0x70, TurnProgression.ResolveDelta(actor, true, guard, 0, 0, 2, 4, table));
        actor.CardId = 15;
        Equal(0x40, TurnProgression.ResolveDelta(actor, true, 0, 0, 0, 0, 1, table));
        Equal(0x70, TurnProgression.ResolveDelta(actor, true, 0, 0, 0x81, 0, 1, table));
        Equal(0x70, TurnProgression.ResolveDelta(actor, false, 0, 0, 0, 0, 1, table));
        actor.CardId = 9;
        Equal(0x30, TurnProgression.ResolveDelta(actor, true, 0, 0x11, 0, 0, 1, table));
        Equal(0x70, TurnProgression.ResolveDelta(actor, true, 0, 0x10, 0, 0, 1, table));
        actor.Control = 0x88;
        var result = TurnProgression.Apply(actor, 0x30);
        Equal(0xB8, result.CurrentControl);
        if (!result.NeedsCardRefresh) throw new Exception("Lost remaining action.");
        result = TurnProgression.Apply(actor, 0x70);
        Equal(0xF8, actor.Control);
        if (result.NeedsCardRefresh) throw new Exception("Terminal actor still requests cards.");
    }

    private static void Equal(int expected, int actual)
    {
        if (expected != actual) throw new Exception($"Expected {expected}, actual {actual}.");
    }
}
