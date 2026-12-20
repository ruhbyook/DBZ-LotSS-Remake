namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // The source increments both 16-bit clocks once per frame. This offset
    // retains the resettable clock independently of the native elapsed clock.
    // State.Ticks represents source $004F. FrameCounter represents source $0051.
    public ushort FrameCounter => unchecked((ushort)(State.Ticks+State.FrameCounterOffset.GetValueOrDefault()));
    private byte CardStyleSeed => unchecked((byte)FrameCounter);
    private static void RestoreFrameCounter(PcSave state)
    {
        // Older native saves retained the resettable clock only on map24.
        // Elsewhere their elapsed native clock is the available starting point.
        state.FrameCounterOffset??=state.Map==24&&state.ChaseField is{} field
            ?unchecked((ushort)(field.Counter-state.Ticks)):(ushort)0;
    }
    private void ResetFrameCounterLow(byte value)
    {
        var counter=(FrameCounter&0xFF00)|value;
        State.FrameCounterOffset=unchecked((ushort)(counter-State.Ticks));
        if(State.Map==24&&State.ChaseField is{} field)field.Counter=(ushort)counter;
    }
    public void BeginBattleMenuClock()
    {
        if (State.Phase != PcPhase.Battle || !CanOpenBattleItems && !CanOpenPartyStatus)
            throw new InvalidOperationException("No available battle menu.");
        // The shared01:A3DB command entry preserves the high clock byte.
        ResetFrameCounterLow(1);
    }
    public void BeginFieldMenuClock()
    {
        if(!CanOpenFieldItems)throw new InvalidOperationException("No available field menu.");
        // 01:A3DB/A3DD changes the low byte only; NMI keeps the high byte.
        ResetFrameCounterLow(1);
    }
    public void TickFieldMenuClock()
    {
        if(!CanOpenFieldItems)throw new InvalidOperationException("No available field menu clock.");
        State.Ticks=checked(State.Ticks+1);
        if(State.Map==24&&State.ChaseField is{} field)field.Counter=FrameCounter;
    }
}
