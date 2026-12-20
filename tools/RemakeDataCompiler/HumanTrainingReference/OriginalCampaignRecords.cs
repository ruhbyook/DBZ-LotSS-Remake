using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeGame;

/// <summary>Original long-party records and compact hand, preserving bytes outside mapped combat fields.</summary>
internal static class OriginalCampaignRecords
{
    public static PlayableBattleEntry Capture(EffectVmMemory memory)
    {
        var party = Enumerable.Range(0, 9).Select(slot => ReadPlayer(memory, slot)).ToArray();
        var cards = Enumerable.Range(0, 5).Select(slot =>
        {
            var a = 0x140 + slot * 6;
            return new CompactCardEntry { Flags = (byte)memory.ReadByte(a), CompanionWord = (ushort)memory.ReadWord(a + 1),
                Attack = (byte)memory.ReadByte(a + 3), Defense = (byte)memory.ReadByte(a + 4), Mode = (byte)memory.ReadByte(a + 5) };
        }).ToArray();
        return PlayableBattleEntry.FromParty(party, new((ushort)memory.ReadWord(0x2F), (ushort)memory.ReadWord(0x31)), cards) with
        { ScenarioStage = (byte)memory.ReadByte(0x14E8) };
    }

    public static BattleRecord ReadPlayer(EffectVmMemory m, int slot)
    {
        if ((uint)slot >= 9) throw new ArgumentOutOfRangeException(nameof(slot));
        var a = 0xB00 + slot * 32;
        return ReadRecord(m, a, (byte)m.ReadByte(0x152D + slot));
    }

    internal static BattleRecord ReadRecord(EffectVmMemory m, int a, byte statusGate = 0)
    {
        return new()
        {
            SlotFlags = (byte)m.ReadByte(a), CardId = (byte)m.ReadByte(a + 1), Level = (byte)m.ReadByte(a + 2),
            CurrentHp = m.ReadWord(a + 3), CurrentKi = m.ReadWord(a + 5), BaseBattlePower = m.ReadLong(a + 7),
            EffectiveBattlePower = m.ReadLong(a + 7), MaxHp = m.ReadWord(a + 10), MaxKi = m.ReadWord(a + 12),
            PriorityValue = (byte)m.ReadByte(a + 14), ActionId = (byte)m.ReadByte(a + 18), ActionCursor = (byte)m.ReadByte(a + 19),
            CardAttack = (byte)m.ReadByte(a + 20), CardDefense = (byte)m.ReadByte(a + 21), Mode = (byte)m.ReadByte(a + 22),
            Defense = m.ReadByte(a + 23), DefenseScale = m.ReadByte(a + 23), Control = (byte)m.ReadByte(a + 24),
            StatusCounter = (byte)m.ReadByte(a + 25), FavoriteCardStyle = (byte)m.ReadByte(a + 27),
            OriginalRosterIndex = (byte)m.ReadByte(a + 28), ActionMetadata = (byte)m.ReadByte(a + 29), ActionScale = (byte)m.ReadByte(a + 30),
            OriginalStatusGate = statusGate
        };
    }

    public static void ApplyCombat(EffectVmMemory memory, PlayableBattleEntry state)
    {
        if (state.Party.Length != 9 || state.Cards.Length != 5) throw new InvalidDataException("Original campaign transfer requires nine roster slots and five cards.");
        for (var slot = 0; slot < 9; slot++) WritePlayer(memory, slot, state.Party[slot]);
        for (var slot = 0; slot < 5; slot++)
        {
            var a = 0x140 + slot * 6; var c = state.Cards[slot];
            memory.WriteByte(a, c.Flags); memory.WriteWord(a + 1, c.CompanionWord);
            memory.WriteByte(a + 3, c.Attack); memory.WriteByte(a + 4, c.Defense); memory.WriteByte(a + 5, c.Mode);
        }
        memory.WriteWord(0x2F, state.Random.Attack); memory.WriteWord(0x31, state.Random.Defense);
    }

    public static void WritePlayer(EffectVmMemory m, int slot, BattleRecordSnapshot p)
    {
        if ((uint)slot >= 9) throw new ArgumentOutOfRangeException(nameof(slot));
        var a = 0xB00 + slot * 32;
        WriteRecord(m, a, p);
        m.WriteByte(0x152D + slot, p.OriginalStatusGate);
    }

    internal static void WriteRecord(EffectVmMemory m, int a, BattleRecordSnapshot p)
    {
        m.WriteByte(a, p.SlotFlags); m.WriteByte(a + 1, p.CardId); m.WriteByte(a + 2, p.Level);
        m.WriteWord(a + 3, p.CurrentHp); m.WriteWord(a + 5, p.CurrentKi);
        m.WriteWord(a + 7, (int)p.BaseBattlePower); m.WriteByte(a + 9, (int)(p.BaseBattlePower >> 16));
        m.WriteWord(a + 10, p.MaxHp); m.WriteWord(a + 12, p.MaxKi); m.WriteByte(a + 14, p.PriorityValue);
        // +0F..11 is persistent XP; +1A and +1F remain unprojected. Never clear them.
        m.WriteByte(a + 18, p.ActionId); m.WriteByte(a + 19, p.ActionCursor);
        m.WriteByte(a + 20, p.CardAttack); m.WriteByte(a + 21, p.CardDefense); m.WriteByte(a + 22, p.Mode);
        m.WriteByte(a + 23, p.DefenseScale); m.WriteByte(a + 24, p.Control); m.WriteByte(a + 25, p.StatusCounter);
        m.WriteByte(a + 27, p.FavoriteCardStyle); m.WriteByte(a + 28, p.OriginalRosterIndex);
        m.WriteByte(a + 29, p.ActionMetadata); m.WriteByte(a + 30, p.ActionScale);
    }
}
