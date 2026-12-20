namespace DbzLotss.RemakeRuntime;

// Resolved gameplay tables produced offline. No cartridge address space.
public sealed class PcCombatData
{
    public PcBodyActionRescan[] BodyRescans {get;set;}=[];
    public byte[] KaiokenFactors { get; set; } = [];
    public byte[] SelectorProfiles { get; set; } = [];
    public byte[] RawSelectorCosts { get; set; } = [];
    public byte[][] SelectorSchedules { get; set; } = [];
    internal PcCombatData WithHeroSlots()
    {
        var copy = (PcCombatData)MemberwiseClone();
        copy.LevelCaps = new byte[192];
        LevelCaps.CopyTo(copy.LevelCaps, 0);
        return copy;
    }
    public byte[] LevelCaps { get; set; } = [];
    public byte[] ProgressProfiles { get; set; } = [];
    public byte[] ProgressDeltas { get; set; } = [];
    public byte[] TargetPolicies { get; set; } = [];
    public byte[] TargetWeights { get; set; } = [];
}

public sealed record PcBodyActionRescan(int Actor,PcActionCoefficients?[] Values,PcActionCoefficients[]? Indexed=null);
public sealed record PcActionCoefficients(byte Metadata,byte Scale);
