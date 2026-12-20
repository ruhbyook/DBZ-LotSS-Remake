namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSave
{
    // Missing legacy metadata binds on the next field input. Explicit false is
    // a pending scene reconstruction; true also permits native region zero.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? FieldEncounterInitialized { get; set; }
}

public sealed partial class PcSession
{
    private void InitializeFieldEncounterRegion()
    {
        if(State.FieldEncounterInitialized==true)return;
        if(State.FieldEncounterInitialized is null&&State.Region!=0)
        {
            // Legacy field imports already retain the running source rate.
            State.FieldEncounterInitialized=true;return;
        }
        RefreshFieldEncounterRegion(initialize:true);
        State.FieldEncounterInitialized=true;
    }

    private void RefreshPeriodicFieldEncounterRegion()
    {
        // 00:976A calls03:F163 before NMI increments004F at00:8139.
        // Movement has already advanced this PC clock for the current frame.
        if(((State.Ticks-1)&63)==0)RefreshFieldEncounterRegion(initialize:false);
    }

    private void RefreshFieldEncounterRegion(bool initialize)
    {
        var map=Data.Map(State.Map);
        var region=PcModEncounterLayer.RegionAt(map,State.X,State.Y);
        if(region is not null)
        {
            State.Region=region.Region;
            // 02:D3EB tests NMITIMEN shadow0028. The periodic caller runs
            // with NMI enabled and returns atD407, including region changes.
            // Scene entry00:8C12 runs before00:8275 enables NMI: loadD408.
            if(initialize)
            {
                var turbo=State.FlightMotion?.Turbo??State.FastFlightTick==State.Ticks;
                State.EncounterRate=unchecked((byte)(region.Rate==0?0:region.Rate+(State.Flying?turbo?2:1:0)));
            }
        }
        if(State.Map==24&&QuestFlag(8))
        {
            State.Region=0;State.EncounterRate=0;
            if(State.ChaseField is{} ended)ended.Encounters=0;
        }
    }
}
