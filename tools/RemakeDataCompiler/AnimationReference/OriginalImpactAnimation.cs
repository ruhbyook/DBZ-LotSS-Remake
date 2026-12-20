using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// The shared display update at 05:E102, called once from the second primary actor.
// WRAM includes retained 7E:9000 decompression scratch and the 7F:0000 graphics buffer.
public sealed class OriginalImpactAnimation
{
    private readonly OriginalEffectData data;
    private readonly EffectVmMemory memory;
    private readonly List<OriginalPpuWrite> ppuWrites = new();
    private readonly OriginalTileMapBuffer tileMap;

    public OriginalImpactAnimation(OriginalEffectData data, EffectVmMemory memory)
    {
        this.data = data ?? throw new ArgumentNullException(nameof(data));
        this.memory = memory ?? throw new ArgumentNullException(nameof(memory));
        if (memory.Bytes.Length != 0x20000) throw new ArgumentException("Impact animation requires full 128 KiB WRAM.", nameof(memory));
        tileMap = new(data, memory);
    }

    private int B(int address) => memory.ReadByte(address);
    private int W(int address) => memory.ReadWord(address);
    private void B(int address, int value) => memory.WriteByte(address, value);
    private void W(int address, int value) => memory.WriteWord(address, value);
    private int Tier => B(0x1540);
    private int Active => (B(0x14C2) & 1) == 0 ? 0x1400 : 0x1440;
    private void Ppu(int register, int value) => ppuWrites.Add(new(register, (byte)value));

    public IReadOnlyList<OriginalPpuWrite> LoadTierGraphics(byte tier)
    {
        ppuWrites.Clear();
        // E094/E09B retain the resource-table byte offset before decompression.
        W(0, data.ReadByte(0x1D92B2 + tier) * 3);
        LoadResource(data.ImpactResourcePointer(tier));
        return ppuWrites.ToArray();
    }

    // 05:E018. The caller selects lane 1541; unlike the high-power wrapper, this has no BP gate.
    public IReadOnlyList<OriginalPpuWrite> StartTierGraphics(byte tier)
    {
        B(0x1540, tier);
        var writes = LoadTierGraphics(tier); var lane = B(0x1541);
        var destination = lane is 0x10 or 0x11
            ? (Active == (lane == 0x10 ? 0x1400 : 0x1440) ? 0 : 0x1000)
            : ((lane + 1) & 15) << 12;
        W(0x801, destination); W(0x806, Math.Min(W(0x89), 0x800)); W(0x803, 0);
        B(0x805, 0x7F); B(0x800, 0x80); B(0x808, 0);
        var sync = (lane - 1) & 255; B(0x1502 + (sync < 4 ? sync : 0), tier);
        return writes;
    }

    // 05:FF33 is independent of the shared 1546 latch and also runs after disabled actors.
    public OriginalImpactTick ExecuteSideLaneTick()
    {
        ppuWrites.Clear();
        if (B(0x1551) == 0) return new(null, []);
        var opposing = Active == 0x1400 ? 0x1440 : 0x1400;
        if (B(0x1551) == 0x80)
        {
            LoadResource(data.ImpactResourcePointer(0x96));
            W(0x801, Active == 0x1440 ? 0 : 0x1000); W(0x806, W(0x89)); W(0x803, 0);
            B(0x805, 0x7F); B(0x800, 0x80); B(0x808, 0);
            for (var i = 0; i < 32; i++) B(0x3C0 + i, data.ReadByte(0x17C159 + i));
            B(0x715, B(0x715) + 1);
            W(0x1562, 0x68); W(0x156A, 0x68); B(0x1560, 0xAE); B(0x1568, 0xAD);
            var flags = B(0x1566) | (opposing == 0x1440 ? 0 : 0x40);
            B(0x1566, flags); B(0x156E, flags); B(0x1561, 0); B(0x1569, 0);
            B(0x1551, B(0x1551) + 1);
        }
        if ((B(0xB9) & 0x80) != 0)
        {
            W(0x1564, W(0x1564) + (opposing == 0x1440 ? 3 : -3));
            B(0x1562, B(0x1562) - 1);
            if (B(0x1562) < 0x40) { B(0x1551, 0); B(0x1560, 0); B(0x1568, 0); }
        }
        else { W(0x1564, W(opposing + 0x24)); W(0x156C, W(opposing + 0x24)); }
        return new(0xFF33, ppuWrites.ToArray());
    }

    public OriginalImpactTick ExecuteTick()
    {
        ppuWrites.Clear();
        if ((B(0x1546) & 0x80) == 0) return new(null, []);
        if (Tier >= 156) throw new InvalidDataException($"Invalid impact tier ${Tier:X2}.");
        var handler = data.ReadWord(0x05E117 + Tier * 2);
        switch (handler)
        {
            case 0xF410: InitializeTimedObjects(); break;
            case 0xF480: UpdateFourPhase(); break;
            case 0xF54F: UpdateBeam(); break;
            case 0xE446: UpdatePurpleCometCollision(); break;
            case 0xE5AA: UpdateQuadKienzanImpact(); break;
            case 0xEC61: UpdateQuadKienzanFlight(); break;
            case 0xE565:
            {
                // Purple Comet Hurricane alternates the high coordinate byte
                // and flip flag before returning to its fixed low-byte path.
                var phase = B(0x1546); B(0x1546, phase + 1);
                if (phase == 0x80) { B(0x1558, 0x85); W(0x155A, 0x60); W(0x155C, 0x80); }
                else if (phase < 0xA0) { B(0x155B, phase & 4); B(0x155F, (phase & 4) ^ 4); }
                else if (phase >= 0xC0) { B(0x1546, 0); B(0x1558, 0); B(0x155F, 0); }
                else { B(0x155A, ((phase & 4) >> 1) | 0x60); B(0x155B, 0); }
                break;
            }
            case 0xE61B: UpdateNappaMovingImpact(); break;
            case 0xE655:
            case 0xE659:
            {
                // Kikoho's two impact roots use byte coordinates: their
                // decrements wrap without borrowing into the retained high bytes.
                var root = handler == 0xE655 ? 0xA5 : 0xA4;
                B(0, root);
                if (B(0x1546) == 0x80)
                {
                    B(0x1558, root); B(0x1568, root);
                    B(0x155A, 0); B(0x155C, 0);
                    B(0x156A, 0x80); B(0x156C, 0x80);
                    B(0x155F, 0x80); B(0x156F, 0x80);
                    B(0x156E, B(0x155E)); B(0x1569, B(0x1559));
                }
                B(0x155A, B(0x155A) - 3); B(0x156A, B(0x156A) - 2);
                B(0x1546, B(0x1546) + 1);
                if (B(0x1546) == 0)
                {
                    B(0x1558, 0); B(0x1568, 0); B(0x155F, 0); B(0x156F, 0);
                }
                break;
            }
            case 0xE6D6: UpdateKakusanHaColumn(); break;
            case 0xE7FF:
                // Sokidan's root cycles on the original word timer's
                // division remainder; returning effects use the second root.
                var rootOffset = unchecked((byte)(B(0xB7) - 0x36));
                B(0x1558, ((rootOffset < 2 ? rootOffset : 1) | 0x80) + ((W(0x51) >> 2) % 3));
                W(0x155A, B(Active + 1) == 0x21 ? 0x44 : 0x60);
                W(0x155C, 0x70); B(0x155E, B(0x155E) | 0x20);
                break;
            case 0xE845:
                // 05:E845: counted two-stage Super Blast root, with byte wrap.
                B(0, 0x80); B(0x1546, B(0x1546) + 1);
                if (B(0x1546) >= 0xBC) { B(0x1546, 0); B(0x1558, 0); }
                else
                {
                    if (B(0x1546) >= 0x9E) B(0, B(0) + 1);
                    B(0x1558, B(0) + ((B(0x1546) >> 2) & 1));
                    W(0x155A, 0x4C); W(0x155C, 0x70); B(0x155E, B(0x155E) | 0x20);
                }
                break;
            case 0xE8DC:
                // 05:E8DC: initialize once, then move until the Y subtraction borrows.
                if (B(0x1546) == 0x80)
                {
                    B(0x1558, 0x90); W(0x155A, 0x50); W(0x155C, 0x90);
                    B(0x155E, B(0x155E) | 0x40); B(0x1546, B(0x1546) + 1);
                }
                else
                {
                    var oldY = W(0x155A); W(0x155C, W(0x155C) - 4); W(0x155A, oldY - 2);
                    if (oldY < 2) { B(0x1546, 0); B(0x1558, 0); }
                }
                break;
            case 0xE9A2:
                // 05:E9A2: phase bit1 chooses X; only nonzero clock&3 advances.
                W(0x155C, (B(0x1546) & 2) == 0 ? 0x70 : 0x90); W(0x155A, 0x50);
                B(0x155E, B(0x155E) | 0x20); B(0x1558, 0x92);
                if ((B(0x51) & 3) != 0)
                { B(0x1546, B(0x1546) + 1); if (B(0x1546) == 0) B(0x1558, 0); }
                break;
            case 0xE87F:
                if (B(0x1546) < 0x8A)
                {
                    B(0x1558, 0x97); W(0x155A, 0x40); W(0x155C, 0xC0);
                    B(0x155E, B(0x155E) | 0x80); B(0x1546, B(0x1546) + 1);
                }
                else
                {
                    if (B(0x1558) != 0x93) B(0x1558, (B(0x155C) >> 5) + 0x91);
                    W(0x155C, W(0x155C) - 3); W(0x155A, W(0x155A) + 2);
                    if (W(0x155A) >= 0xF0) { B(0x1546, 0); B(0x1558, 0); }
                }
                break;
            case 0xF0EA:
            case 0xF0EE:
                B(0x1558, handler == 0xF0EA ? 0x9C : 0x82);
                if (B(0x1546) == 0x80)
                {
                    W(0x155A, 0xFFE0); W(0x155C, 0x80); B(0x1546, 0x81);
                }
                else W(0x155A, W(0x155A) + 3);
                break;
            case 0xE6B1:
                B(0x1546, B(0x1546) + 1);
                if (B(0x1546) >= 0xBC) { B(0x1546, 0); B(0x1560, 0); }
                else
                {
                    B(0x1560, ((B(0x1546) >> 2) & 1) + 0x81);
                    W(0x1562, 0x60); W(0x1564, 0x60);
                }
                break;
            // 05:F6EF/F6F4/F6F9 select row-table offsets, then join F71A.
            case 0xF6EF: LoadSymmetricImpact(0x9E); break;
            case 0xF6F4: LoadSymmetricImpact(0xC4); break;
            case 0xF6F9: LoadSymmetricImpact(0xEA); break;
            case 0xEF5A: UpdateExpandingImpact(); break;
            case 0xF06A: UpdateFlyingImpact(); break;
            case 0xF167: UpdateSkillBeam(); break;
            case 0xF156:
                // 85:F156 uses a fixed word map, then shares EAA4's
                // transfer/selected-lane reset. It does not decompress graphics.
                ClearTileMaps(); B(2, 0x17); W(0, 0x8464);
                tileMap.LoadWords(0x178464);
                Transfer(); SelectTransferLane(); ResetLane();
                break;
            case 0xEF26:
                if (B(0x1546) == 0x80) UpdateExpandingImpact();
                else
                {
                    W(0x155C, W(0x155C) + ((B(0xB9) & 1) == 0 ? -2 : 2));
                    W(0x155A, W(0x155A) - 2); UpdateExpandingImpact();
                    if (B(0x1559) == 8) B(0x1559, 2);
                }
                break;
            case 0xED46: UpdateSpiritBombImpact(0x83); break;
            case 0xED4A: UpdateSpiritBombImpact(); break;
            case 0xED88: UpdateCountedRoot(0x1560, (((B(0x1546) + 1) >> 2) & 1) + 0x81, 0x60, 0x70); break;
            case 0xEDB4:
                // 05:EDB4-EDFA: Kamehameha's small-body root uses byte coordinates.
                // The active graphics family selects one of three coordinate pairs.
                B(0x1546, B(0x1546) + 1);
                if (B(0x1546) >= 0xBC) { B(0x1546, 0); B(0x1558, 0); }
                else
                {
                    B(0x1558, ((B(0x1546) >> 2) & 1) + 0x81);
                    B(0x155B, 0); B(0x155D, 0);
                    var offset = B(Active + 0x34) switch { 5 => 2, 7 => 4, _ => 0 };
                    B(0x155A, data.ReadByte(0x05EDFB + offset));
                    B(0x155C, data.ReadByte(0x05EDFC + offset));
                }
                break;
            case 0xEE01: UpdateMasenkoImpact(); break;
            case 0xEE5E: UpdateMoonImpact(); break;
            case 0xEE99: UpdateRisingMoon(); break;
            case 0xEED4: UpdateSuperBlastImpact(); break;
            case 0xEFCC: UpdateOozaruImpact(); break;
            case 0xEB36: UpdateOozaruOrb(); break;
            case 0xEB31: UpdateOozaruOrb(0x0600); break;
            case 0xECE4: UpdateOozaruProjectile(); break;
            case 0xF119:
                ClearTileMaps();
                for (var offset = 0x280; offset < 0x380; offset += 2) W(0x10000 + offset, 1);
                Transfer(); SelectTransferLane(); ResetLane();
                break;
            case 0xF6FE: LoadSymmetricImpact(0x112); break;
            case 0xF703: LoadSymmetricImpact(0x13E); break;
            case 0xF708: LoadSymmetricImpact(0); break;
            case 0xF70D: LoadSymmetricImpact(0x2E); break;
            case 0xF712: LoadSymmetricImpact(0x58); break;
            case 0xF717: LoadSymmetricImpact(0x7C); break;
            case 0xF7CA: LoadTileMap(18, ShouldMirrorSkillImpact()); break;
            case 0xF820: LoadTileMap(21, B(0xB7) == 0x28); break;
            case 0xF76B: LoadTileMap(0, false); W(0x806, 0x800); break;
            case 0xF77A: LoadTileMap(3, false); break;
            case 0xF7B3: LoadTileMap(9, false); W(0x806, 0x800); break;
            case 0xF7C2: LoadTileMap(12, false); break;
            case 0xF782:
                if (B(0x1546) != 0x82)
                {
                    LoadGraphicsHalf();
                    for (var i = 0; i < 16; i++) B(0x11760 + i, 0);
                }
                else LoadTileMap(Tier == 9 ? 6 : Tier == 12 ? 15 : 24, B(0xB7) is 0x54 or 0x55 or 0x3D);
                break;
            case 0xE97B:
                // 05:E97B: Galick Gun's alternating impact root, fixed
                // position and byte timer, including its wrap at FF.
                B(0x1546, B(0x1546) + 1);
                if (B(0x1546) >= 0xBC) { B(0x1546, 0); B(0x1560, 0); }
                else
                {
                    B(0x1560, ((B(0x1546) >> 2) & 1) | 0x84);
                    W(0x1562, 0x40); W(0x1564, 0xB8);
                }
                break;
            case 0xE9D4: UpdateArrivingSpiritBomb(); break;
            case 0xE921:
                if (B(0x1546) == 0x80)
                {
                    B(0x1560, 0x90); W(0x1562, 0x48); W(0x1564, 0xA8); B(0x1566, 0xC0);
                    W(0x1558, 0x1091); W(0x155A, 0x40); W(0x155C, 0xA0); B(0x155E, 0);
                    B(0x1546, B(0x1546) + 1);
                }
                else
                {
                    W(0x1564, W(0x1564) - 4); W(0x1562, W(0x1562) + 2);
                    if (W(0x1562) >= 0xE0) { B(0x1546, 0); B(0x1560, 0); }
                }
                break;
            case 0xEA0E: UpdateDepartingSpiritBomb(); break;
            case 0xEA52: LoadWordTileMap(0x1093ED + (Tier - 0x83) * 2, 0x10); break;
            case 0xEAD0:
                LoadResource(0x100000 | data.ReadWord(0x1093ED + (Tier - 0x83) * 2));
                Transfer(); SelectTransferLane(); ResetLane();
                break;
            case 0xEA6F: LoadWordTileMap(0x1EC0C6 + (Tier - 0x51) * 2, 0x1E); break;
            case 0xEA8C: LoadWordTileMap(0x17969C + (Tier - 0x30) * 2, 0x17); break;
            case 0xEAEB: UpdateAlternatingVegetaImpact(); break;
            case 0xE24F: B(0x1546, 0); break;
            case 0xE253: B(0x1511, B(0x1541)); B(0x1521, B(0x1541)); B(0x1546, 0); break;
            case 0xE260: UpdateStrongImpact(); break;
            case 0xE2BD: UpdateCountedRoot(0x1558, 0x91, B(0xB7) == 0x28 ? 0x72 : 0x58, B(0xB7) == 0x28 ? 0xA0 : 0x70); break;
            case 0xE2F8: UpdateCountedRoot(0x1560, ((B(0x1546) + 1) >> 2 & 1) | 0x82, 0x68, 0x90); break;
            case 0xE31F: UpdateCountedRoot(0x1560, 0xA7, 0x24, 0x88); break;
            case 0xE342: UpdateScatteredImpact(4, 0x80); break;
            case 0xE347: UpdateScatteredImpact(6, 0x84); break;
            case 0xE38E: UpdateScatteredBurst(); break;
            default: throw new NotSupportedException($"Original impact tier ${Tier:X2}, handler $05:{handler:X4} is not implemented.");
        }
        return new(handler, ppuWrites.ToArray());
    }

    // 05:E342/E347 share a timed central root and seven expanding sprites.
    private void UpdateScatteredImpact(int limit, int initialRoot)
    {
        W(0, (initialRoot << 8) | limit);
        if (B(0x1546) == 0x80)
        {
            B(0x1560, B(1)); W(0x1562, 0x58); W(0x1564, 0x80);
            LoadGraphicsHalf(); B(0x1561, 8); return;
        }
        if (B(0x1561) == 0)
        {
            var root = B(0x1560);
            if (root >= B(0))
            {
                if (root == 4) B(0x1560, 0x84);
                B(0x1546, 0); return;
            }
            B(0x1560, (root + 1) | 0x80); B(0x1561, 8); return;
        }
        UpdateScatteredBurst();
    }

    // 05:E38E is also entered directly by transformation tier80. It shares
    // the seven-sprite tail of E342/E347 without their root setup/lifetime.
    private void UpdateScatteredBurst()
    {
        if (B(0x1546) < 0x8A)
        {
            var writer = new OriginalSpriteLayoutWriter(data, memory);
            for (var index = 0; index < 14; index += 2)
            {
                W(0, data.ReadWord(0x05E40E + index)); B(2, 5);
                B(3, B(0x1546) & 0x7F);
                int Coordinate(int offset)
                {
                    var scale = data.ReadByte(0x05E400 + offset);
                    var delta = (scale & 0x7F) * B(3);
                    return data.ReadByte(0x05E3F2 + offset) + ((scale & 0x80) == 0 ? delta : -delta);
                }
                B(0x0A, Coordinate(index)); B(0x0C, Coordinate(index + 1));
                B(3, 0); B(9, 0); writer.Append(cameraRelative: false);
            }
        }
        B(0x1546, B(0x1546) + 1);
    }

    // 05:E5AA: the disc uses word coordinates and changes vertical direction
    // at phase 8C. The next phase selects its root and ends it at C0.
    private void UpdateQuadKienzanImpact()
    {
        var phase = B(0x1546);
        if (phase == 0x80)
        {
            B(0x1558, 0x89); W(0x155A, 0x60); W(0x155C, 0x80);
            B(0x1546, phase + 1); return;
        }
        W(0x155A, W(0x155A) + (phase < 0x8C ? 3 : -3));
        W(0x155C, W(0x155C) + ((B(Active + 0x21) & 1) != 0 ? 3 : -3));
        B(0x1546, phase + 1); phase = B(0x1546);
        if (phase >= 0xC0) { B(0x1558, 0); B(0x1546, 0); }
        else B(0x1558, Math.Min(((phase & 0x7F) >> 3) + 9, 14) | 0x80);
    }

    // 05:EC61 launches four discs along the original word-vector table.
    // Leaving the horizontal byte range advances the disc, then restarts
    // its phase on the next tick; the fourth departure clears the root.
    private void UpdateQuadKienzanFlight()
    {
        if (B(0x1546) == 0x80)
        {
            B(0x1558, 0x87); W(0x155A, 0x40); W(0x155C, 0xC0);
            B(0x1546, 0x81); return;
        }
        var offset = (B(0x1548) << 2) & 255;
        W(0x155A, W(0x155A) + data.ReadWord(0x05ECD4 + offset));
        W(0x155C, W(0x155C) - data.ReadWord(0x05ECD6 + offset));
        B(0x1558, Math.Min((((B(0x155A) - 0x40) & 255) >> 4) + 8, 14) | 0x80);
        if (B(0x155D) == 0) return;
        B(0x1548, B(0x1548) + 1);
        if (B(0x1548) < 4) B(0x1546, 0x80);
        else { B(0x1558, 0); B(0x1546, 0); }
    }

    // 05:E446: opposing roots converge, wait for the middle root, then
    // separate. Object-root timers advance independently of this phase byte.
    private void UpdatePurpleCometCollision()
    {
        var phase = B(0x1546);
        if (phase == 0x80)
        {
            B(0x1558, 0x83); B(0x1560, 0x83); W(0x155A, 0x60); W(0x1562, 0x60);
            W(0x155C, 0xFFD0); W(0x1564, 0x130); B(0x1561, B(0x1559)); B(0x1569, B(0x1559));
            W(0x1566, W(0x155E)); W(0x156E, W(0x155E)); B(0x1546, phase + 1); return;
        }
        if (phase == 0x81)
        {
            W(0x155C, W(0x155C) + 4); W(0x1564, W(0x1564) - 4);
            if (B(0x155C) == 0x80)
            {
                B(0x1558, 0); B(0x1560, 0); W(0x1568, 0x1084); W(0x156A, 0x60); W(0x156C, 0x80); B(0x1546, phase + 1);
            }
            return;
        }
        if (phase == 0x82)
        {
            if (B(0x1569) != 0) return;
            W(0x1568, 0x84); W(0x1558, 0x0880); W(0x1560, 0x0880); B(0x1546, phase + 1); return;
        }
        W(0x155C, W(0x155C) + (phase == 0x83 ? -2 : 2)); W(0x155A, W(0x155A) + 2);
        W(0x1564, W(0x1564) + (phase == 0x83 ? 2 : -2)); W(0x1562, W(0x1562) - 2);
        if (B(0x1559) != 0) return;
        if (B(0x1558) < 6)
        {
            B(0x1558, (B(0x1558) + 1) | 0x80); B(0x1560, B(0x1558)); B(0x1559, 5); B(0x1561, 5); return;
        }
        if (phase == 0x83)
        {
            W(0x155A, 0x60); W(0x1562, 0x60); W(0x155C, 0x80); W(0x1564, 0x80);
            W(0x1558, 0x0880); W(0x1560, 0x0880); B(0x1546, phase + 1);
        }
        else { B(0x1546, 0); B(0x1558, 0); B(0x1560, 0); B(0x1568, 0); }
    }

    // 05:E6D6: build the vertical Kakusan Ha map, upload its tail,
    // then move the retained BG scroll until the unsigned subtraction ends.
    private void UpdateKakusanHaColumn()
    {
        var phase = B(0x1546);
        if (phase == 0x81)
        {
            TransferBeamTail(); Ppu(0x2108, 0x62);
            W(0x17DD, Tier == 0x76 ? 0x100 : 0x140); W(0x17DB, 0);
            B(0x1546, phase + 1); return;
        }
        if (phase != 0x80)
        {
            var previous = W(0x17DD);
            W(0x17DD, previous + (Tier == 0x76 ? -3 : 3));
            if (Tier == 0x76 ? previous < 3 : W(0x17DD) >= 0x240) B(0x1546, 0);
            return;
        }
        ClearTileMaps(); B(2, 0x17); B(6, 0x17);
        W(4, data.ReadWord(0x178010)); W(0, data.ReadWord(0x178028));
        for (var row = 0; row < 0x5C0; row += 0x40)
        {
            W(0x1001E + row, data.ReadWord(0x170000 | W(0)));
            W(0x10020 + row, data.ReadWord(0x170000 | ((W(0) + 2) & 0xFFFF)));
        }
        for (var source = 0; source < 0x28; source += 8)
        for (var column = 0; column < 4; column++)
            W(0x105DC + source / 8 * 0x40 + column * 2,
                data.ReadWord(0x170000 | ((W(4) + source + column * 2) & 0xFFFF)));
        if (Tier != 0x76)
        {
            // The shared routine's other branch flips rows and the tile V bit.
            B(2, 0x7F); W(0, 0);
            for (var top = 0; top < 0x280; top += 0x40)
            for (var column = 0; column < 0x40; column += 2)
            {
                var a = 0x10000 + top + column; var b = 0x107C0 - top + column;
                var value = W(a); W(a, W(b) ^ 0x8000); W(b, value ^ 0x8000);
            }
            W(0x10, 0xFFFF);
            for (var address = 0x107C0; address < 0x10800; address += 2) W(address, 0);
        }
        Transfer(); W(0x806, 0x800); B(0x1546, phase + 1);
    }

    private void InitializeTimedObjects()
    {
        ClearTileMaps();
        var source = 0x1091B5;
        for (var row = 0x28A; row < 0x580; row += 64)
            for (var column = 0; column < 21; column++)
                B(0x10000 + row + column * 2, data.ReadByte(source++));
        int horizontal;
        if ((B(0x1D6) & 0x60) == 0x60) horizontal = W(0x14CD) == 0 ? 0 : 0xFF00;
        else if (Active == 0x1400) horizontal = 0xFFC0;
        else { MirrorTileMap(); horizontal = 0x38; }
        W(0x17DB, horizontal); W(0x17DD, 0);
        Transfer(); B(0xB0, B(0xB0) | 2); B(0x1546, 0);
        new OriginalTimedObjectAnimation(data, memory).InitializeTemplate();
    }

    // 05:EAEB / EB08 alternates compressed graphics every eight ticks. The
    // saved phase survives EB08's lane reset; FF wraps back to the active 80.
    private void UpdateAlternatingVegetaImpact()
    {
        var phase = B(0x1546);
        if ((phase & 7) == 0)
        {
            B(0x1540, Tier ^ 3);
            LoadResource(0x170000 | data.ReadWord(0x17969C + (Tier - 0x30) * 2));
            Transfer(); SelectTransferLane(); ResetLane();
        }
        var next = (phase + 1) & 255;
        B(0x1546, next == 0 ? 0x80 : next);
    }

    // 05:EE5E shares the signed vertical exit at EEBD with EE98.
    private void UpdateMoonImpact()
    {
        if (B(0x1546) == 0x80)
        {
            B(0x1558, 0x82); W(0x155A, 0x60); W(0x155C, 0x80);
            B(0x1546, B(0x1546) + 1); return;
        }
        B(0x1558, B(0xB7) == 0x5A ? 0x82 : ((B(0x1546) >> 2) & 1) | 0x82);
        if (B(0x1546) < 0x9E) { B(0x1546, B(0x1546) + 1); return; }
        W(0x155A, W(0x155A) - 2);
        if ((W(0x155A) & 0x8000) != 0) { B(0x1546, 0); B(0x1558, 0); }
    }

    // 05:EA0E. Depart diagonally until the signed vertical coordinate reaches -16.
    private void UpdateDepartingSpiritBomb()
    {
        if (B(0x1546) == 0x80)
        {
            B(0x1558, 0x8F); W(0x155A, 0x68); W(0x155C, 0xA0);
            B(0x1546, B(0x1546) + 1); return;
        }
        MoveSpiritBomb(0xFFF0);
    }

    // 05:E9D4 holds the initial pose for ten ticks, then grows while approaching.
    private void UpdateArrivingSpiritBomb()
    {
        if (B(0x1546) < 0x8A)
        {
            B(0x1558, 0x93); W(0x155A, 0xA0); W(0x155C, 0xD0);
            B(0x1546, B(0x1546) + 1); return;
        }
        if (B(0x1558) != 0x97) { B(0, B(0x155C) >> 5); B(0x1558, 0x99 - B(0)); }
        MoveSpiritBomb(0x40);
    }

    private void MoveSpiritBomb(int boundary)
    {
        W(0, boundary); W(0x155C, W(0x155C) - 3); W(0x155A, W(0x155A) - 2);
        if (W(0x155A) == boundary) { B(0x1546, 0); B(0x1558, 0); }
    }

    // 05:ED46/ED4A enter the same counted divide-by-three animation with
    // distinct roots for the fully charged and ordinary Spirit Bomb impact.
    private void UpdateSpiritBombImpact(int root = 0x80)
    {
        B(0, root); B(0x1546, B(0x1546) + 1);
        if (B(0x1546) >= 0xBC)
        {
            B(0x1546, 0); B(0x1558, 0); return;
        }
        B(0x1558, root + B(0x1546) % 3);
        W(0x155A, 0x68); W(0x155C, 0xA0);
    }

    // 05:EE01. Counted object; effect29 also selects by the active actor's pose.
    private void UpdateMasenkoImpact()
    {
        B(0x1546, B(0x1546) + 1);
        if (B(0x1546) >= 0xBC)
        {
            B(0x1546, 0); B(0x1558, 0); return;
        }
        B(0x1558, ((B(0x1546) >> 2) & 1) | 0x82);
        B(0x155B, 0); B(0x155D, 0);
        var effect = B(0xB7);
        var offset = effect == 0x29 ? (B(Active + 0x34) == 0x0E ? 2 : 0) : effect == 0x30 ? 4 : 6;
        var coordinates = 0x05EE56 + offset;
        B(0x155A, data.ReadByte(coordinates)); B(0x155C, data.ReadByte(coordinates+1));
    }

    // 05:EE99 raises the moon until the signed word coordinate crosses the top.
    private void UpdateRisingMoon()
    {
        if (B(0x1546) == 0x80)
        {
            B(0x1558, 0x82); W(0x155A, 0xD0); W(0x155C, 0x70); B(0x155E, B(0x155E) | 0x20);
            B(0x1546, B(0x1546) + 1); return;
        }
        var next = (W(0x155A) - 2) & 65535; W(0x155A, next);
        // BPL retains the preceding 16-bit subtraction flags across SEP.
        if ((next & 0x8000) != 0) { B(0x1546, 0); B(0x1558, 0); }
    }

    // 05:ECE4 waits for the root timer, then advances the projectile until its X high byte is nonzero.
    private void UpdateOozaruProjectile()
    {
        if (B(0x1546) == 0x80)
        {
            B(0x1558, 0x87); B(0x1559, 10); W(0x155A, 0x40); W(0x155C, 0xC0);
            B(0x1546, B(0x1546) + 1); return;
        }
        if (B(0x1559) != 0) return;
        W(0x155A, W(0x155A) + 2); W(0x155C, W(0x155C) - 3);
        B(0x1558, Math.Min((((B(0x155A) - 0x40) & 255) >> 4) + 8, 14) | 0x80);
        if (B(0x155D) != 0) { B(0x1558, 0); B(0x1546, 0); }
    }

    // 05:EB36 oscillates a root using independent horizontal and vertical fixed-point velocities.
    private void UpdateOozaruOrb(int roots = 0x0E09)
    {
        W(0x10, roots);
        if (B(0x1546) == 0x80)
        {
            B(0x1558, (roots & 255) | 0x80); W(0x155A, 0x70); W(0x155C, 0x80);
            B(0x1547, 1); W(0x1548, 0x300); W(0x154A, 0x80);
            B(0x154C, 4); W(0x154D, 0); W(0x154F, 0x80);
            B(0x1546, B(0x1546) + 1); return;
        }
        B(1, B(0x1549)); B(2, 0);
        var left = B(0x1547) == 1;
        var horizontal = (W(0x155C) + (left ? -1 : 1) * W(1)) & 65535;
        W(0x155C, horizontal);
        if (left && horizontal < 0x80) B(0x154C, 4);
        if (!left && horizontal >= 0x80) B(0x154C, 8);
        if (left ? horizontal < 0x70 : horizontal >= 0x90)
        {
            W(0x154A, W(0x154A) + 6);
            var next = W(0x1548) - W(0x154A); W(0x1548, next < 0 ? 0 : next);
        }
        else W(0x1548, W(0x1548) + W(0x154A));
        // The branch retains the flags from the preceding 16-bit load across SEP.
        if (W(0x1548) == 0) B(0x1547, B(0x1547) ^ 3);
        B(1, B(0x154E));
        var up = B(0x154C) == 4;
        var vertical = (W(0x155A) + (up ? -1 : 1) * W(1)) & 65535;
        W(0x155A, vertical);
        if (up ? vertical < 0x50 : vertical >= 0x60)
        {
            var next = W(0x154D) - W(0x154F); W(0x154D, next < 0 ? 0 : next);
        }
        else W(0x154D, W(0x154D) + W(0x154F));
        B(0x1546, B(0x1546) + 1);
        B(0x1558, Math.Min(((B(0x1546) & 127) >> 4) + B(0x10), B(0x11)) | 0x80);
    }

    // 05:EFCC repeats the root animation until phase83, using the root's independent timer.
    private void UpdateOozaruImpact()
    {
        void Start()
        {
            B(0x1558, 0x87); W(0x155A, 0x48); W(0x155C, 0x78);
            B(0x1546, B(0x1546) + 1); B(0x1559, 8);
        }
        if (B(0x1546) == 0x80) { Start(); return; }
        if (B(0x1559) != 0) return;
        if (B(0x1558) < 9) { B(0x1558, (B(0x1558) + 1) | 0x80); B(0x1559, 8); return; }
        if (B(0x1546) < 0x83) Start();
        else B(0x1546, 0);
    }

    // 05:EF5A uses the independently clocked object root 1558/1559, not a fixed frame count.
    private void UpdateExpandingImpact()
    {
        if (B(0x1546) == 0x80)
        {
            B(0x1558, 0x80); W(0x155A, 0x54);
            var x = 0x80;
            if (B(Active + 0x34) != 3)
            {
                B(0x155A, 0x58);
                var effect = B(0xB7);
                if (effect is not (0x50 or 0x31 or 0x27))
                {
                    if (effect == 0x29) x = (B(Active + 0x34) & 0xFE) == 0x18 ? 0x70 : 0x80;
                    else x = (B(Active + 0x21) & 0x7F) == 0x19 ? 0x90 : 0x70;
                }
            }
            W(0x155C, x); LoadGraphicsHalf(); B(0x1559, 8); return;
        }
        if (B(0x1559) != 0) return;
        if (B(0x1558) >= 6) { B(0x1546, 0); return; }
        B(0x1558, (B(0x1558) + 1) | 0x80); B(0x1559, 8);
    }

    private void UpdateStrongImpact()
    {
        if (B(0x1546) == 0x80)
        {
            B(0x1566, B(0x155E)); B(0x156E, B(0x155E)); B(0x1561, 0); B(0x1569, 0);
            var objects = new OriginalObjectAnimation(data, memory);
            objects.RandomizeGroup(8); objects.RandomizeGroup(16);
            W(0x155A, 0x60); W(0x155C, 0x80); B(0x1558, 0x9D); B(0x1559, 8);
        }
        else if (B(0x1559) == 0)
        {
            B(0x1558, (B(0x1558) >= 0x1F ? 0x1C : B(0x1558)) + 0x81); B(0x1559, 8);
        }
        // The original increments twice even while the independently clocked object timer is waiting.
        B(0x1546, B(0x1546) + 2);
        if (B(0x1546) == 0) { B(0x1558, 0); B(0x1560, 0); B(0x1568, 0); }
    }

    private bool ShouldMirrorSkillImpact()
    {
        var effect = B(0xB7);
        if ((effect == 0x24 && B(Active + 0x34) == 5) ||
            (effect == 0x29 && B(Active + 0x34) == 0x16)) return true;
        if (effect is 0x31 or 0x36 or 0x37 or 0x57 or 0x5D ||
            (effect == 0x5E && B(Active + 1) != 0x30)) return Active == 0x1440;
        return effect is 0x54 or 0x55 or 0x3D;
    }

    private void UpdateFlyingImpact()
    {
        if (B(0x1546) == 0x80)
        {
            W(0x155C, Active == 0x1400 ? 0xFFE0 : 0x120);
            B(0x1546, 0x81); return;
        }
        var pose = Tier switch
        {
            0x7F => 0xA6, 0x6E => 0x9A, 0x6B => 0x98, 0x67 => 0x85, 0x70 => 0x84,
            _ => ((Tier & 4) >> 2) | 0x98
        };
        B(0x1558, pose); W(0x155C, W(0x155C) + (Active == 0x1400 ? 6 : -6));
        W(0x155A, AdjustImpactPosition(0x300) >> 3);
        if (Active == 0x1400) B(0x155E, B(0x155E) | 0x40);
    }

    private int AdjustImpactPosition(int value) => (value + ((B(0x14C7) & 2) != 0
        ? data.ReadWord(0x05F3A2 + B(0x14D4) * 2) : 0)) & 0xFFFF;

    // 05:F353 returns the side comparison's Z flag while preserving A.
    private bool SkillBeamFacesRight => B(0xB9) == 0x81 ? Active == 0x1400 : Active == 0x1440;

    private void UpdateSkillBeam()
    {
        var index = (Tier & 15) * 2;
        if (B(0x1546) == 0x80)
        {
            ClearTileMaps();
            var pointer = 0x170000 | data.ReadWord(0x178000 + index);
            W(0x12, pointer); B(0x14, 0x17); // 05:F2A3..F2AB's retained map pointer.
            var origin = AdjustImpactPosition(data.ReadWord(pointer));
            var destination = origin;
            var row = origin;
            var terminated = false;
            for (var offset = 2; offset < 0x8000; offset += 2)
            {
                var value = data.ReadWord(pointer + offset);
                if (value == 0xFFFF) { terminated = true; break; }
                W(0x10000 + destination, value); destination = (destination + 2) & 0xFFFF;
                if ((destination & 0x3F) == 0) { row = (row + 0x40) & 0xFFFF; destination = row; }
            }
            if (!terminated) throw new InvalidDataException("Unterminated skill beam map.");
            B(Active + 0x21, 0);
            if (!SkillBeamFacesRight) MirrorTileMap();
            Transfer();
            W(0x809, 0x6500); W(0x80B, 0x800); W(0x80E, 0x280);
            B(0x80D, 0x7F); B(0x808, 0x80); B(0x810, 0);
            W(0x17DB, 0x100); W(0x17DD, 0xFFF8); B(0xB0, B(0xB0) & 0xFD);
            Ppu(0x2108, 0x61); B(0x1546, B(0x1546) + 1);
            B(Active + 0x21, 2); W(Active + 0x26, 0x100);
            var x = (origin & 0x3F) << 2;
            W(Active + 0x24, SkillBeamFacesRight ? x : 0x100 - x);
            return;
        }
        if (B(0x1546) != 0x82)
        {
            if (B(0x17DC) == 0)
            {
                if (Tier is 0x1A or 0x1B)
                {
                    LoadResource(data.ImpactResourcePointer((byte)Tier)); Transfer();
                    W(0x801, 0x3400); W(0x806, 0x200); W(0x803, 0x800);
                }
                B(0x1546, B(0x1546) + 1);
            }
        }
        else if (B(0x17DC) != (SkillBeamFacesRight ? 0xFF : 0))
        {
            var pointer = 0x170000 | data.ReadWord(0x178018 + index);
            if (index == 0x0E && Active != 0x1440) pointer += 0x0C;
            var length = data.ReadWord(pointer);
            W(0x12, pointer); B(0x14, 0x17); W(0x15, length << 3);
            var destination = ((AdjustImpactPosition(0xCAC0) >> 1) - ((length << 3) & 0xFFFF)) & 0xFFFF;
            if ((B(0x17DC) & 1) != 0) destination &= 0xFBFF;
            if (!SkillBeamFacesRight) destination ^= 0x400;
            destination |= (B(0x17DB) >> 3) & 0xFE;
            var transfer = FreeTransfer();
            for (var i = 0; i < 2; i++)
            {
                var sourceOffset = data.ReadByte(pointer) * B(0x1548);
                W(i == 0 ? 0x18 : 0x1A, sourceOffset);
                B(0x1548, B(0x1548) + 1);
                if (((data.ReadByte(pointer + 2) - 1) & 255) < B(0x1548)) B(0x1548, 0);
                var entry = transfer + i * 8;
                W(entry + 1, destination + i); W(entry + 6, length); W(entry + 3, pointer + 4 + sourceOffset);
                B(entry + 5, 0x17); B(entry, 0x81);
            }
            B(transfer + 16, 0);
        }
        B(0xB0, B(0xB0) & 0xFD);
        if (B(Active + 0x21) == 2) { B(0xB0, B(0xB0) | 2); W(0x17DB, 0x80 - W(Active + 0x24)); }
    }

    private void LoadSymmetricImpact(int index)
    {
        ClearTileMaps();
        var y = 0;
        for (; y < 0x1000; y += 64, index += 2)
        {
            var pointer = data.ReadWord(0x108ADD + index);
            W(0, pointer);
            if (pointer == 0) break;
            B(2, 0x10);
            // 05:F732's BCS skips the vertical flip for table indices >= 9E.
            SymmetricRow(0x100000 | pointer, y, index < 0x9E && y >= 0x300 ? 0x80 : 0);
        }
        if (y == 0x1000) throw new InvalidDataException("Unterminated symmetric impact map.");
        Transfer(); SelectTransferLane(); ResetLane();
        if ((B(0x1D6) & 0x60) == 0x60) W(0x17DD, 0xFFF0);
        if (B(0xB7) < 0x20) B(0xB0, B(0xB0) | 2);
    }

    // 05:E61B/E68A: two moving objects; all coordinate changes are low-byte only.
    private void UpdateNappaMovingImpact()
    {
        if (B(0x1546) == 0x80)
        {
            B(0x1558, 0xA5); B(0x1568, 0xA5); B(0x155A, 0); B(0x155C, 0);
            B(0x156A, 0x80); B(0x156C, 0x80); B(0x155F, 0x80); B(0x156F, 0x80);
            B(0x156E, B(0x155E)); B(0x1569, B(0x1559));
        }
        var direction = (B(0x14C2) & 1) == 0 ? 1 : -1;
        B(0x155C, B(0x155C) + direction * 6); B(0x156C, B(0x156C) + direction * 4);
        B(0x1546, B(0x1546) + 1);
        if (B(0x1546) == 0)
        { B(0x1558, 0); B(0x1568, 0); B(0x155F, 0); B(0x156F, 0); }
    }

    // 05:EED4: a byte timer selects the alternating orb and its effect-specific position.
    private void UpdateSuperBlastImpact()
    {
        B(0x1546, B(0x1546) + 1);
        if (B(0x1546) >= 0xBC) { B(0x1546, 0); B(0x1558, 0); return; }
        B(0x1558, ((B(0x1546) >> 2) & 1) | 0x80);
        B(0x155B, 0); B(0x155D, 0);
        var offset = B(0xB7) == 0x38 ? 0 : B(0xB7) == 0x3D ? 2 : 4;
        B(0x155A, data.ReadByte(0x05EF20 + offset));
        B(0x155C, data.ReadByte(0x05EF21 + offset));
        if (offset == 2) B(0x1558, 0x80);
    }

    private void UpdateCountedRoot(int root, int pose, int y, int x)
    {
        B(0x1546, B(0x1546) + 1);
        if (B(0x1546) >= 0xBC) { B(0x1546, 0); B(root, 0); return; }
        B(root, pose); W(root + 2, y); W(root + 4, x);
    }

    private void UpdateFourPhase()
    {
        if (B(0x1547) != 0)
        {
            B(0x1547, B(0x1547) + 1);
            if (B(0x1547) >= 3)
            {
                var next = (B(0x1546) + 1) & 255;
                B(0x1546, next < 0x84 ? next : 0); B(0x1547, 0);
            }
            else if (B(0x1547) == 2)
            {
                LoadResource(data.ImpactResourcePointer((byte)Tier));
                for (var x = 0; x < 16; x += 2) { W(0x11000 + x, 0); W(0x11020 + x, 0xFF00); }
                Transfer(); W(0x801, 0x3800); W(0x806, W(0x89) - 0x1000); W(0x803, 0x1000);
            }
            return;
        }
        ClearTileMaps(); B(0x1547, 1);
        var table = Tier == 3 ? 0x108ED4 : 0x108F8C;
        var rows = 0x100000 | data.ReadWord(table + (B(0x1546) & 3) * 2);
        for (var row = 0; row < 22; row++)
        {
            var pointer = 0x100000 | data.ReadWord(rows + row * 2);
            SymmetricRow(pointer, row * 64, Tier != 3 && B(0x1546) == 0x83 ? 1 : 0);
        }
        Transfer(); W(0x17DB, 0); W(0x17DD, 0); B(0xB0, B(0xB0) | 2);
    }

    // F8B2 deliberately writes a blank cell's low byte twice, leaving its high byte retained.
    private void SymmetricRow(int pointer, int y, int attributes)
    {
        var margin = (data.ReadByte(pointer++) * 2) & 255;
        var right = (0x40 - margin) & 255;
        W(4, 0); B(6, 0x7F); B(8, margin); B(9, right); B(3, attributes);
        W(0, pointer);
        do
        {
            var column = y & 0x3F;
            if (column < margin || column >= right) B(0x10000 + y, 0);
            else
            {
                B(0x10000 + y, data.ReadByte(pointer)); B(0x10001 + y, attributes);
                if (((y + 2) & 0x1F) == 0) attributes |= 0x40;
                else
                {
                    if (((y + 2) & 0x20) == 0) pointer++;
                    else { pointer--; attributes |= 0x40; }
                }
                W(0, pointer); B(3, attributes);
            }
            y += 2;
        } while ((y & 0x3F) != 0);
    }

    private void UpdateBeam()
    {
        if (B(0x1546) == 0x80)
        {
            ClearTileMaps();
            // 05:F60F..F639 retains the row writer's direct-page bank and
            // attribute bytes, including the switch for the final four rows.
            W(0, 0); B(2, 0x7F); B(3, 0);
            var rows = new[] { (0x1D6, 0, 0), (0x216, 0, 0), (0x256, 0, 0), (0x296, 0, 0),
                (0x2D6, 45, 0x80), (0x316, 30, 0x80), (0x356, 15, 0x80), (0x396, 0, 0x80) };
            var cursor = 0;
            for (var i = 0; i < rows.Length; i++)
            {
                var (position, start, attributes) = rows[i];
                if (i == 4) B(3, 0x80);
                if (i >= 4) cursor = start;
                var y = position + (B(0xB7) < 0x12 ? 0x80 : 0);
                byte last = 0;
                for (var cell = 0; cell < 15; cell++)
                {
                    last = data.ReadByte(0x108CF0 + cursor++);
                    B(0x10000 + y++, last); B(0x10000 + y++, attributes);
                }
                while ((y & 0x3F) != 0) { B(0x10000 + y++, last); B(0x10000 + y++, attributes); }
            }
            B(Active + 0x21, 0);
            if (Active != 0x1440) MirrorTileMap();
            Transfer(); TransferBeamTail(); W(0x17DB, 0x100); W(0x17DD, 0xFFF8);
            Ppu(0x2108, 0x61); B(0x1546, B(0x1546) + 1); return;
        }
        if (B(0x1546) != 0x82)
        {
            if (B(0x17DC) == 0) B(0x1546, B(0x1546) + 1);
        }
        else if (B(0x17DC) != (Active == 0x1440 ? 0xFF : 0))
        {
            var transfer = FreeTransfer();
            var destination = ((B(0x17DC) & 1) != 0 ? 0x60E0 : 0x64E0) + (B(0xB7) < 0x12 ? 0x40 : 0);
            if (Active != 0x1440) destination ^= 0x400;
            destination |= (B(0x17DB) >> 3) & 0xFE;
            for (var i = 0; i < 2; i++)
            {
                var offset = transfer + i * 8;
                W(offset + 1, destination + i); W(offset + 6, 0x10); W(offset + 3, 0x8D2C);
                B(offset + 5, 0x10); B(offset, 0x81);
            }
            B(transfer + 16, 0);
        }
        B(0xB0, B(0xB0) & 0xFD);
        if (B(Active + 0x21) == 2) { B(0xB0, B(0xB0) | 2); W(0x17DB, 0x80 - W(Active + 0x37)); }
        W(Active + 0x37, W(Active + 0x24));
    }

    private int FreeTransfer()
    {
        for (var address = 0x800; address + 24 <= 0xB00; address += 8)
            if ((B(address) & 0x80) == 0) return address;
        throw new InvalidDataException("Original graphics transfer queue has no free entries.");
    }

    private void TransferBeamTail()
    {
        W(0x809, 0x6480 + (B(0xB7) < 0x12 ? 0x40 : 0)); W(0x80B, 0x800);
        W(0x80E, 0x280); B(0x80D, 0x7F); B(0x808, 0x80); B(0x810, 0);
    }

    private void LoadGraphicsHalf()
    {
        var source = B(0x1546) == 0x80 ? 0x800 : 0x1000;
        if (B(0x1546) is not (0x80 or 0x81)) return;
        LoadResource(data.ImpactResourcePointer((byte)Tier)); Transfer();
        var lane = B(0x1541);
        var destination = lane == 0x10 ? (Active == 0x1400 ? 0 : 0x1000)
            : lane == 0x11 ? (Active == 0x1440 ? 0 : 0x1000) : (((lane + 1) & 15) << 12);
        // 05:F04C/F04E retain the transfer destination and doubled source
        // in direct page before filling the graphics queue entry.
        W(0x12, destination); W(0x10, source);
        W(0x801, destination + source / 2); W(0x806, 0x800); W(0x803, source);
        B(0x1546, B(0x1546) + 1);
    }

    private void LoadTileMap(int index, bool mirror)
    {
        ClearTileMaps();
        var pointer = data.ReadWord(0x05F886 + index) | (data.ReadByte(0x05F888 + index) << 16);
        LoadResource(pointer);
        if (mirror) MirrorTileMap();
        Transfer(); SelectTransferLane(); Ppu(0x2108, 0x60); Ppu(0x2109, 0x68); Ppu(0x210A, 0x70);
        B(0x14FF, 0); ResetLane();
    }

    private void LoadWordTileMap(int table, int bank)
    {
        ClearTileMaps();
        var pointer = (bank << 16) | data.ReadWord(table);
        tileMap.LoadWords(pointer);
        Transfer(); SelectTransferLane(); ResetLane();
    }

    private void ResetLane()
    {
        var address = B(0x1541) == 2 ? 0x17DB : B(0x1541) == 3 ? 0x17DF : 0x17E3;
        W(address, 0); W(address + 2, 0); B(0x1546, 0);
    }

    private void ClearTileMaps() => tileMap.Clear();

    private void MirrorTileMap() => tileMap.Mirror();

    private void Transfer() => tileMap.QueueTransfer();

    private void SelectTransferLane()
    {
        if (B(0x1541) != 2) W(0x801, B(0x1541) == 3 ? 0x6800 : 0x7000);
    }

    private void LoadResource(int pointer)
    {
        ppuWrites.Add(new OriginalGraphicsResourceLoader(data, memory).Load(pointer));
    }
}

public sealed record OriginalPpuWrite(int Register, byte Value);
public sealed record OriginalImpactTick(int? Handler, IReadOnlyList<OriginalPpuWrite> PpuWrites);
