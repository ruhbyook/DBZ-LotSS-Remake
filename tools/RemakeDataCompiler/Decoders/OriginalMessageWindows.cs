using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed class OriginalMessageWindows
{
    private readonly OriginalEffectData data;
    private readonly EffectVmMemory memory;
    // New owned playback retains the native helper's DP outputs. Historical
    // frame owners keep their earlier tile-only contract until versioned.
    internal bool RetainNativeScratch { get; set; }

    public OriginalMessageWindows(OriginalEffectData data, EffectVmMemory memory)
    {
        _ = new OriginalBattleVisualScript(data, memory);
        this.data = data; this.memory = memory;
    }

    // 01:B72B chooses the original window dimensions; 29 returns without touching the buffer.
    public void Redraw()
    {
        var type = memory.ReadByte(0xD66);
        if (type == 0x29) return;
        var dimensions = data.ReadWord(0x02E0F2 + type * 4);
        var destination = data.ReadWord(0x02E0F4 + type * 4);
        if (RetainNativeScratch)
        {
            if (dimensions < 0x8000) memory.WriteWord(0, dimensions);
            memory.WriteWord(2, destination);
        }
        var width = dimensions & 255; var height = dimensions >> 8;
        if (dimensions >= 0x8000)
        {
            if (type is 2 or 3 or 0x14)
            {
                width = type == 0x14 ? 0x12 : 9; height = (memory.ReadByte(0x1BB) * 2 + 2) & 255;
            }
            else if (type == 0xB)
            {
                width = 10; var page = memory.ReadByte(0xD63); var count = memory.ReadByte(0x1B2);
                var visible = page == 0 ? Math.Min(count, 8) : page == 1 ? count >= 16 ? 8 : (count - 8) & 255 :
                    count >= 24 ? 8 : (count - 16) & 255;
                memory.WriteByte(0x1B3, visible); height = (visible * 2 + 2) & 255;
            }
            else return;
            if (RetainNativeScratch) memory.WriteWord(0, width | height << 8);
        }
        DrawBorder(destination, width, height);
    }

    // 01:B55A. Byte counters and obligatory loop bodies are significant for zero/small dimensions.
    public void DrawBorder(int destination, int width, int height)
    {
        if ((uint)destination > 65535 || (uint)width > 255 || (uint)height > 255) throw new ArgumentOutOfRangeException(nameof(destination));
        var row = 0; var x = destination;
        if (RetainNativeScratch) { memory.WriteByte(0x10, 0); memory.WriteByte(0x11, 0); }
        void Tile(int value) { memory.WriteWord(0x3000 + x, value); x = (x + 2) & 65535; }
        void Edge(int left, int middle, int right)
        {
            Tile(left); var column = 1;
            if (RetainNativeScratch) memory.WriteByte(0x10, column);
            while (((column + 1) & 255) != width)
            {
                Tile(middle); column = (column + 1) & 255;
                if (RetainNativeScratch) memory.WriteByte(0x10, column);
            }
            Tile(right);
        }
        Edge(0x2832, 0x2833, 0x2834);
        while (true)
        {
            destination = (destination + 0x40) & 65535; x = destination; row = (row + 1) & 255;
            if (RetainNativeScratch)
            { memory.WriteWord(2, destination); memory.WriteByte(0x10, 0); memory.WriteByte(0x11, row); }
            if (((row + 1) & 255) == height) break;
            Tile(0x2835); var column = 1;
            if (RetainNativeScratch) memory.WriteByte(0x10, column);
            do
            {
                if (memory.ReadByte(0x7B4) == 0) memory.WriteWord(0x3000 + x, 0x2801);
                x = (x + 2) & 65535; column = (column + 1) & 255;
                if (RetainNativeScratch) memory.WriteByte(0x10, column);
            } while (((column + 1) & 255) != width);
            Tile(0x2836);
        }
        Edge(0x283B, 0x283C, 0x283D); memory.WriteByte(0x7B4, 0);
    }

    // 01:B61E clears the old dialogue layer, retaining the special lower-panel background.
    public void PrepareDialogue()
    {
        if (memory.ReadByte(0xD66) == 0x1D) return;
        if (memory.ReadByte(0x61) == 1)
        {
            Fill(0x580, 0x7FE, 0x3D40); Fill(0, 0x57E, 0);
        }
        else Fill(0, 0x7FE, 0);
    }

    // 01:D33A and 03:B7CB/B7F4 restore the current portrait's border/resource.
    public void RestorePortrait()
    {
        if (memory.ReadByte(0x7B5) < 0x80)
        {
            if (memory.ReadByte(0xD66) == 8) OriginalHudResource.Draw(data, memory, 0x2E, 0x508, 0);
            return;
        }
        if (memory.ReadByte(0x7B6) >= 0x80)
        {
            // D33A enters B7F4 directly, skipping the clear-window call at B7F0.
            OriginalHudResource.Draw(data, memory, 0x2E, 0x5F4, 0);
        }
        else OriginalHudResource.Draw(data, memory, 0x2E, 0x5C4, 0);
    }

    private void Fill(int first, int last, int value)
    { for (var x = last; x >= first; x -= 2) memory.WriteWord(0x3000 + x, value); }
}
