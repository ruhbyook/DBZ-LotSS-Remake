using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

public sealed record PcModCourse(int Venue, int Sessions);
public sealed partial class PcSave
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string,int>? CourseUses { get; set; }
}

public sealed partial class PcSession
{
    private void StartCourse(PcModFieldEvent trainer)
    {
        if (State.Flying) return;
        var course=trainer.Training!;
        var room=Data.Rooms.Single(r=>r.Door==course.Venue);
        // Keep the campaign allowance intact while the original menu owns a local course.
        var previous=State.TrainingAllowance;
        int used=State.CourseUses?.GetValueOrDefault(trainer.Id) ?? 0;
        State.TrainingAllowance=new(){Map=24,Remaining=Math.Max(0,course.Sessions-used)};
        State.Story=new(){Stage=PcStoryStage.OptionalTraining,OptionalTraining=new(){
            Door=room.Door,Npc=room.Npcs.First(n=>n.Id is 15 or 26 or 30).Id,
            X=State.X,Y=State.Y,Facing=State.Facing,Trainer=trainer.Id,PreviousAllowance=previous}};
        StartMessage(29);
    }

    private void EndCourse()
    {
        if (State.Story?.OptionalTraining is {Trainer:{} id} n)
        {
            var course=Content.ModStory!.Field[id].Training!;
            (State.CourseUses??=[])[id]=course.Sessions-State.TrainingAllowance!.Remaining;
            State.TrainingAllowance=n.PreviousAllowance;
        }
        State.Story=null;
    }

    private void ValidateCourse()
    {
        if (State.CourseUses?.Any(p=>p.Value is <0 or >15)==true)
            throw new InvalidDataException("Invalid training visit count.");
        if (State.Story?.OptionalTraining is not {Trainer:{} id} n) return;
        if (Content.ModStory?.Field.GetValueOrDefault(id) is not {Training:{} course} ev ||
            course.Venue!=n.Door || ev.Location!=State.ModLocation?.Id || ev.Door!=State.RoomDoor ||
            ev.Location==null && ev.Map!=State.Map || n.X!=State.X || n.Y!=State.Y ||
            State.TrainingAllowance is not {Map:24} a || a.Remaining>course.Sessions ||
            n.PreviousAllowance is {} old && ((uint)old.Map>=32 || (uint)old.Remaining>PcOptionalTrainingRules.Allowance(old.Map)))
            throw new InvalidDataException("This save needs the original trainer and venue.");
    }
}
