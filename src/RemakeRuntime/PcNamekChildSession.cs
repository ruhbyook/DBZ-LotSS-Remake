namespace DbzLotss.RemakeRuntime;

public enum PcNamekChildPhase { Introduction, BeforeSpawn, Appearance, AfterAppearance, RescuedDialogue }
public sealed class PcNamekChildState
{
    public PcNamekChildPhase Phase { get; set; }
    public int Ticks { get; set; }
    public int Slot { get; set; } = -1;
}

public sealed partial class PcSession
{
    private bool NamekChildNeedsTicks => State.Story?.Stage == PcStoryStage.NamekChild &&
        State.Story.Child?.Phase is PcNamekChildPhase.BeforeSpawn or PcNamekChildPhase.Appearance or PcNamekChildPhase.AfterAppearance;
    private bool HiddenChildSearchTarget => State.Map == 60 && State.RoomDoor == 40 && !QuestFlag(3) &&
        (State.Facing == 1 && State.X >= 112 && State.X < 128 && State.Y < 100 ||
         State.Facing == 3 && State.X >= 104 && State.X < 112 && State.Y >= 84 && State.Y < 100);

    private void BeginNamekChild()
    {
        QuestFlag(30, true);
        State.Story = new() { Stage = PcStoryStage.NamekChild, Child = new() };
        StartMessage(0xBC);
    }
    private void ContinueNamekChildDialogue()
    {
        var child = State.Story!.Child!;
        if (child.Phase == PcNamekChildPhase.Introduction)
        { child.Phase = PcNamekChildPhase.BeforeSpawn; return; }
        if (child.Phase != PcNamekChildPhase.RescuedDialogue) throw new InvalidOperationException("Unexpected child dialogue.");
        QuestFlag(3, true); QuestFlag(5, true);
        if (QuestFlag(4))
        { if (QuestFlag(6) && !QuestFlag(28)) QuestFlag(6, false); QuestFlag(28, true); }
        State.Story = null;
    }
    private void TickNamekChild()
    {
        State.Ticks++; var child = State.Story!.Child!;
        var limit = child.Phase == PcNamekChildPhase.Appearance ? 15 : 16;
        if (++child.Ticks < limit) return;
        child.Ticks = 0;
        switch (child.Phase)
        {
            case PcNamekChildPhase.BeforeSpawn:
                // Native14 tests occupied bit80, not living bit40. KO and
                // unavailable typed records still occupy their physical slots.
                // The scan stops after eight records and may replace slot8.
                child.Slot = Math.Min(State.Party.Count, 8);
                var fighter = child.Slot < State.Party.Count ? CloneFighter(State.Party[child.Slot]) : new PcFighter();
                if (child.Slot < State.Party.Count)
                {
                    var inherited = fighter.ToRecord(Data);
                    fighter.BattleDefense = checked((byte)inherited.Defense);
                    fighter.BattleFavorite = inherited.FavoriteCardStyle;
                }
                fighter.Id = 84; fighter.Curve = fighter.RosterIdentity = 12; fighter.Level = 0;
                fighter.Hp = fighter.MaxHp = 51; fighter.Ki = fighter.MaxKi = 6;
                fighter.Bp = 0; fighter.Experience = 0; fighter.Unavailable = false;
                // 03:BB46 writes a fresh C0 slot and priority1, while leaving
                // the source tail (status, cursor, defense and favorite) intact.
                fighter.BodyFlags = 0xC0; fighter.BattleRage = 1;
                fighter.PowerCard = null; fighter.CopyOrigin = null; fighter.BodyChangeOrigin = null;
                fighter.Kaioken = null; fighter.BattlePowerBackup = null;
                if (child.Slot == State.Party.Count) State.Party.Add(fighter); else State.Party[child.Slot] = fighter;
                child.Phase = PcNamekChildPhase.Appearance;
                break;
            case PcNamekChildPhase.Appearance: child.Phase = PcNamekChildPhase.AfterAppearance; break;
            case PcNamekChildPhase.AfterAppearance:
                child.Phase = PcNamekChildPhase.RescuedDialogue;
                StartMessage(QuestFlag(0) ? 0xBE : 0xBD); break;
        }
    }
    private static void ValidateNamekChild(PcSave state)
    {
        var story = state.Story!; var child = story.Child;
        if (child is null || !Enum.IsDefined(child.Phase) || state.Map != 60 || state.RoomDoor != 40 || state.Flying ||
            state.Phase != PcPhase.Field || state.Battle is not null || state.PendingFieldScript is not null ||
            story.Scene is not null || story.Village is not null || story.Survivors is not null || story.Namek is not null ||
            story.Saiyan is not null || story.Recruitment is not null || story.RemainingTicks != 0 ||
            !state.StoryFlags.Contains("quest:30") || state.StoryFlags.Contains("quest:3") ||
            !(state.Facing == 1 && state.X >= 112 && state.X < 128 && state.Y < 100 ||
              state.Facing == 3 && state.X >= 104 && state.X < 112 && state.Y >= 84 && state.Y < 100))
            throw new InvalidDataException("Invalid hidden-child owner.");
        var spawned = child.Phase >= PcNamekChildPhase.Appearance;
        if (spawned ? child.Slot < 0 || child.Slot >= state.Party.Count || child.Slot > 8 ||
            state.Party[child.Slot] is not { Id:84, Curve:12, RosterIdentity:12, Level:0, Hp:51, MaxHp:51, Ki:6, MaxKi:6, Bp:0, Experience:0, Unavailable:false }
            : child.Slot != -1) throw new InvalidDataException("Invalid rescued child record.");
        var limit = child.Phase switch { PcNamekChildPhase.BeforeSpawn or PcNamekChildPhase.AfterAppearance => 16, PcNamekChildPhase.Appearance => 15, _ => 1 };
        var message = child.Phase switch { PcNamekChildPhase.Introduction => 0xBC,
            PcNamekChildPhase.RescuedDialogue => state.StoryFlags.Contains("quest:0") ? 0xBE : 0xBD, _ => -1 };
        if (child.Ticks < 0 || child.Ticks >= limit || (message < 0 ? state.Dialogue is not null : state.Dialogue?.Script != message))
            throw new InvalidDataException("Invalid child timer/dialogue.");
    }
}
