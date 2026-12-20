using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed class OriginalActorAnimation
{
    private readonly OriginalEffectData data;
    private readonly Dictionary<int, EffectVmControlState> actors = new();
    private readonly OriginalImpactAnimation? impacts;
    private readonly OriginalPaletteAnimation palettes;
    private readonly List<OriginalPpuWrite> scriptPpuWrites = new();
    private readonly List<OriginalMultiplicationWrite> scriptMultiplicationWrites = new();

    public OriginalActorAnimation(OriginalEffectData data, EffectVmMemory memory)
    {
        this.data = data ?? throw new ArgumentNullException(nameof(data));
        Memory = memory ?? throw new ArgumentNullException(nameof(memory));
        palettes = new OriginalPaletteAnimation(data, memory);
        if (memory.Bytes.Length == 0x20000) impacts = new OriginalImpactAnimation(data, memory);
        foreach (var slot in new[] { 0x1400, 0x1440, 0x1460, 0x1480 })
        {
            var state = new EffectVmControlState(memory) { CurrentActorSlotPointer = slot };
            data.ConfigureActor(state);
            state.VideoRegisterWrite = (address, value) => scriptPpuWrites.Add(new(address, (byte)value));
            state.SoundEffectDispatcher = id => OriginalSoundQueue.Enqueue(memory, id);
            state.PortraitRefresh = (side, identity) => new OriginalBattlePortrait(data, memory).RefreshSelected(side, identity);
            state.VisualMessageStart = message => new OriginalEffectMessage(data, memory, (left, right) =>
            {
                scriptMultiplicationWrites.Add(new(0x4202, left)); scriptMultiplicationWrites.Add(new(0x4203, right));
            }).Start(message);
            state.VisualScriptStart = visualId => new OriginalBattleVisualScript(data, memory).StartSelected(visualId);
            state.BodySwitchStaging = StageBodySwitch;
            state.CopyStaging = () => new OriginalBattleCopy(data, memory).Apply();
            state.Mode7Multiplication = (left, right) =>
            {
                scriptPpuWrites.Add(new(0x211B, (byte)left)); scriptPpuWrites.Add(new(0x211B, (byte)(left >> 8)));
                scriptPpuWrites.Add(new(0x211C, (byte)right));
            };
            // CA90 reads both operand words before dispatch, even for short commands.
            state.StreamCommandPrefetch = address =>
            {
                memory.WriteWord(0, address); memory.WriteByte(2, 0x1E);
                memory.WriteWord(4, data.ReadWord(0x1E0000 + address + 1));
                memory.WriteWord(6, data.ReadWord(0x1E0000 + address + 3));
            };
            if (impacts is not null) state.ImpactGraphicsLoader = tier => scriptPpuWrites.AddRange(impacts.LoadTierGraphics(tier));
            actors.Add(slot, state);
        }
    }

    public EffectVmMemory Memory { get; }

    // 85:D274..D306. The command uses fixed1400/1440 record lanes even
    // when the opponent acts. The common DD51 stream advance stays in the VM.
    private void StageBodySwitch()
    {
        var active = (Memory.ReadByte(0x14C2) & 1) == 0 ? 0x1400 : 0x1440;
        Memory.WriteByte(active + 0x20, Memory.ReadByte((active ^ 0x40) + 0x20));
        Memory.WriteByte(active + 0x21, Memory.ReadByte(active + 0x21) | 0x80);
        new OriginalCounterattackPresentation(data, Memory).LoadPalette(active);
        Memory.WriteByte(0x15F1, 2);
        Memory.WriteWord(0x15F2, Memory.ReadWord(0x14C3)); Memory.WriteWord(0x15F4, Memory.ReadWord(0x14C5));
        Memory.WriteByte(0x15F6, Memory.ReadByte(0x1401)); Memory.WriteByte(0x15F7, Memory.ReadByte(0x1441));
        Memory.WriteByte(0x15F8, Memory.ReadByte(0x141B)); Memory.WriteByte(0x15F9, Memory.ReadByte(0x145B));
        for (var i = 13; i >= 0; i--)
        {
            var value = Memory.ReadByte(0x1400 + i);
            Memory.WriteByte(0x1400 + i, Memory.ReadByte(0x1440 + i)); Memory.WriteByte(0x1440 + i, value);
        }
        Memory.WriteByte(0x145B, Memory.ReadByte(0x141B));
        Memory.WriteByte(0x1401, 0x31); Memory.WriteByte(0x141B, 4);
        Memory.WriteByte(0x1400, Memory.ReadByte(0x1400) | 0x80); Memory.WriteByte(0x1440, Memory.ReadByte(0x1440) & 0x7F);
        Memory.WriteByte(0x1418, Memory.ReadByte(0x1418) | 0x70); Memory.WriteWord(0x1403, 10);
        Memory.WriteByte(0xC37, 0); Memory.WriteByte(0xC36, 0); Memory.WriteByte(0x1EE, 0);
    }

    public EffectVmControlState Actor(int slot) => actors.TryGetValue(slot, out var state) ? state
        : throw new ArgumentOutOfRangeException(nameof(slot), "Unknown original display actor.");

    // 05:CA10 through CA6A: effect script, actor action(s), then orientation.
    // ExecuteActorUpdate adds the 1440-only shared tail after this boundary.
    public OriginalActorScriptTick ExecuteActorScripts(int slot)
    {
        if (slot is not (0x1400 or 0x1440)) throw new ArgumentOutOfRangeException(nameof(slot), "Only primary actors run the main effect script.");
        scriptPpuWrites.Clear();
        scriptMultiplicationWrites.Clear();
        var state = Actor(slot);
        Memory.WriteWord(0x20, slot);
        if ((state.CurrentActorState20 & 0x80) != 0)
        {
            state.SideReadinessB8 |= state.CurrentSideReadinessMask;
            return new OriginalActorScriptTick(null, 0, 0, true);
        }
        Memory.WriteByte(0x1506, Memory.ReadByte(0x1506) | 1);
        var result = new BattleResultState(Memory.ReadByte(0x14CC), Memory.ReadByte(0x14CD), Memory.ReadLong(0x14CF));
        var paletteRefreshes = state.ActorPaletteRefreshCount;
        state.LastPresentationRefreshLane = -1;
        var tick = EffectVmScheduler.ExecuteTick(data.Streams, state, slot, result);
        if (tick.StopReason is EffectVmSchedulerStopReason.BudgetExhausted or EffectVmSchedulerStopReason.EndOfStream)
            throw new InvalidDataException($"Original actor ${slot:X4} did not reach a valid tick boundary: {tick.StopReason}.");
        if (state.ActorPaletteRefreshCount != paletteRefreshes)
            // Command 44 runs 05:C0A0 inside the script. Core already advanced $0715.
            new OriginalCounterattackPresentation(data, Memory).LoadPalette(slot, incrementDirty: false);
        if (state.LastPresentationRefreshLane >= 0)
            // Command 59/63 calls 05:C07B for the staged $1460 display lane.
            new OriginalCounterattackPresentation(data, Memory).LoadPalette(state.LastPresentationRefreshLane,
                incrementDirty: false);
        var main = data.ExecuteActorAction(state);
        var auxiliary = 0;
        if (slot == 0x1440)
        {
            Memory.WriteWord(0x20, 0x1460);
            auxiliary = data.ExecuteActorAction(Actor(0x1460));
            Memory.WriteWord(0x20, slot);
        }
        EffectVmPoseCommandExecutor.ExecuteOrientationTick(state);
        return new OriginalActorScriptTick(tick, main, auxiliary, false) { MultiplicationWrites = scriptMultiplicationWrites.ToArray() };
    }

    // 05:CA10 through CA88. Disabled actors still run the 1440-only shared tail.
    public OriginalActorUpdateTick ExecuteActorUpdate(int slot)
    {
        if (impacts is null) throw new InvalidOperationException("Full actor update requires all 128 KiB of shared WRAM.");
        var script = ExecuteActorScripts(slot);
        var writes = new List<OriginalPpuWrite>(scriptPpuWrites);
        OriginalImpactTick? impact = null, sideLane = null;
        OriginalPaletteTick? palette = null;
        if (slot == 0x1440)
        {
            impact = impacts.ExecuteTick(); writes.AddRange(impact.PpuWrites);
            sideLane = impacts.ExecuteSideLaneTick(); writes.AddRange(sideLane.PpuWrites);
            if ((Memory.ReadByte(0xB8) & 0xC0) == 0xC0)
                Memory.WriteByte(0x51, (Memory.ReadByte(0x51) & 0xF9) | 2);
            palette = palettes.ExecuteTick();
        }
        return new(script, impact, sideLane, palette, writes);
    }
}

public sealed record OriginalActorScriptTick(EffectVmSchedulerTickResult? Effect, int MainActionInstructions,
    int AuxiliaryActionInstructions, bool Disabled)
{
    public IReadOnlyList<OriginalMultiplicationWrite> MultiplicationWrites { get; init; } = [];
}
public sealed record OriginalActorUpdateTick(OriginalActorScriptTick Script, OriginalImpactTick? Impact,
    OriginalImpactTick? SideLane, OriginalPaletteTick? Palette, IReadOnlyList<OriginalPpuWrite> PpuWrites);
