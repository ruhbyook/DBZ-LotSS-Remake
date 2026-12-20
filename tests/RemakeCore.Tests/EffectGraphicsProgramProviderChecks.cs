using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Battle.Damage;

namespace DbzLotss.RemakeCore.Tests;

// New seam regression only. Full source/provider frame equivalence remains a
// separate integration check once the graphics-resource backend is connected.
public static class EffectGraphicsProgramProviderChecks
{
    public static object Run()
    {
        var checks = 0;
        void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidDataException(message);
            checks++;
        }
        void Refuses(Action action, string message)
        {
            try
            {
                action();
            }
            catch (Exception exception) when (exception is InvalidDataException or NotSupportedException)
            {
                checks++;
                return;
            }
            throw new InvalidDataException(message);
        }

        var data = CameraProgram();
        var serialized = JsonSerializer.SerializeToUtf8Bytes(data);
        var restored = JsonSerializer.Deserialize<EffectGraphicsProgramData>(serialized)!;
        var provider = new EffectGraphicsProgramProvider(restored);
        Require(JsonSerializer.SerializeToUtf8Bytes(restored).SequenceEqual(serialized), "Typed package roundtrip is exact.");

        var shortState = State(0);
        shortState.State01E7 = 0x80;
        shortState.ActorState30 = 255;
        Action<int> observer = _ => { };
        shortState.StreamCommandPrefetch = observer;
        var shortTick = provider.ExecuteTick(shortState, 0x1400);
        Require(shortTick.Trace.Select(row => row.CommandId).SequenceEqual(new byte[] { 0x0E, 0x14, 0x05 }) &&
            shortTick.StopReason == EffectVmSchedulerStopReason.Returned && shortTick.EndCursor == 5,
            "Masked camera request reaches the overlapping successor and yields after completed command05.");
        var resumedShortTick = provider.ExecuteTick(shortState, 0x1400);
        Require(resumedShortTick.Trace.Select(row => row.CommandId).SequenceEqual(new byte[] { 0x06 }) &&
            resumedShortTick.StopReason == EffectVmSchedulerStopReason.Waiting && resumedShortTick.EndCursor == 5,
            "The next actor tick resumes at command06 after command05's return boundary.");
        Require(shortState.SyncTokenB9 == 3 && shortState.CameraMotionFlags14FF == 0,
            "Short camera branch preserves sync and camera values.");
        Require(ReferenceEquals(shortState.StreamCommandPrefetch, observer), "Caller callback is restored.");

        var longState = State(0x20);
        longState.State01E7 = 0x80;
        var longTick = provider.ExecuteTick(longState, 0x1400);
        Require(longTick.Trace.Select(row => row.CommandId).SequenceEqual(new byte[] { 0x0E, 0x03, 0x06 }),
            "Long camera request consumes the preloaded byte.");
        Require((longState.CurrentActorPose21 & 127) == 5, "Long-form pose operand is preserved.");

        provider.ApplyCommandPrefetch(longState, 0x9000);
        Require(longState.Memory!.ReadWord(0) == 0x9000 && longState.Memory.ReadByte(2) == 0x1E &&
            longState.Memory.ReadWord(4) == 0x1404 && longState.Memory.ReadWord(6) == 0x0503,
            "Pointer/bank and both operand-prefetch words preserve shared-memory aliases.");

        var handoff = new EffectGraphicsProgramProvider(HandoffProgram());
        var handoffState = State(0x20);
        var handoffTick = handoff.ExecuteTick(handoffState, 0x1400, new BattleResultState(0, 0, 0));
        Require(handoffTick.Trace.Count == 2 && handoffTick.Trace[1].AbsoluteCommandCursor == 0x81F7 &&
            handoffState.CurrentActorStreamSubstate33 == 1, "Zero-result shared handoff executes in the same tick.");

        handoffState.CurrentActorAction2C = 0x80;
        handoffState.ActorState30 = 0;
        Require(handoff.ExecuteActorAction(handoffState) == 1 && handoffState.CurrentActorAction2C == 0 &&
            handoffState.ActorState30 == 255, "Typed actor Stop reproduces the existing mini-interpreter.");

        var missing = data with { Commands = data.Commands.Where(command => command.Address != 0x9005).ToArray() };
        Refuses(() => _ = new EffectGraphicsProgramProvider(missing), "Missing graph edges must fail validation.");
        var conflict = data with { Commands = data.Commands.Select(command => command.Address == 0x9000
            ? command with { PrefetchedOperandA = 0xFFFF } : command).ToArray() };
        Refuses(() => _ = new EffectGraphicsProgramProvider(conflict), "Known operand-prefetch conflicts must fail validation.");

        var entries = (ushort[])data.ActiveEntries.Clone();
        entries[0] = 0x9100;
        var boundaryData = data with
        {
            ActiveEntries = entries,
            Boundaries = [new(0, true, 0x9100, 0x85, "Unsupported graphics opcode $85.")]
        };
        var boundaryProvider = new EffectGraphicsProgramProvider(boundaryData);
        Refuses(() => boundaryProvider.ExecuteTick(State(0), 0x1400),
            "An exported unsupported boundary must never become a zero-filled Stop.");
        return new { Passed = true, Checks = checks, OriginalCpuExecuted = false, NativeLibraryCalls = 0 };
    }

    private static EffectVmControlState State(int effect)
        => new(new EffectVmMemory()) { CurrentEffectIdB7 = effect, PresentationSide14C2 = 0 };

    private static EffectGraphicsProgramData CameraProgram()
        => Program([(0x9000, new byte[] { 0x0E, 4, 0x14 }), (0x9002, new byte[] { 0x14, 3 }),
            (0x9003, new byte[] { 3, 5 }), (0x9004, new byte[] { 5 }), (0x9005, new byte[] { 6 })]);

    private static EffectGraphicsProgramData HandoffProgram()
        => Program([(0x9000, new byte[] { 8, 0, 6, 6, 6 }), (0x9006, new byte[] { 0 })]);

    private static EffectGraphicsProgramData Program((int Address, byte[] Bytes)[] definitions)
    {
        var bytes = new Dictionary<int, byte>();
        var all = definitions.Concat(new[]
        {
            (Address: 0x81F7, Bytes: new byte[] { 0 }),
            (Address: 0x821D, Bytes: new byte[] { 0 }),
            (Address: 0x8240, Bytes: new byte[] { 0 })
        }).ToArray();
        foreach (var (address, values) in all)
        for (var index = 0; index < values.Length; index++)
            bytes[address + index] = values[index];
        ushort Word(int address) => (ushort)(bytes.GetValueOrDefault(address) | bytes.GetValueOrDefault(address + 1) << 8);
        var commands = all.Select(row => new EffectGraphicsCommand((ushort)row.Address, row.Bytes[0],
            row.Bytes.Skip(1).ToArray(), Word(row.Address + 1), Word(row.Address + 3))).ToArray();
        return new(EffectGraphicsProgramData.CurrentFormat, new string('0', 64),
            Enumerable.Repeat((ushort)0x9000, 125).ToArray(), Enumerable.Repeat((ushort)0x9000, 125).ToArray(),
            [0x81F7, 0x821D, 0x8240], commands,
            Enumerable.Repeat((ushort)0xA000, 5).ToArray(), Enumerable.Repeat((ushort)0xA000, 5).ToArray(),
            [new(0xA000, EffectActorOperation.Stop, 0)], []);
    }
}
