namespace DbzLotss.RemakeRuntime;
public static class PcNamekHealingCardNavigation
{
    // Source03:AA92: two columns, three rows/page; no top/bottom wrapping.
    public static int Move(int slot,int count,PcFieldMenuInput input)
    {
        if(count is<1 or>24||(uint)slot>=count)throw new ArgumentOutOfRangeException(nameof(slot));
        if(input.Left||input.Right)return(slot^1)<count?slot^1:slot;
        if(input.Down)
        {var next=slot+2;return slot%6>=4&&(next&~1)>=count?slot:Math.Min(next,count-1);}
        if(input.Up)return slot<2?slot:slot-2;
        return slot;
    }
}
public sealed partial class PcSession
{
    public void TickNamekOfferCursor()
    {
        if(State.Story?.Survivors?.Phase!=PcNamekSurvivorPhase.Ask||State.Dialogue?.Choice!=25)
            throw new InvalidOperationException("No Namek offer cursor.");
        State.Ticks=checked(State.Ticks+1);
    }
    public void TickNamekHealingCard()
    {
        if(!NeedsNamekHealingCard)throw new InvalidOperationException("No Namek healing-card selector.");
        State.Ticks=checked(State.Ticks+1);State.Story!.Survivors!.SelectorTicks=checked(State.Story.Survivors.SelectorTicks+1);
    }
    public void UpdateNamekHealingCard(PcFieldMenuInput input)
    {
        if(!NeedsNamekHealingCard)throw new InvalidOperationException("No Namek healing-card selector.");
        var owner=State.Story!.Survivors!;
        // BB87 checks A before directional navigation. B alone has no exit.
        if(input.Confirm)
        {if(IsNamekHealingCard(State.Inventory[owner.Selection].Id))GiveNamekHealingCard(owner.Selection);return;}
        if(input.Up||input.Down||input.Left||input.Right)
        {owner.Selection=PcNamekHealingCardNavigation.Move(owner.Selection,State.Inventory.Count,input);owner.SelectorTicks=0;}
    }
}
