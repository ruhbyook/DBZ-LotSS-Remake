namespace DbzLotss.RemakeCore.Content.Effects;

// Graphics inputs observed around the real Moon item transaction. The actual
// item removal, form/BP change, retained-action Ki debit and progress stay in
// the caller. This class owns only private support selection and its result.
public sealed class EffectMoonSupport
{
    public const ushort SelectionVisual = 0x148;
    public const ushort ResultVisual = 0x26;
    private readonly byte[] inventory;
    private readonly EffectSelectedSkillRecord appliedActor;
    private readonly int removedSlot;

    public EffectMoonSupport(int removedSlot, ReadOnlySpan<byte> inventoryAfter,
        EffectSelectedSkillRecord appliedActor)
    {
        ArgumentNullException.ThrowIfNull(appliedActor);
        if ((inventoryAfter.Length & 1) != 0 || inventoryAfter.Length > 48)
            throw new ArgumentException("Invalid observed Moon inventory records.", nameof(inventoryAfter));
        if (removedSlot < 0 || removedSlot > inventoryAfter.Length / 2)
            throw new ArgumentOutOfRangeException(nameof(removedSlot));
        this.removedSlot = removedSlot;
        inventory = inventoryAfter.ToArray();
        this.appliedActor = new(appliedActor.Index, appliedActor.Formation, appliedActor.Snapshot);
    }

    internal void PrepareSelection(IEffectGraphicsData data, EffectVmMemory memory)
    {
        // 05:84D0..855D takes this support branch before the ordinary
        // selection's alternating graphics-buffer/14FC bookkeeping.
        memory.WriteByte(0xC35, memory.ReadByte(0xC35) & 0xF7);
        for (var offset = 0; offset < 48; offset++)
            memory.WriteByte(0x100 + offset, offset < inventory.Length ? inventory[offset] : 0);
        memory.WriteByte(0x1B2, inventory.Length / 2);
        // Carry the source's parallel item metadata at the observed removal
        // index. The real stock list itself is the already-applied after list.
        for (var offset = removedSlot * 2; offset < 48; offset += 2)
        {
            memory.WriteWord(0x2BA0 + offset, memory.ReadWord(0x2BA2 + offset));
            memory.WriteWord(0x2BA2 + offset, 0);
        }
        memory.WriteByte(0xB6, 3);
        memory.WriteByte(0x14C2, 0);
        memory.WriteWord(0x14E0, SelectionVisual);
        new EffectBattleVisualScript(data, memory).StartSelected(SelectionVisual);
        // Source PrepareSupport explicitly copies physical enemy slot zero,
        // independently of the final ordinary action's chosen opponent.
        memory.WriteWord(0x14C5, 0);
        for (var offset = 0; offset < 32; offset++)
            memory.WriteByte(0x1440 + offset, memory.ReadByte(0xE00 + offset));
    }

    internal void ApplyObservedResult(IEffectGraphicsData data, EffectVmMemory memory)
    {
        var actor = appliedActor.Snapshot;
        if (memory.ReadByte(0x1420) != actor.CardId)
            throw new InvalidDataException("Moon graphics produced a different body from the observed transformation.");
        for (var address = 0x1502; address <= 0x1505; address++) memory.WriteByte(address, 0);
        // 05:A61D's multiplication scratch is private graphics state. The BP
        // written to the working actor comes from the actual applied result.
        memory.WriteWord(0x17EA, memory.ReadWord(0x1407));
        memory.WriteByte(0x17EC, memory.ReadByte(0x1409));
        memory.WriteWord(0x17ED, 10);
        new EffectGraphicsArithmetic(memory).Multiply24By16();
        memory.WriteByte(0x1401, actor.CardId);
        memory.WriteWord(0x1407, unchecked((int)actor.BaseBattlePower));
        memory.WriteByte(0x1409, unchecked((int)(actor.BaseBattlePower >> 16)));
        memory.WriteByte(0xB6, 3);
        memory.WriteWord(0x1527, 8);
        new EffectBattleVisualScript(data, memory).StartSelected(ResultVisual);
    }

    public EffectBattleResultCaptionTail CreateResultTail(IEffectGraphicsData data, EffectBattleFramePlayer player)
        => new(player, memory => ApplyObservedResult(data, memory));

    public static EffectBattleGraphicsResidency CompleteAction(EffectBattleGraphicsResidency graphics)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        var memory = graphics.CreateMemory();
        memory.WriteWord(0x14C5, 0);
        for (var offset = 0; offset < 32; offset++)
            memory.WriteByte(0x1440 + offset, memory.ReadByte(0xE00 + offset));
        return new(memory.Bytes.Span, graphics.CreateVideo(), graphics.CopyScreens(), graphics.CopyTiles());
    }
}
