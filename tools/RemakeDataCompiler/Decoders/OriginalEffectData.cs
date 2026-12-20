using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed class OriginalEffectData
{
    private readonly byte[] actionBank;
    private readonly byte[] effectBank;
    private readonly byte[] originalRom;
    private readonly int header;

    public OriginalEffectData(byte[] rom)
    {
        ArgumentNullException.ThrowIfNull(rom);
        header = rom.Length % 0x8000 == 512 ? 512 : 0;
        if (rom.Length - header != 0x100000 ||
            !rom.AsSpan(header + 0x2DEC3, 5).SequenceEqual(new byte[] { 0xA4, 0x20, 0xA9, 0, 0xEB }))
            throw new InvalidDataException("Unsupported original actor action interpreter.");
        originalRom = (byte[])rom.Clone();
        actionBank = new byte[65536]; effectBank = new byte[65536];
        rom.AsSpan(header + 0xE8000, 0x8000).CopyTo(actionBank.AsSpan(0x8000));
        rom.AsSpan(header + 0xF0000, 0x8000).CopyTo(effectBank.AsSpan(0x8000));
        Streams = new EffectVmStreamBank(effectBank);
    }

    public EffectVmStreamBank Streams { get; }

    internal OriginalBattleGraphics CreateBattleGraphics() => new(originalRom);

    public byte ReadByte(int address)
    {
        var bank = (address >> 16) & 0x7F;
        if (bank >= 0x20 || (address & 0xFFFF) < 0x8000)
            throw new InvalidDataException($"Original effect ROM address ${address:X6} is invalid.");
        return originalRom[header + bank * 0x8000 + (address & 0x7FFF)];
    }

    public int ReadWord(int address) => ReadByte(address) | (ReadByte(address + 1) << 8);

    internal int ImpactResourcePointer(byte tier)
    {
        var address = 0x05E0B1 + actionBank[0x92B2 + tier] * 3;
        return ReadWord(address) | (ReadByte(address + 2) << 16);
    }

    public void ConfigureActor(EffectVmControlState state)
    {
        state.ActorGraphicsFamilyLookup = identity =>
        {
            if (identity >= 106) throw new InvalidDataException("Invalid actor graphics identity.");
            var address = 0xCB06 + identity * 4;
            if (effectBank[address] == 0 && effectBank[address + 1] == 0 && effectBank[address + 2] == 0)
                throw new InvalidDataException("Unused actor graphics identity.");
            return effectBank[address + 3];
        };
        state.ImpactGraphicsSizeLookup = ImpactGraphicsSize;
        state.CardAttributeLookup = DbzLotss.RemakeCore.Battle.Power.CardBattlePower.GetOriginalCardAttribute;
    }

    public int ImpactGraphicsSize(byte tier)
    {
        var resource = actionBank[0x92B2 + tier];
        var pointerOffset = header + 0x2E0B1 + resource * 3;
        var pointer = originalRom[pointerOffset] | (originalRom[pointerOffset + 1] << 8) | (originalRom[pointerOffset + 2] << 16);
        var bank = (pointer >> 16) & 0x7F;
        if (bank >= 0x20 || (pointer & 0xFFFF) < 0x8000) throw new InvalidDataException("Invalid impact resource pointer.");
        var offset = header + bank * 0x8000 + (pointer & 0x7FFF);
        return originalRom[offset] | (originalRom[offset + 1] << 8);
    }

    public int ExecuteActorAction(EffectVmControlState state) => EffectVmActorActionInterpreter.ExecuteTick(actionBank, state);
}
