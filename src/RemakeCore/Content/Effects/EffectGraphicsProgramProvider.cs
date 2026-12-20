using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Battle.Events;

namespace DbzLotss.RemakeCore.Content.Effects;

// Owns synthetic sparse command storage. It receives no ROM, resource reader,
// CPU, graphics backend or gameplay callback implementation.
public sealed class EffectGraphicsProgramProvider
{
    private readonly Dictionary<ushort, EffectGraphicsCommand> commands;
    private readonly Dictionary<ushort, EffectActorInstruction> actorInstructions;
    private readonly Dictionary<ushort, string> boundaries;
    private readonly ushort[] primaryActorEntries;
    private readonly ushort[] opposingActorEntries;
    private readonly EffectVmStreamBank streams;
    private readonly byte[] actorBank;

    public EffectGraphicsProgramProvider(EffectGraphicsProgramData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.Format != EffectGraphicsProgramData.CurrentFormat)
            throw new InvalidDataException("Unsupported native graphics-program format.");
        RequireCount(data.ActiveEntries, 125, "active entries");
        RequireCount(data.OpposingEntries, 125, "opposing entries");
        RequireCount(data.PrimaryActorEntries, 5, "primary actor entries");
        RequireCount(data.OpposingActorEntries, 5, "opposing actor entries");
        if (!data.SharedEntries.SequenceEqual(new ushort[] { 0x81F7, 0x821D, 0x8240 }))
            throw new InvalidDataException("Shared program roots do not match the scheduler contract.");

        commands = data.Commands.ToDictionary(command => command.Address,
            command => command with { Operands = (byte[])command.Operands.Clone() });
        actorInstructions = data.ActorInstructions.ToDictionary(instruction => instruction.Address);
        boundaries = data.Boundaries.GroupBy(boundary => boundary.Address)
            .ToDictionary(group => group.Key, group => string.Join(" / ", group.Select(item => item.Reason).Distinct()));
        primaryActorEntries = (ushort[])data.PrimaryActorEntries.Clone();
        opposingActorEntries = (ushort[])data.OpposingActorEntries.Clone();

        var effectBank = new byte[65536];
        var effectKnown = new bool[effectBank.Length];
        foreach (var command in commands.Values)
        {
            if (command.Operands.Length != EffectGraphicsProgramGraph.OperandCount(command.Opcode))
                throw new InvalidDataException($"Invalid command at ${command.Address:X4}.");
            Write(effectBank, effectKnown, command.Address, command.Opcode);
            for (var index = 0; index < command.Operands.Length; index++)
                Write(effectBank, effectKnown, command.Address + index + 1, command.Operands[index]);
        }
        WriteTable(effectBank, effectKnown, 0x8000, data.ActiveEntries);
        WriteTable(effectBank, effectKnown, 0x80FA, data.OpposingEntries);
        foreach (var command in commands.Values)
        {
            for (var index = 0; index < 4; index++)
            {
                var at = command.Address + index + 1;
                var word = index < 2 ? command.PrefetchedOperandA : command.PrefetchedOperandB;
                var value = (byte)(word >> ((index & 1) * 8));
                if (at >= effectBank.Length || effectKnown[at] && effectBank[at] != value)
                    throw new InvalidDataException($"Operand-prefetch data conflicts at ${at:X4}.");
            }
        }
        ValidateMainGraphs(data);
        streams = new EffectVmStreamBank(effectBank);

        actorBank = new byte[65536];
        var actorKnown = new bool[actorBank.Length];
        foreach (var instruction in actorInstructions.Values)
        {
            Write(actorBank, actorKnown, instruction.Address, EffectGraphicsProgramGraph.ActorOpcode(instruction));
            if (EffectGraphicsProgramGraph.ActorHasOperand(instruction))
                Write(actorBank, actorKnown, instruction.Address + 1, instruction.Argument);
        }
        WriteTable(actorBank, actorKnown, 0x908C, primaryActorEntries);
        WriteTable(actorBank, actorKnown, 0x9183, opposingActorEntries);
        foreach (var root in primaryActorEntries.Concat(opposingActorEntries))
            ValidateActorGraph(root);
    }

    // This overload mirrors the existing scheduler's slot-based entry point.
    public EffectVmSchedulerTickResult ExecuteTick(
        EffectVmControlState state,
        int currentActorSlotPointer,
        BattleResultState? resultState = null,
        BattleState? battleState = null,
        BattleActorRef? activeActor = null,
        BattleActorRef? opposingActor = null,
        int maxInstructions = EffectVmScheduler.DefaultInstructionBudget)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.CurrentActorSlotPointer = currentActorSlotPointer;
        var active = BattleModeFlags.IsActiveExchangeSlotPointer(currentActorSlotPointer, state.PresentationSide14C2);
        return ExecuteTick(state, active, resultState, battleState, activeActor, opposingActor, maxInstructions);
    }

    public EffectVmSchedulerTickResult ExecuteTick(
        EffectVmControlState state,
        bool currentActorIsActiveSlot,
        BattleResultState? resultState = null,
        BattleState? battleState = null,
        BattleActorRef? activeActor = null,
        BattleActorRef? opposingActor = null,
        int maxInstructions = EffectVmScheduler.DefaultInstructionBudget)
    {
        ArgumentNullException.ThrowIfNull(state);
        var previousPrefetch = state.StreamCommandPrefetch;
        state.StreamCommandPrefetch = address =>
        {
            ApplyCommandPrefetch(state, address);
            previousPrefetch?.Invoke(address);
        };
        try
        {
            return EffectVmScheduler.ExecuteTick(streams, state, currentActorIsActiveSlot,
                resultState, battleState, activeActor, opposingActor, maxInstructions);
        }
        finally
        {
            state.StreamCommandPrefetch = previousPrefetch;
        }
    }

    public void ApplyCommandPrefetch(EffectVmControlState state, int address)
    {
        if ((uint)address > ushort.MaxValue || !commands.TryGetValue((ushort)address, out var command))
        {
            var detail = boundaries.GetValueOrDefault(unchecked((ushort)address), "Command was not exported.");
            throw new NotSupportedException($"Graphics program boundary at ${address:X4}. {detail}");
        }

        // CA90 publishes a pointer, a bank byte and two operand words before
        // dispatch, including short instructions.
        state.Memory?.WriteWord(0, command.Address);
        state.Memory?.WriteByte(2, 0x1E);
        state.Memory?.WriteWord(4, command.PrefetchedOperandA);
        state.Memory?.WriteWord(6, command.PrefetchedOperandB);
    }

    public int ExecuteActorAction(EffectVmControlState state, int maxInstructions = 64)
    {
        ArgumentNullException.ThrowIfNull(state);
        if ((state.CurrentActorAction2C & 0x80) != 0)
        {
            var action = state.CurrentActorAction2C & 0x7F;
            if (action >= 5)
                throw new NotSupportedException("Actor action lies outside the five supported entries.");
            var primary = state.CurrentActorSlotPointer == 0x1460 ||
                BattleModeFlags.IsActiveExchangeSlotPointer(state.CurrentActorSlotPointer, state.PresentationSide14C2);
            var root = (primary ? primaryActorEntries : opposingActorEntries)[action];
            var address = unchecked((ushort)(root + (state.ActorState30 & 255)));
            if (!actorInstructions.ContainsKey(address))
                throw new InvalidDataException($"Actor cursor does not name an exported instruction at ${address:X4}.");
        }
        return EffectVmActorActionInterpreter.ExecuteTick(actorBank, state, maxInstructions);
    }

    private void ValidateMainGraphs(EffectGraphicsProgramData data)
    {
        for (var effect = 0; effect < 125; effect++)
        {
            var queue = new Queue<ushort>();
            var visited = new HashSet<ushort>();
            queue.Enqueue(data.ActiveEntries[effect]);
            queue.Enqueue(data.OpposingEntries[effect]);
            foreach (var root in data.SharedEntries)
                queue.Enqueue(root);
            while (queue.TryDequeue(out var address))
            {
                if (!visited.Add(address))
                    continue;
                if (!commands.TryGetValue(address, out var command))
                {
                    if (!boundaries.ContainsKey(address))
                        throw new InvalidDataException($"Missing exported successor at ${address:X4}.");
                    continue;
                }
                foreach (var target in EffectGraphicsProgramGraph.Successors(command, effect))
                    queue.Enqueue(target);
            }
        }
    }

    private void ValidateActorGraph(ushort root)
    {
        var visited = new HashSet<int>();
        var cursor = 0;
        while (visited.Add(cursor))
        {
            var address = unchecked((ushort)(root + cursor));
            if (!actorInstructions.TryGetValue(address, out var instruction))
                throw new InvalidDataException($"Missing actor successor at ${address:X4}.");
            if (instruction.Operation == EffectActorOperation.Stop)
                return;
            cursor = EffectGraphicsProgramGraph.ActorNextCursor(instruction, cursor);
        }
    }

    private static void RequireCount(ushort[] entries, int count, string name)
    {
        if (entries.Length != count)
            throw new InvalidDataException($"Expected {count} {name}.");
    }

    private static void WriteTable(byte[] bank, bool[] known, int address, ushort[] entries)
    {
        for (var index = 0; index < entries.Length; index++)
        {
            Write(bank, known, address + index * 2, (byte)entries[index]);
            Write(bank, known, address + index * 2 + 1, (byte)(entries[index] >> 8));
        }
    }

    private static void Write(byte[] bank, bool[] known, int address, byte value)
    {
        if ((uint)address >= bank.Length)
            throw new InvalidDataException("Graphics instruction exceeds its sparse address space.");
        if (known[address] && bank[address] != value)
            throw new InvalidDataException($"Conflicting graphics bytes at ${address:X4}.");
        bank[address] = value;
        known[address] = true;
    }
}
