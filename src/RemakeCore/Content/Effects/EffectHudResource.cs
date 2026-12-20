namespace DbzLotss.RemakeCore.Content.Effects;

internal static class EffectHudResource
{
    internal static int Draw(IEffectGraphicsData data, EffectVmMemory memory, int id, int destination, int? attribute)
    {
        var entry = 0xDA16 + ((id * 2) & 255);
        var pointer = 0x020000 | data.ReadWord(0x020000 | entry);
        var width = data.ReadByte(pointer); var height = data.ReadByte(pointer + 1);
        memory.WriteWord(0, pointer); memory.WriteByte(2, 2); memory.WriteWord(3, entry);
        memory.WriteWord(5, width | (height << 8)); memory.WriteWord(7, width | (height << 8));
        memory.WriteByte(0x20, attribute is null ? 0x80 : 0);
        if (attribute is { } color) memory.WriteByte(0xF, color);
        var columns = width <= 0x80 ? width + 1 : 1;
        var rows = height <= 0x80 ? height + 1 : 1;
        var source = pointer + 4;
        for (var row = 0; row < rows; row++)
        {
            var x = destination;
            for (var column = 0; column < columns; column++)
            {
                memory.WriteByte(0x3000 + x, data.ReadByte(source++)); x = (x + 1) & 0xFFFF;
                memory.WriteByte(0x3000 + x, attribute is { } a ? 0x24 + a : data.ReadByte(source++)); x = (x + 1) & 0xFFFF;
            }
            destination = (destination + 0x40) & 0xFFFF;
        }
        memory.WriteByte(8, height - rows); memory.WriteWord(0x10, destination);
        return rows * columns;
    }
}
