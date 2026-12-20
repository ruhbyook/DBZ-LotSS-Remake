namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // 03:F163/F212: outdoor map0, walking, after flag3 and before flag11.
    // The thresholds inspect active roster identities, independent of order.
    private bool TryRaditzLevelEvent()
    {
        if (State.Map != 0 || State.RoomDoor is not null || State.Flying ||
            !QuestFlag(3) || QuestFlag(11)) return false;
        PcFighter? Member(int identity) => State.Party.FirstOrDefault(p =>
            (p.RosterIdentity ?? p.Curve) == identity && p.ToRecord(Data).SlotFlags >= 0xC0);
        if (Member(0)?.Level is not >= 5 && Member(2)?.Level is not >= 4) return false;
        return AutomaticFieldRequest(2);
    }

    private void BeginRaditzLevelEvent()
    {
        // 06:D1D4 sets flag11 before messageA7, so the event cannot repeat.
        State.PendingFieldScript = null;
        QuestFlag(11, true);
        State.Story = new() { Stage = PcStoryStage.RaditzReady };
        StartMessage(0xA7);
    }

    private void ContinueRaditzLevelEvent()
    {
        // 03:B969 transfers script2 to script1 at the Raditz encounter site.
        State.X = 0x278; State.Y = 0x288; State.Facing = 1;
        State.FlightMotion = null; State.FastFlightTick = null;
        State.Story = new() { Stage = PcStoryStage.RaditzBattle };
        BeginBattleCore(5);
        if (Data.BattleUi?.RaditzDialogue is not null)
        {
            State.Battle!.RaditzStoryDialogue = true;
            // Script2 writes1665=80: A8 omits the already-shown arrival speech.
            BeginRaditzOpening(retry: true);
        }
    }

    private static void ValidateRaditzLevelEvent(PcSave state)
    {
        if (state.Phase != PcPhase.Field || state.Map != 0 || state.RoomDoor is not null ||
            state.Flying || state.Battle is not null || state.PendingFieldScript is not null ||
            !state.StoryFlags.Contains("quest:3") || !state.StoryFlags.Contains("quest:11") ||
            state.Story is not { Stage: PcStoryStage.RaditzReady, RemainingTicks: 0, Scene: null } ||
            state.Dialogue is not { Script: 0xA7, Npc: null, SourceValue: null })
            throw new InvalidDataException("Invalid saved automatic Raditz event.");
    }
}
