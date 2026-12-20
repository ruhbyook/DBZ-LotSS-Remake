using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// 00:965A's first-round King Kai display. Physical encounter identity is restored after drawing.
internal sealed class OriginalBattlePlanningDisplay(OriginalEffectData data, OriginalBattleGraphics graphics,
    EffectVmMemory memory, OriginalVideoMemory video)
{
    private readonly List<OriginalVideoRegisterWrite> writes = [];

    internal IReadOnlyList<OriginalVideoRegisterWrite> InitializeKingKai()
    {
        if (memory.Bytes.Length != 0x20000 || B(0x24) != 15 || B(0x1D6) != 128 || B(0x1E7) != 2 ||
            B(0x1A0) != 7 || B(0x1BC) is not (0 or 0x80) || B(0xC40) != 0 || B(0x1303) != 2 || B(0xEA3) != 0x1A ||
            B(0xEA0) != 1 || B(0xEA1) != 0 || B(0xE00) != 64 || B(0xE01) != 0x55 || B(0xE1C) != 0x55 ||
            B(0xD67) != 128 || B(0xD66) != 0x48 || Enumerable.Range(1, 4).Any(i => B(0xE00 + i * 32) != 0))
            throw new NotSupportedException("Planning display requires King Kai's first-round roster, queued introduction and completed bank-two handoff.");
        return InitializeCore();
    }

    internal IReadOnlyList<OriginalVideoRegisterWrite> InitializeSceneThree()
    {
        if (memory.Bytes.Length != 0x20000 || B(0x24) != 3 || B(0x25) != 3 ||
            B(0x61) != 1 || B(0x1D6) != 128 || B(0x1E7) != 2 ||
            B(0xD69) != 1 || B(0xEA3) != 0x1A || B(0xE00) != 64 ||
            B(0xE01) != 0x55 || Enumerable.Range(1, 4).Any(i => B(0xE00 + i * 32) != 0))
            throw new NotSupportedException("Scene-three re-entry display requires its retained one-character King Kai roster.");
        return InitializeCore();
    }

    internal IReadOnlyList<OriginalVideoRegisterWrite> InitializeRoundTwo()
    {
        if (memory.Bytes.Length != 0x20000 || B(0x24) != 2 || B(0x25) != 3 ||
            B(0x1D6) != 0x80 || B(0x1E7) != 2 || !OriginalKingKaiTrainingContext.IsRetainedRound(data, memory) ||
            B(0xEA3) != 0x1A || B(0xE00) != 0x40 || B(0xD66) != 0x23 ||
            B(0xD67) != 0x80 || W(0xD7D) != 0)
            throw new NotSupportedException("Round-two display requires retained King Kai cards and the cleared planning menu.");
        return InitializeCore();
    }

    // 01:F4B2 is the ordinary first-entry graphics/layout continuation. The
    // scene caller owns its later tilemap upload and $EA1 ready flag.
    internal IReadOnlyList<OriginalVideoRegisterWrite> InitializeRaditz()
    {
        if (memory.Bytes.Length != 0x20000 || B(0x24) != 2 || B(0x25) != 3 ||
            B(0x61) != 1 || B(0xEA3) != 5 || B(0x1303) != 2 ||
            B(0xD67) != 128 || B(0xD66) != 0x20 || W(0xD7D) != 16 ||
            B(0xEA0) == 0 || B(0xEA1) != 0)
            throw new NotSupportedException("Ordinary first-entry display requires the completed encounter roster.");
        return InitializeCore(overrideIdentity: false, queueAndUpload: false);
    }

    // 00:9083's 01:F4B2 call reuses retained Raditz actors after scene four.
    internal IReadOnlyList<OriginalVideoRegisterWrite> InitializeStoryRaditzReturn()
    {
        if (memory.Bytes.Length != 0x20000 || B(0x24) != 2 || B(0x25) != 3 ||
            B(0x1D6) != 0 || B(0x1E7) != 0 || B(0xC40) == 0 ||
            B(0x1648) != 0x80 || B(0x1D8) != 1 || B(0xEA3) != 5 ||
            B(0xD66) != 0x23 || B(0xEA0) == 0 || B(0xEA1) != 0)
            throw new NotSupportedException("Returned Raditz display requires its retained actors and cards.");
        return InitializeCore(overrideIdentity: false, queueAndUpload: false);
    }

    private IReadOnlyList<OriginalVideoRegisterWrite> InitializeCore(bool overrideIdentity = true, bool queueAndUpload = true)
    {
        writes.Clear();
        var queue = 0x800;
        if (queueAndUpload)
        {
            while (queue < 0xAF8 && B(queue) >= 128) queue += 8;
            if (queue >= 0xAF8) throw new InvalidDataException("Planning display upload queue is full.");
        }
        var identity = B(0xE01);
        if (overrideIdentity) B(0xE01, B(0x1E2) == 0 ? 0 : 1);
        PrepareGraphics();
        W(0x20, 0);
        for (var slot = 0; slot < 3; slot++)
        {
            if ((B(0xE00 + slot * 32) & 64) != 0)
            {
                W(0, (B(0xE01 + slot * 32) * 2) & 255); B(2, 2);
                W(0, 0xA597 + W(0)); W(0, data.ReadWord(memory.ReadLong(0)));
                WriteActorLayout(W(0x20));
            }
            W(0x20, W(0x20) + 256);
        }
        // Only physical slot zero is active on this route; no large-actor or extra-slot objects.
        if ((B(0x1BC) & 15) == 0)
        {
            DrawOutdoorTiles(); W(0x242, 0);
        }
        for (var slot = 0; slot < 3; slot++)
        {
            var actor = 0xE00 + slot * 32;
            if ((B(actor) & 64) == 0) continue;
            W(0x10, data.ReadWord(0x01FD79 + B(actor + 1) * 2) - 0x200);
            W(actor + 15, W(actor + 15) - W(0x10));
        }
        for (var slot = 3; slot < 5; slot++)
        {
            W(0, (data.ReadByte(0x01FCA7 + B(0xE01 + slot * 32)) * 2) & 255);
            W(0xE0F + slot * 32, data.ReadWord(0x01FC87 + (slot - 3) * 16 + W(0)));
        }
        if (overrideIdentity) B(0xE01, identity);
        if (queueAndUpload)
        {
            B(0xEA1, 128); QueueMenu(queue);
            writes.AddRange(new OriginalVideoTransfers(data, memory, video).ExecuteBlankingUpload().RegisterWrites);
        }
        return writes.ToArray();
    }

    // 01:B6BF. The caller arbitrates pending portrait/HUD transfers before requesting this upload.
    internal void QueueMenu()
    {
        var queue = 0x800;
        while (queue < 0xAF8 && B(queue) >= 128) queue += 8;
        if (queue >= 0xAF8) throw new InvalidDataException("Planning menu upload queue is full.");
        QueueMenu(queue);
    }

    private void QueueMenu(int queue)
    {
        B(queue + 8, 0); B(queue, 128); W(queue + 1, 0x6800); W(queue + 3, 0x4000);
        W(queue + 6, 0x800); B(queue + 5, 0x7E); B(0xD74, 0);
    }

    // 01:F91F and the inactive extra-slot path at 01:F9AC. The frame owner resets/hides OAM.
    internal int AppendKingKaiOpponent(bool exiting = false, bool sceneThree = false, bool sceneTwo = false)
    {
        if (memory.Bytes.Length != 0x20000 || (sceneTwo ? B(0x24) != 2 || B(0x25) is not (2 or 3) || !OriginalKingKaiTrainingContext.IsRetainedRound(data, memory) :
            exiting ? B(0x24) is not (0 or 128) : sceneThree ? B(0x24) is not (3 or 0x83) : B(0x24) != 15) || B(0x1D6) != 128 || B(0x1E7) != 2 ||
            B(0xEA1) != 128 || B(0xE00) != 64 || B(0xE01) != 0x55 || B(0x1BC) is not (0 or 0x80) ||
            W(0x55) > 512 || (W(0x55) & 3) != 0 ||
            Enumerable.Range(1, 4).Any(i => B(0xE00 + i * 32) != 0))
            throw new NotSupportedException("Opponent drawing requires the prepared King Kai planning display.");
        B(2, 0x7E); W(0, 0x5000); B(0x0C, B(0xE0F)); B(0x0A, B(0xE10)); B(3, 0);
        B(0x10, 2); B(0x12, data.ReadByte(0x01F980) + 1);
        return new OriginalSpriteLayoutWriter(data, memory).AppendFieldLayout();
    }

    // Opening ordinary 01:F91F path: one active Raditz slot, no extra slot.
    internal int AppendRaditzOpponent()
    {
        if (memory.Bytes.Length != 0x20000 || B(0x24) != 2 || B(0x25) is not (2 or 3) ||
            B(0xEA3) != 5 || B(0xEA1) != 128 || B(0xE00) == 0 ||
            B(0xE01) != 2 || B(0xE20) != 0 || B(0xE40) != 0 || B(0xE60) != 0 ||
            (B(0x1BC) & 1) != 0 || W(0x55) > 512 || (W(0x55) & 3) != 0)
            throw new NotSupportedException("Ordinary opponent drawing requires the first Raditz planning layout.");
        B(2, 0x7E); W(0, 0x5000); B(0x0C, B(0xE0F)); B(0x0A, B(0xE10)); B(3, 0);
        B(0x10, 2); B(0x12, data.ReadByte(0x01F980) + 1);
        return new OriginalSpriteLayoutWriter(data, memory).AppendFieldLayout();
    }

    // 01:F53B..F557 uploads the shared tiles twice before encounter-specific
    // portraits, palette and enemy layout work.
    internal IReadOnlyList<OriginalVideoRegisterWrite> UploadRaditzBaseTiles()
    {
        if (memory.Bytes.Length != 0x20000 || B(0x24) != 2 || B(0x25) != 3 ||
            B(0x61) != 1 || B(0xEA3) != 5 || B(0x1303) != 2 ||
            B(0xD67) != 128 || B(0xD66) != 0x20 || W(0xD7D) != 16)
            throw new NotSupportedException("Ordinary base tiles require the completed first-map roster handoff.");
        writes.Clear(); UploadSharedTilesCore(); return writes.ToArray();
    }

    // Full 01:F53B graphics/palette preparation before F4B2's actor layout.
    internal IReadOnlyList<OriginalVideoRegisterWrite> LoadRaditzGraphics()
    {
        if (memory.Bytes.Length != 0x20000 || B(0x24) != 2 || B(0x25) != 3 ||
            B(0x61) != 1 || B(0xEA3) != 5 || B(0x1303) != 2 ||
            B(0xD67) != 128 || B(0xD66) != 0x20 || W(0xD7D) != 16)
            throw new NotSupportedException("Ordinary graphics require the completed first-map roster handoff.");
        writes.Clear(); PrepareGraphics(); return writes.ToArray();
    }

    private void PrepareGraphics()
    {
        UploadSharedTilesCore();
        for (var slot = 0; slot < 5; slot++) B(0x10000 + slot, (B(0xE00 + slot * 32) & 64) != 0 ? B(0xE01 + slot * 32) : 0);
        for (var slot = 4; slot >= 0; slot--)
        {
            var identity = B(0x10000 + slot) & 127;
            W(0x86, data.ReadWord(0x05BEA1 + slot * 2)); B(0x88, 0x7F); W(0x12, identity * 4);
            LoadActorGraphics();
            W(0x12800 + slot * 4, data.ReadWord(0x1ECB06 + W(0x12)));
            B(0x12802 + slot * 4, data.ReadByte(0x1ECB08 + W(0x12)));
        }
        UploadActor(0x0410, 0, 0x800); UploadActor(0x0800, 0x800, 0x1000); UploadActor(0x5400, 0x1800, 0x1000);
        for (var i = 0; i < 32; i += 2) W(0x300 + i, 0);
        W(0x10, 0);
        for (var slot = 0; slot <= 5; slot++)
        {
            B(2, B(0x12802 + slot * 4)); W(0, W(0x12800 + slot * 4)); B(0x10, B(0x10) + 1);
            if (slot == 5) { B(0x715, B(0x715) + 1); break; }
            var destination = data.ReadWord(0x01FADF + slot * 2);
            for (var i = 0; i < 32; i += 2) W(0x200 + destination + i, data.ReadWord(memory.ReadLong(0) + i));
        }
        for (var slot = 0; slot < 5; slot++)
        {
            W(0x10, slot); var actor = 0xE00 + slot * 32;
            if ((B(actor) & 64) == 0) continue;
            W(0, slot * 18);
            var index = (data.ReadByte(0x01FCA7 + B(actor + 1)) * 2 + B(0)) & 255;
            W(actor + 15, data.ReadWord(0x01FC2D + index));
        }
    }

    private void UploadSharedTilesCore()
    {
        for (var i = 0; i < 2; i++)
        {
            W(0x83, 0xEB84); B(0x85, 8); Port(0x2115, 128);
            var loader = new OriginalGraphicsResourceLoader(data, memory);
            loader.LoadRaw(0x08EB84); loader.LoadPlanar(0x08EB84, 0x9000);
            WordPort(0x2116, i == 0 ? 0 : 0x5000);
            WordPort(0x4302, 0x9000); WordPort(0x4300, 0x1801); Port(0x4304, 0x7E);
            WordPort(0x4305, W(0x89)); Port(0x420B, 1); CopyVideo(0x9000, W(0x89));
        }
    }

    // 05:C029, fixed pose 23. Reuses the existing retained-memory actor decoder.
    internal IReadOnlyList<OriginalVideoRegisterWrite> LoadActorGraphics()
    {
        var firstWrite = writes.Count;
        var identity = W(0x12) / 4; var family = data.ReadByte(0x1ECB09 + identity * 4);
        var table = data.ReadWord(0x158060 + family * 6) | data.ReadByte(0x158062 + family * 6) << 16;
        var pointer = data.ReadWord(table + 0x45) | data.ReadByte(table + 0x47) << 16;
        W(0, table); B(2, table >> 16); W(4, pointer); B(6, pointer >> 16);
        var destination = 0x10000 + W(0x86);
        var previous = new OriginalActorGraphicsMemory(memory.Bytes.Slice(destination, 8192).ToArray(), memory.Bytes.Slice(0x9000, 8192).ToArray());
        var loaded = graphics.Load(identity, 23, previous, memory);
        for (var i = 0; i < loaded.UploadedBytes; i++) B(destination + i, loaded.Memory.Tiles[i]);
        for (var i = 0; i < 8192; i++) B(0x9000 + i, loaded.Memory.Scratch[i]);
        foreach (var block in loaded.BlockSizes) Port(0x2115, 128);
        return writes.Skip(firstWrite).ToArray();
    }

    private void WriteActorLayout(int destination)
    {
        var pointer = memory.ReadLong(0); var y = 0; var x = destination;
        B(0x5000 + x++, 0); W(3, data.ReadWord(pointer)); W(5, W(3)); y += 2;
        B(8, data.ReadByte(0x01FBB3 + (B(4) >> 1))); B(4, B(4) - 1);
        B(7, data.ReadByte(0x01FBB3 + (B(3) >> 1))); B(3, B(3) - 1);
        do
        {
            do
            {
                B(0x5000 + x, B(8)); var tile = data.ReadByte(pointer + y);
                if (tile != 255) { B(0x5001 + x, tile); B(0x5002 + x, 0x30); B(0x5003 + x, B(7)); x += 4; }
                y++; B(7, B(7) + 8); B(3, B(3) - 1);
            } while (B(3) < 128);
            B(3, B(5)); B(7, data.ReadByte(0x01FBB3 + (B(3) >> 1))); B(3, B(3) - 1);
            B(8, B(8) + 8); B(4, B(4) - 1);
        } while (B(4) < 128);
        B(0x5000 + x, 128);
    }

    private void DrawOutdoorTiles()
    {
        var identity = B(0xE01); var size = data.ReadByte(0x01FD10 + identity);
        W(2, (size + 4) & 254);
        W(0, (((B(0xE0F) + 4) & 255) >> 2) & 254);
        W(0, (B(0xE10) & 248) * 8 + W(0));
        var x = (W(0) & 0xFF00) | ((B(0) - B(2)) & 255);
        B(0x10, size); W(0, (size * 2) & 255); W(3, 0xAB20 + W(0)); B(2, 2); B(5, 2);
        W(0, data.ReadWord(memory.ReadLong(3))); W(5, ((size + 4) * 2) & 255);
        var pointer = memory.ReadLong(0);
        for (var y = 0; y < Math.Max(2, W(5)); y += 2) W(0x4000 + x + y, data.ReadWord(pointer + y));
    }

    private void UploadActor(int address, int source, int length)
    {
        WordPort(0x2116, address); WordPort(0x4300, 0x1801); WordPort(0x4302, source);
        Port(0x4304, 0x7F); WordPort(0x4305, length); Port(0x420B, 1); CopyVideo(0x10000 + source, length);
    }
    private void CopyVideo(int source, int length)
    { for (var i = 0; i < length; i++) video.WriteVramPort((i & 1) != 0, (byte)B(source + i)); }
    private void Port(int address, int value)
    {
        writes.Add(new(address, (byte)value));
        if (address == 0x2115) video.SetVramAddress(video.VramWordAddress, (byte)value);
        else if (address == 0x2116) video.SetVramAddress((ushort)((video.VramWordAddress & 0xFF00) | value), video.VramControl);
        else if (address == 0x2117) video.SetVramAddress((ushort)((video.VramWordAddress & 255) | value << 8), video.VramControl);
    }
    private void WordPort(int address, int value) { Port(address, value & 255); Port(address + 1, value >> 8 & 255); }
    private int B(int address) => memory.ReadByte(address);
    private int W(int address) => memory.ReadWord(address);
    private void B(int address, int value) => memory.WriteByte(address, value);
    private void W(int address, int value) => memory.WriteWord(address, value);
}
