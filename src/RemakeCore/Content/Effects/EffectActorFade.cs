namespace DbzLotss.RemakeCore.Content.Effects;

public sealed class EffectActorFade
{
    private readonly IEffectGraphicsData data;
    private readonly EffectVmMemory memory;

    public EffectActorFade(IEffectGraphicsData data, EffectVmMemory memory)
    {
        this.data = data ?? throw new ArgumentNullException(nameof(data));
        this.memory = memory ?? throw new ArgumentNullException(nameof(memory));
        if (memory.Bytes.Length != 0x20000) throw new ArgumentException("Actor fade requires full WRAM.", nameof(memory));
    }

    // 05:C1EE. This runs after display/loading but before the queued upload.
    public EffectActorFadeTick ExecuteTick(int lane)
        => ExecuteTick(lane, battleGuard: true);

    // 03:B38E enters at 05:C20D, bypassing the battle-result guard at 05:C1EE.
    internal EffectActorFadeTick ExecuteFieldTick() => ExecuteTick(0, battleGuard: false);

    private EffectActorFadeTick ExecuteTick(int lane, bool battleGuard)
    {
        if (lane is not (0 or 2 or 4 or 6)) throw new ArgumentOutOfRangeException(nameof(lane));
        var actor = data.ReadWord(0x059B89 + lane);
        var timer = memory.ReadByte(actor + 0x29);
        if (battleGuard && memory.ReadByte(0x1474) is 0x13 or 0x14 && timer < 0x80)
        {
            memory.WriteByte(actor + 0x29, 0);
            return new(0, null);
        }
        if ((timer & 0x7F) == 0) return new(0, null);
        // A background-backed body does not upload an OBJ bitmap here. Its
        // retained descriptor can now belong to the HUD (7E:3000), especially
        // after Moon. Never apply the sprite fade mask to that shared tilemap.
        var retained = 0x800 + memory.ReadWord(0x15E9 + lane);
        if (battleGuard && (data.ReadByte(0x0D8200 + (memory.ReadByte(actor + 0x20) & 127)) & 128) != 0 &&
            retained >= 0x800 && retained + 7 < 0xB00 &&
            memory.ReadLong(retained + 3) is >= 0x7E3000 and < 0x7E3800)
        {
            memory.WriteByte(actor + 0x29, 0);
            return new(0, null);
        }
        timer = (timer - 1) & 0xFF;
        memory.WriteByte(actor + 0x29, timer);
        if (memory.ReadByte(actor + 0x21) >= 0x80) return new(0, null);
        if ((timer & 0x7F) != 0) memory.WriteByte(actor + 0x21, memory.ReadByte(actor + 0x21) | 0x80);
        var index = ((timer >= 0x80 ? (timer & 0x7F) | 0x10 : timer) * 2) & 0xFF;
        var mask = data.ReadWord(0x05C273 + index);
        var descriptor = 0x800 + memory.ReadWord(0x15E9 + lane);
        if (descriptor < 0x800 || descriptor + 7 >= 0xB00 || ((descriptor - 0x800) & 7) != 0)
            throw new InvalidDataException("Invalid actor fade transfer reference.");
        var source = memory.ReadLong(descriptor + 3);
        var cursor = (memory.ReadWord(descriptor + 6) - 2) & 0xFFFF;
        var words = 0;
        // The original executes the body once before testing the signed decremented Y.
        do
        {
            var address = source + cursor - 0x7E0000;
            if (address < 0 || address + 1 >= memory.Bytes.Length)
                throw new NotSupportedException("Actor fade source leaves mapped WRAM.");
            memory.WriteWord(address, memory.ReadWord(address) & mask);
            words++;
            cursor = (cursor - 2) & 0xFFFF;
        } while (cursor < 0x8000);
        return new(words, mask);
    }
}

public sealed record EffectActorFadeTick(int WordsMasked, int? Mask);
