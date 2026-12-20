using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

/// <summary>Shared-WRAM card generation, action cursor and character-specific refresh rules.</summary>
public sealed class OriginalBattleCardRefresh
{
    private readonly OriginalEffectData data;
    private readonly EffectVmMemory memory;
    private readonly Action<byte, byte>? multiplication;
    public int LastResolverTarget { get; private set; }
    public OriginalBattleCardRefresh(OriginalEffectData data, EffectVmMemory memory, Action<byte, byte>? multiplication = null)
    { _ = new OriginalBattleVisualScript(data, memory); this.data = data; this.memory = memory; this.multiplication = multiplication; }
    private int B(int a) => memory.ReadByte(a & 65535);
    private int W(int a) => memory.ReadWord(a & 65535);
    private void B(int a, int v) => memory.WriteByte(a & 65535, v);
    private void W(int a, int v) => memory.WriteWord(a & 65535, v);
    private int R(int a) => data.ReadByte(a);
    private int RW(int a) => data.ReadWord(a);
    private int List(int offset) => R((B(0x1C) << 16) | ((W(0x1A) + offset) & 65535));
    private void Advance(int a) => W(a, CardSetupGenerator.AdvanceRng((ushort)W(a)));

    public void GenerateCard(int identity)
    {
        multiplication?.Invoke((byte)identity, 14);
        W(3, RW(0x0D829E + ((identity * 2) & 255))); B(5, R(0x02B214 + identity * 14));
        B(0, 0); B(1, 0); B(2, 0);
        if ((B(3) & 0xF0) == 0)
        { B(2, B(3) & 15); B(0, (B(4) & 0xF0) << 1); B(1, (B(4) & 15) << 5); }
        Advance(0x2F); B(0, R(0x1D8CD0 + ((B(0x2F) & 31) | B(0))));
        Advance(0x31); B(1, R(0x1D8CD0 + ((B(0x31) & 31) | B(1))));
        for (var tries = 0; tries < 65536; tries++)
        {
            Advance(0x31); B(3, R(0x1D8D70 + (B(0x31) & 15)));
            var seed = B(2); var mode = B(3);
            if (seed is 1 or 2)
            {
                if (!(seed == 1 && B(0x2F) >= 0x80) && (B(0x2F) & 3) < seed) mode = 5;
            }
            else if (seed == 3) { if (mode == B(5)) continue; }
            else if (seed != 0)
            {
                if (B(0x2F) >= 0x80) mode = B(5);
                else if (seed == 5)
                { B(2, 2); if ((B(0x2F) & 3) < 2) mode = 5; }
            }
            B(2, mode); return;
        }
        throw new InvalidDataException("Original card-style rejection loop did not terminate.");
    }

    private void LoadList(int identity)
    {
        W(0x18, identity * 2); B(0x1C, 2); W(0x1A, 0xB7D2);
        W(0x1A, List(W(0x18)) | (List(W(0x18) + 1) << 8));
    }

    private void Cost(int action)
    {
        B(0x10, action);
        W(0, R(0x03884B + action));
    }

    internal bool HasAffordableSkill(int identity)
    {
        LoadList(identity); W(0x18, List(0));
        if (List(0) == 1) return false;
        var y = 2;
        do { Cost(List(y)); if (W(0x1E) == 0) return false; if (W(0x1E) >= W(0)) return true; y++; } while (y < W(0x18));
        return false;
    }

    internal void SelectCursor(int record)
    {
        B(0xD50, 0x10);
        while (true)
        {
            B(0x10, B(record + 0x13)); B(2, 3); var profile = R(0x03903D + B(record + 1));
            if (profile != 0)
            {
                B(3, profile); W(0, (0x8FB5 + ((profile * 2) & 255)) & 65535); W(0, RW(0x030000 | W(0)));
                if (B(0x10) >= 6) B(0x10, 0); B(0x11, 0);
                var cursor = B(0x10); var selected = R(0x030000 | ((W(0) + cursor) & 65535));
                if (selected == 255) { B(0x10, 0); selected = R(0x030000 | W(0)); }
                if (selected == 255) throw new InvalidDataException("Original action schedule has no first entry.");
                B(0xD83, selected);
            }
            else B(0xD83, 0);
            B(record + 0x13, B(0x10)); var selector = List(B(0xD83) + 1); B(record + 0x12, selector); Cost(selector);
            if (W(record + 5) >= W(0)) break;
            B(record + 0x13, B(record + 0x13) + 1); B(0xD50, B(0xD50) - 1);
            if (B(0xD50) < 0x80) continue;
            B(0xD83, 0); break;
        }
        B(record + 0x13, B(record + 0x13) + 1); B(record + 0x12, B(0xD83));
    }

    // 05:A056/A0C6. Y remains a side-relative record offset throughout the wrapper.
    public void Refresh(int side, int offset)
    {
        if (side is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(side));
        var record = (side == 0 ? 0xB00 : 0xE00) + offset;
        GenerateCard(B(record + 1)); B(record + 0x14, B(0)); B(record + 0x15, B(1)); B(record + 0x16, B(2));
        var mode = B(2); B(0, mode == 7 || mode == B(record + 0x1B) ? 8 : 0);
        B(record + 0x18, (B(record + 0x18) & 0xF0) | B(0) | 7); B(record, B(record) & 0xEF); B(record + 0x12, 0);
        if (mode == 5)
        {
            W(0x1E, W(record + 5));
            if (HasAffordableSkill(B(record + 1)))
            {
                var control = B(record + 0x18); SelectCursor(record); B(0, B(record + 0x18) & 8); B(record + 0x18, control | B(0));
            }
        }
        Materialize(side, offset);
    }

    public void Materialize(int side, int offset)
    {
        LastResolverTarget = 0;
        if (side is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(side));
        var record = (side == 0 ? 0xB00 : 0xE00) + offset;
        LoadList(B(record + 1)); B(0xD83, B(record + 0x12));
        B(record + 0x12, List(B(0xD83) + 1)); B(0, B(record + 0x14)); B(record + 0x12, Expand(B(record + 0x12)));
        if (B(record + 0x16) == 5 && (side == 1 || B(0xD81) >= 0x80))
        {
            W(0x1E, W(record + 5)); var id = B(record + 1); int action;
            if (side == 1 && id is 0x39 or 0x3A) action = 0;
            else
            {
                action = Resolve(id, offset);
                if (B(0xD84) >= 0x80) B(0xD84, B(0xD84) & 127); else B(0xD84, action);
            }
            if (action != 255)
            {
                B(record + 0x12, action); B(0x10, B(0xD84)); B(0xD83, 0); var found = false;
                for (var i = 1; i < 65536; i++)
                {
                    if (List(i) == B(0x10)) { found = true; break; }
                    B(0xD83, B(0xD83) + 1);
                }
                if (!found) throw new InvalidDataException("Original resolver selector was not found in the action bank.");
            }
        }
        B(0, List((List(0) + B(0xD83) + 1) & 255)); B(record + 0x1D, B(0));
        B(0, B(0xD83) * 2); B(0, List((List(0) * 2 + B(0) + 1) & 255)); B(record + 0x1E, B(0));
        if (B(record + 0x12) is 0x12 or 0x1C or 0x23 or 0x27) B(record + 0x18, B(record + 0x18) | 8);
    }

    private int Expand(int selector)
    {
        if (selector == 0x35)
        { if ((B(0xC37) & 0x8F) < 0x85) return selector; B(0xD83, B(0xD83) + 1); return 0x36; }
        if (selector < 0x38 || selector >= 0x3F) return selector;
        B(0xD84, selector | 0x80); W(0x2A, 0x88CC); B(0x2C, 3); W(0x2D, RW(0x0388CD + (selector & 7) * 2));
        var card = B(0); int action; int delta;
        if (selector is 0x39 or 0x3A)
        { delta = card < 4 ? 0 : card < 7 ? 1 : 2; action = (selector == 0x39 ? new[] { 2, 3, 10 } : new[] { 6, 7, 8 })[delta]; }
        else
        { delta = card < 6 ? 0 : 1; action = selector switch { 0x38 => delta == 0 ? 2 : 3, 0x3B => delta == 0 ? 14 : 15, 0x3C => delta == 0 ? 21 : 22, 0x3D => delta == 0 ? 23 : 24, _ => delta == 0 ? 19 : 55 }; }
        B(0xD83, B(0xD83) + delta); return action;
    }

    private int Propose(int selector, bool expand = false)
    { var action = expand ? Expand(selector) : selector; Cost(action); return W(0x1E) >= W(0) ? action : 255; }
    private bool PlayerHpFraction(int y, int divisor)
    { B(0x10, divisor); return W(0xB0A + y) / divisor >= W(0xB03 + y); }
    private void SlotMask(int y) => B(0x10, R(0x038BCC + (y >> 5)));
    private bool StrongerEnemy(int y)
    {
        var bp = memory.ReadLong(0xB07 + y);
        for (var x = 0; x < 0xA0; x += 32) if (bp < memory.ReadLong(0xE07 + x)) return true;
        return false;
    }

    private int Resolve(int identity, int y)
    {
        var target = RW(0x038A11 + ((identity * 2) & 255)); var odd = (B(0x2F) & 1) != 0;
        LastResolverTarget = 0x030000 | target;
        switch (target)
        {
            case 0x8AE3: case 0x8C9E: return 255;
            case 0x8AE6: return Propose(0x39, true);
            case 0x8AF5: return Propose(2);
            case 0x8AF9: return Propose(0x40);
            case 0x8AFD: case 0x8B0F:
                B(0x12, target == 0x8AFD ? 20 : 50); return B(0xE03 + y) < B(0x12) ? Propose(0x0D) : 255;
            case 0x8B13: return odd ? Propose(0x10) : Propose(0x3B, true);
            case 0x8B21: return B(0xEA0) >= 4 ? Propose(0x12) : 255;
            case 0x8B2C: return PlayerHpFraction(y, 10) ? Propose(0x14) : 255;
            case 0x8B60: return PlayerHpFraction(y, 10) ? 255 : Propose(0x1B);
            case 0x8B6D: return odd ? Propose(0x39, true) : Propose(0x1C);
            case 0x8B7B:
                W(0x63, B(0x1BB) * 32);
                for (var cursor = 0; ; cursor += 32)
                { if (B(0xB00 + cursor) >= 0xC0 && (B(0xB00 + cursor) & 2) != 0) return Propose(0x13); if (cursor + 32 >= W(0x63)) break; }
                return W(0x1E) < 50 ? Propose(0x1E) : 255;
            case 0x8BD1: return Propose(0x38, true);
            case 0x8BD6: return Propose(0x3B, true);
            case 0x8BDB: return Propose(0x1C);
            case 0x8BE0: return Propose(0x1F);
            case 0x8BE5: case 0x8C33: return Propose(3);
            case 0x8BEA: return Propose(0x1A);
            case 0x8BF2: return Propose(odd ? 0x3F : 0x1F);
            case 0x8C01: return Propose(odd ? 0x23 : 0x24);
            case 0x8C10: return Propose(odd ? 0x1A : 0x25);
            case 0x8C1F: return Propose(odd ? 2 : 0x1C);
            case 0x8C2E: return Propose(10);
            case 0x8C38: return Propose(0x2A);
            case 0x8C3D: SlotMask(y); return OnceOnlyEnemyHeal(y);
            case 0x8C89: return OnceOnlyEnemyHeal(y);
            case 0x8C62: return (W(0xE0A + y) >> 1) >= W(0xE03 + y) ? Propose(0x2E) : 255;
            case 0x8C77: return (W(0xE0A + y) >> 1) >= W(0xE03 + y) ? Propose(0x2F) : 255;
            case 0x8CA1:
                for (var cursor = 0; cursor < 0x120; cursor += 32)
                {
                    if (B(0xB00 + cursor) < 0xC0) continue;
                    if ((B(0xB00 + cursor) & 2) != 0) return Propose(0x32);
                    if (B(0xB1C + cursor) == 0 && B(0xB1B + cursor) == 6 && B(0x10C1) < 0x80) { B(0x10C1, 0x80); return Propose(0x2C); }
                }
                for (var tries = 0; tries < 65536; tries++)
                { Advance(0x2F); var index = B(0x2F) & 7; if (index < 5) return RandomProposal(index); }
                throw new InvalidDataException("Original resolver random rejection did not terminate.");
            case 0x8CFC:
                if (!StrongerEnemy(y)) return 255;
                B(0xC36, 0x80); B(0xB01 + y, 0x3A); return Propose(0x33);
            case 0x8D2D: return SpiritBomb(y, odd);
            case 0x8DA5:
                SlotMask(y);
                for (var cursor = 0; cursor < 0x120; cursor += 32) if ((B(0xB00 + cursor) & 2) != 0) return Propose(0x13);
                if (W(0x1E) >= 60 || (B(0x10C2) & B(0x10)) != 0) return 255;
                B(0x10C2, B(0x10C2) | B(0x10)); return Propose(0x1D);
            case 0x8DE3: return AdaptiveRecovery(y);
            case 0x8E53: return RandomProposal(B(0x2F) & 3);
            default: throw new NotSupportedException($"Unmapped original action resolver ${target:X4}.");
        }
    }

    private int RandomProposal(int index)
    { var selector = R(0x038CF7 + index); return Propose(selector, selector == 0x39); }
    private int OnceOnlyEnemyHeal(int y)
    {
        if ((B(0x10C1) & B(0x10)) != 0) return 255;
        B(0x10C1, B(0x10C1) | B(0x10)); return (W(0xE0A + y) >> 1) >= W(0xE03 + y) ? Propose(0x2C) : 255;
    }
    private int SpiritBomb(int y, bool odd)
    {
        if (B(0xC37) >= 0x80)
        {
            var action = 0x35;
            if (odd && (B(0xC37) & 0x8F) >= 0x85) { B(0xC37, B(0xC37) | 0x40); action = 0x36; }
            else if (!odd) B(0xC37, B(0xC37) | 0x40);
            Cost(action); B(0, B(0) + 10);
            if (B(0x1E) >= B(0)) return action;
            B(0xC37, 0); return 255;
        }
        if (!StrongerEnemy(y)) return 255;
        B(0xC37, 0x80); var result = Propose(0x35); if (result == 255) B(0xC37, 0); return result;
    }
    private int AdaptiveRecovery(int y)
    {
        if (B(0x10C3) < 0x80)
        { B(0x10C3, B(0x10C3) | 0x80); if ((W(0xB0C + y) >> 3) >= W(0x1E)) return Propose(0x1D); }
        if ((B(0x10C3) & 0x40) == 0)
        { B(0x10C3, B(0x10C3) | 0x40); if ((W(0xB0C + y) >> 1) >= W(0x1E)) return Propose(0x1D); }
        if ((B(0x10C3) & 0x20) == 0)
        { B(0x10C3, B(0x10C3) | 0x20); if ((B(0xB0A + y) >> 3) >= B(0xB03 + y)) return Propose(0x1D); }
        if ((B(0x10C3) & 0x10) == 0)
        { B(0x10C3, B(0x10C3) | 0x10); if ((B(0xB0A + y) >> 1) >= B(0xB03 + y)) return Propose(0x1D); }
        return 255;
    }
}
