using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;

namespace DbzLotss.RemakeDataCompiler;

// Offline source flight drawing isolated from the field scene interpreter.
// OriginalFieldRenderer.DrawFlyingPlayer owns the selection and ordering.
// The retained source layout writer and OAM raster provide the pixel oracle.
public static class PcWorldFlightReference
{
    public static (byte[] Pixels, byte[] Priority) Sprites(byte[] rom, int map, int family,
        int group, int x, int y, int facing, int clock, bool stopped, bool fast)
    {
        var source = new OriginalEffectData(rom);
        var memory = new EffectVmMemory(new byte[0x20000]);
        memory.WriteByte(0x1D2, family);
        memory.WriteByte(0x1D3, group);
        memory.WriteByte(0x1D8, map);
        memory.WriteByte(0x1E2, family);
        memory.WriteByte(0xD59, facing);
        memory.WriteByte(0x1BC, 0x81 | (stopped ? 32 : 0) | (fast ? 64 : 0));
        memory.WriteWord(0x1A2, x);
        memory.WriteWord(0x1A4, y);
        memory.WriteWord(0x4F, clock);
        var graphics = new OriginalFieldGraphics(source, false);
        graphics.LoadGroup((byte)family);
        graphics.LoadGroup((byte)group);
        graphics.LoadPalettes(memory);
        var writer = new OriginalSpriteLayoutWriter(source, memory);
        var field = new OriginalFieldMap(source, (byte)map);
        DrawFlyingPlayer();
        var pixels = PcZarbonReference.OamPixels(memory, graphics.Vram.Span, out var priority);
        return (pixels, priority);

        void DrawFlyingPlayer()
        {
            var flags = memory.ReadByte(0x1BC);
            var direction = memory.ReadByte(0xD59);
            if (direction > 3) throw new InvalidDataException("Invalid field flight facing.");
            var frame = memory.ReadByte(0x4F);
            var isStopped = (flags & 32) != 0;
            var mirror = direction == 3 ? 64 : 0;
            if ((flags & 128) != 0)
            {
                // Valid directions leave carry clear after ASL at01:8185.
                var pose = source.ReadByte(isStopped ? 0x0183BD + direction * 3 : 0x0183B0 + direction * 2);
                pose += (byte)((frame & 8) != 0 ? 1 : 0);
                memory.WriteByte(0x1E3, pose);
                Draw(pose, 36 - ((frame & 8) != 0 ? 1 : 0), mirror);
            }
            if ((flags & 64) != 0 && (frame & 1) != 0)
            {
                var pose = isStopped ? 2 : source.ReadByte(0x0183B8 + direction);
                Draw(pose, 36 - ((frame & 8) != 0 ? 1 : 0), source.ReadByte(0x0183A4 + direction));
            }
            if (!isStopped && (frame & 1) == 0) return;
            var tile = field.Sample(memory.ReadWord(0x1A2) & 0xFFE0, memory.ReadWord(0x1A4) & 0xFFE0);
            var metatile = tile?.Metatile ?? memory.ReadWord(0x736);
            memory.WriteWord(0x736, metatile);
            var index = ((metatile >> 1) & 15) | ((metatile >> 2) & 0xFF0);
            var height = source.ReadByte(0x0186D8 + index);
            memory.WriteByte(0x736, height);
            memory.WriteByte(0x1E7, height == 1 ? memory.ReadByte(0x1E7) | 4 : memory.ReadByte(0x1E7) & 0xFB);
            if (memory.ReadByte(0x1648) >= 128 && memory.ReadByte(0x1D8) == 0x48) return;
            var displacement = height == 1 ? 0 : (height * 4) & 255;
            Draw(0, displacement - 8 - (height == 0 ? 2 : 0), mirror);
        }

        void Draw(int pose, int offset, int flags)
        {
            if ((memory.ReadByte(0x1BC) & 16) != 0) return;
            var table = 0x020000 | source.ReadWord(0x028000 + memory.ReadByte(0x1E2) * 2);
            memory.WriteWord(0, source.ReadWord(table + pose * 2));
            memory.WriteByte(2, 2);
            memory.WriteByte(3, flags);
            memory.WriteByte(9, 0);
            memory.WriteByte(0x0E, 240);
            memory.WriteWord(0x0C, memory.ReadWord(0x1A2));
            memory.WriteWord(0x0A, memory.ReadWord(0x1A4) - offset);
            writer.Append(cameraRelative: true);
        }
    }
}
