namespace DbzLotss.RemakeCore.Battle;

/// <summary>
/// Asset-free battle record model based on the verified $0Bxx/$0Exx record fields.
/// Field names describe remake intent; comments preserve the original offsets.
/// </summary>
public sealed class BattleRecord
{
    public byte SlotFlags { get; set; } // +$00

    public byte CardId { get; set; } // +$01

    public byte Level { get; set; } // +$02

    public byte QueuedCardId { get; set; } // +$20

    public byte ActorPoseState { get; set; } // +$21

    public byte PreviousCardId { get; set; } // +$3F

    public int CurrentHp { get; set; } // +$03..+$04

    public int CurrentKi { get; set; } // +$05

    public int MaxKi { get; set; }

    public int Attack { get; set; }

    public int Defense { get; set; }

    public int Speed { get; set; }

    public long BaseBattlePower { get; set; } // +$07..+$09

    public long EffectiveBattlePower { get; set; } // base BP plus card/favorite modifiers

    public int MaxHp { get; set; } // +$0A

    public int DefenseScale { get; set; } // +$17

    public byte PriorityValue { get; set; } // +$0E battler Rage stat / priority tiebreak

    public byte ActionId { get; set; } // +$12

    public byte ActionCursor { get; set; } // +$13

    public byte CardAttack { get; set; } // +$14

    public byte CardDefense { get; set; } // +$15

    public byte Mode { get; set; } // +$16

    public byte Control { get; set; } // +$18

    public byte StatusCounter { get; set; } // +$19

    public byte OriginalStatusGate { get; set; } // $152D indexed status-counter gate

    public byte FavoriteCardStyle { get; set; } // +$1B

    public byte OriginalRosterIndex { get; set; } // +$1C, persistent identity used by command-menu gates

    public byte ActionMetadata { get; set; } // +$1D

    public byte ActionScale { get; set; } // +$1E

    public byte CardLinkedActionScale { get; set; } // card-linked side-data source for $14C2 bit1/bit3

    public byte CurrentEffectId { get; set; }

    public Dictionary<string, int> Statuses { get; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> Flags { get; } = new(StringComparer.OrdinalIgnoreCase);

    public bool IsPlayerPriorityPresent => BattleRecordFlags.HasPlayerPriorityPresence(SlotFlags);

    public bool IsOpponentPriorityPresent => BattleRecordFlags.HasPresent(SlotFlags);

    public bool ControlIsNegative => (Control & 0x80) != 0;

    public bool HasTerminalControl70 => (Control & 0x70) == 0x70;

    public bool HasStagedF0Marker => Control >= 0xF0;

    public bool HasStatusSkip => (StatusCounter & 0x80) != 0;
}
