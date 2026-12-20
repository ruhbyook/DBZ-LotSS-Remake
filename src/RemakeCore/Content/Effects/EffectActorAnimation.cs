using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Battle.Power;

namespace DbzLotss.RemakeCore.Content.Effects;

public sealed class EffectActorAnimation
{
    private readonly EffectGraphicsProgramProvider programs;
    private readonly Dictionary<int, EffectVmControlState> actors = new();
    private readonly EffectImpactAnimation impacts;
    private readonly EffectPaletteAnimation palettes;
    private readonly EffectActorPalette actorPalettes;
    private readonly List<EffectVideoWrite> scriptPpuWrites = new();
    private readonly List<EffectMultiplicationWrite> scriptMultiplicationWrites = new();

    public EffectActorAnimation(EffectGraphicsProgramProvider programs, IEffectGraphicsData data,
        EffectActorAnimationSeed seed, IEffectActorAnimationCallbacks callbacks)
    {
        this.programs = programs ?? throw new ArgumentNullException(nameof(programs));
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(callbacks);
        ArgumentNullException.ThrowIfNull(seed);
        Memory = seed.CreateMemory();
        impacts = new(data, Memory);
        palettes = new(data, Memory);
        actorPalettes = new(data, Memory);
        var bodyCaster = seed.PreserveBodySwitchCasterAppearance && Memory.ReadByte(0xB7) == 0x4D
            ? Memory.ReadByte((Memory.ReadByte(0x14C2) & 1) == 0 ? 0x1401 : 0x1441) : (int?)null;
        foreach (var slot in new[] { 0x1400, 0x1440, 0x1460, 0x1480 })
        {
            var state = new EffectVmControlState(Memory)
            { CurrentActorSlotPointer = slot, LegacyBodySwitchTiming = seed.LegacyBodySwitchTiming,
                BodySwitchCasterIdentity = bodyCaster };
            state.ActorGraphicsFamilyLookup = identity =>
            {
                if (identity >= 106) throw new InvalidDataException("Invalid actor graphics identity.");
                var address = 0x1ECB06 + identity * 4;
                if (data.ReadWord(address) == 0 && data.ReadByte(address + 2) == 0)
                    throw new InvalidDataException("Unused actor graphics identity.");
                return data.ReadByte(address + 3);
            };
            state.ImpactGraphicsSizeLookup = tier => data.ReadWord(data.ImpactResourcePointer(tier));
            state.CardAttributeLookup = CardBattlePower.GetOriginalCardAttribute;
            state.VideoRegisterWrite = (address, value) => scriptPpuWrites.Add(new(address, (byte)value));
            state.SoundEffectDispatcher = sound => callbacks.DispatchSound(Memory, sound);
            state.PortraitRefresh = (side, identity) => callbacks.RefreshPortrait(Memory, side,
                side == (Memory.ReadByte(0x14C2) & 1) ? state.BodySwitchAppearance(identity) : identity);
            state.VisualMessageStart = message => callbacks.StartMessage(Memory, message, (left, right) =>
            {
                scriptMultiplicationWrites.Add(new(0x4202, left));
                scriptMultiplicationWrites.Add(new(0x4203, right));
            });
            state.VisualScriptStart = visual => callbacks.StartVisualScript(Memory, visual);
            state.BodySwitchStaging = StageBodySwitch;
            state.CopyStaging = () => callbacks.StageCopy(Memory);
            state.Mode7Multiplication = (left, right) =>
            {
                scriptPpuWrites.Add(new(0x211B, (byte)left));
                scriptPpuWrites.Add(new(0x211B, (byte)(left >> 8)));
                scriptPpuWrites.Add(new(0x211C, (byte)right));
            };
            // Provider.ExecuteTick installs the exported CA90 operand prefetch.
            state.ImpactGraphicsLoader = tier => scriptPpuWrites.AddRange(impacts.LoadTierGraphics(tier));
            actors.Add(slot, state);
        }
    }

    public EffectVmMemory Memory { get; }

    public EffectVmControlState Actor(int slot) => actors.TryGetValue(slot, out var state) ? state
        : throw new ArgumentOutOfRangeException(nameof(slot), "Unknown display actor.");

    public EffectActorScriptTick ExecuteActorScripts(int slot)
    {
        if (slot is not (0x1400 or 0x1440))
            throw new ArgumentOutOfRangeException(nameof(slot), "Only primary actors run the main graphics program.");
        scriptPpuWrites.Clear();
        scriptMultiplicationWrites.Clear();
        var state = Actor(slot);
        Memory.WriteWord(0x20, slot);
        if ((state.CurrentActorState20 & 0x80) != 0)
        {
            state.SideReadinessB8 |= state.CurrentSideReadinessMask;
            return new(null, 0, 0, true);
        }
        Memory.WriteByte(0x1506, Memory.ReadByte(0x1506) | 1);
        var result = new BattleResultState(Memory.ReadByte(0x14CC), Memory.ReadByte(0x14CD), Memory.ReadLong(0x14CF));
        var paletteRefreshes = state.ActorPaletteRefreshCount;
        state.LastPresentationRefreshLane = -1;
        var tick = programs.ExecuteTick(state, slot, result);
        if (tick.StopReason is EffectVmSchedulerStopReason.BudgetExhausted or EffectVmSchedulerStopReason.EndOfStream)
            throw new InvalidDataException($"Actor ${slot:X4} did not reach a valid graphics tick boundary: {tick.StopReason}.");
        if (state.ActorPaletteRefreshCount != paletteRefreshes)
            actorPalettes.LoadPalette(slot, incrementDirty: false);
        if (state.LastPresentationRefreshLane >= 0)
            actorPalettes.LoadPalette(state.LastPresentationRefreshLane, incrementDirty: false);
        var main = programs.ExecuteActorAction(state);
        var auxiliary = 0;
        if (slot == 0x1440)
        {
            Memory.WriteWord(0x20, 0x1460);
            auxiliary = programs.ExecuteActorAction(Actor(0x1460));
            Memory.WriteWord(0x20, slot);
        }
        EffectVmPoseCommandExecutor.ExecuteOrientationTick(state);
        return new(tick, main, auxiliary, false) { MultiplicationWrites = scriptMultiplicationWrites.ToArray() };
    }

    // Disabled1440 still runs this shared tail. Completion resets51 before
    // the palette tick. The outer frame owner advances clocks after completion.
    public EffectActorUpdateTick ExecuteActorUpdate(int slot)
    {
        var script = ExecuteActorScripts(slot);
        var writes = new List<EffectVideoWrite>(scriptPpuWrites);
        EffectImpactTick? impact = null;
        EffectImpactTick? sideLane = null;
        EffectPaletteTick? palette = null;
        if (slot == 0x1440)
        {
            impact = impacts.ExecuteTick();
            writes.AddRange(impact.PpuWrites);
            sideLane = impacts.ExecuteSideLaneTick();
            writes.AddRange(sideLane.PpuWrites);
            if ((Memory.ReadByte(0xB8) & 0xC0) == 0xC0)
                Memory.WriteByte(0x51, (Memory.ReadByte(0x51) & 0xF9) | 2);
            palette = palettes.ExecuteTick();
        }
        return new(script, impact, sideLane, palette, writes);
    }

    private void StageBodySwitch()
    {
        var active = (Memory.ReadByte(0x14C2) & 1) == 0 ? 0x1400 : 0x1440;
        Memory.WriteByte(active + 0x20, Memory.ReadByte((active ^ 0x40) + 0x20));
        Memory.WriteByte(active + 0x21, Memory.ReadByte(active + 0x21) | 0x80);
        actorPalettes.LoadPalette(active);
        Memory.WriteByte(0x15F1, 2);
        Memory.WriteWord(0x15F2, Memory.ReadWord(0x14C3));
        Memory.WriteWord(0x15F4, Memory.ReadWord(0x14C5));
        Memory.WriteByte(0x15F6, Memory.ReadByte(0x1401));
        Memory.WriteByte(0x15F7, Memory.ReadByte(0x1441));
        Memory.WriteByte(0x15F8, Memory.ReadByte(0x141B));
        Memory.WriteByte(0x15F9, Memory.ReadByte(0x145B));
        for (var index = 13; index >= 0; index--)
        {
            var value = Memory.ReadByte(0x1400 + index);
            Memory.WriteByte(0x1400 + index, Memory.ReadByte(0x1440 + index));
            Memory.WriteByte(0x1440 + index, value);
        }
        Memory.WriteByte(0x145B, Memory.ReadByte(0x141B));
        Memory.WriteByte(0x1401, 0x31);
        Memory.WriteByte(0x141B, 4);
        Memory.WriteByte(0x1400, Memory.ReadByte(0x1400) | 0x80);
        Memory.WriteByte(0x1440, Memory.ReadByte(0x1440) & 0x7F);
        Memory.WriteByte(0x1418, Memory.ReadByte(0x1418) | 0x70);
        Memory.WriteWord(0x1403, 10);
        Memory.WriteByte(0xC37, 0);
        Memory.WriteByte(0xC36, 0);
        Memory.WriteByte(0x1EE, 0);
    }
}

public sealed record EffectMultiplicationWrite(int Register, byte Value);
public sealed record EffectActorScriptTick(EffectVmSchedulerTickResult? Effect, int MainActionInstructions,
    int AuxiliaryActionInstructions, bool Disabled)
{
    public IReadOnlyList<EffectMultiplicationWrite> MultiplicationWrites { get; init; } = [];
}
public sealed record EffectActorUpdateTick(EffectActorScriptTick Script, EffectImpactTick? Impact,
    EffectImpactTick? SideLane, EffectPaletteTick? Palette, IReadOnlyList<EffectVideoWrite> PpuWrites);
