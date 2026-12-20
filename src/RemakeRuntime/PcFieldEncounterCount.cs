using System.Text.Json.Serialization;
namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSave
{
    // Known01B0 history before map24's existing chase owner takes over.
    // Null keeps older native saves canonical; it does not invent lost history.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public byte? FieldEncounterCount { get; set; }
}
public sealed partial class PcSession
{
    private void CountOrdinaryFieldEncounter()
    {
        // 02:D1F6 counts an actual ordinary encounter request, not its victory,
        // a scripted fight, a prevented request or merely crossing a region.
        if(State.FieldEncounterCount is{} count)State.FieldEncounterCount=unchecked((byte)(count+1));
    }
    private PcNamekChaseField BindNamekChaseField()
    {
        if(State.ChaseField is{} existing)
        {
            if(State.FieldEncounterCount is not null)throw new InvalidOperationException("Conflicting field encounter counters.");
            return existing;
        }
        var field=new PcNamekChaseField{Encounters=State.FieldEncounterCount??0};
        State.FieldEncounterCount=null;State.ChaseField=field;return field;
    }
    private static void ValidateFieldEncounterCount(PcSave state)
    {
        if(state.FieldEncounterCount is not null&&state.ChaseField is not null)
            throw new InvalidDataException("Conflicting saved field encounter counters.");
    }
}
