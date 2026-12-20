using System.Security.Cryptography;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeDataCompiler;

public sealed record EffectGraphicsProgramExport(
    EffectGraphicsProgramData Data,
    EffectGraphicsProgramExportEvidence Evidence);

public sealed record EffectActorActionRequest(ushort Address, byte Action, bool Supported);

public sealed record EffectGraphicsProgramExportEvidence(
    string SourceSha256,
    int ActiveEntryCount,
    int OpposingEntryCount,
    int SharedEntryCount,
    int DecodedCommandCount,
    int DecodedCommandByteCount,
    int PrimaryActorEntryCount,
    int OpposingActorEntryCount,
    int ActorInstructionCount,
    bool AllCommandGraphsDecoded,
    EffectGraphicsProgramBoundary[] Boundaries,
    EffectActorActionRequest[] ActorActionRequests,
    string[] RequiredCallbacks);

// Offline only. The exported model contains graphics commands, explicit
// operand-prefetch values and graphics pointer tables. It contains no ROM bank.
public static class EffectGraphicsProgramExporter
{
    public static EffectGraphicsProgramExport Export(byte[] rom, string expectedSha256)
    {
        ArgumentNullException.ThrowIfNull(rom);
        var sourceSha = Convert.ToHexString(SHA256.HashData(rom));
        if (!string.Equals(sourceSha, expectedSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Graphics-program source SHA256 mismatch.");
        var header = rom.Length % 0x8000 == 512 ? 512 : 0;
        if (rom.Length - header != 0x100000)
            throw new InvalidDataException("Unsupported graphics-program source size.");

        byte Read(int bank, int address)
        {
            if (bank is not (0x1D or 0x1E) || address is < 0x8000 or > 0xFFFF)
                throw new InvalidDataException($"Graphics data reference is outside its source bank ${bank:X2}:{address:X4}.");
            return rom[header + bank * 0x8000 + (address & 0x7FFF)];
        }
        ushort Word(int bank, int address)
            => (ushort)(Read(bank, address) | Read(bank, address + 1) << 8);
        ushort[] Entries(int bank, int address, int count)
            => Enumerable.Range(0, count).Select(index => Word(bank, address + index * 2)).ToArray();

        var active = Entries(0x1E, 0x8000, 125);
        var opposing = Entries(0x1E, 0x80FA, 125);
        ushort[] shared = [0x81F7, 0x821D, 0x8240];
        var primaryActors = Entries(0x1D, 0x908C, 5);
        var opposingActors = Entries(0x1D, 0x9183, 5);
        var commands = new Dictionary<ushort, EffectGraphicsCommand>();
        var boundaries = new List<EffectGraphicsProgramBoundary>();

        // Effect id remains constant through the graphics scheduler. Following
        // every condition's outcomes covers result/card/family/favorite inputs.
        for (var effect = 0; effect < 125; effect++)
        foreach (var isActive in new[] { true, false })
        {
            var queue = new Queue<ushort>();
            var visited = new HashSet<ushort>();
            queue.Enqueue((isActive ? active : opposing)[effect]);
            foreach (var root in shared)
                queue.Enqueue(root);

            while (queue.TryDequeue(out var address))
            {
                if (!visited.Add(address))
                    continue;
                byte opcode = 0;
                EffectGraphicsCommand command;
                try
                {
                    opcode = Read(0x1E, address);
                    var count = EffectGraphicsProgramGraph.OperandCount(opcode);
                    var operands = new byte[count];
                    for (var index = 0; index < count; index++)
                        operands[index] = Read(0x1E, address + index + 1);
                    command = new(address, opcode, operands,
                        Word(0x1E, address + 1), Word(0x1E, address + 3));
                }
                catch (Exception exception) when (exception is NotSupportedException or InvalidDataException)
                {
                    boundaries.Add(new(effect, isActive, address, opcode, exception.Message));
                    continue;
                }

                if (commands.TryGetValue(address, out var previous))
                {
                    if (previous.Opcode != command.Opcode || !previous.Operands.SequenceEqual(command.Operands) ||
                        previous.PrefetchedOperandA != command.PrefetchedOperandA ||
                        previous.PrefetchedOperandB != command.PrefetchedOperandB)
                        throw new InvalidDataException("A source command changed during export.");
                }
                else
                    commands.Add(address, command);

                foreach (var target in EffectGraphicsProgramGraph.Successors(command, effect))
                    queue.Enqueue(target);
            }
        }

        var actorInstructions = new Dictionary<ushort, EffectActorInstruction>();
        foreach (var root in primaryActors.Concat(opposingActors))
        {
            var visited = new HashSet<int>();
            var cursor = 0;
            while (visited.Add(cursor))
            {
                var address = unchecked((ushort)(root + cursor));
                var opcode = Read(0x1D, address);
                var operation = opcode switch
                {
                    0 => EffectActorOperation.Stop,
                    1 => EffectActorOperation.Wait,
                    3 => EffectActorOperation.Pose,
                    0x22 => EffectActorOperation.Marker,
                    _ => EffectActorOperation.Skip
                };
                var hasOperand = operation is EffectActorOperation.Wait or EffectActorOperation.Pose or EffectActorOperation.Marker;
                var argument = hasOperand ? Read(0x1D, address + 1) : opcode;
                var instruction = new EffectActorInstruction(address, operation, argument);
                if (actorInstructions.TryGetValue(address, out var previous) && previous != instruction)
                    throw new InvalidDataException("An actor instruction changed during export.");
                actorInstructions[address] = instruction;
                if (operation == EffectActorOperation.Stop)
                    break;
                cursor = EffectGraphicsProgramGraph.ActorNextCursor(instruction, cursor);
            }
        }

        var orderedCommands = commands.Values.OrderBy(command => command.Address).ToArray();
        var orderedBoundaries = boundaries.OrderBy(boundary => boundary.Effect)
            .ThenBy(boundary => boundary.Active).ThenBy(boundary => boundary.Address).ToArray();
        var requests = orderedCommands.Where(command => command.Opcode == 4)
            .Select(command => new EffectActorActionRequest(command.Address,
                (byte)(command.Operands[0] & 127), (command.Operands[0] & 127) < 5)).ToArray();
        var data = new EffectGraphicsProgramData(EffectGraphicsProgramData.CurrentFormat, sourceSha,
            active, opposing, shared, orderedCommands, primaryActors, opposingActors,
            actorInstructions.Values.OrderBy(instruction => instruction.Address).ToArray(), orderedBoundaries);

        // Also validates shared byte overlaps, synthetic table reconstruction,
        // every exported graph edge and every actor mini-program successor.
        _ = new EffectGraphicsProgramProvider(data);
        var commandBytes = orderedCommands.SelectMany(command =>
                Enumerable.Range(command.Address, command.Operands.Length + 1)).Distinct().Count();
        var evidence = new EffectGraphicsProgramExportEvidence(sourceSha,
            active.Length, opposing.Length, shared.Length, orderedCommands.Length, commandBytes,
            primaryActors.Length, opposingActors.Length, actorInstructions.Count,
            orderedBoundaries.Length == 0, orderedBoundaries, requests, RequiredCallbacks(orderedCommands));
        return new(data, evidence);
    }

    private static string[] RequiredCallbacks(EffectGraphicsCommand[] commands)
    {
        var callbacks = new HashSet<string>();
        foreach (var command in commands)
        {
            switch (command.Opcode)
            {
                case 0x27:
                    callbacks.Add("ImpactGraphicsLoader/ImpactGraphicsSizeLookup");
                    break;
                case 0x2C:
                    callbacks.Add("VideoRegisterWrite");
                    break;
                case 0x35:
                case 0x22:
                case 0x23:
                    callbacks.Add("SoundEffectDispatcher");
                    break;
                case 0x44:
                    callbacks.Add("ActorGraphicsFamilyLookup");
                    break;
                case 0x46:
                case 0x4E:
                case 0x67:
                case 0x68:
                    callbacks.Add("PortraitRefresh");
                    break;
                case 0x4F:
                    callbacks.Add("VisualMessageStart");
                    break;
                case 0x65:
                    callbacks.Add("VisualScriptStart/CardAttributeLookup");
                    break;
                case 0x3D:
                    callbacks.Add("CopyStaging");
                    break;
                case 0x47:
                    callbacks.Add("BodySwitchStaging");
                    break;
            }
        }
        return callbacks.Order().ToArray();
    }
}
