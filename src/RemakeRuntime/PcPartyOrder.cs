namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // Original 01:9547 copies each selected whole record into a draft roster;
    // 01:9427 commits it only after the final Yes. This PC command exposes the
    // same stable field/battle/training status boundary. A draft is not live state.
    public bool CanReorderParty => CanOpenPartyStatus && State.Party.Count > 0;
    public bool CanSwapPartyOrderRows(int first,int second)=>CanReorderParty&&
        (uint)first<State.Party.Count&&(uint)second<State.Party.Count&&
        (State.Battle is null||State.Party[first].Id!=74&&State.Party[second].Id!=74);

    public void ReorderParty(IReadOnlyList<int> order)
    {
        if (!CanReorderParty) throw new InvalidOperationException("Change party order while walking or at the battle status menu, outside an active action.");
        ArgumentNullException.ThrowIfNull(order);
        // Capture callers' draft before validation. Every occupied record must
        // appear once, including KO/guest records; no filtering or resurrection.
        var selected = order.ToArray();
        if (selected.Length != State.Party.Count || selected.Distinct().Count() != selected.Length ||
            selected.Any(i => (uint)i >= State.Party.Count))
            throw new ArgumentException("Choose every party member exactly once.", nameof(order));
        if(State.Battle is not null&&State.Party.Where((p,i)=>p.Id==74&&selected[i]!=i).Any())
            throw new ArgumentException("Temporary Vegeta stays in his automatic support slot.",nameof(order));
        if (selected.SequenceEqual(Enumerable.Range(0, selected.Length))) return;
        var candidate = Restore(Content, Save());
        candidate.State.Party = selected.Select(i => candidate.State.Party[i]).ToList();
        if(candidate.State.Battle is{} battle)
        {
            var moved=new int[selected.Length];for(var i=0;i<selected.Length;i++)moved[selected[i]]=i;
            // These two owners are resolved by fighter identity in the source.
            if(battle.Holder is{} holder)battle.Holder=moved[holder];
            if(battle.SpiritBomb is{} spirit)spirit.Owner=moved[spirit.Owner];
            // 01:9427 commits whole records but leaves scratch bindings alone.
            // Acid's152A mask and Body Change's15F2 offset belong to physical
            // slots. Moving Ginyu out of that slot can retain him after its KO
            // restoration; relocating the binding would remove that behavior.
            // Completed animation records have no continuation. Drop their old
            // physical indices before accepting the new lineup. The source's
            // physical-slot repeated-target memory is deliberately unchanged.
            battle.Events.Clear();battle.EventCursor=0;battle.PhysicalVisuals=null;
            battle.SkillVisuals=null;battle.NativeSkills=null;battle.NativeActionCompletions=null;battle.SuperSaiyanVisuals=null;battle.Hud=null;
        }
        // A retained story owner must accept the entire new state before any
        // live mutation. Stats, stored fighters, clocks, RNG and economy stay
        // attached to their original records; ordering is ordinary gameplay.
        State = Restore(Content, candidate.Save()).State;
    }
}
