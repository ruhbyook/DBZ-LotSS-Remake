using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed class OriginalActorDisplay
{
    private readonly OriginalEffectData data;
    private readonly OriginalBattleGraphics graphics;
    private readonly EffectVmMemory memory;
    private readonly OriginalSpriteLayoutWriter sprites;
    private readonly OriginalActorFade fade;

    public OriginalActorDisplay(OriginalEffectData data, OriginalBattleGraphics graphics, EffectVmMemory memory)
    {
        this.data = data ?? throw new ArgumentNullException(nameof(data));
        this.graphics = graphics ?? throw new ArgumentNullException(nameof(graphics));
        this.memory = memory ?? throw new ArgumentNullException(nameof(memory));
        if (memory.Bytes.Length != 0x20000) throw new ArgumentException("Actor display requires full WRAM.", nameof(memory));
        sprites = new(data, memory);
        fade = new(data, memory);
    }

    public OriginalActorDisplayAndFadeTick ExecuteDisplayAndFade(int lane)
    {
        var display = ExecuteTick(lane);
        return new(display, fade.ExecuteTick(lane));
    }

    // 05:9AFF selects the actor before the special effect may redirect its buffer lane.
    public OriginalActorDisplayTick ExecuteTick(int lane)
    {
        if (lane is not (0 or 2 or 4 or 6)) throw new ArgumentOutOfRangeException(nameof(lane));
        var actor = data.ReadWord(0x059B89 + lane);
        if (memory.ReadByte(0xB7) is 0x34 or 0x35 or 0x49 && memory.ReadByte(0xB9) >= 0x80) lane = 0;
        memory.WriteWord(0x14, lane);
        if (memory.ReadByte(actor + 0x20) >= 0x80) return new(0, null, []);
        OriginalActorPoseLoad? loaded = null;
        if (memory.ReadByte(actor + 0x21) >= 0x80)
            loaded = Load(actor, lane);
        var writes = loaded?.BlockSizes.Select(_ => new OriginalPpuWrite(0x2115, 0x80)).ToArray() ?? [];
        if (memory.ReadByte(actor + 0x21) >= 0x80) return new(0, loaded?.UploadedBytes, writes);
        var flags = memory.ReadByte(actor + 0x22);
        if (memory.ReadByte(actor + 0x28) == 0x19) flags ^= 0x40;
        memory.WriteByte(3, flags); memory.WriteByte(9, memory.ReadByte(actor + 0x23));
        memory.WriteWord(0x0C, memory.ReadWord(actor + 0x24));
        memory.WriteWord(0x0A, memory.ReadWord(actor + 0x26));
        memory.WriteWord(0, data.ReadWord(0x05C021 + lane)); memory.WriteByte(2, 0x7F);
        ApplyPoseOffset(actor);
        memory.WriteByte(0x0E, 0xA8);
        var x = memory.ReadWord(0x0C); var y = memory.ReadWord(0x0A);
        var count = sprites.Append(!(x >= 0x38 && x < 0xC8 && y < 0xC0));
        return new(count, loaded?.UploadedBytes, writes);
    }

    private OriginalActorPoseLoad Load(int actor, int lane)
    {
        var destination = data.ReadWord(0x05C019 + lane);
        var pose = memory.ReadByte(actor + 0x21) & 0x7F;
        var previous = new OriginalActorGraphicsMemory(memory.Bytes.Slice(0x10000 + destination, 8192).ToArray(),
            memory.Bytes.Slice(0x9000, 8192).ToArray());
        memory.WriteWord(0x86, destination); memory.WriteWord(0x16, destination); memory.WriteByte(0x88, 0x7F);
        var loaded = graphics.Load(memory.ReadByte(actor + 0x20), pose, previous, memory);
        for (var i = 0; i < loaded.UploadedBytes; i++) memory.WriteByte(0x10000 + destination + i, loaded.Memory.Tiles[i]);
        for (var i = 0; i < 8192; i++) memory.WriteByte(0x9000 + i, loaded.Memory.Scratch[i]);
        if (loaded.BlockSizes.Count != 0) memory.WriteWord(0x89, loaded.BlockSizes[^1]);
        var request = 0x800;
        while (request < 0xB00 && memory.ReadByte(request) >= 0x80) request += 8;
        if (request + 8 >= 0xB00) throw new InvalidDataException("Original actor transfer queue is full.");
        memory.WriteByte(request + 8, 0);
        memory.WriteWord(request + 1, data.ReadWord(0x05C011 + lane));
        memory.WriteWord(request + 3, destination); memory.WriteByte(request + 5, 0x7F);
        memory.WriteWord(request + 6, loaded.UploadedBytes); memory.WriteByte(request, 0x80);
        memory.WriteWord(0x15E9 + lane, request - 0x800);
        memory.WriteByte(actor + 0x21, pose); memory.WriteByte(actor + 0x28, pose);
        var layout = 0x10000 + data.ReadWord(0x05C021 + lane);
        memory.WriteByte(layout++, 0);
        foreach (var piece in loaded.Pieces)
        {
            memory.WriteByte(layout++, piece.Y);
            memory.WriteByte(layout++, piece.Tile | (lane >= 4 ? 0x80 : 0));
            memory.WriteByte(layout++, piece.Attributes);
            memory.WriteByte(layout++, piece.X);
        }
        memory.WriteByte(layout, 0x80);
        return loaded;
    }

    private void ApplyPoseOffset(int actor)
    {
        var pose = memory.ReadByte(actor + 0x21);
        if (pose is < 6 or >= 0x12) return;
        var mask = data.ReadByte(0x059C0B + pose - 6);
        memory.WriteByte(0x20, mask);
        var offset = data.ReadWord(0x059C17 + (memory.ReadByte(actor + 0x34) & 31) * 2);
        if ((mask & 4) != 0) memory.WriteWord(0x0A, memory.ReadWord(0x0A) - offset);
        else if ((mask & 8) != 0) memory.WriteWord(0x0A, memory.ReadWord(0x0A) + offset);
        else
        {
            var direction = (mask & 1) != 0 ? -1 : (mask & 2) != 0 ? 1 : 0;
            if ((memory.ReadByte(actor + 0x22) & 0x40) != 0) direction = -direction;
            memory.WriteWord(0x0C, memory.ReadWord(0x0C) + direction * offset);
        }
    }
}

public sealed record OriginalActorDisplayTick(int Sprites, int? UploadedBytes, IReadOnlyList<OriginalPpuWrite> PpuWrites);
public sealed record OriginalActorDisplayAndFadeTick(OriginalActorDisplayTick Display, OriginalActorFadeTick Fade);
