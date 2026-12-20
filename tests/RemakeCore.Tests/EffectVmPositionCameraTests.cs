using DbzLotss.RemakeCore.Content.Effects;

internal static class EffectVmPositionCameraTests
{
    public static void Run()
    {
        CheckPositions();
        CheckCameraCommands();
        CheckCameraMotion();
        CheckOrientation();
    }

    private static void CheckPositions()
    {
        var state = new EffectVmControlState { CurrentActorSubpixelX2E = 123, CurrentActorSubpixelY2F = 234 };
        void Command(params byte[] bytes)
        {
            var execution = EffectVmPositionCommandExecutor.Execute(bytes, 0, state);
            Require(execution.ContinuesSameTick && execution.NextCursor == bytes.Length, "Position immediate continuation and length");
        }
        Command(0x0C, 0x34, 0x12, 0xCD, 0xAB);
        Require(state.CurrentActorPositionX24 == 0x1234 && state.CurrentActorPositionY26 == 0xABCD &&
            state.CurrentActorSubpixelX2E == 0 && state.CurrentActorSubpixelY2F == 0, "Absolute XY and both fractional resets");
        state.CurrentActorSubpixelY2F = 23;
        Command(0x13, 0xFE, 0xFF);
        Require(state.CurrentActorPositionX24 == 0xFFFE && state.CurrentActorPositionY26 == 0xABCD && state.CurrentActorSubpixelY2F == 23, "X-only write preserves Y fraction");
        state.CurrentActorSubpixelX2E = 42;
        Command(0x12, 1, 0x80);
        Require(state.CurrentActorPositionY26 == 0x8001 && state.CurrentActorSubpixelX2E == 42 && state.CurrentActorSubpixelY2F == 0, "Y-only write preserves X fraction");
        foreach (var slot in new[] { 0x1400, 0x1440, 0x1460, 0x1480 })
        {
            state.CurrentActorSlotPointer = slot;
            state.CurrentActorSubpixelX2E = 42;
            Command(0x0D, 0x34, 0x12, 0x78, 0x56);
            Require(state.CurrentActorPositionX24 == (slot == 0x1400 ? 0x1234 : 0x5678) &&
                state.CurrentActorAnchorX37 == state.CurrentActorPositionX24 && state.CurrentActorSubpixelX2E == 42, "Slot-selected X anchor preserves fractions");
            state.SideState17D2 = 0;
            state.CurrentActorSubpixelY2F = 91;
            Command(0x1F, 1, 2, 3, 4);
            Require(state.CurrentActorPositionY26 == 0x201 && state.CurrentActorSubpixelY2F == 91, "Y selection uses side state, not actor pointer");
            state.SideState17D2 = 0x81;
            Command(0x1F, 1, 2, 3, 4);
            Require(state.CurrentActorPositionY26 == 0x403, "Odd side selects second Y");
            Command(0x0A, 0);
            Require(state.CurrentActorPositionY26 == 0x103 && state.CurrentActorSubpixelY2F == 91, "Hide current actor writes high Y byte only");
            Command(0x48);
            Require(state.CurrentActorPositionY26 == 0x5F && state.CurrentActorSubpixelY2F == 0 && state.CurrentActorSubpixelX2E == 42, "Vertical default restores visible Y only");
            Command(0x42);
            Require(state.CurrentActorPositionX24 == 0x80 && state.CurrentActorPositionY26 == 0x5F && state.CurrentActorSubpixelX2E == 0, "XY default falls through vertical default");
        }
        foreach (var slot in new[] { 0x1400, 0x1440, 0x1460, 0x1480 })
        foreach (var selector in new byte[] { 1, 2, 3, 255 })
        {
            state = new EffectVmControlState
            {
                CurrentActorSlotPointer = slot, CurrentActorPositionY26 = 0xEF77,
                PrimaryDisplayLane1426Y = 0xA011, SecondaryDisplayLane1466Y = 0xB022,
                StagedDisplay1486Y = 0xC033, StagedDisplay14A6Y = 0xD044
            };
            Command(0x0A, selector);
            var target = selector == 1 ? slot == 0x1400 ? 0x1440 : 0x1400 : selector == 2 ? 0x1460 : 0x1480;
            Require(state.CurrentActorPositionY26 == (target == slot ? 0x177 : 0xEF77), "Hide current slot alias");
            Require(state.PrimaryDisplayLane1426Y == (target == 0x1400 && target != slot ? 0x111 : 0xA011) &&
                state.SecondaryDisplayLane1466Y == (target == 0x1440 && target != slot ? 0x122 : 0xB022) &&
                state.StagedDisplay1486Y == (target == 0x1460 && target != slot ? 0x133 : 0xC033) &&
                state.StagedDisplay14A6Y == (target == 0x1480 && target != slot ? 0x144 : 0xD044), "Hide affects only selected other slot");
        }
        state = new EffectVmControlState();
        var tick = EffectVmScheduler.ExecuteTick(new byte[] { 0x42, 0x13, 0x40, 0, 3, 5, 6 }, state);
        Require(tick.Trace.Count == 4 && state.CurrentActorPositionX24 == 0x40 && state.ActorPose21 == 0x85, "Position commands integrated in same-tick scheduler");
        Reject(() => EffectVmPositionCommandExecutor.Execute(new byte[] { 0x0C, 0, 0, 0 }, 0, state));
    }

    private static void CheckCameraCommands()
    {
        for (var request = 0; request < 256; request++)
        foreach (var effect in new[] { 0, 0x16, 0x1F, 0x20, 0xFF })
        foreach (var battleFlags in new[] { 0, 0x80 })
        foreach (var side in new[] { 0, 1 })
        {
            var state = new EffectVmControlState
            {
                State01E7 = battleFlags, CurrentEffectIdB7 = effect, PresentationSide14C2 = side,
                CameraMotionStepHigh1501 = 99
            };
            var masked = battleFlags == 0x80 && effect < 0x20 && effect != 0x16 ? request & 0xF3 : request;
            var expected = masked;
            if ((masked & 15) == 3) expected = ((side ^ ((masked >> 7) & 1)) == 0) ? 2 : 1;
            var result = EffectVmCameraCommandExecutor.Execute(new byte[] { 0x0E, (byte)request, 0x55 }, 0, state);
            Require(state.CameraMotionFlags14FF == expected && state.CameraMotionStep1500 == 0x55 && state.CameraMotionStepHigh1501 == 0, "Camera request mask/direction/preload");
            Require(result.EncodedLength == (masked == 0 ? 2 : 3) && result.ContinuesSameTick, "Camera runtime-dependent command width");
        }
        var s = new EffectVmControlState { State01E7 = 0x80 };
        var tick = EffectVmScheduler.ExecuteTick(new byte[] { 0x0E, 4, 0x14, 0x55, 6 }, s);
        Require(s.CameraMotionFlags14FF == 0 && s.CameraMotionStep1500 == 0x14 && s.SyncTokenB9 == 0x55 &&
            tick.Trace[1].CommandCursor == 2, "Masked short camera instruction executes preloaded byte as following command");
        Require(!EffectCommandDecoder.TryGetKnownLength(0x0E, out _), "Camera width cannot be inferred without state");
        Reject(() => EffectVmCameraCommandExecutor.Execute(new byte[] { 0x0E, 0 }, 0, s));
        s.RangeValue17E5 = 0xABCD;
        EffectVmCameraCommandExecutor.Execute(new byte[] { 0x0B, 0 }, 0, s);
        Require(s.RangeValue17E5 == 0xAACD, "Camera high-byte toggle preserves all other bits");
        s.SecondaryMotion17DF = 0xFFE0; s.DepthMotion17E3 = 0xFFF0;
        EffectVmCameraCommandExecutor.Execute(new byte[] { 0x0B, 1 }, 0, s);
        Require(s.SecondaryMotion17DF == 0x40 && s.DepthMotion17E3 == 0x50, "Camera offset wraps words");
        s.CameraMotionFlags14FF = 4;
        EffectVmCameraCommandExecutor.Execute(new byte[] { 0x0B, 1 }, 0, s);
        Require(s.SecondaryMotion17DF == 0x40 && s.DepthMotion17E3 == 0x50, "Camera vertical request blocks fixed offset");
        s.MotionAccumulator17DB = s.ImpactSweep17DD = s.DirectVertical17E1 = 123;
        EffectVmCameraCommandExecutor.Execute(new byte[] { 0x43 }, 0, s);
        Require(s.CameraMotionFlags14FF == 0 && s.MotionAccumulator17DB == 0 && s.ImpactSweep17DD == 0 &&
            s.SecondaryMotion17DF == 0 && s.DirectVertical17E1 == 0 && s.DepthMotion17E3 == 0 && s.RangeValue17E5 == 0 &&
            s.CameraMotionStep1500 == 0x14, "Camera reset clears six words but preserves step bytes");
        s.RangeValue17E5 = 0xAB25;
        EffectVmControlCommandExecutor.Execute(new byte[] { 0x18, 0x20, 0x30 }, 0, s);
        Require(s.RangeValue17E5 == 0xAB20, "Range wait release preserves high byte");
    }

    private static void CheckCameraMotion()
    {
        foreach (var (flags, effect, range, step, expectedRange, expectedScratch) in new[]
        {
            (8, 0x23, 0xFED4, 10, 0xFECA, 0xFECA),
            (8, 0, 1, 4, 0, 0xFF00),
            (4, 0, 0x157, 4, 0x158, 0x158),
            (4, 0x23, 0x157, 4, 0x15B, 0x15B)
        })
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            var camera = new EffectVmControlState(memory) { CameraMotionFlags14FF = flags,
                CurrentEffectIdB7 = effect, RangeValue17E5 = range, CameraMotionStep1500 = step };
            EffectVmCameraMotion.ExecuteTick(camera);
            Require(camera.RangeValue17E5 == expectedRange && memory.ReadWord(0x10) == expectedScratch,
                "Original vertical camera arithmetic retains DP10/11, including byte-only underflow clearing");
        }
        EffectVmControlState State(int flags, int step = 4) => new()
        {
            CameraMotionFlags14FF = flags, CameraMotionStep1500 = step,
            MotionAccumulator17DB = 0x100, SecondaryMotion17DF = 0x100, DepthMotion17E3 = 0x100,
            DirectVertical17E1 = 0x100, RangeValue17E5 = 0x100, EffectPhaseB0 = 0xFF
        };
        foreach (var direction in new[] { 1, 2, 3 })
        foreach (var tier in new[] { 0, 1, 2, 255 })
        foreach (var lane in new[] { 0, 1, 2 })
        {
            var s = State(direction, 5); s.ImpactTier1540 = tier;
            s.CameraLaneGate1507 = lane == 1 ? 1 : 0; s.CameraLaneGate1517 = lane == 2 ? 0x80 : 0;
            EffectVmCameraMotion.ExecuteTick(s);
            var sign = direction == 2 ? 1 : -1;
            Require(s.MotionAccumulator17DB == (tier < 2 ? 0x100 + sign * 5 : 0x100) &&
                s.SecondaryMotion17DF == (lane == 0 ? 0x100 + sign * 5 : 0x100) &&
                s.DepthMotion17E3 == 0x100 + sign * 2, "Continuous camera priority, lane gates and half-step");
        }
        var state = State(2, 3); state.CameraMotionStepHigh1501 = 1;
        EffectVmCameraMotion.ExecuteTick(state);
        Require(state.MotionAccumulator17DB == 0x203 && state.DepthMotion17E3 == 0x201, "Low-byte-only half-step retains high step byte");
        foreach (var effect in new[] { 0, 0x16, 0x1F, 0x20 })
        {
            var low = effect is 0 or 0x1F;
            state = State(8); state.CurrentEffectIdB7 = effect; state.RangeValue17E5 = 1;
            EffectVmCameraMotion.ExecuteTick(state);
            Require(state.RangeValue17E5 == (low ? 0 : 0xFFFD) && state.CameraMotionFlags14FF == (low ? 0 : 8) &&
                state.EffectPhaseB0 == (low ? 0xFB : 0xFF), "Negative vertical underflow clears both range bytes, preserving effect exemptions");
            state = State(4); state.CurrentEffectIdB7 = effect; state.RangeValue17E5 = 0x157; state.EffectPhaseB0 = 0;
            EffectVmCameraMotion.ExecuteTick(state);
            Require(state.RangeValue17E5 == (low ? 0x158 : 0x15B) && state.CameraMotionFlags14FF == (low ? 0 : 4) &&
                state.EffectPhaseB0 == (low ? 4 : 0), "Positive vertical clamp and effect exemptions");
        }
        foreach (var effect in Enumerable.Range(0, 256))
        foreach (var range in new[] { 0,1,0xFF,0x100,0x157,0xFFFF })
        foreach (var step in new[] { 0,1,4,0xFF,0x100,0x101,0xFFFF })
        {
            state = State(8, step & 255); state.CameraMotionStepHigh1501 = step >> 8;
            state.CurrentEffectIdB7 = effect; state.RangeValue17E5 = range;
            var low = effect < 0x20 && effect != 0x16; var underflow = range < step;
            EffectVmCameraMotion.ExecuteTick(state);
            Require(state.RangeValue17E5 == (low && underflow ? 0 : (range - step) & 0xFFFF) &&
                state.CameraMotionFlags14FF == (low && underflow ? 0 : 8) && state.EffectPhaseB0 == (low ? 0xFB : 0xFF),
                "Underflow branch jumps directly to the high-byte store with zero, while exempt effects wrap.");
        }
        state = State(0x2C); EffectVmCameraMotion.ExecuteTick(state);
        Require(state.DirectVertical17E1 == 0xFC && state.RangeValue17E5 == 0x100, "Negative direct motion wins when both vertical bits set");
        foreach (var flags in new[] { 0x40, 0x80, 0xC0 })
        foreach (var phase in new[] { 0, 1, 4 })
        foreach (var effect in new[] { 0, 0x16, 0x20 })
        {
            state = State(flags, 1); state.FramePhase4F = phase; state.CurrentEffectIdB7 = effect;
            EffectVmCameraMotion.ExecuteTick(state);
            Require(state.CameraMotionStep1500 == 0 && state.CameraMotionFlags14FF == 0, "Oscillation countdown completes before final motion");
            var moving = phase != 1;
            var vertical = (flags & 0x80) != 0;
            var delta = !moving ? 0 : phase == 0 ? 2 : -2;
            var half = !moving ? 0 : phase == 0 ? 2 : 0x7FFE;
            Require(state.DirectVertical17E1 == (vertical ? 0x100 + delta : 0x100) &&
                state.RangeValue17E5 == (vertical && effect == 0 ? 0x100 + delta : 0x100), "Vertical oscillation phase and low-effect range gate");
            Require(state.MotionAccumulator17DB == (!vertical ? 0x100 + delta * 2 : 0x100) &&
                state.SecondaryMotion17DF == (!vertical ? (0x100 + half) & 0xFFFF : 0x100) &&
                state.DepthMotion17E3 == (!vertical && effect == 0 ? (0x100 + half) & 0xFFFF : 0x100), "Horizontal oscillation logical half-step and depth gate");
        }
        state = State(0x80, 0); EffectVmCameraMotion.ExecuteTick(state);
        Require(state.CameraMotionStep1500 == 255 && state.CameraMotionFlags14FF == 0x80, "Zero countdown wraps rather than stopping");
        state = State(0x82, 7); EffectVmCameraMotion.ExecuteTick(state);
        Require(state.CameraMotionStep1500 == 7 && state.MotionAccumulator17DB == 0x107 && state.DirectVertical17E1 == 0x102, "Continuous motion and shake coexist without countdown");
        state = State(0x24); state.PresentationMarker14FE = 1; state.RangeValue17E5 = 0x122; state.EffectPhaseB0 = 0;
        var upload = EffectVmCameraMotion.ExecuteTick(state);
        Require(upload == new EffectVmCameraScrollUpdate(0x100, 0xFFBC, 0x100, 0x122) && state.EffectPhaseB0 == 4, "Late alignment emits original BG3/BG4 scroll upload");
        state = State(0x84); state.PresentationState01D6 = 0x80;
        Require(EffectVmCameraMotion.ExecuteTick(state) == null && state.RangeValue17E5 == 0x100 && state.CameraMotionStep1500 == 4, "Disabled presentation freezes camera");
        state = State(0, 4);
        var script = new byte[] { 0x0E, 0x80, 2, 0x0F, 0x14, 7, 6 };
        EffectVmScheduler.ExecuteTick(script, state);
        Require(state.SyncTokenB9 == 0 && state.CurrentActorStreamCursor3536 == 3, "Camera wait blocks subsequent commands");
        EffectVmCameraMotion.ExecuteTick(state);
        EffectVmScheduler.ExecuteTick(script, state);
        Require(state.SyncTokenB9 == 0, "Camera wait remains until countdown completes");
        EffectVmCameraMotion.ExecuteTick(state);
        EffectVmScheduler.ExecuteTick(script, state);
        Require(state.SyncTokenB9 == 7 && state.CurrentActorStreamCursor3536 == 6, "Camera tick releases real command0F wait");
    }

    private static void CheckOrientation()
    {
        foreach (var slot in new[] { 0x1400, 0x1440, 0x1460, 0x1480 })
        for (var mode = 0; mode < 256; mode++)
        {
            var state = new EffectVmControlState { CurrentActorSlotPointer = slot, CurrentActorOrientation31 = mode, CurrentActorByte22 = 0xC6, CurrentActorPose21 = 9 };
            EffectVmPoseCommandExecutor.ExecuteOrientationTick(state);
            if (mode == 0)
            {
                Require(state.CurrentActorByte22 == 0xC6 && state.CurrentActorPose21 == 9, "Disabled orientation leaves sprite unchanged");
                continue;
            }
            var next = mode == 255 ? 128 : mode + 1;
            var phase = (next / 2) % 4;
            var orientation = (6 | (slot == 0x1400 ? 0 : 0x40)) ^ (phase is 1 or 2 ? 0xC0 : 0);
            Require(state.CurrentActorOrientation31 == next && state.CurrentActorByte22 == orientation &&
                state.CurrentActorPose21 == (phase % 2 == 0 ? 0x84 : 0x83), "Orientation counter/side/pose cycle");
        }
    }

    private static void Reject(Action action)
    {
        try { action(); }
        catch (ArgumentException) { return; }
        throw new InvalidOperationException("Truncated command was accepted.");
    }

    private static void Require(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException(description);
    }
}
