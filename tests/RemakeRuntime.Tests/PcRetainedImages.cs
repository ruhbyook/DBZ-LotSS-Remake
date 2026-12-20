using System.Text.Json;
using DbzLotss.RemakeRuntime;
internal static class PcRetainedImages
{
    internal static bool Matches(PcContent current,PcContent parent,PcImage original)
        =>Matches(current,parent.Pixels,original);
    internal static bool Matches(PcContent current,PcRetainedContent parent,PcImage original)
        =>Matches(current,parent.Pixels,original);
    private static bool Matches(PcContent current,Func<string,byte[]> pixels,PcImage original)
    {
        var image=current.Image(original.Id);
        // The visual upgrade adds independently source-checked metadata to
        // actor assets. Existing atlas/field priorities and every original
        // image descriptor field and actual RGBA byte must stay exact.
        if(current.Data.BattleArtwork?.Motion?.Visuals is not null&&original.Id.StartsWith("actors/",StringComparison.Ordinal)&&original.Priority is null&&original.Columns is null)
        {
            if(image.Priority is null||image.Columns is null)return false;
            image=image with {Priority=null,Columns=null};
        }
        return JsonSerializer.Serialize(image)==JsonSerializer.Serialize(original)&&current.Pixels(original.Id).SequenceEqual(pixels(original.Id));
    }
}
