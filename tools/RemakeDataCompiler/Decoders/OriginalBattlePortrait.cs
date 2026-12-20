using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal sealed class OriginalBattlePortrait(OriginalEffectData data, EffectVmMemory memory)
{
    // 1D:8583 -> 01:C987, the left battle portrait's A0 resource path.
    public void RefreshLeft() => Refresh(false);
    public void RefreshRight() => Refresh(true);

    // 05:D408 temporarily overrides one portrait identity, then restores the displayed actor byte.
    public void RefreshSelected(int side, int identity)
    {
        var address = side == 0 ? 0x1420 : 0x1460;
        var previous = memory.ReadByte(address);
        if (identity != 0xFE) memory.WriteByte(address, identity);
        try { Refresh(side != 0); }
        finally { memory.WriteByte(address, previous); }
    }

    private void Refresh(bool right)
    {
        var destination = right ? 0x2C80 : 0x2C00; var row = right ? 4 : 0;
        memory.WriteWord(0xD7A, destination); memory.WriteByte(0xD75, right ? 0xA1 : 0xA0); memory.WriteByte(0xD03 + row, right ? 0xE0 : 0x20);
        var rawIdentity = memory.ReadByte(right ? 0x1460 : 0x1420);
        var identity = right && memory.ReadByte(0x1D6) >= 0x80 && (memory.ReadByte(0x1E7) & 2) == 0 ? 0x96 :
            rawIdentity == 255 ? 0x81 : rawIdentity == 254 ? 0x83 : rawIdentity & 127;
        memory.WriteByte(0xD01 + row, identity); memory.WriteByte(0xD02 + row, 0xC0);
        new OriginalUiPortraits(data, memory).RefreshRequested();
    }
}
