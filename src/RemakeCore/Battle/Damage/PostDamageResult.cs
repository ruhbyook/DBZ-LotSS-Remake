namespace DbzLotss.RemakeCore.Battle.Damage;

public sealed class PostDamageResult
{
    public PostDamageResult(
        byte presentationId,
        bool subtractedHp,
        bool sideSkipProtected,
        bool defeated,
        bool oneHpExceptionApplied,
        int previousHp,
        int currentHp,
        bool bpX10Restored = false)
    {
        PresentationId = presentationId;
        SubtractedHp = subtractedHp;
        SideSkipProtected = sideSkipProtected;
        Defeated = defeated;
        OneHpExceptionApplied = oneHpExceptionApplied;
        PreviousHp = previousHp;
        CurrentHp = currentHp;
        BpX10Restored = bpX10Restored;
    }

    public byte PresentationId { get; }

    public bool SubtractedHp { get; }

    public bool SideSkipProtected { get; }

    public bool Defeated { get; }

    public bool OneHpExceptionApplied { get; }

    public int PreviousHp { get; }

    public int CurrentHp { get; }

    public bool BpX10Restored { get; }
}
