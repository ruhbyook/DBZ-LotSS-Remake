using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Battle.Power;

namespace DbzLotss.RemakeCore.Content.Effects;

public static class EffectVmControlCommandExecutor
{
    public static int ApplyRelativeOffset(int commandCursor, byte offset)
    {
        return commandCursor + offset;
    }

    public static EffectVmCommandExecutionResult Execute(
        ReadOnlySpan<byte> stream,
        int commandCursor,
        EffectVmControlState state,
        BattleResultState? resultState = null)
    {
        ArgumentNullException.ThrowIfNull(state);

        var command = EffectCommandDecoder.Decode(stream, commandCursor);
        var length = command.EncodedLength
            ?? throw new NotSupportedException($"Effect command ${command.CommandId:X2} does not have a known control-flow width.");

        return command.CommandId switch
        {
            0x00 => StopReady(commandCursor, length, state),
            0x01 => TimedWait(commandCursor, length, state, command.OperandBytes[0]),
            0x05 => (state.ActorState30 & 0xFF) != 0xFF
                ? EffectVmCommandExecutionResult.Waiting(commandCursor, length)
                : EffectVmCommandExecutionResult.Returned(commandCursor, commandCursor + length, length),
            0x06 => EffectVmCommandExecutionResult.Waiting(commandCursor, length),
            0x08 => ExecuteTableBranch(commandCursor, length, command.OperandBytes, EffectResultBranchSelector.SelectCommand08(RequireResult(resultState)), state, zeroTargetExits: true),
            0x0F => WaitWhile(commandCursor, length, state.CameraMotionFlags14FF != 0),
            0x11 => ExecuteTableBranch(commandCursor, length, command.OperandBytes, SelectCommand11(state), state, zeroTargetExits: false),
            0x14 => SetSyncToken(commandCursor, length, state, command.OperandBytes[0]),
            0x15 => WaitForSyncToken(commandCursor, length, state, command.OperandBytes[0]),
            0x18 => RangeWait(commandCursor, length, state, command.OperandBytes[0], command.OperandBytes[1]),
            0x24 => WaitWhile(commandCursor, length, (state.SharedImpactObjectState1546 & 0x80) != 0),
            0x2E => ExecuteTableBranch(commandCursor, length, command.OperandBytes, EffectResultBranchSelector.SelectCommand2E(RequireResult(resultState)), state, zeroTargetExits: true),
            0x33 => PoseTimerWait(commandCursor, length, state, command.OperandBytes[0], command.OperandBytes[1]),
            0x36 => BranchIf(commandCursor, length, Command36Matches(state, command.OperandBytes[0]), command.OperandBytes[1]),
            0x37 => RelativeBranch(commandCursor, length, command.OperandBytes[0]),
            0x39 => BranchIf(commandCursor, length, (state.AttackScaleModifier14D3 & 0xFF) == command.OperandBytes[0], command.OperandBytes[1]),
            0x3A => AbsoluteBranch(commandCursor, length, ReadWord(command.OperandBytes, 0)),
            0x3C => BranchIf(commandCursor, length, Command3CMatches(state, command.OperandBytes[0]), command.OperandBytes[1]),
            0x49 => HideActiveDisplay(commandCursor, length, state),
            0x4A => BranchIf(commandCursor, length, Command4AMatches(state), command.OperandBytes[0], fallthroughLength: 2),
            0x4B => BranchIf(commandCursor, length, Command4BMatches(state), command.OperandBytes[0], fallthroughLength: 2),
            0x4C => SyncTokenAbsoluteBranch(commandCursor, length, state, command.OperandBytes),
            0x4D => BranchIf(commandCursor, length, state.CurrentEffectIdB7 == 0x4D && (state.BodySwitchState15F1 & 0x80) != 0, command.OperandBytes[0], fallthroughLength: 2),
            0x5F => WaitWhile(commandCursor, length, state.VisualEngineLatch071B != 0),
            0x61 => BranchIf(commandCursor, length, (state.BranchSelector14C1 & 0xFF) == command.OperandBytes[0], command.OperandBytes[1]),
            0x62 => AbsoluteBranchIf(commandCursor, length, state.DefeatedPartyBits14D2 != 0, ReadWord(command.OperandBytes, 0)),
            0x64 => BranchIf(commandCursor, length, (state.CurrentSlotAction14 & 0xFF) == 0x09, command.OperandBytes[0], fallthroughLength: 2),
            0x66 => BranchIf(commandCursor, length, Command66Matches(state, command.OperandBytes[0]), command.OperandBytes[1]),
            0x69 => WaitWhile(commandCursor, length, (state.SideLaneDisplayLatch1551 & 0x80) != 0),
            0x79 => BranchIf(commandCursor, length, RequireResult(resultState).HitCount >= command.OperandBytes[0], command.OperandBytes[1]),
            0x7B => BranchIf(commandCursor, length, (state.ScaledWord0B0C >> 1) > state.ScaledWord0B05, command.OperandBytes[0], fallthroughLength: 2),
            0x83 => BranchIf(commandCursor, length, (state.OpposingSlotFlags00 & 0x40) != 0, command.OperandBytes[0], fallthroughLength: 2),
            0x84 => AbsoluteBranchIf(commandCursor, length, (state.BattleFlowFlags14C7 & 0x10) != 0, ReadWord(command.OperandBytes, 0)),
            _ => throw new NotSupportedException($"Effect command ${command.CommandId:X2} is not a supported control-flow command.")
        };
    }

    private static BattleResultState RequireResult(BattleResultState? result)
    {
        return result ?? throw new ArgumentNullException(nameof(result), "This effect VM command requires result-state bytes.");
    }

    private static EffectVmCommandExecutionResult ExecuteTableBranch(
        int commandCursor,
        int length,
        IReadOnlyList<byte> operands,
        int branchIndex,
        EffectVmControlState state,
        bool zeroTargetExits)
    {
        var selected = operands[branchIndex];
        if (zeroTargetExits && selected == 0)
        {
            // 85:D89A loads A=1, calls D8A2, then jumps back to CA90 in the same update.
            state.CurrentActorStreamSubstate33 = 1;
            state.CurrentActorStreamCursor3536 = 0;
            state.ActorCommandTimer2B = 0;
            return EffectVmCommandExecutionResult.StreamHandoff(commandCursor, 0, length, true, branchIndex, selected);
        }
        return EffectVmCommandExecutionResult.RelativeBranch(
                commandCursor,
                ApplyRelativeOffset(commandCursor, selected),
                length,
                branchIndex,
                selected);
    }

    private static int SelectCommand11(EffectVmControlState state)
    {
        if ((state.State01E7 & 0x80) != 0)
        {
            return 0;
        }

        if ((state.State01E7 & 0x04) != 0)
        {
            return 1;
        }

        return (state.SideState17D2 & 0x01) == 0 ? 2 : 3;
    }

    private static bool Command36Matches(EffectVmControlState state, byte compareByte)
    {
        return (compareByte & 0x80) == 0
            ? (state.SelectedActorId01 & 0xFF) == compareByte
            : (state.SelectedActorState34 & 0xFF) == (compareByte & 0x7F);
    }

    private static bool Command3CMatches(EffectVmControlState state, byte compareByte)
    {
        var effectiveCompare = compareByte == 0xFF && (state.PresentationCounter14E8 & 0xFF) == 0x02
            ? 0x28
            : compareByte;
        return (state.CurrentEffectIdB7 & 0xFF) == effectiveCompare;
    }

    private static bool Command4AMatches(EffectVmControlState state)
    {
        var effectId = state.CurrentEffectIdB7 & 0xFF;
        var sourceGate = effectId switch
        {
            0x55 => true,
            0x54 or 0x53 or 0x3C or 0x30 or 0x28 or 0x24 => (state.SourceActorStyle1B & 0xFF) == 0x06,
            _ => false
        };
        return sourceGate && SharedCommand4A4BTargetGateMatches(state);
    }

    private static bool Command4BMatches(EffectVmControlState state)
    {
        // 85:D1F9/203/207 converge at D230, whose BNE still observes
        // the incoming CMP zero flag. BRA preserves that flag. Only effect29
        // with source family19/1B falls through to the recipient gate.
        return (state.CurrentEffectIdB7 & 0xFF) == 0x29 &&
            (state.SourceActorState34 & 0xFF) is 0x19 or 0x1B &&
            SharedCommand4A4BTargetGateMatches(state);
    }

    private static bool SharedCommand4A4BTargetGateMatches(EffectVmControlState state)
    {
        // 85:B582 tests the large-form attribute of identity&7F, not id!=0.
        var id=(byte)(state.TargetActorState20&0x7F);
        if (((state.CardAttributeLookup?.Invoke(id)??CardBattlePower.GetOriginalCardAttribute(id))&0x80)!=0)return false;

        return (state.TargetActorState34 & 0xFF) is 0x00 or 0x01 or 0x04 or 0x0A or 0x1A or 0x1B;
    }

    private static bool Command66Matches(EffectVmControlState state, byte selector)
    {
        var useActiveSlot = selector == 0;
        var cardId = useActiveSlot ? state.Command66ActiveSlotCardId01 : state.Command66OpposingSlotCardId01;
        var fallbackAttribute = useActiveSlot
            ? state.Command66ActiveSlotCardAttribute
            : state.Command66OpposingSlotCardAttribute;
        var attribute = ResolveCommand66CardAttribute(state, cardId, fallbackAttribute);
        return CardBattlePower.IsSpecialCardAttribute(attribute);
    }

    private static byte ResolveCommand66CardAttribute(
        EffectVmControlState state,
        int cardId,
        int fallbackAttribute)
    {
        var normalizedCardId = CardBattlePower.NormalizeCardId((byte)(cardId & 0xFF));
        return state.CardAttributeLookup is null
            ? (byte)(fallbackAttribute & 0xFF)
            : state.CardAttributeLookup(normalizedCardId);
    }

    private static EffectVmCommandExecutionResult HideActiveDisplay(int cursor,int length,EffectVmControlState state)
    {
        // 85:D260 selects the active lane even when called by its opponent.
        state.HiddenActiveDisplay14D7=0x80;state.SourceActorDisplay20=0x80;
        state.SideReadinessB8|=0x80;
        return EffectVmCommandExecutionResult.Advanced(cursor,cursor+length,length);
    }

    private static EffectVmCommandExecutionResult StopReady(
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        state.SideReadinessB8 = (state.SideReadinessB8 | state.CurrentSideReadinessMask) & 0xFF;
        return EffectVmCommandExecutionResult.Waiting(commandCursor, length);
    }

    private static EffectVmCommandExecutionResult TimedWait(
        int commandCursor,
        int length,
        EffectVmControlState state,
        byte threshold)
    {
        state.ActorCommandTimer2B = (state.ActorCommandTimer2B + 1) & 0xFF;
        if (state.ActorCommandTimer2B >= threshold)
        {
            state.ActorCommandTimer2B = 0;
            return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length, continuesSameTick: false);
        }

        return EffectVmCommandExecutionResult.Waiting(commandCursor, length);
    }

    private static EffectVmCommandExecutionResult RangeWait(
        int commandCursor,
        int length,
        EffectVmControlState state,
        byte lowInclusive,
        byte highExclusive)
    {
        var value = state.RangeValue17E5 & 0xFF;
        if (value >= lowInclusive && value < highExclusive)
        {
            state.RangeValue17E5 = (state.RangeValue17E5 & 0xFF00) | lowInclusive;
            return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
        }

        return EffectVmCommandExecutionResult.Waiting(commandCursor, length);
    }

    private static EffectVmCommandExecutionResult PoseTimerWait(
        int commandCursor,
        int length,
        EffectVmControlState state,
        byte threshold,
        byte poseOperand)
    {
        var selectedPose = poseOperand == 0x25 && (state.ActorStyle1B & 0xFF) == 0x06
            ? 0x27
            : poseOperand;
        selectedPose = state.BodySwitchPose(selectedPose);
        state.LastSelectedPose33 = selectedPose;

        if ((state.ActorPose21 & 0xFF) != selectedPose)
        {
            state.ActorPose21 = selectedPose | 0x80;
            state.ActorPoseWriteCount++;
        }

        return TimedWait(commandCursor, length, state, threshold);
    }

    private static EffectVmCommandExecutionResult SetSyncToken(
        int commandCursor,
        int length,
        EffectVmControlState state,
        byte token)
    {
        state.SyncTokenB9 = token;
        return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
    }

    private static EffectVmCommandExecutionResult WaitForSyncToken(
        int commandCursor,
        int length,
        EffectVmControlState state,
        byte token)
    {
        return (state.SyncTokenB9 & 0xFF) == token
            ? EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length)
            : EffectVmCommandExecutionResult.Waiting(commandCursor, length);
    }

    private static EffectVmCommandExecutionResult SyncTokenAbsoluteBranch(
        int commandCursor,
        int length,
        EffectVmControlState state,
        IReadOnlyList<byte> operands)
    {
        return (state.SyncTokenB9 & 0xFF) == operands[0]
            ? EffectVmCommandExecutionResult.AbsoluteBranch(commandCursor, ReadWord(operands, 1), length)
            : EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
    }

    private static EffectVmCommandExecutionResult BranchIf(
        int commandCursor,
        int length,
        bool condition,
        byte relativeOffset,
        int? fallthroughLength = null)
    {
        return condition
            ? RelativeBranch(commandCursor, length, relativeOffset)
            : EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + (fallthroughLength ?? length), length);
    }

    private static EffectVmCommandExecutionResult AbsoluteBranchIf(
        int commandCursor,
        int length,
        bool condition,
        int absoluteTarget)
    {
        return condition
            ? EffectVmCommandExecutionResult.AbsoluteBranch(commandCursor, absoluteTarget, length)
            : EffectVmCommandExecutionResult.Returned(commandCursor, commandCursor + length, length);
    }

    private static EffectVmCommandExecutionResult RelativeBranch(int commandCursor, int length, byte relativeOffset)
    {
        return EffectVmCommandExecutionResult.RelativeBranch(
            commandCursor,
            ApplyRelativeOffset(commandCursor, relativeOffset),
            length,
            branchIndex: null,
            selectedOperand: relativeOffset);
    }

    private static EffectVmCommandExecutionResult AbsoluteBranch(int commandCursor, int length, int absoluteTarget)
    {
        return EffectVmCommandExecutionResult.AbsoluteBranch(commandCursor, absoluteTarget, length);
    }

    private static EffectVmCommandExecutionResult WaitWhile(int commandCursor, int length, bool blocked)
    {
        return blocked
            ? EffectVmCommandExecutionResult.Waiting(commandCursor, length)
            : EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
    }

    private static int ReadWord(IReadOnlyList<byte> operands, int offset)
    {
        return operands[offset] | (operands[offset + 1] << 8);
    }
}

public sealed partial class EffectVmControlState
{
    public const int DisplayTimerRecordCount = 21;

    public int EffectPhaseB0 { get => ReadByte(0xB0); set => WriteByte(0xB0, value); }
    public int ScreenFlash153D { get => ReadByte(0x153D); set => WriteByte(0x153D, value); }
    public int BackdropColor0200 { get => ReadWord(0x200); set => WriteWord(0x200, value); }
    public int ImpactPositionVariant14D4 { get => ReadByte(0x14D4); set => WriteByte(0x14D4, value); }

    public int SideReadinessB8 { get => ReadByte(0xB8); set => WriteByte(0xB8, value); }

    public int CurrentSideReadinessMask
    {
        get => Memory is null ? standaloneFields.GetValueOrDefault(nameof(CurrentSideReadinessMask)) : CurrentActorSlotPointer == ActiveSlot ? 0x80 : 0x40;
        set => standaloneFields[nameof(CurrentSideReadinessMask)] = value;
    }

    public int ActorCommandTimer2B { get => ReadByte(CurrentActorSlotPointer + 0x2B); set => WriteByte(CurrentActorSlotPointer + 0x2B, value); }

    public int ActorState30 { get => ReadByte(CurrentActorSlotPointer + 0x30); set => WriteByte(CurrentActorSlotPointer + 0x30, value); }

    public int CameraMotionFlags14FF { get => ReadByte(0x14FF); set => WriteByte(0x14FF, value); }
    public int CameraMotionStep1500 { get => ReadByte(0x1500); set => WriteByte(0x1500, value); }
    public int CameraMotionStepHigh1501 { get => ReadByte(0x1501); set => WriteByte(0x1501, value); }
    public int CameraLaneGate1507 { get => ReadByte(0x1507); set => WriteByte(0x1507, value); }
    public int CameraLaneGate1517 { get => ReadByte(0x1517); set => WriteByte(0x1517, value); }
    public int PresentationState01D6 { get => ReadByte(0x1D6); set => WriteByte(0x1D6, value); }
    public int FramePhase4F { get => ReadByte(0x4F); set => WriteByte(0x4F, value); }

    public int RangeValue17E5 { get => ReadWord(0x17E5); set => WriteWord(0x17E5, value); }

    public int SharedImpactObjectState1546 { get => ReadByte(0x1546); set => WriteByte(0x1546, value); }

    public int SharedImpactObjectPhase1547 { get => ReadByte(0x1547); set => WriteByte(0x1547, value); }

    public int SharedImpactObjectSubstate1548 { get => ReadByte(0x1548); set => WriteByte(0x1548, value); }

    public int SideLaneGroupRoot1558 { get => ReadByte(0x1558); set => WriteByte(0x1558, value); }

    public int SideLaneGroupRoot1560 { get => ReadByte(0x1560); set => WriteByte(0x1560, value); }

    public int MirroredDisplayGroupRoot1568 { get => ReadByte(0x1568); set => WriteByte(0x1568, value); }

    public int DisplayTimerRoot1570 { get => ReadByte(0x1570); set => WriteByte(0x1570, value); }

    public EffectVmMemoryArray DisplayTimerRecordTimers1571 { get; }

    public EffectVmMemoryArray DisplayTimerRecordPositionA1572 { get; }

    public EffectVmMemoryArray DisplayTimerRecordPositionB1574 { get; }

    public int LastPresentationHelperId { get; set; }

    public int LastPresentationRefreshLane { get; set; } = -1;

    public int PresentationDirtyCounter0715 { get => ReadByte(0x715); set => WriteByte(0x715, value); }

    public int CurrentActorState20 { get => ReadByte(CurrentActorSlotPointer + 0x20); set => WriteByte(CurrentActorSlotPointer + 0x20, value); }
    public int CurrentActorSlotPointer { get; set; } = 0x1400;
    public int CurrentActorId01 { get => ReadByte(CurrentActorSlotPointer + 0x1); set => WriteByte(CurrentActorSlotPointer + 0x1, value); }
    public int CurrentActorCard02 { get => ReadByte(CurrentActorSlotPointer + 0x2); set => WriteByte(CurrentActorSlotPointer + 0x2, value); }
    public int VisualCardThresholdScratch04 { get => ReadByte(0x04); set => WriteByte(0x04, value); }
    public int CurrentActorAction2C { get => ReadByte(CurrentActorSlotPointer + 0x2C); set => WriteByte(CurrentActorSlotPointer + 0x2C, value); }
    public int CurrentActorActionDelay2D { get => ReadByte(CurrentActorSlotPointer + 0x2D); set => WriteByte(CurrentActorSlotPointer + 0x2D, value); }
    public int CurrentActorOrientation31 { get => ReadByte(CurrentActorSlotPointer + 0x31); set => WriteByte(CurrentActorSlotPointer + 0x31, value); }
    public int CurrentActorState34 { get => ReadByte(CurrentActorSlotPointer + 0x34); set => WriteByte(CurrentActorSlotPointer + 0x34, value); }
    public Func<byte, byte>? ActorGraphicsFamilyLookup { get; set; }
    public int ActorPaletteRefreshCount { get; set; }
    public int StagedDisplayAction148C { get => ReadByte(0x148C); set => WriteByte(0x148C, value); }
    public int StagedDisplayActionDelay148D { get => ReadByte(0x148D); set => WriteByte(0x148D, value); }
    public int StagedDisplayActionCursor1490 { get => ReadByte(0x1490); set => WriteByte(0x1490, value); }
    public int EffectSubphaseB6 { get => ReadByte(0xB6); set => WriteByte(0xB6, value); }

    public int CurrentActorPose21 { get => ReadByte(CurrentActorSlotPointer + 0x21); set => WriteByte(CurrentActorSlotPointer + 0x21, value); }

    public int CurrentActorByte22 { get => ReadByte(CurrentActorSlotPointer + 0x22); set => WriteByte(CurrentActorSlotPointer + 0x22, value); }

    public int CurrentActorByte23 { get => ReadByte(CurrentActorSlotPointer + 0x23); set => WriteByte(CurrentActorSlotPointer + 0x23, value); }

    public int CurrentActorPositionX24 { get => ReadWord(CurrentActorSlotPointer + 0x24); set => WriteWord(CurrentActorSlotPointer + 0x24, value); }

    public int CurrentActorPositionY26 { get => ReadWord(CurrentActorSlotPointer + 0x26); set => WriteWord(CurrentActorSlotPointer + 0x26, value); }
    public int CurrentActorAnchorX37 { get => ReadWord(CurrentActorSlotPointer + 0x37); set => WriteWord(CurrentActorSlotPointer + 0x37, value); }

    public int CurrentActorMarker29 { get => ReadByte(CurrentActorSlotPointer + 0x29); set => WriteByte(CurrentActorSlotPointer + 0x29, value); }

    public int CurrentActorSubpixelX2E { get => ReadByte(CurrentActorSlotPointer + 0x2E); set => WriteByte(CurrentActorSlotPointer + 0x2E, value); }

    public int CurrentActorSubpixelY2F { get => ReadByte(CurrentActorSlotPointer + 0x2F); set => WriteByte(CurrentActorSlotPointer + 0x2F, value); }

    public int CurrentActorFlags32 { get => ReadByte(CurrentActorSlotPointer + 0x32); set => WriteByte(CurrentActorSlotPointer + 0x32, value); }

    public int MovementScale14C8 { get => ReadByte(0x14C8); set => WriteByte(0x14C8, value); }

    public int ScaledVectorDelta14C9 { get => ReadByte(0x14C9); set => WriteByte(0x14C9, value); }

    public int ScaledVectorDelta14CA { get => ReadByte(0x14CA); set => WriteByte(0x14CA, value); }

    public int ScaledVectorDelta14CB { get => ReadByte(0x14CB); set => WriteByte(0x14CB, value); }

    public int ScaledVectorDeltaWord14C9 => (ScaledVectorDelta14C9 & 0xFF) | ((ScaledVectorDelta14CA & 0xFF) << 8);

    public int ScaledVectorDeltaWord14CA => (ScaledVectorDelta14CA & 0xFF) | ((ScaledVectorDelta14CB & 0xFF) << 8);

    public int HitMarkerType1552 { get => ReadByte(0x1552); set => WriteByte(0x1552, value); }

    public int HitMarkerTimer1553 { get => ReadByte(0x1553); set => WriteByte(0x1553, value); }

    public int HitMarkerX1554 { get => ReadWord(0x1554); set => WriteWord(0x1554, value); }

    public int HitMarkerCompanion1555 { get => ReadByte(0x1555); set => WriteByte(0x1555, value); }

    public int HitMarkerY1556 { get => ReadWord(0x1556); set => WriteWord(0x1556, value); }

    public int HitMarkerCompanion1557 { get => ReadByte(0x1557); set => WriteByte(0x1557, value); }

    public int AuxiliaryRequestActorState20 { get => ReadByte(ActiveSlot + 0x20); set => WriteByte(ActiveSlot + 0x20, value); }

    public int AuxiliaryRequestId121B { get => ReadByte(0x121B); set => WriteByte(0x121B, value); }

    public int AuxiliaryRequestClass121C { get => ReadByte(0x121C); set => WriteByte(0x121C, value); }

    public int AuxiliaryRequestCompanion121E { get => ReadByte(0x121E); set => WriteByte(0x121E, value); }

    public int AuxiliaryRequestStage15E8 { get => ReadByte(0x15E8); set => WriteByte(0x15E8, value); }

    public int AuxiliaryRequestBankContext24 { get => ReadByte(0x24); set => WriteByte(0x24, value); }

    public int StrongResultRank14CD { get => ReadByte(0x14CD); set => WriteByte(0x14CD, value); }

    public int StrongResultSelector2F { get => ReadByte(0x2F); set => WriteByte(0x2F, value); }

    public int StrongResultPhase1425 { get => ReadByte(0x1425); set => WriteByte(0x1425, value); }

    public int StrongResultPhase1465 { get => ReadByte(0x1465); set => WriteByte(0x1465, value); }

    public int CurrentActorStreamSubstate33 { get => ReadByte(CurrentActorSlotPointer + 0x33); set => WriteByte(CurrentActorSlotPointer + 0x33, value); }

    public int CurrentActorStreamCursor3536 { get => ReadWord(CurrentActorSlotPointer + 0x35); set => WriteWord(CurrentActorSlotPointer + 0x35, value); }

    public int PrimaryLaneInitState1401 { get => ReadByte(0x1401); set => WriteByte(0x1401, value); }

    public int PrimaryLaneInitEffect44Override14D5 { get => ReadByte(0x14D5); set => WriteByte(0x14D5, value); }

    public int SecondaryLaneInitState1441 { get => ReadByte(0x1441); set => WriteByte(0x1441, value); }

    public int PrimaryDisplayLane1420State20 { get => ReadByte(0x1420); set => WriteByte(0x1420, value); }

    public int PrimaryDisplayLane1421Pose { get => ReadByte(0x1421); set => WriteByte(0x1421, value); }

    public int PrimaryDisplayLane1422 { get => ReadByte(0x1422); set => WriteByte(0x1422, value); }

    public int PrimaryDisplayLane1423 { get => ReadByte(0x1423); set => WriteByte(0x1423, value); }

    public int PrimaryDisplayLane1424X { get => ReadWord(0x1424); set => WriteWord(0x1424, value); }

    public int PrimaryDisplayLane1426Y { get => ReadWord(0x1426); set => WriteWord(0x1426, value); }

    public int PrimaryDisplayLane1432 { get => ReadByte(0x1432); set => WriteByte(0x1432, value); }

    public int SecondaryDisplayLane1460State20 { get => ReadByte(0x1460); set => WriteByte(0x1460, value); }

    public int SecondaryDisplayLane1461Pose { get => ReadByte(0x1461); set => WriteByte(0x1461, value); }

    public int SecondaryDisplayLane1462 { get => ReadByte(0x1462); set => WriteByte(0x1462, value); }

    public int SecondaryDisplayLane1463 { get => ReadByte(0x1463); set => WriteByte(0x1463, value); }

    public int SecondaryDisplayLane1464X { get => ReadWord(0x1464); set => WriteWord(0x1464, value); }

    public int SecondaryDisplayLane1466Y { get => ReadWord(0x1466); set => WriteWord(0x1466, value); }

    public int SecondaryDisplayLane1472 { get => ReadByte(0x1472); set => WriteByte(0x1472, value); }

    public int StagedDisplay1480State20 { get => ReadByte(0x1480); set => WriteByte(0x1480, value); }

    public int StagedDisplay1481Pose { get => ReadByte(0x1481); set => WriteByte(0x1481, value); }

    public int StagedDisplay1482 { get => ReadByte(0x1482); set => WriteByte(0x1482, value); }

    public int StagedDisplay1483 { get => ReadByte(0x1483); set => WriteByte(0x1483, value); }

    public int StagedDisplay1484X { get => ReadWord(0x1484); set => WriteWord(0x1484, value); }

    public int StagedDisplay1486Y { get => ReadWord(0x1486); set => WriteWord(0x1486, value); }

    public int StagedDisplay1489Marker { get => ReadByte(0x1489); set => WriteByte(0x1489, value); }

    public int StagedDisplay14A0State20 { get => ReadByte(0x14A0); set => WriteByte(0x14A0, value); }

    public int StagedDisplay14A1Pose { get => ReadByte(0x14A1); set => WriteByte(0x14A1, value); }

    public int StagedDisplay14A2 { get => ReadByte(0x14A2); set => WriteByte(0x14A2, value); }

    public int StagedDisplay14A3 { get => ReadByte(0x14A3); set => WriteByte(0x14A3, value); }

    public int StagedDisplay14A4X { get => ReadWord(0x14A4); set => WriteWord(0x14A4, value); }

    public int StagedDisplay14A6Y { get => ReadWord(0x14A6); set => WriteWord(0x14A6, value); }

    public int StagedDisplay14A9Marker { get => ReadByte(0x14A9); set => WriteByte(0x14A9, value); }

    public int MarkerProfileSlot1400X24 { get => ReadWord(0x1424); set => WriteWord(0x1424, value); }

    public int MarkerProfileSlot1400Y26 { get => ReadWord(0x1426); set => WriteWord(0x1426, value); }

    public int MarkerProfileSlot1400State34 { get => ReadByte(0x1434); set => WriteByte(0x1434, value); }

    public int MarkerProfileSlot1440X24 { get => ReadWord(0x1464); set => WriteWord(0x1464, value); }

    public int MarkerProfileSlot1440Y26 { get => ReadWord(0x1466); set => WriteWord(0x1466, value); }

    public int MarkerProfileSlot1440State34 { get => ReadByte(0x1474); set => WriteByte(0x1474, value); }

    public int SoundEffectHelperLatch15DA { get => ReadByte(0x15DA); set => WriteByte(0x15DA, value); }

    public int LastSoundEffectHelperId { get; set; }

    public int SoundEffectHelperDispatchCount { get; set; }

    public Action<int>? SoundEffectDispatcher { get; set; }

    public int PresentationMarker14FE { get => ReadByte(0x14FE); set => WriteByte(0x14FE, value); }

    public int PresentationSide14C2 { get => ReadByte(0x14C2); set => WriteByte(0x14C2, value); }

    public int ImpactTier1540 { get => ReadByte(0x1540); set => WriteByte(0x1540, value); }

    public int ImpactLane1541 { get => ReadByte(0x1541); set => WriteByte(0x1541, value); }

    public int ImpactProfileActorId20 { get => ReadByte(ActiveSlot + 0x20); set => WriteByte(ActiveSlot + 0x20, value); }

    public int StagedPulseMarker153B { get => ReadByte(0x153B); set => WriteByte(0x153B, value); }

    public int StagedPulseGate47 { get => ReadByte(0x47); set => WriteByte(0x47, value); }

    public int StagedPulseGate48 { get => ReadByte(0x48); set => WriteByte(0x48, value); }

    public int StagedPulseThresholdCounter14CC { get => ReadByte(0x14CC); set => WriteByte(0x14CC, value); }

    public int StagedPulseWaitCounter14CDCE { get => ReadWord(0x14CD); set => WriteWord(0x14CD, value); }

    public int PowerState01EF { get => ReadByte(0x1EF); set => WriteByte(0x1EF, value); }

    public int ActiveBattlePowerForTierGuard { get => ReadLong(0x1407); set => WriteLong(0x1407, value); }

    public int OpposingBattlePowerForTierGuard { get => ReadLong(0x1447); set => WriteLong(0x1447, value); }

    public int ImpactDisplayInitialized0800 { get; set; }

    public int ImpactDisplayTier0800 { get; set; }

    public int ImpactDisplayLane0801 { get; set; }

    public int ImpactBackupTier1542 { get => ReadByte(0x1542); set => WriteByte(0x1542, value); }

    public int ImpactBackupLane1543 { get => ReadByte(0x1543); set => WriteByte(0x1543, value); }

    public int ImpactBackupSharedObject1544 { get => ReadByte(0x1544); set => WriteByte(0x1544, value); }

    public int ImpactBackupLastTier1502_1545 { get => ReadByte(0x1545); set => WriteByte(0x1545, value); }

    public int LastImpactTier1502 { get => ReadByte(0x1502); set => WriteByte(0x1502, value); }

    public int LastImpactTier1503 { get => ReadByte(0x1503); set => WriteByte(0x1503, value); }

    public int LastImpactTier1504 { get => ReadByte(0x1504); set => WriteByte(0x1504, value); }

    public int LastImpactTier1505 { get => ReadByte(0x1505); set => WriteByte(0x1505, value); }

    public int SideLaneSetupGroupOffset { get; set; }

    public int SideLaneSetupDelay1559 { get => ReadByte(0x1559 + SideLaneSetupGroupOffset); set => WriteByte(0x1559 + SideLaneSetupGroupOffset, value); }

    public int SideLaneSetupFlags155E { get => ReadByte(0x155E + SideLaneSetupGroupOffset); set => WriteByte(0x155E + SideLaneSetupGroupOffset, value); }

    public int SideLaneSetupSubstate155F { get => ReadByte(0x155F + SideLaneSetupGroupOffset); set => WriteByte(0x155F + SideLaneSetupGroupOffset, value); }

    public int MotionAccumulator17DB { get => ReadWord(0x17DB); set => WriteWord(0x17DB, value); }

    public int ImpactSweep17DD { get => ReadWord(0x17DD); set => WriteWord(0x17DD, value); }

    public int SecondaryMotion17DF { get => ReadWord(0x17DF); set => WriteWord(0x17DF, value); }

    public int DirectVertical17E1 { get => ReadWord(0x17E1); set => WriteWord(0x17E1, value); }

    public int DepthMotion17E3 { get => ReadWord(0x17E3); set => WriteWord(0x17E3, value); }

    public int ActorStyle1B { get => ReadByte(CurrentActorSlotPointer + 0x1B); set => WriteByte(CurrentActorSlotPointer + 0x1B, value); }

    public int ActorPose21 { get => CurrentActorPose21; set => CurrentActorPose21 = value; }

    public int LastSelectedPose33 { get; set; }

    public int ActorPoseWriteCount { get; set; }

    public int SyncTokenB9 { get => ReadByte(0xB9); set => WriteByte(0xB9, value); }

    public int State01E7 { get => ReadByte(0x1E7); set => WriteByte(0x1E7, value); }

    public int SideState17D2 { get => ReadByte(0x17D2); set => WriteByte(0x17D2, value); }

    public int SelectedActorId01 { get => ReadByte(ActiveSlot + 0x1); set => WriteByte(ActiveSlot + 0x1, value); }

    public int SelectedActorState34 { get => ReadByte(ActiveSlot + 0x34); set => WriteByte(ActiveSlot + 0x34, value); }

    public int SelectedActorPose21 { get => ReadByte(ActiveSlot + 0x21); set => WriteByte(ActiveSlot + 0x21, value); }

    public int HiddenActiveDisplay14D7 {get=>ReadByte(0x14D7);set=>WriteByte(0x14D7,value);}
    public int SourceActorDisplay20 {get=>ReadByte(ActiveSlot+0x20);set=>WriteByte(ActiveSlot+0x20,value);}

    public int SourceActorStyle1B { get => ReadByte(ActiveSlot + 0x1B); set => WriteByte(ActiveSlot + 0x1B, value); }

    public int SourceActorState34 { get => ReadByte(ActiveSlot + 0x34); set => WriteByte(ActiveSlot + 0x34, value); }

    public int TargetActorState20 { get => ReadByte(OpposingSlot + 0x20); set => WriteByte(OpposingSlot + 0x20, value); }

    public int TargetActorState34 { get => ReadByte(OpposingSlot + 0x34); set => WriteByte(OpposingSlot + 0x34, value); }

    public int Command66ActiveSlotCardId01 { get => ReadByte(ActiveSlot + 0x1); set => WriteByte(ActiveSlot + 0x1, value); }

    public int Command66ActiveSlotCardAttribute { get; set; }

    public int Command66OpposingSlotCardId01 { get => ReadByte(OpposingSlot + 0x1); set => WriteByte(OpposingSlot + 0x1, value); }

    public int Command66OpposingSlotCardAttribute { get; set; }

    public Func<byte, byte>? CardAttributeLookup { get; set; }

    public int AttackScaleModifier14D3 { get => ReadByte(0x14D3); set => WriteByte(0x14D3, value); }

    public int CurrentEffectIdB7 { get => ReadByte(0xB7); set => WriteByte(0xB7, value); }

    public int PresentationCounter14E8 { get => ReadByte(0x14E8); set => WriteByte(0x14E8, value); }

    public int BodySwitchState15F1 { get => ReadByte(0x15F1); set => WriteByte(0x15F1, value); }

    public int VisualEngineLatch071B { get => ReadByte(0x71B); set => WriteByte(0x71B, value); }

    public int BranchSelector14C1 { get => ReadByte(0x14C1); set => WriteByte(0x14C1, value); }

    public int DefeatedPartyBits14D2 { get => ReadByte(0x14D2); set => WriteByte(0x14D2, value); }

    public int CurrentSlotAction14 { get => ReadByte(CurrentActorSlotPointer + 0x14); set => WriteByte(CurrentActorSlotPointer + 0x14, value); }

    public int SideLaneDisplayLatch1551 { get => ReadByte(0x1551); set => WriteByte(0x1551, value); }

    public int ScaledWord0B0C { get => ReadWord(0xB0C); set => WriteWord(0xB0C, value); }

    public int ScaledWord0B05 { get => ReadWord(0xB05); set => WriteWord(0xB05, value); }

    public int OpposingSlotFlags00 { get => ReadByte(OpposingSlot + 0x0); set => WriteByte(OpposingSlot + 0x0, value); }
    public int SelectedActorFlags00 { get => ReadByte(ActiveSlot); set => WriteByte(ActiveSlot, value); }

    public int BattleFlowFlags14C7 { get => ReadByte(0x14C7); set => WriteByte(0x14C7, value); }
}

public sealed class EffectVmCommandExecutionResult
{
    private EffectVmCommandExecutionResult(
        EffectVmCommandOutcome outcome,
        int commandCursor,
        int? nextCursor,
        int encodedLength,
        bool continuesSameTick,
        int? branchIndex,
        byte? selectedOperand,
        bool nextCursorIsStreamRelative = false)
    {
        Outcome = outcome;
        CommandCursor = commandCursor;
        NextCursor = nextCursor;
        EncodedLength = encodedLength;
        ContinuesSameTick = continuesSameTick;
        BranchIndex = branchIndex;
        SelectedOperand = selectedOperand;
        NextCursorIsStreamRelative = nextCursorIsStreamRelative;
    }

    public EffectVmCommandOutcome Outcome { get; }

    public int CommandCursor { get; }

    public int? NextCursor { get; }

    public int EncodedLength { get; }

    public bool ContinuesSameTick { get; }

    public int? BranchIndex { get; }

    public byte? SelectedOperand { get; }
    public bool NextCursorIsStreamRelative { get; }

    public static EffectVmCommandExecutionResult Advanced(int commandCursor, int nextCursor, int encodedLength, bool continuesSameTick = true)
    {
        return new EffectVmCommandExecutionResult(
            EffectVmCommandOutcome.Advanced,
            commandCursor,
            nextCursor,
            encodedLength,
            continuesSameTick,
            branchIndex: null,
            selectedOperand: null);
    }

    public static EffectVmCommandExecutionResult RelativeBranch(
        int commandCursor,
        int nextCursor,
        int encodedLength,
        int? branchIndex,
        byte? selectedOperand)
    {
        return new EffectVmCommandExecutionResult(
            EffectVmCommandOutcome.RelativeBranch,
            commandCursor,
            nextCursor,
            encodedLength,
            continuesSameTick: true,
            branchIndex,
            selectedOperand);
    }

    public static EffectVmCommandExecutionResult AbsoluteBranch(int commandCursor, int nextCursor, int encodedLength)
    {
        return new EffectVmCommandExecutionResult(
            EffectVmCommandOutcome.AbsoluteBranch,
            commandCursor,
            nextCursor,
            encodedLength,
            continuesSameTick: true,
            branchIndex: null,
            selectedOperand: null);
    }

    public static EffectVmCommandExecutionResult StreamHandoff(int commandCursor, int nextCursor, int encodedLength,
        bool continuesSameTick = false, int? branchIndex = null, byte? selectedOperand = null) =>
        new(EffectVmCommandOutcome.AbsoluteBranch, commandCursor, nextCursor, encodedLength, continuesSameTick, branchIndex, selectedOperand,
            nextCursorIsStreamRelative: true);

    public static EffectVmCommandExecutionResult Waiting(int commandCursor, int encodedLength)
    {
        return new EffectVmCommandExecutionResult(
            EffectVmCommandOutcome.Waiting,
            commandCursor,
            commandCursor,
            encodedLength,
            continuesSameTick: false,
            branchIndex: null,
            selectedOperand: null);
    }

    public static EffectVmCommandExecutionResult ZeroTargetExit(
        int commandCursor,
        int encodedLength,
        int branchIndex,
        byte selectedOperand)
    {
        return new EffectVmCommandExecutionResult(
            EffectVmCommandOutcome.ZeroTargetExit,
            commandCursor,
            null,
            encodedLength,
            continuesSameTick: false,
            branchIndex,
            selectedOperand);
    }

    public static EffectVmCommandExecutionResult Returned(int commandCursor, int nextCursor, int encodedLength)
    {
        return new EffectVmCommandExecutionResult(
            EffectVmCommandOutcome.Returned,
            commandCursor,
            nextCursor,
            encodedLength,
            continuesSameTick: false,
            branchIndex: null,
            selectedOperand: null);
    }
}

public enum EffectVmCommandOutcome
{
    Advanced,
    RelativeBranch,
    AbsoluteBranch,
    Waiting,
    ZeroTargetExit,
    Returned
}
