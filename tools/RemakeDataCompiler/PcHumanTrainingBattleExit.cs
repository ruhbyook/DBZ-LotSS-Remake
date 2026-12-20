// Offline unchanged source controller, using the already-linked shared helper/DTO.
using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed class OriginalBattleExit(OriginalEffectData data, EffectVmMemory memory)
{
    private readonly List<OriginalMultiplicationWrite> multiplicationWrites = new();
    private int B(int a) => memory.ReadByte(a);
    private void B(int a, int v) => memory.WriteByte(a, v);
    private int W(int a) => memory.ReadWord(a);
    private void W(int a, int v) => memory.WriteWord(a, v);

    // 05:97C9 through RTL, including the scenario handoff and C41F override.
    public OriginalBattleExitTick Execute()
    {
        multiplicationWrites.Clear(); new OriginalBattleMenuRestoration(memory).Restore();
        for (var i = 0; i < 9; i++) B(0xB00 + i * 32, B(0xB00 + i * 32) & 0xC0);
        W(0x14F3, 0); B(0x14F5, 0);
        int mode;
        var scenario = B(0xEA3);
        if ((B(0x1D6) & 0x60) == 0x60 || scenario == 0x57 || scenario == 0x54 && W(0xE03) < 21) mode = 0;
        else if (scenario == 0x51) mode = 2;
        else if (B(0x15FA) != 0x80 && (B(0x1E7) & 2) == 0) mode = 0x0D;
        else if (B(0xAB) == 0x16)
        {
            B(0xEA3, B(0x1460) == 0x1F ? 0x39 : B(0x1460) == 0x36 ? 0x54 : 0x6E);
            LoadNextEncounter(); mode = 2;
        }
        else if (scenario is 0x6E or 0x56) mode = 0x11;
        else if (scenario == 0x6F) mode = 0x12;
        else { B(0x25, 3); mode = 0; }
        return CompleteWithMode(mode);
    }

    // 05:985F is also entered directly after scripted-story menu restoration.
    internal OriginalBattleExitTick CompleteWithMode(int mode)
    {
        B(0x24, mode & 0x7F); B(0x716, 0x81);
        if (B(0x24) != 2 && B(0x14C1) != 0x1E) RequestExitMusic();
        if (B(0x14C1) >= 0x10)
        {
            var index = B(0x14C1) - 0x10; B(0x24, data.ReadByte(0x05C450 + index));
            if (B(0x24) == 7) B(0x1220, B(0x1220) + 1);
            B(0x14E8, 0);
            if (index == 14) B(0x14E8, B(0x14E9));
            else RequestExitMusic();
            B(0x14C1, 0);
        }
        return new(B(0x24), multiplicationWrites.ToArray());
    }

    // 04:85A1 with request 84 is distinct from the eight-slot sound-effect queue.
    private void RequestExitMusic() { B(0x1306, 0x84); B(0x1308, 0); }

    private int Multiply(int left, int right)
    {
        multiplicationWrites.Add(new(0x4202, (byte)left)); multiplicationWrites.Add(new(0x4203, (byte)right));
        return left * right;
    }

    private void LoadNextEncounter()
    {
        B(0xEA0, 0); var table = Multiply(B(0xEA3), 5);
        for (var i = 0; i < 5; i++)
        {
            var actor = 0xE00 + i * 32; B(actor, 0); var id = data.ReadByte(0x02BF0B + table + i);
            if (id == 255) continue;
            B(actor + 1, id); B(actor + 0x1C, id); B(actor, 0x40); B(0xEA0, B(0xEA0) + 1);
        }
        B(0xEA5, B(0xEA0) switch { 2 => B(0xE20) != 0 ? 4 : 3, 3 => B(0xE20) != 0 ? 2 : 1, 4 => 5, _ => 0 });
        var start = (B(0xEA0) & 1) != 0 ? 0 : 32;
        for (var offset = start; offset < 0xA0; offset += 32)
        {
            var actor = 0xE00 + offset; if (B(actor) == 0) continue;
            var record = 0x02B214 + Multiply(B(actor + 1), 14);
            W(actor + 10, data.ReadWord(record + 2)); W(actor + 3, W(actor + 10));
            W(actor + 12, data.ReadWord(record + 7)); W(actor + 5, W(actor + 12));
            B(actor + 14, data.ReadByte(record + 10)); B(actor + 0x17, data.ReadByte(record + 9));
            B(actor + 2, data.ReadByte(record + 1)); B(actor + 0x1B, data.ReadByte(record));
            var power = data.ReadWord(record + 4) | data.ReadByte(record + 6) << 16;
            W(0, power); B(2, power >> 16); new OriginalBattleResultNumber(memory).EncodePackedDecimal(power);
            B(4, 0); W(0x12, data.ReadWord(0x01F7F2 + (B(3) & 7) * 2));
            W(0x2F, CardSetupGenerator.AdvanceRng((ushort)W(0x2F)));
            var first = (power & 65535) - W(3); var low = first & 65535; var high = power >> 16;
            if ((B(0x2F) & 1) != 0) { low -= W(0x12) + (first < 0 ? 1 : 0); if (low < 0) high--; }
            else { low += W(0x12); if (low > 65535) high++; }
            W(actor + 7, low); B(actor + 9, high);
        }
    }
}

public sealed record OriginalBattleExitTick(int Mode, IReadOnlyList<OriginalMultiplicationWrite> MultiplicationWrites);
