using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed class OriginalBattleCamera
{
    private readonly EffectVmControlState state;

    public OriginalBattleCamera(EffectVmMemory memory)
    {
        ArgumentNullException.ThrowIfNull(memory);
        if (memory.Bytes.Length != 0x20000) throw new ArgumentException("Battle camera requires full WRAM.", nameof(memory));
        state = new(memory);
    }

    // 10:8004 uses the shared camera mechanics; 1C:8004 writes each scroll register twice.
    public OriginalBattleCameraTick ExecuteTick()
    {
        var active = state.PresentationState01D6 < 0x80 && state.CameraMotionFlags14FF != 0;
        var scroll = EffectVmCameraMotion.ExecuteTick(state);
        if (scroll is null) return new(active, null, []);
        var writes = new List<OriginalPpuWrite>();
        foreach (var (register, value) in new[] { (0x2111,scroll.Bg3X),(0x2112,scroll.Bg3Y),(0x2113,scroll.Bg4X),(0x2114,scroll.Bg4Y) })
        {
            writes.Add(new(register, (byte)value)); writes.Add(new(register, (byte)(value >> 8)));
        }
        return new(active, scroll, writes);
    }
}

public sealed record OriginalBattleCameraTick(bool Active, EffectVmCameraScrollUpdate? Scroll, IReadOnlyList<OriginalPpuWrite> PpuWrites);
