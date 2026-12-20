using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

/// <summary>Scene-six coordinates and party setup for the verified opening, training and Earth return routes.</summary>
internal sealed class OriginalFieldScenePreparation(OriginalEffectData data, EffectVmMemory memory)
{
    internal void PrepareCoordinates()
    {
        Validate();
        var map = memory.ReadByte(0x1A0);
        var x = data.ReadWord(0x06FCDF + map * 4); var y = data.ReadWord(0x06FCE1 + map * 4);
        foreach (var address in new[] { 0x1AA, 0x1C0, 0x1C4 }) memory.WriteWord(address, x);
        foreach (var address in new[] { 0x1AC, 0x1C2, 0x1C6 }) memory.WriteWord(address, y);
        foreach (var address in new[] { 0x1C8, 0x1CC }) memory.WriteWord(address, x - 128);
        foreach (var address in new[] { 0x1CA, 0x1CE }) memory.WriteWord(address, y - 120);
        var header = data.ReadWord(0x06F2DE + map * 2);
        var width = data.ReadByte(0x060000 + header); var height = data.ReadByte(0x060001 + header);
        // 00:8E26 also leaves these direct-page pointers and layout metadata behind.
        memory.WriteWord(0, 0xF2DE + map * 2); memory.WriteByte(2, 6); memory.WriteWord(3, header); memory.WriteByte(5, 6);
        memory.WriteWord(0x704, header + 2); memory.WriteByte(0x706, 6);
        memory.WriteByte(0x703, width); memory.WriteByte(0x702, height); memory.WriteByte(0x1E7, data.ReadByte(0x02E41B + map));
        // These boundary clears are byte writes in the original, even though the coordinates are words.
        if (memory.ReadByte(0x1C9) >= width) { memory.WriteByte(0x1C8, 0); memory.WriteByte(0x1CC, 0); }
        if (memory.ReadByte(0x1CB) >= height) { memory.WriteByte(0x1CA, 0); memory.WriteByte(0x1CE, 0); }
        var cameraX = (x - 128) & 65535; var cameraY = (y - 120) & 65535;
        memory.WriteWord(0x1A6, cameraX >= 32768 ? 0 : cameraX); memory.WriteWord(0x1A8, cameraY >= 32768 ? 0 : cameraY);
        if (((memory.ReadByte(0x1A7) + 1) & 255) >= width) memory.WriteByte(0x1A6, 0);
        if (((memory.ReadByte(0x1A9) + 1) & 255) >= height) memory.WriteByte(0x1A8, 0);
    }

    internal void PrepareParty()
    {
        Validate();
        foreach (var address in new[] { 0x1D9, 0x1648, 0x165F, 0x1D4, 0xD59 }) memory.WriteByte(address, 0);
        // 03:E419 stores all occupied records before 03:E4D1 captures the active identity order.
        for (var slot = 0; slot < 9; slot++)
        {
            var address = 0xB00 + slot * 32;
            if ((memory.ReadByte(address) & 0xC0) == 0) continue;
            var offset = memory.ReadByte(address + 28) * 32;
            memory.WriteWord(0, offset); memory.WriteWord(2, slot * 32);
            for (var i = 0; i < 32; i++) memory.WriteByte(0x2800 + offset + i, memory.ReadByte(address + i));
        }
        var count = 0;
        for (var slot = 0; slot < 9; slot++)
            if (memory.ReadByte(0xB00 + slot * 32) >= 0xC0) memory.WriteByte(0x190 + count++, memory.ReadByte(0xB1C + slot * 32));
        memory.WriteByte(0x190 + count, 255);
        for (var slot = 0; slot < 9; slot++) memory.WriteByte(0xB00 + slot * 32, 0);
        for (var i = 0; i < 16; i++) memory.WriteByte(0x170 + i, 0);
        memory.WriteByte(0x1BB, 0); memory.WriteByte(0x1E4, data.ReadByte(0x03F04F + memory.ReadByte(0x1A0)));
        for (var slot = 0; slot < 9; slot++)
        { memory.WriteWord(0xB18 + slot * 32, 0); memory.WriteWord(0xB12 + slot * 32, 0); }
        var players = new OriginalPlayerConstruction(data, memory);
        memory.WriteWord(0x2A, 0xEA54); memory.WriteByte(0x2C, 3);
        memory.WriteWord(0x2D, data.ReadWord(0x03EA55 + memory.ReadByte(0x1A0) * 2));
        if (memory.ReadByte(0x1A0) == 0) players.ConstructFirstMapParty();
        else if (memory.ReadByte(0x1A0) == 3)
        {
            // 03:EB23 clears the active roster, constructs Gohan, and heals stored Piccolo.
            for (var i = 0; i < 0x120; i++) memory.WriteByte(0xB00 + i, 0);
            players.Construct(0, 1, 5); memory.WriteByte(0x1BB, 1); memory.WriteByte(0xD59, 1); memory.WriteByte(0x1B6, 0);
            memory.WriteWord(0x2843, memory.ReadWord(0x284A)); memory.WriteWord(0x2845, memory.ReadWord(0x284C));
        }
        else if (memory.ReadByte(0x1A0) == 5)
        {
            ClearParty();
            for (var slot = 0; slot < 4; slot++) players.Construct(slot, slot + 3, 9);
            // Store the newly trained fighters before selecting earned Gohan/Piccolo.
            for (var slot = 0; slot < 4; slot++)
            {
                var actor = 0xB00 + slot * 32; var offset = memory.ReadByte(actor + 28) * 32;
                memory.WriteWord(0, offset); memory.WriteWord(2, slot * 32);
                for (var i = 0; i < 32; i++) memory.WriteByte(0x2800 + offset + i, memory.ReadByte(actor + i));
            }
            ClearParty(); memory.WriteByte(0x2800, 0xC0); memory.WriteWord(0x20, 0);
            for (var slot = 0; slot < 2; slot++)
            {
                memory.WriteWord(0, (slot + 1) * 32); memory.WriteWord(2, slot * 32);
                for (var i = 0; i < 32; i++) memory.WriteByte(0xB00 + slot * 32 + i, memory.ReadByte(0x2820 + slot * 32 + i));
                memory.WriteWord(0xB03 + slot * 32, memory.ReadWord(0xB0A + slot * 32));
                memory.WriteWord(0xB05 + slot * 32, memory.ReadWord(0xB0C + slot * 32));
                memory.WriteByte(0x20, slot + 1);
            }
            memory.WriteByte(0x1BB, 2); memory.WriteByte(0x164C, 2);
            memory.WriteByte(0x164D, 7 - memory.ReadByte(0x2842));
            memory.WriteByte(0x10, memory.ReadByte(0x164D));
            for (var slot = 0; slot < 9; slot++)
                if (memory.ReadByte(0xB00 + slot * 32) >= 128 && memory.ReadByte(0xB1C + slot * 32) == 2)
                { new OriginalPlayerLevelProgression(data, memory, (_, _) => { }).GrantLevels(0xB00 + slot * 32); break; }
            memory.WriteByte(0x1E2, 2); memory.WriteByte(0x1D2, 2); memory.WriteByte(0x1D3, 9);
            var progress = memory.ReadByte(0x1B6);
            if (progress < 16) memory.WriteByte(0x174, memory.ReadByte(0x174) | 2);
            else
            {
                var flag = progress < 18 ? 0 : progress < 20 ? 1 : progress < 25 ? 2 : progress < 36 ? 3 : progress < 46 ? 4 : 5;
                memory.WriteByte(0x10, flag); memory.WriteWord(0x12, 0);
                memory.WriteByte(0x11, 1 << flag); memory.WriteByte(0x170, memory.ReadByte(0x170) | 1 << flag);
            }
            memory.WriteByte(0x171, 6); memory.WriteByte(0x173, 30);
            memory.WriteByte(0x1D8, 0x4E); memory.WriteByte(0x1648, 128);
        }
        else
        {
            // 03:EC25 restores stored Goku before healing and the original byte-sized level grant.
            for (var i = 0; i < 0x120; i++) memory.WriteByte(0xB00 + i, 0);
            memory.WriteByte(0x2800, 0xC0); memory.WriteWord(0, 0); memory.WriteWord(2, 0);
            for (var i = 0; i < 32; i++) memory.WriteByte(0xB00 + i, memory.ReadByte(0x2800 + i));
            memory.WriteByte(0x1BB, 1);
            memory.WriteWord(0xB03, memory.ReadWord(0xB0A)); memory.WriteWord(0xB05, memory.ReadWord(0xB0C));
            memory.WriteByte(0xB18, 0); memory.WriteByte(0x1B6, 0);
            var level = memory.ReadByte(0xB02);
            memory.WriteByte(0x164D, (level < 4 ? 7 : 8) - level); memory.WriteByte(0x164C, 0);
            memory.WriteByte(0x10, memory.ReadByte(0x164D));
            if (memory.ReadByte(0xB1C) == 0)
                new OriginalPlayerLevelProgression(data, memory, (_, _) => { }).GrantLevels(0xB00);
        }
    }

    private void ClearParty() { for (var i = 0; i < 0x120; i++) memory.WriteByte(0xB00 + i, 0); }

    private void Validate()
    {
        if (memory.Bytes.Length != 0x20000 || memory.ReadByte(0x1A0) is not (0 or 3 or 5 or 7))
            throw new NotSupportedException("Unmapped original scene-six party preparation.");
    }
}
