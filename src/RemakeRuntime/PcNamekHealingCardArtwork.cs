namespace DbzLotss.RemakeRuntime;
public sealed record PcNamekHealingCardArtwork(int[] Positions,int LowerCursor)
{
    internal static void Validate(PcFieldMenuArtwork art)
    {
        if(art.NamekHealingCards is not{} n)return;
        if(n.Positions is not{Length:6}||n.Positions.Any(p=>p<2||p>=2048||(p&1)!=0)||n.Positions.Distinct().Count()!=6||n.LowerCursor<0||n.LowerCursor>=2048||(n.LowerCursor&1)!=0||!art.Windows.TryGetValue(0x3B,out var window)||window is not{Destination:0x8C,Width:20,Height:8})
            throw new InvalidDataException("Invalid source Namek healing-card artwork.");
    }
}
public sealed partial class PcFieldMenuArtwork
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNamekHealingCardArtwork? NamekHealingCards { get; set; }
}
