namespace DbzLotss.RemakeRuntime;
// D202 retains its last painted cursor until a direction or menu redraw clears
// it. Missing state is a legacy/unpainted entry, never a fabricated cursor.
public sealed record PcOptionalTrainingMenuCursor(long EnteredAt,long? PaintedAt);
public sealed partial class PcSession
{
    private void ResetOptionalTrainingMenuCursor()
    {
        var n=State.Story?.OptionalTraining;
        if(n is not null)n.MenuCursor=Data.FieldMenuArtwork?.OptionalTraining is not null&&
            n.Phase is PcOptionalTrainingPhase.Root or PcOptionalTrainingPhase.KiSelection
            ?new(State.Ticks,null):null;
    }
    public void TickOptionalTrainingMenu()
    {
        var n=State.Story?.OptionalTraining;
        if(!OptionalTrainingMenuActive||!PcFieldMenuRenderer.OptionalTrainingAvailable(this)||
            n is null||n.Phase is not(PcOptionalTrainingPhase.Root or PcOptionalTrainingPhase.KiSelection))
            throw new InvalidOperationException("No native trainer cursor clock is active.");
        var cursor=n.MenuCursor??new PcOptionalTrainingMenuCursor(State.Ticks,null);
        // 01:D202 reads elapsed004F before the source frame increments it.
        // Resettable0051 remains independent and progresses via FrameCounter.
        if((State.Ticks&7)==0)cursor=cursor with{PaintedAt=State.Ticks};
        n.MenuCursor=cursor;State.Ticks=checked(State.Ticks+1);
    }
    private static void ValidateOptionalTrainingMenuCursor(PcGameData data,PcSave s,PcOptionalTraining n)
    {
        if(n.MenuCursor is not{} c)return;
        if(data.FieldMenuArtwork?.OptionalTraining is null||
            n.Phase is not(PcOptionalTrainingPhase.Root or PcOptionalTrainingPhase.KiSelection)||
            c.EnteredAt<0||c.EnteredAt>s.Ticks)
            throw new InvalidDataException("Invalid native trainer cursor ownership.");
        var latest=s.Ticks>c.EnteredAt?(s.Ticks-1)&~7L:-1;
        long? expected=latest>=c.EnteredAt?latest:null;
        if(c.PaintedAt!=expected)
            throw new InvalidDataException("Invalid native trainer cursor paint clock.");
    }
}
