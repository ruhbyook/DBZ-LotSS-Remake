namespace DbzLotss.RemakeGame;

internal sealed record OriginalPpuCompositionWrite(int Line,int H,int Index,byte Value);
internal sealed record OriginalPpuCompositionRaster(int Format,byte[] StartValues,OriginalPpuCompositionWrite[] Writes)
{
    internal const int Count=13;
    internal static ReadOnlySpan<byte> RegisterIndices=>[0x23,0x24,0x25,0x26,0x27,0x28,0x29,0x2A,0x2B,0x2D,0x2E,0x2F,0x30];
    internal static int Index(int address)=>address switch{>=0x2123 and <=0x212B=>address-0x2123,>=0x212D and <=0x2130=>address-0x212D+9,_=>-1};
    internal void Validate()
    {
        if(Format!=1 || StartValues is not{Length:Count} || Writes is null || Writes.Length>4096)
            throw new InvalidDataException("Invalid timed composition-register history.");
        var previous=(-1,-1);
        foreach(var w in Writes)
        {
            if(w is null || w.Line is <0 or >261 || w.H is <0 or >1362 || (w.H&1)!=0 || w.Index is <0 or >=Count ||
                (w.Line,w.H).CompareTo(previous)<0)throw new InvalidDataException("Invalid timed composition-register edge.");
            previous=(w.Line,w.H);
        }
    }
    internal byte[] Final()
    {
        var values=StartValues.ToArray();foreach(var w in Writes)values[w.Index]=w.Value;return values;
    }
    internal byte[][] Rows(int height)
    {
        var values=StartValues.ToArray();var rows=Enumerable.Repeat(values,height).ToArray();
        foreach(var w in Writes)
        {
            values=values.ToArray();values[w.Index]=w.Value;
            var first=w.H<=512?Math.Max(0,w.Line-1):w.Line;
            for(var row=first;row<height;row++)rows[row]=values;
        }
        return rows;
    }
}
