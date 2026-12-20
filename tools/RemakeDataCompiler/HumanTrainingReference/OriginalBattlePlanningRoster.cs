using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// Shared card-planning setup used by 00:95B7's King Kai prelude.
internal sealed class OriginalBattlePlanningRoster
{
    private readonly OriginalEffectData data;
    private readonly EffectVmMemory memory;
    private readonly Action<byte, byte>? multiplication;

    internal OriginalBattlePlanningRoster(OriginalEffectData data, EffectVmMemory memory, Action<byte, byte>? multiplication = null)
    {
        _ = new OriginalBattleVisualScript(data, memory);
        this.data = data; this.memory = memory; this.multiplication = multiplication;
    }

    // 01:F692 and 01:B8DE preserve the physical table slots and inactive record bytes.
    internal void LoadEncounter()
    {
        B(0xEA0, 0); var encounter = B(0xEA3); multiplication?.Invoke((byte)encounter, 5);
        for (var slot = 0; slot < 5; slot++)
        {
            var actor = 0xE00 + slot * 32; B(actor, 0);
            var identity = data.ReadByte(0x02BF0B + encounter * 5 + slot);
            if (identity == 255) continue;
            B(actor + 1, identity); B(actor + 0x1C, identity); B(actor, 0x40); B(0xEA0, B(0xEA0) + 1);
        }
        B(0xEA5, B(0xEA0) switch { 2 => B(0xE20) != 0 ? 4 : 3, 3 => B(0xE20) != 0 ? 2 : 1, 4 => 5, _ => 0 });
    }

    // 01:F719 starts at slot one for even counts, including zero; it tests nonzero flags, not bit 40.
    internal void InitializeStats()
    {
        var offsets = Enumerable.Range(0, 8).Select(i => (ushort)data.ReadWord(0x01F7F2 + i * 2)).ToArray();
        for (var actor = (B(0xEA0) & 1) != 0 ? 0xE00 : 0xE20; actor < 0xEA0; actor += 32)
        {
            if (B(actor) == 0) continue;
            var identity = B(actor + 1); var row = 0x02B214 + identity * 14;
            multiplication?.Invoke((byte)identity, 14);
            W(actor + 10, data.ReadWord(row + 2)); W(actor + 3, W(actor + 10));
            W(actor + 12, data.ReadWord(row + 7)); W(actor + 5, W(actor + 12));
            B(actor + 14, data.ReadByte(row + 10)); B(actor + 23, data.ReadByte(row + 9));
            B(actor + 2, data.ReadByte(row + 1)); B(actor + 27, data.ReadByte(row));
            var power = data.ReadWord(row + 4) | data.ReadByte(row + 6) << 16;
            W(0, power); B(2, power >> 16);
            new OriginalBattleResultNumber(memory).EncodePackedDecimal(power);
            B(4, 0); W(0x12, offsets[B(3) & 7]);
            W(0x2F, CardSetupGenerator.AdvanceRng((ushort)W(0x2F)));
            power = EnemyBattlePowerSetup.Adjust(power, (byte)B(0x2F), offsets);
            W(actor + 7, power); B(actor + 9, power >> 16);
        }
    }

    // 01:F802 draws all five cards, even for inactive slots whose identities were retained.
    internal void GenerateCards()
    {
        if (B(0xD9B) >= 128) { B(0xD9B, 0x40); return; }
        B(1, 0); var cards = new OriginalBattleCardRefresh(data, memory, multiplication);
        for (var actor = 0xE00; actor < 0xEA0; actor += 32)
        {
            cards.GenerateCard(B(actor + 1)); B(actor + 22, B(2)); W(actor + 20, W(0));
        }
    }

    // 01:F871 clears the encounter variant bits, then admits the rare bit-$40
    // draw only without an active support-item message and on RNG low five bits 31.
    internal void SelectEncounterVariant()
    {
        B(0xEA2, B(0xEA2) & 0x3F);
        if (B(0x1AE) < 128 && (B(0x2F) & 31) == 31) B(0xEA2, B(0xEA2) | 0x40);
    }

    // 03:801D/804B and 03:8034/8084 average the active physical records'
    // 24-bit powers with the shared 01:C129 divider. The source's 16-bit read
    // at record+9 intentionally includes the following retained byte.
    internal void AveragePartyPower() => AveragePower(0xB00, 9, false, 0x63);
    internal void AverageEnemyPower() => AveragePower(0xE00, 5, true, 0x67);

    private void AveragePower(int start, int slots, bool enemy, int destination)
    {
        if (memory.Bytes.Length != 0x20000 || B(0xEA3) != 5 ||
            (enemy ? B(0xEA0) == 0 : Enumerable.Range(0, slots)
                .All(i => (B(start + i * 32) & 0xC0) != 0xC0)))
            throw new NotSupportedException("Planning power average requires active physical records.");
        W(0, 0); W(2, 0); W(4, 0);
        for (var slot = 0; slot < slots; slot++)
        {
            var actor = start + slot * 32;
            if (enemy ? (B(actor) & 0x40) == 0 : (B(actor) & 0xC0) != 0xC0) continue;
            if (!enemy) B(5, B(5) + 1);
            var low = W(0) + W(actor + 7);
            W(0, low); W(2, W(2) + W(actor + 9) + (low >> 16));
        }
        B(3, enemy ? B(0xEA0) : B(5));
        new OriginalBattleArithmetic(memory).Divide24By16();
        W(destination, W(0)); W(destination + 2, W(2)); B(destination + 3, 0);
    }

    // 01:F898..F90E compares the two source averages, then rolls for bit $80.
    internal void SelectPowerVariant()
    {
        if (memory.Bytes.Length != 0x20000 || B(0xEA3) != 5 || B(0xEA0) == 0 ||
            B(0x63) == 0 && B(0x64) == 0 && B(0x65) == 0)
            throw new NotSupportedException("Power variant requires both completed ordinary averages.");
        if ((B(0xEA2) & 0x20) != 0) return;
        bool Carries(int low, int high)
        {
            var borrow = W(high) < W(0x69) ? 1 : 0;
            return W(low) - W(0x67) - borrow >= 0;
        }
        var threshold = 10;
        if (Carries(0x63, 0x65))
        {
            W(0x10, W(0x63)); W(0, W(0x63));
            W(0x12, W(0x65)); W(2, W(0x65));
            var bit = W(0x12) & 1; W(0x12, W(0x12) >> 1); W(0x10, W(0x10) << 1 | bit);
            if (Carries(0x10, 0x12)) threshold = 20;
            else
            {
                W(3, 5); new OriginalBattleArithmetic(memory).Divide24By16(); B(3, 0);
                W(0x10, W(0)); W(0x12, W(2));
                threshold = Carries(0x10, 0x12) ? 30 : 40;
            }
        }
        B(0, threshold);
        int roll;
        do
        {
            W(0x2F, CardSetupGenerator.AdvanceRng((ushort)W(0x2F)));
            roll = B(0x2F) & 0x7F;
        } while (roll >= 0x65);
        if (roll < B(0)) B(0xEA2, B(0xEA2) | 0x80);
    }

    // 05:9701 resets battle-local state and remembers original enemy identities for rewards.
    internal void ResetBattleState()
    {
        foreach (var address in new[] { 0x15E8, 0x14C1, 0x14F3, 0x14E8, 0x1EE, 0x14EA, 0x14ED, 0x14EE,
            0x1529, 0x152A, 0x14D2, 0x15F1, 0x153B, 0x153C, 0x1546, 0x1551, 0x14FD, 0x1507, 0x1517, 0x1700 }) B(address, 0);
        W(0x14F4, 0);
        for (var slot = 0; slot < 5; slot++) B(0x17C1 + slot, (B(0xE00 + slot * 32) & 0x40) != 0 ? B(0xE01 + slot * 32) : 255);
        B(0x1480, 0x80);
    }

    private int B(int address) => memory.ReadByte(address);
    private int W(int address) => memory.ReadWord(address);
    private void B(int address, int value) => memory.WriteByte(address, value);
    private void W(int address, int value) => memory.WriteWord(address, value);
}
