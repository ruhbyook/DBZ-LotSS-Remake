namespace DbzLotss.RemakeCore.Battle;

public sealed class RoundMenuState
{
    public byte StyleSeed { get; set; } // $0051 at the card-generation boundary; caller owns its timing.
    public byte StoryFlags { get; set; } // $01D6
    public byte SelectionFlags { get; set; } // $0C42
    public byte RoundFlags { get; set; } // $0C41
    public byte RoundCounter { get; set; } // $0C40
    public byte AssignedCardCount { get; set; } // $0C3A
    public byte QueuedPlayerCount { get; set; } // $074B
    public byte MenuState { get; set; } // $0C38
    public byte PlayerActionGate { get; set; } // $0D81
    public ushort AnimationRequest { get; set; } // $0726
    public byte RefillMode { get; set; } // $0C3E
    public byte MessageState { get; set; } // $0D5F
    public byte DisplayKey { get; set; } // $7E4800
    public byte[] MenuScratch { get; } = new byte[128]; // $1100..$117F
}

/// <summary>The command-menu reentry at $00:91BD, not the battle-end reset.</summary>
public static class RoundMenuReset
{
    public static void Apply(IReadOnlyList<BattleRecord> players, IReadOnlyList<BattleRecord> enemies, RoundMenuState state)
    {
        ArgumentNullException.ThrowIfNull(players);
        ArgumentNullException.ThrowIfNull(enemies);
        ArgumentNullException.ThrowIfNull(state);
        if (players.Count > 9 || enemies.Count > 5 || players.Any(p => p is null) || enemies.Any(e => e is null))
            throw new ArgumentException("Invalid original battle roster.");
        state.DisplayKey = (state.StoryFlags & 0x40) != 0 ? (byte)0x4E :
            (state.SelectionFlags & 0xC0) == 0x40 ? (byte)0x38 : (byte)0x22;
        var counter = unchecked((byte)(state.RoundCounter + 1));
        state.RoundCounter = (counter & 0x80) != 0 ? (byte)0x80 : counter;
        state.AssignedCardCount = state.QueuedPlayerCount = state.MenuState = state.PlayerActionGate = 0;
        state.AnimationRequest = 0;
        state.RoundFlags &= 0x7F;
        foreach (var player in players)
        {
            if (player.SlotFlags < 0xC0) continue;
            if (player.OriginalRosterIndex == 0 && (state.SelectionFlags & 0x20) != 0)
                state.QueuedPlayerCount++;
            else
            {
                if (player.OriginalRosterIndex == 0) state.SelectionFlags &= 0x5F;
                player.Control = 0;
            }
            player.SlotFlags &= 0xEF;
        }
        foreach (var enemy in enemies)
        {
            enemy.Control = 0;
            enemy.CardAttack = 0;
        }
        Array.Clear(state.MenuScratch);
    }
}
