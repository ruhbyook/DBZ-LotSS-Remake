using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// 03:9AE8's Talk command, distinct from automatic overworld collision scripts.
internal sealed class OriginalFieldConversation(OriginalEffectData data, EffectVmMemory memory)
{
    private int B(int a) => memory.ReadByte(a);
    private void B(int a, int v) => memory.WriteByte(a, v);
    private int W(int a) => memory.ReadWord(a);
    private void W(int a, int v) => memory.WriteWord(a, v);

    public void Begin()
    {
        if (B(0x1648) >= 128 || (B(0x1BC) & 15) != 0 || B(0x716) != 0)
            throw new NotSupportedException("Talk is not available in this field state.");
        // 03:9BB1 reaches one tile farther when talking across counter terrain 44.
        var x = W(0x1A2); var y = W(0x1A4); var counter = B(0xD88) == 0x44;
        if (counter)
        {
            W(0xD5A, x); W(0xD5C, y);
            switch (B(0xD59))
            {
                case 0: W(0x1A4, y + 16); break;
                case 1: W(0x1A4, y - 16); break;
                case 2: W(0x1A2, x - 16); break;
                case 3: W(0x1A2, x + 16); break;
            }
        }
        OriginalFieldObjectResult hit;
        try { hit = new OriginalFieldObjects(data, memory).CheckInteractionObjects(); }
        finally { if (counter) { W(0x1A2, x); W(0x1A4, y); } }
        if (hit.ObjectAddress is not { } address) { Message(0x31); return; }
        var id = (byte)B(address + 1);
        PrepareNpc(id);
        if (id == 0x67) { StartScript(0x43); return; }
        if (id == 0x6C) { StartScript(0x4C); return; }
        ResolveDialogue(id);
    }

    internal void PrepareNpc(byte id)
    {
        if (id >= 0x60) return;
        var target = data.ReadWord(0x039C32 + id * 2);
        switch (target)
        {
            case 0x9CF2: B(0x1640, 0x19); B(0x1641, 0x40); break;
            case 0x9CFD:
                B(0x1610, 0x84); B(0x1611, 128); B(0x1612, 255); W(0xD53, 0x28); break;
            case 0x9D15: B(0x1640, 0x17); B(0x1641, 0x50); break;
            case 0x9D21: B(0x1640, 0x1A); B(0x1641, 0x50); break;
            case 0x9D26: B(0x1D6, 0x40); B(0x725, 1); break;
            case 0x9D32:
                var missing = !HasActiveParty(5);
                B(0x172, missing && (B(0x172) & 2) != 0 ? B(0x172) | 32 : B(0x172) & 0xDF);
                B(0x1640, 4); B(0x1641, 0x40); break;
            case 0x9D58:
                B(0, B(0x1B2) - 1);
                for (var slot = 0; slot < 256; slot++)
                {
                    if (B(0x100 + slot * 2) == 9)
                    { Flag(13); B(0x170 + W(0x12), B(0x170 + W(0x12)) | B(0x11)); break; }
                    B(0, B(0) - 1); if (B(0) >= 128) break;
                }
                B(0x1640, 0x20); B(0x1641, 0x40); break;
            case 0x9D84: B(0x1640, 4); B(0x1641, 0x40); break;
            case 0x9D8F: B(0x1640, 0x1D); B(0x1641, 0x40); break;
            case 0x9D94: B(0x1640, 0x12); B(0x1641, 0x40); break;
            case 0x9D99: StartScript(0x41); break;
            case 0x9DA1: B(0x170, W(0xB03) < 14 ? B(0x170) | 4 : B(0x170) & 0xFB); break;
            case 0x9DBF:
                W(0x1640, 0x8052); W(0x1642, 0x8052);
                if (HasActiveParty(11)) W(0x1640, 0x8061);
                if (HasActiveParty(12)) W(0x1642, 0x8054);
                break;
            case 0x9DE5: B(0x2132, 0xE0); StartScript(0x37); break;
            case 0x9D20: case 0x9D25: case 0x9D31: case 0x9D83: case 0x9D8E: case 0x9DA0: break;
            default: throw new NotSupportedException("This NPC's service setup is not connected yet.");
        }
    }

    internal void ResolveDialogue(byte id)
    {
        if (id >= 0x68) throw new NotSupportedException("This NPC uses an unmapped conversation route.");
        B(0, (id * 2) & 255); B(1, 0); B(2, 3); W(0, 0x9DF1 + W(0));
        W(0, data.ReadWord(0x030000 | W(0)));
        var offset = 0;
        for (var step = 0; step < 64; step++)
        {
            var command = data.ReadByte(0x030000 | ((W(0) + offset) & 65535));
            if (command >= 128)
            {
                B(0x7AD, command & 31); var set = Flag(command);
                offset = set ? (data.ReadWord(0x030000 | ((W(0) + offset + 1) & 65535)) - W(0)) & 65535 : (offset + 3) & 65535;
            }
            else if ((command & 64) != 0)
            {
                B(0x7AE, command & 31); Flag(command);
                B(0x170 + W(0x12), B(0x170 + W(0x12)) | B(0x11)); offset = (offset + 1) & 65535;
            }
            else
            {
                var message = data.ReadWord(0x030000 | ((W(0) + offset + 1) & 65535));
                if (message != 65535) Message(message);
                return;
            }
        }
        throw new InvalidDataException("Conversation conditions did not terminate.");
    }

    private bool Flag(int value)
    {
        var flag = value & 31; B(0x10, flag); W(0x12, flag >> 3); B(0x11, data.ReadByte(0x039B9B + (flag & 7)));
        return (B(0x170 + W(0x12)) & B(0x11)) != 0;
    }
    private bool HasActiveParty(int identity)
    {
        B(0, identity);
        for (var slot = 0; slot < 9; slot++)
            if (B(0xB00 + slot * 32) >= 0xC0 && B(0xB1C + slot * 32) == identity) return true;
        return false;
    }
    private void Message(int message) { W(0x72C, message); B(0x71B, 128); B(0x72A, 0); }
    private void StartScript(int script) { B(0x1D8, script); B(0x1648, 128); }
}
