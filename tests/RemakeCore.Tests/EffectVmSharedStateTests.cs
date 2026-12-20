using DbzLotss.RemakeCore.Content.Effects;

internal static class EffectVmSharedStateTests
{
    public static void Run()
    {
        // Source82 overwrites a shared byte,including clearing previous bits.
        for(var value=0;value<256;value++)
        {
            var flagsMemory=new EffectVmMemory();flagsMemory.WriteByte(0x1505,0xA5);flagsMemory.WriteByte(0x1507,0x5A);
            var flags=new EffectVmControlState(flagsMemory){ImpactLaneMask1506=value^255,ActorCommandTimer2B=99};
            var other=new EffectVmControlState(flagsMemory);
            var result=EffectVmScheduler.ExecuteTick(new byte[]{0x82,(byte)value,0x06},flags);
            Require(flagsMemory.ReadByte(0x1506)==value&&other.ImpactLaneMask1506==value&&flags.ActorCommandTimer2B==0&&result.Trace.Count==2&&result.StopReason==EffectVmSchedulerStopReason.Waiting&&flags.CurrentActorStreamCursor3536==2,"Source82 shared overwrite and same-tick continuation");
            Require(flagsMemory.ReadByte(0x1505)==0xA5&&flagsMemory.ReadByte(0x1507)==0x5A,"Source82 writes exactly one byte");
            var standalone=new EffectVmControlState();EffectVmVideoCommandExecutor.Execute(new byte[]{0x82,(byte)value},0,standalone);Require(standalone.ImpactLaneMask1506==value,"Source82 standalone state");
        }
        var memory = new EffectVmMemory();
        memory.WriteByte(0x14C8, 7);
        var first = new EffectVmControlState(memory) { CurrentActorSlotPointer = 0x1400 };
        var second = new EffectVmControlState(memory) { CurrentActorSlotPointer = 0x1440 };
        var auxiliary = new EffectVmControlState(memory) { CurrentActorSlotPointer = 0x1460 };
        Require(first.MovementScale14C8 == 7, "Binding existing memory must not overwrite movement scale");
        first.CurrentActorPositionX24 = 0xAB34;
        Require(first.PrimaryDisplayLane1424X == 0xAB34 && second.MarkerProfileSlot1400X24 == 0xAB34, "Current, display and marker position aliases");
        first.StrongResultPhase1425 = 2;
        Require(first.CurrentActorPositionX24 == 0x234 && memory.ReadWord(0x1424) == 0x234, "Strong-hit byte aliases high X");
        second.StagedDisplay1481Pose = 0x87;
        Require(auxiliary.ActorPose21 == 0x87 && auxiliary.CurrentActorPose21 == 0x87, "Auxiliary pose aliases across actor views");
        auxiliary.CurrentActorAction2C = 0x83;
        Require(first.StagedDisplayAction148C == 0x83, "Auxiliary action alias");
        first.CurrentActorPositionY26 = 0xFA23;
        EffectVmPositionCommandExecutor.Execute(new byte[] { 0x0A, 1 }, 0, second);
        Require(first.CurrentActorPositionY26 == 0x123 && second.PrimaryDisplayLane1426Y == 0x123, "Cross-actor hide immediately updates original actor");
        first.PresentationSide14C2 = 0;
        first.CurrentActorId01 = 9; second.CurrentActorId01 = 16;
        Require(first.SelectedActorId01 == 9 && second.SelectedActorId01 == 9 && first.CurrentSideReadinessMask == 0x80 && second.CurrentSideReadinessMask == 0x40, "Active actor aliases and readiness");
        first.PresentationSide14C2 = 1;
        Require(first.SelectedActorId01 == 16 && first.CurrentSideReadinessMask == 0x40 && second.CurrentSideReadinessMask == 0x80, "Side switch changes active alias without reimport");
        first.HitMarkerX1554 = 0xAB34;
        second.HitMarkerCompanion1555 = 2;
        Require(first.HitMarkerX1554 == 0x234, "Marker word/high-byte coherence");
        first.DisplayTimerRecordPositionA1572[2] = 0x1234;
        second.DisplayTimerRecordTimers1571[2] = 0x1FF;
        Require(memory.ReadWord(0x157C) == 0x1234 && memory.ReadByte(0x157B) == 255 && first.DisplayTimerRecordTimers1571[2] == 255, "Five-byte timer records share their byte and word views");
        var timerInput = Enumerable.Range(0, 0x2000).Select(i => (byte)(i*17+3)).ToArray();
        var timerMemory = new EffectVmMemory(timerInput);
        var timerState = new EffectVmControlState(timerMemory);
        EffectVmImpactCommandExecutor.Execute(new byte[] { 0x2A }, 0, timerState);
        var timerExpected = (byte[])timerInput.Clone();
        for (var i = 0; i < 21; i++) timerExpected[0x1571+i*5] = EffectVmImpactCommandExecutor.Command2ADisplayTimerProfile[i];
        Require(timerMemory.Bytes.Span.SequenceEqual(timerExpected), "Command 2A changes exactly 21 timer bytes, preserving root, both positions and all neighboring state");
        timerState.DisplayTimerRecordPositionA1572[20] = 0xA123;
        timerState.DisplayTimerRecordPositionB1574[20] = 0xB456;
        Require(timerMemory.ReadWord(0x15D6) == 0xA123 && timerMemory.ReadWord(0x15D8) == 0xB456 && timerMemory.ReadByte(0x15DA) == timerInput[0x15DA], "Last five-byte record stops before the sound latch");
        first.SideLaneSetupGroupOffset = 8;
        first.SideLaneSetupFlags155E = 1;
        Require(memory.ReadByte(0x1566) == 1 && memory.ReadByte(0x155E) == 0, "Lane group setup targets chosen group");
        first.ActiveBattlePowerForTierGuard = 0xAB1234;
        Require(memory.ReadLong(0x1407) == 0xAB1234, "Three-byte BP view");

        foreach (var side in new[] { 0, 1 })
        foreach (var lane in new[] { 0, 1, 2, 3, 4, 0x10, 0x11, 255 })
        {
            first.PresentationSide14C2 = side; first.ImpactLane1541 = lane;
            first.ImpactTier1540 = 5; first.ImpactGraphicsLength89 = 0x1000;
            var result = EffectVmVideoCommandExecutor.Execute(new byte[] { 0x3F, 4 }, 0, first);
            var expectedBase = lane == 0x10 ? side * 0x1000 : lane == 0x11 ? (1 - side) * 0x1000 : ((lane + 1) & 15) << 12;
            Require(result.EncodedLength == 2 && !result.ContinuesSameTick && first.GraphicsTransferDestination0801 == ((expectedBase + 0x400) & 0xFFFF), "Video page destination, side mapping and tick return");
            Require(first.GraphicsTransferSource0803 == 0x800 && first.GraphicsTransferLength0806 == 0x800 &&
                first.GraphicsTransferBank0805 == 0x7F && first.GraphicsTransferState0800 == 0x80 && first.GraphicsTransferPending0808 == 0, "Video transfer descriptor");
            Require(memory.ReadByte(0x1502 + (lane is >= 1 and <= 4 ? lane - 1 : 0)) == 5, "Nonstandard lane records tier at index zero");
        }
        first.ImpactGraphicsLength89 = 0x120;
        EffectVmVideoCommandExecutor.PrepareTransfer(first);
        Require(first.GraphicsTransferLength0806 == 0x120, "Initial transfer retains short resource length");

        first.PresentationSide14C2 = 0; first.CurrentEffectIdB7 = 3;
        first.StrongResultRank14CD = 4; first.State01E7 = 0x80;
        first.CurrentActorPositionX24 = 0x1234; second.CurrentActorPositionX24 = 0x5678;
        first.CurrentActorStreamCursor3536 = 0;
        var stream = new byte[24]; stream[0] = 0x1C; stream[1] = 0x11; stream[0x11] = 0x42;
        var tick = EffectVmScheduler.ExecuteTick(stream, first);
        Require(tick.StopReason == EffectVmSchedulerStopReason.Returned && tick.Trace.Count == 1 &&
            first.CurrentActorPositionX24 == 0x234 && second.CurrentActorPositionX24 == 0x278 && first.CurrentActorStreamCursor3536 == 0x11,
            "Strong result updates aliased bytes but does not execute following anchor reset yet");
        first.CurrentActorStreamCursor3536 = 0;
        tick = EffectVmScheduler.ExecuteTick(new byte[] { 0x40, 0x42 }, first);
        Require(tick.Trace.Count == 1 && tick.StopReason == EffectVmSchedulerStopReason.Returned && first.CurrentActorPositionX24 == 0x234,
            "Impact startup returns before following anchor command");

        for (var offset = 0; offset < 256; offset++)
            Require(EffectVmControlCommandExecutor.ApplyRelativeOffset(0x1234, (byte)offset) == 0x1234 + offset,
                "Relative branch operand is an unsigned byte");
    }

    private static void Require(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException(description);
    }
}
