using DbzLotss.RemakeCore.Content.Effects;

internal static class EffectVmPresentationTests
{
    public static void Run()
    {
        var state = new EffectVmControlState { CurrentActorId01 = 2, CurrentActorState34 = 7 };
        EffectVmScheduler.ExecuteTick(new byte[] { 3, 4, 0x33, 2, 4, 6 }, state);
        Require(state.CurrentActorPose21 == 0x84 && state.ActorPose21 == 0x84 && state.ActorCommandTimer2B == 1, "Pose write and pose wait share +21");
        var release = EffectVmScheduler.ExecuteTick(new byte[] { 3, 4, 0x33, 2, 4, 6 }, state);
        Require(release.StopReason == EffectVmSchedulerStopReason.Returned && release.Trace.Count == 1 && state.CurrentActorStreamCursor3536 == 5, "Pose delay releases without next-command execution");
        void Command(params byte[] bytes) => EffectVmPoseCommandExecutor.Execute(bytes, 0, state);
        Command(0x31, 1, 9); Require(state.ActorPose21 == 0x84, "Nonmatching actor condition");
        Command(0x31, 2, 9); Require(state.ActorPose21 == 0x89, "Actor ID pose condition");
        Command(0x3B, 7, 5); Require(state.ActorPose21 == 0x85, "Family pose condition");
        Command(0x53, 6); Require(state.StagedDisplay1481Pose == 0x86 && state.StagedDisplay14A1Pose == 0x86, "Staged pose pair");
        Command(0x10, 19); Require(state.CurrentActorMarker29 == 19, "Marker byte write");
        state.CurrentActorByte22 = 0xC6; state.CurrentActorSlotPointer = 0x1440;
        Command(0x1A, 0x0F); Require(state.CurrentActorByte22 == 6, "Orientation sentinel removes side baseline");
        Command(0x1A, 0); Require(state.CurrentActorByte22 == 0x46, "Orientation side baseline");
        Command(0x20, 0); Require(state.CurrentActorOrientation31 == 0 && state.CurrentActorByte22 == 0x46, "Orientation mode reset");
        state.ActorGraphicsFamilyLookup = id => (byte)(id + 2);
        Command(0x44, 3); Require(state.CurrentActorState20 == 3 && state.CurrentActorState34 == 5 && state.ActorPaletteRefreshCount == 1, "Identity family refresh");
        state.ImpactTier1540 = 0x20; Command(0x2B, 0xFF); Require(state.EffectPhaseB0 == 0xFD, "Tier20 phase mask");
        state.PresentationSide14C2 = 1; Command(0x2D, 0x80); Require(state.EffectSubphaseB6 == 4, "Side-derived subphase");
        foreach (var effect in new[] { 0x2F, 0x43, 0x24 })
        {
            state.CurrentEffectIdB7 = effect; state.StagedDisplayAction148C = 9;
            var result = EffectVmPoseCommandExecutor.Execute(new byte[] { 4, 2 }, 0, state);
            Require(state.CurrentActorAction2C == 0x82 && state.ActorState30 == 0 && result.Outcome == EffectVmCommandOutcome.Returned, "Action starts then returns");
            Require(state.StagedDisplayAction148C == (effect == 0x24 ? 9 : 0x83), "Special action staging gate");
        }
        CheckBankJumps();
        CheckActorAction();
    }

    private static void CheckBankJumps()
    {
        var bytes = new byte[65536]; bytes[0x8001] = 0x90;
        new byte[] { 0x3A, 0, 0x8F }.CopyTo(bytes, 0x9000);
        new byte[] { 3, 0x18, 1, 1, 0 }.CopyTo(bytes, 0x8F00);
        var bank = new EffectVmStreamBank(bytes);
        var state = new EffectVmControlState();
        var tick = EffectVmScheduler.ExecuteTick(bank, state, currentActorIsActiveSlot: true);
        Require(tick.StopReason == EffectVmSchedulerStopReason.Returned && state.CurrentActorStreamCursor3536 == 0xFF04, "Absolute target becomes wrapped stream offset");
        Require(tick.Trace[1].AbsoluteCommandCursor == 0x8F00 && state.ActorPose21 == 0x98, "Absolute jump reaches preceding bank code");
        tick = EffectVmScheduler.ExecuteTick(bank, state, currentActorIsActiveSlot: true);
        Require(tick.Trace[0].AbsoluteCommandCursor == 0x8F04 && tick.StopReason == EffectVmSchedulerStopReason.Waiting, "Wrapped cursor resumes on the next tick");
        bytes[0x9000] = 0x37; bytes[0x9001] = 0xFE; bytes[0x90FE] = 6;
        state.CurrentActorStreamCursor3536 = 0;
        tick = EffectVmScheduler.ExecuteTick(bank, state, currentActorIsActiveSlot: true);
        Require(tick.Trace[1].AbsoluteCommandCursor == 0x90FE && state.CurrentActorStreamCursor3536 == 0xFE, "Relative skip is unsigned, including bit7");
        foreach (var command in new byte[] { 0x62, 0x84 })
        {
            state = new EffectVmControlState();
            tick = EffectVmScheduler.ExecuteTick(new byte[] { command, 0, 0, 0x14, 5 }, state);
            Require(tick.StopReason == EffectVmSchedulerStopReason.Returned && state.SyncTokenB9 == 0, "Conditional absolute fallthrough returns");
        }
        tick = EffectVmScheduler.ExecuteTick(new byte[] { 5, 0x14, 5 }, new EffectVmControlState { ActorState30 = 255 });
        Require(tick.StopReason == EffectVmSchedulerStopReason.Returned && tick.Trace.Count == 1, "Action completion wait returns");
        new byte[] { 0x33, 2, 0x18, 0x14, 0x55, 0 }.CopyTo(bytes, EffectVmStreamBank.OriginalSpecialStream2Offset);
        state = new EffectVmControlState { CurrentActorStreamSubstate33 = 2 };
        tick = EffectVmScheduler.ExecuteTick(bank, state, currentActorIsActiveSlot: true);
        Require(tick.StopReason == EffectVmSchedulerStopReason.Waiting && state.ActorCommandTimer2B == 1 &&
            tick.Trace[0].StreamKind == EffectVmResolvedStreamKind.SpecialStream2, "Special stream selected at actor update entry");
        tick = EffectVmScheduler.ExecuteTick(bank, state, currentActorIsActiveSlot: true);
        Require(tick.StopReason == EffectVmSchedulerStopReason.Returned && state.CurrentActorStreamCursor3536 == 3, "Special pose wait resumes and completes");
        EffectVmScheduler.ExecuteTick(bank, state, currentActorIsActiveSlot: true);
        Require(state.SyncTokenB9 == 0x55, "Special stream remains selected after the delay");
    }

    private static void CheckActorAction()
    {
        var bank = new byte[65536]; bank[0x908C] = 0x00; bank[0x908D] = 0x92;
        new byte[] { 3, 4, 1, 2, 3, 9, 0 }.CopyTo(bank, 0x9200);
        var state = new EffectVmControlState { CurrentActorAction2C = 0x80 };
        Require(EffectVmActorActionInterpreter.ExecuteTick(bank, state) == 2 && state.ActorPose21 == 0x84 && state.ActorState30 == 2 && state.CurrentActorActionDelay2D == 1, "Mini-script immediate pose plus waiting delay");
        EffectVmActorActionInterpreter.ExecuteTick(bank, state);
        Require(state.ActorState30 == 4 && state.ActorPose21 == 0x84 && state.CurrentActorActionDelay2D == 0, "Mini-script delay completes without processing following pose");
        EffectVmActorActionInterpreter.ExecuteTick(bank, state);
        Require(state.ActorPose21 == 0x89 && state.ActorState30 == 255 && state.CurrentActorAction2C == 0, "Mini-script pose and terminator complete together");
    }

    private static void Require(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException(description);
    }
}
