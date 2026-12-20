using DbzLotss.RemakeCore.Battle;

internal static class RoundResetRegression
{
    public static void Reset()
    {
        var player = new BattleRecord { SlotFlags = 0xD8, OriginalRosterIndex = 0, Control = 0xF8,
            CurrentHp = 73, CurrentKi = 6, StatusCounter = 0x82, ActionId = 4, ActionCursor = 2, CardAttack = 8 };
        var nonparticipant = new BattleRecord { SlotFlags = 0x40, OriginalRosterIndex = 2, Control = 0xF0 };
        var enemy = new BattleRecord { SlotFlags = 0x40, Control = 0xF8, StatusCounter = 0x81,
            CurrentHp = 6, CurrentKi = 3, CardAttack = 4, CardDefense = 2, Mode = 3 };
        var state = new RoundMenuState { RoundFlags = 0xFF, RoundCounter = 0x7F, SelectionFlags = 0xC0,
            AnimationRequest = 0xFFFF, AssignedCardCount = 2, QueuedPlayerCount = 3, MenuState = 9, PlayerActionGate = 0x80 };
        Array.Fill(state.MenuScratch, (byte)0xFF);
        RoundMenuReset.Apply([player, nonparticipant], [enemy], state);
        Equal(0, player.Control); Equal(0xC8, player.SlotFlags);
        Equal(73, player.CurrentHp); Equal(6, player.CurrentKi); Equal(0x82, player.StatusCounter);
        Equal(4, player.ActionId); Equal(2, player.ActionCursor); Equal(8, player.CardAttack);
        Equal(0xF0, nonparticipant.Control);
        Equal(0, enemy.Control); Equal(0, enemy.CardAttack); Equal(2, enemy.CardDefense); Equal(3, enemy.Mode);
        Equal(6, enemy.CurrentHp); Equal(3, enemy.CurrentKi); Equal(0x81, enemy.StatusCounter);
        Equal(0x80, state.RoundCounter); Equal(0x7F, state.RoundFlags); Equal(0x40, state.SelectionFlags);
        Equal(0x22, state.DisplayKey); Equal(0, state.AnimationRequest); Equal(0, state.QueuedPlayerCount);
        if (state.MenuScratch.Any(value => value != 0)) throw new Exception("Menu scratch was not cleared.");

        player.Control = 0xA5;
        player.SlotFlags = 0xD8;
        state.SelectionFlags = 0x60;
        RoundMenuReset.Apply([player], [enemy], state);
        Equal(0xA5, player.Control); Equal(1, state.QueuedPlayerCount); Equal(0xC8, player.SlotFlags);
        Equal(0x38, state.DisplayKey); Equal(0x80, state.RoundCounter);
        state.RoundCounter = 0xFF;
        state.StoryFlags = 0x40;
        RoundMenuReset.Apply([player], [], state);
        Equal(0, state.RoundCounter); Equal(0x4E, state.DisplayKey);
    }

    private static void Equal(int expected, int actual)
    {
        if (expected != actual) throw new Exception($"Expected {expected}, actual {actual}.");
    }
}
