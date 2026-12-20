using System.Runtime.CompilerServices;

namespace DbzLotss.RemakeCore.Content.Effects;

public sealed partial class EffectVmControlState
{
    private readonly Dictionary<string, int> standaloneFields = new();

    public EffectVmControlState() : this(null) { }

    public EffectVmControlState(EffectVmMemory? memory)
    {
        Memory = memory;
        if (memory is null) MovementScale14C8 = 0x10;
        DisplayTimerRecordTimers1571 = new(memory, 0x1571, 5, 1, DisplayTimerRecordCount);
        DisplayTimerRecordPositionA1572 = new(memory, 0x1572, 5, 2, DisplayTimerRecordCount);
        DisplayTimerRecordPositionB1574 = new(memory, 0x1574, 5, 2, DisplayTimerRecordCount);
    }

    public EffectVmMemory? Memory { get; }
    public Func<byte, int>? ImpactGraphicsSizeLookup { get; set; }
    public Action<byte>? ImpactGraphicsLoader { get; set; }
    public Action<int>? StreamCommandPrefetch { get; set; }
    public Action<int, int>? Mode7Multiplication { get; set; }
    public Action<int, int>? VideoRegisterWrite { get; set; }
    public Action<int, int>? PortraitRefresh { get; set; }
    public Action<int>? VisualMessageStart { get; set; }
    public Action<int>? VisualScriptStart { get; set; }
    public Action? BodySwitchStaging { get; set; }
    public bool LegacyBodySwitchTiming { get; set; }
    public int? BodySwitchCasterIdentity { get; set; }

    internal int BodySwitchAppearance(int requested)
        => requested == 49 && CurrentEffectIdB7 == 0x4D && BodySwitchState15F1 != 2 &&
           BodySwitchCasterIdentity is 98 && CurrentActorSlotPointer == ActiveSlot
            ? 98 : requested;
    // Ginyu's wide stance/face are28/29. Goku's corresponding native
    // poses are23/37; using28/29 would select his Spirit Bomb arm-raising.
    internal int BodySwitchPose(int requested)
        => BodySwitchAppearance(49) == 98
            ? (requested & 0x80) | ((requested & 0x7F) switch { 28 => 23, 29 => 37, var pose => pose })
            : requested;

    public Action? CopyStaging { get; set; }
    public int ImpactGraphicsLoadCount { get; set; }
    public int ImpactGraphicsLength89 { get => ReadWord(0x89); set => WriteWord(0x89, value); }
    public int GraphicsTransferState0800 { get => ReadByte(0x800); set => WriteByte(0x800, value); }
    public int GraphicsTransferDestination0801 { get => ReadWord(0x801); set => WriteWord(0x801, value); }
    public int GraphicsTransferSource0803 { get => ReadWord(0x803); set => WriteWord(0x803, value); }
    public int GraphicsTransferBank0805 { get => ReadByte(0x805); set => WriteByte(0x805, value); }
    public int GraphicsTransferLength0806 { get => ReadWord(0x806); set => WriteWord(0x806, value); }
    public int GraphicsTransferPending0808 { get => ReadByte(0x808); set => WriteByte(0x808, value); }
    private int ActiveSlot => (PresentationSide14C2 & 1) == 0 ? 0x1400 : 0x1440;
    private int OpposingSlot => ActiveSlot == 0x1400 ? 0x1440 : 0x1400;

    // Standalone helper fixtures retain independent inputs. Runtime states bind
    // every mapped alias to the same byte storage, including current-slot aliases.
    private int ReadByte(int address, [CallerMemberName] string name = "") =>
        Memory?.ReadByte(address) ?? standaloneFields.GetValueOrDefault(name);
    private int ReadWord(int address, [CallerMemberName] string name = "") =>
        Memory?.ReadWord(address) ?? standaloneFields.GetValueOrDefault(name);
    private int ReadLong(int address, [CallerMemberName] string name = "") =>
        Memory?.ReadLong(address) ?? standaloneFields.GetValueOrDefault(name);
    private void WriteByte(int address, int value, [CallerMemberName] string name = "")
    {
        if (Memory is null) standaloneFields[name] = value;
        else Memory.WriteByte(address, value);
    }
    private void WriteWord(int address, int value, [CallerMemberName] string name = "")
    {
        if (Memory is null) standaloneFields[name] = value;
        else Memory.WriteWord(address, value);
    }
    private void WriteLong(int address, int value, [CallerMemberName] string name = "")
    {
        if (Memory is null) standaloneFields[name] = value;
        else { Memory.WriteWord(address, value); Memory.WriteByte(address + 2, value >> 16); }
    }
}
