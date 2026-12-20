using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Battle.Events;

namespace DbzLotss.RemakeCore.Content.Effects;

public static class EffectVmScheduler
{
    public const int DefaultInstructionBudget = 64;

    public static EffectVmSchedulerTickResult ExecuteTick(
        ReadOnlySpan<byte> stream,
        EffectVmControlState state,
        BattleResultState? resultState = null,
        BattleState? battleState = null,
        BattleActorRef? activeActor = null,
        BattleActorRef? opposingActor = null,
        int maxInstructions = DefaultInstructionBudget)
    {
        ArgumentNullException.ThrowIfNull(state);
        ValidateInstructionBudget(maxInstructions);

        var startCursor = state.CurrentActorStreamCursor3536;
        var cursor = startCursor;
        var trace = new List<EffectVmSchedulerTraceEntry>();

        for (var executed = 0; executed < maxInstructions; executed++)
        {
            if (cursor >= stream.Length)
            {
                state.CurrentActorStreamCursor3536 = cursor;
                return new EffectVmSchedulerTickResult(startCursor, cursor, EffectVmSchedulerStopReason.EndOfStream, trace);
            }

            var decoded = EffectCommandDecoder.Decode(stream, cursor);
            var execution = ExecuteCommand(stream, cursor, decoded, state, resultState, battleState, activeActor, opposingActor);
            if (execution.NextCursorIsStreamRelative && execution.ContinuesSameTick)
                throw new NotSupportedException("An immediate shared-stream handoff requires the full effect bank.");
            trace.Add(new EffectVmSchedulerTraceEntry(
                cursor,
                decoded.CommandId,
                decoded.Category,
                execution.Outcome,
                execution.NextCursor,
                execution.EncodedLength,
                execution.ContinuesSameTick,
                execution.BranchIndex,
                execution.SelectedOperand,
                EffectVmResolvedStreamKind.DirectSpan,
                streamBaseOffset: 0,
                absoluteCommandCursor: cursor));

            switch (execution.Outcome)
            {
                case EffectVmCommandOutcome.Waiting:
                    state.CurrentActorStreamCursor3536 = cursor;
                    return new EffectVmSchedulerTickResult(startCursor, cursor, EffectVmSchedulerStopReason.Waiting, trace);

                case EffectVmCommandOutcome.ZeroTargetExit:
                    state.CurrentActorStreamCursor3536 = cursor;
                    return new EffectVmSchedulerTickResult(startCursor, cursor, EffectVmSchedulerStopReason.ZeroTargetExit, trace);

                case EffectVmCommandOutcome.Returned:
                    cursor = RequireNextCursor(execution);
                    state.CurrentActorStreamCursor3536 = cursor;
                    state.ActorCommandTimer2B = 0;
                    return new EffectVmSchedulerTickResult(startCursor, cursor, EffectVmSchedulerStopReason.Returned, trace);

                case EffectVmCommandOutcome.Advanced:
                case EffectVmCommandOutcome.RelativeBranch:
                case EffectVmCommandOutcome.AbsoluteBranch:
                    cursor = RequireNextCursor(execution);
                    state.CurrentActorStreamCursor3536 = cursor;
                    state.ActorCommandTimer2B = 0;
                    if (!execution.ContinuesSameTick)
                    {
                        return new EffectVmSchedulerTickResult(startCursor, cursor, EffectVmSchedulerStopReason.Returned, trace);
                    }

                    break;

                default:
                    throw new NotSupportedException($"Unsupported effect VM command outcome {execution.Outcome}.");
            }
        }

        state.CurrentActorStreamCursor3536 = cursor;
        return new EffectVmSchedulerTickResult(startCursor, cursor, EffectVmSchedulerStopReason.BudgetExhausted, trace);
    }

    public static EffectVmSchedulerTickResult ExecuteTick(
        EffectVmStreamBank streamBank,
        EffectVmControlState state,
        int currentActorSlotPointer,
        BattleResultState? resultState = null,
        BattleState? battleState = null,
        BattleActorRef? activeActor = null,
        BattleActorRef? opposingActor = null,
        int maxInstructions = DefaultInstructionBudget)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.CurrentActorSlotPointer = currentActorSlotPointer;
        return ExecuteTick(
            streamBank,
            state,
            BattleModeFlags.IsActiveExchangeSlotPointer(currentActorSlotPointer, state.PresentationSide14C2),
            resultState,
            battleState,
            activeActor,
            opposingActor,
            maxInstructions);
    }

    public static EffectVmSchedulerTickResult ExecuteTick(
        EffectVmStreamBank streamBank,
        EffectVmControlState state,
        bool currentActorIsActiveSlot,
        BattleResultState? resultState = null,
        BattleState? battleState = null,
        BattleActorRef? activeActor = null,
        BattleActorRef? opposingActor = null,
        int maxInstructions = DefaultInstructionBudget)
    {
        ArgumentNullException.ThrowIfNull(streamBank);
        ArgumentNullException.ThrowIfNull(state);
        ValidateInstructionBudget(maxInstructions);

        var startCursor = state.CurrentActorStreamCursor3536;
        var cursor = startCursor;
        var trace = new List<EffectVmSchedulerTraceEntry>();

        for (var executed = 0; executed < maxInstructions; executed++)
        {
            var resolved = streamBank.Resolve(state, currentActorIsActiveSlot, allowSpecialStream: true);
            cursor = resolved.Cursor;
            if (resolved.AbsoluteCursor >= streamBank.Bank.Length)
            {
                state.CurrentActorStreamCursor3536 = cursor;
                return new EffectVmSchedulerTickResult(startCursor, cursor, EffectVmSchedulerStopReason.EndOfStream, trace);
            }

            var stream = streamBank.Bank.Span;
            var decoded = EffectCommandDecoder.Decode(stream, resolved.AbsoluteCursor);
            state.StreamCommandPrefetch?.Invoke(resolved.AbsoluteCursor);
            var execution = ExecuteCommand(stream, resolved.AbsoluteCursor, decoded, state, resultState, battleState, activeActor, opposingActor);
            // The CPU holds a wrapped offset relative to the current stream, not a bank address.
            // Explicit shared-stream handoffs publish that offset directly; ordinary jumps do not.
            int? nextCursor = execution.NextCursor is { } next
                ? execution.NextCursorIsStreamRelative ? next : (next - resolved.BaseOffset) & 0xFFFF
                : null;
            trace.Add(new EffectVmSchedulerTraceEntry(
                cursor,
                decoded.CommandId,
                decoded.Category,
                execution.Outcome,
                nextCursor,
                execution.EncodedLength,
                execution.ContinuesSameTick,
                execution.BranchIndex,
                execution.SelectedOperand,
                resolved.Kind,
                resolved.BaseOffset,
                resolved.AbsoluteCursor));

            switch (execution.Outcome)
            {
                case EffectVmCommandOutcome.Waiting:
                    state.CurrentActorStreamCursor3536 = cursor;
                    return new EffectVmSchedulerTickResult(startCursor, cursor, EffectVmSchedulerStopReason.Waiting, trace);

                case EffectVmCommandOutcome.ZeroTargetExit:
                    state.CurrentActorStreamCursor3536 = cursor;
                    return new EffectVmSchedulerTickResult(startCursor, cursor, EffectVmSchedulerStopReason.ZeroTargetExit, trace);

                case EffectVmCommandOutcome.Returned:
                    cursor = nextCursor ?? throw new InvalidOperationException("Missing effect successor.");
                    state.CurrentActorStreamCursor3536 = cursor;
                    state.ActorCommandTimer2B = 0;
                    return new EffectVmSchedulerTickResult(startCursor, cursor, EffectVmSchedulerStopReason.Returned, trace);

                case EffectVmCommandOutcome.Advanced:
                case EffectVmCommandOutcome.RelativeBranch:
                case EffectVmCommandOutcome.AbsoluteBranch:
                    cursor = nextCursor ?? throw new InvalidOperationException("Missing effect successor.");
                    state.CurrentActorStreamCursor3536 = cursor;
                    state.ActorCommandTimer2B = 0;
                    if (!execution.ContinuesSameTick)
                    {
                        return new EffectVmSchedulerTickResult(startCursor, cursor, EffectVmSchedulerStopReason.Returned, trace);
                    }

                    break;

                default:
                    throw new NotSupportedException($"Unsupported effect VM command outcome {execution.Outcome}.");
            }
        }

        state.CurrentActorStreamCursor3536 = cursor;
        return new EffectVmSchedulerTickResult(startCursor, cursor, EffectVmSchedulerStopReason.BudgetExhausted, trace);
    }

    private static void ValidateInstructionBudget(int maxInstructions)
    {
        if (maxInstructions <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxInstructions), maxInstructions, "Instruction budget must be positive.");
        }
    }

    private static EffectVmCommandExecutionResult ExecuteCommand(
        ReadOnlySpan<byte> stream,
        int cursor,
        EffectCommandDecodeResult decoded,
        EffectVmControlState state,
        BattleResultState? resultState,
        BattleState? battleState,
        BattleActorRef? activeActor,
        BattleActorRef? opposingActor)
    {
        return decoded.Category switch
        {
            EffectCommandCategory.Position => EffectVmPositionCommandExecutor.Execute(stream, cursor, state),
            EffectCommandCategory.Camera => EffectVmCameraCommandExecutor.Execute(stream, cursor, state),
            EffectCommandCategory.Video => EffectVmVideoCommandExecutor.Execute(stream, cursor, state),
            EffectCommandCategory.Message => EffectVmMessageCommandExecutor.Execute(stream, cursor, state),
            EffectCommandCategory.Pose => EffectVmPoseCommandExecutor.Execute(stream, cursor, state),
            EffectCommandCategory.Wait or EffectCommandCategory.Sync or EffectCommandCategory.Branch =>
                EffectVmControlCommandExecutor.Execute(stream, cursor, state, resultState),
            EffectCommandCategory.Movement =>
                EffectVmMovementCommandExecutor.Execute(stream, cursor, state),
            EffectCommandCategory.Impact =>
                EffectVmImpactCommandExecutor.Execute(stream, cursor, state),
            EffectCommandCategory.BattleSlot =>
                ExecuteBattleSlotCommand(stream, cursor, decoded.CommandId, state, battleState, activeActor, opposingActor),
            _ => throw new NotSupportedException($"Effect command ${decoded.CommandId:X2} is not supported by the mechanics scheduler.")
        };
    }

    private static EffectVmCommandExecutionResult ExecuteBattleSlotCommand(
        ReadOnlySpan<byte> stream,
        int cursor,
        byte commandId,
        EffectVmControlState state,
        BattleState? battleState,
        BattleActorRef? activeActor,
        BattleActorRef? opposingActor)
    {
        if (battleState is null && (commandId == 0x47 && state.BodySwitchStaging is not null ||
            commandId == 0x3D && state.CopyStaging is not null))
            return EffectVmBattleSlotCommandExecutor.Execute(stream, cursor, state);
        if (commandId is 0x3D or 0x47)
        {
            if (battleState is null || activeActor is null)
            {
                throw new ArgumentNullException(nameof(battleState), "Commands $3D/$47 require battle-state and active-actor context.");
            }

            return EffectVmBattleSlotCommandExecutor.Execute(stream, cursor, battleState, activeActor.Value, opposingActor);
        }

        return EffectVmBattleSlotCommandExecutor.Execute(stream, cursor, state);
    }

    private static int RequireNextCursor(EffectVmCommandExecutionResult execution)
    {
        return execution.NextCursor
            ?? throw new InvalidOperationException($"Effect command outcome {execution.Outcome} did not provide a next cursor.");
    }
}

public sealed class EffectVmSchedulerTickResult
{
    public EffectVmSchedulerTickResult(
        int startCursor,
        int endCursor,
        EffectVmSchedulerStopReason stopReason,
        IReadOnlyList<EffectVmSchedulerTraceEntry> trace)
    {
        StartCursor = startCursor;
        EndCursor = endCursor;
        StopReason = stopReason;
        Trace = trace ?? throw new ArgumentNullException(nameof(trace));
    }

    public int StartCursor { get; }

    public int EndCursor { get; }

    public EffectVmSchedulerStopReason StopReason { get; }

    public IReadOnlyList<EffectVmSchedulerTraceEntry> Trace { get; }
}

public sealed class EffectVmSchedulerTraceEntry
{
    public EffectVmSchedulerTraceEntry(
        int commandCursor,
        byte commandId,
        EffectCommandCategory category,
        EffectVmCommandOutcome outcome,
        int? nextCursor,
        int encodedLength,
        bool continuesSameTick,
        int? branchIndex,
        byte? selectedOperand,
        EffectVmResolvedStreamKind streamKind = EffectVmResolvedStreamKind.DirectSpan,
        int streamBaseOffset = 0,
        int? absoluteCommandCursor = null)
    {
        CommandCursor = commandCursor;
        CommandId = commandId;
        Category = category;
        Outcome = outcome;
        NextCursor = nextCursor;
        EncodedLength = encodedLength;
        ContinuesSameTick = continuesSameTick;
        BranchIndex = branchIndex;
        SelectedOperand = selectedOperand;
        StreamKind = streamKind;
        StreamBaseOffset = streamBaseOffset;
        AbsoluteCommandCursor = absoluteCommandCursor ?? commandCursor;
    }

    public int CommandCursor { get; }

    public byte CommandId { get; }

    public EffectCommandCategory Category { get; }

    public EffectVmCommandOutcome Outcome { get; }

    public int? NextCursor { get; }

    public int EncodedLength { get; }

    public bool ContinuesSameTick { get; }

    public int? BranchIndex { get; }

    public byte? SelectedOperand { get; }

    public EffectVmResolvedStreamKind StreamKind { get; }

    public int StreamBaseOffset { get; }

    public int AbsoluteCommandCursor { get; }
}

public enum EffectVmSchedulerStopReason
{
    EndOfStream,
    Waiting,
    Returned,
    ZeroTargetExit,
    BudgetExhausted
}
