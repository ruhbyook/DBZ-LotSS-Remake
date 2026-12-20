namespace DbzLotss.RemakeRuntime;

public enum PcTrainingReturnPhase { Dialogue, FadeOut, TravelRequest }
public sealed class PcTrainingReturnState
{
    public PcTrainingReturnPhase Phase { get; set; }
    public int Timer { get; set; }
    public int Bonus { get; set; }
    public int BaseExperience { get; set; }
    public int DestinationMap { get; set; }=16;
    // 03:CDB1: per-setting final growth weights. The source total wraps at16 bits.
    public static ReadOnlySpan<int> Weights=>[70,100,150,250,400,600,850,1000,1300,1600];
    public static int BonusFor(byte[] wins)
    {if(wins.Length!=10)throw new ArgumentException("Ten gravity settings required.");var sum=0;for(var i=0;i<10;i++)sum+=wins[i]*Weights[i];return sum&65535;}
}
public sealed partial class PcSession
{
    private bool TrainingReturnNeedsTicks=>State.Story?.TrainingReturn?.Phase is PcTrainingReturnPhase.FadeOut or PcTrainingReturnPhase.TravelRequest;
    private void BeginTrainingReturn()
    {
        if(State.Story?.Gravity is not{Phase:PcGravityPhase.NamekReturnRequest}||State.GokuShipField is null||!QuestFlag(1)||GokuTravelDays<10)
            throw new InvalidOperationException("Final growth requires actual completed later training.");
        var p=State.Party.Single();var n=new PcTrainingReturnState{BaseExperience=p.Experience,Bonus=PcTrainingReturnState.BonusFor(State.GokuShipField.GravityWins)};
        p.Experience=(p.Experience+n.Bonus)&0xFFFFFF;
        var curve=Data.Curves.Single(c=>c.Id==0);var cap=Data.Combat.LevelCaps[0];
        while(p.Level<cap)
        {
            var next=curve.Levels.Single(l=>l.Level==p.Level+1);var difference=(next.Experience-p.Experience)&0xFFFFFF;
            // 03:841E tests the signed high-byte subtraction,not an unsigned comparison.
            if(difference!=0&&difference<0x800000)break;
            p.Level=next.Level;p.Bp=(p.Bp+next.Bp)&0xFFFFFF;p.MaxHp=next.Hp;p.MaxKi=(p.MaxKi+next.Ki)&65535;p.Hp=p.MaxHp;p.Ki=p.MaxKi;
        }
        State.Ticks++;State.Story=new(){Stage=PcStoryStage.NamekTrainingReturn,TrainingReturn=n};StartMessage(341);
    }
    private void ContinueTrainingReturnDialogue()
    {var n=State.Story!.TrainingReturn!;if(n.Phase!=PcTrainingReturnPhase.Dialogue)throw new InvalidOperationException("No final training narration.");n.Phase=PcTrainingReturnPhase.FadeOut;n.Timer=0;}
    private void TickTrainingReturn()
    {
        if(State.Story!.TrainingReturn!.Phase==PcTrainingReturnPhase.TravelRequest){BeginGinyuArrival();return;}
        var n=State.Story.TrainingReturn;State.Ticks++;
        if(n.Phase!=PcTrainingReturnPhase.FadeOut)throw new InvalidOperationException("No timed training return.");
        if(++n.Timer==Data.VegetaDeparture.FadeOut.Length){n.Timer=0;n.Phase=PcTrainingReturnPhase.TravelRequest;}
        // Preserve the visible ship and stored Namek roster until scene06's actual
        // destination initializer. DestinationMap owns the requested map16.
    }
    private static void ValidateTrainingReturn(PcSave s)
    {
        var story=s.Story!;var n=story.TrainingReturn;
        if(n is null||!Enum.IsDefined(n.Phase)||n.DestinationMap!=16||s.GokuShipField is null||s.Phase!=PcPhase.Field||s.Battle is not null||s.PendingFieldScript is not null||s.Map!=61||s.RoomDoor!=158||s.Party.Count!=1||s.Party[0].Curve!=0||s.Flying||!s.StoryFlags.Contains("quest:0")||!s.StoryFlags.Contains("quest:1")||Enumerable.Range(0,8).Sum(bit=>s.StoryFlags.Contains("quest:"+(128+bit))?1<<bit:0)<10||n.Bonus!=PcTrainingReturnState.BonusFor(s.GokuShipField.GravityWins)||n.BaseExperience is <0 or >0xFFFFFF||s.Party[0].Experience!=((n.BaseExperience+n.Bonus)&0xFFFFFF)||n.Timer<0||n.Timer>=(n.Phase==PcTrainingReturnPhase.FadeOut?48:1)||story.Scene is not null||story.RemainingTicks!=0||story.Zarbon is not null||story.Guru is not null||story.Bobo is not null||story.Fairy is not null||story.CaveQuest is not null||story.FieldReturn is not null||story.Cutaway is not null||story.Piccolo is not null||story.Gravity is not null||story.GokuShip is not null||story.Dodoria is not null||story.Cui is not null||story.Child is not null||story.Village is not null||story.Namek is not null||story.Survivors is not null||story.Saiyan is not null||story.Recruitment is not null)
            throw new InvalidDataException("Invalid final gravity return.");
        if(n.Phase==PcTrainingReturnPhase.Dialogue?s.Dialogue is not{Script:341} d||d.Operation>3||d.WaitTicks>0&&(d.Operation!=3||d.WaitTicks>97)||d.Choice is not null||d.PendingGift is not null||d.UnportedEvent is not null||d.Npc is not null||d.SourceValue is not null||d.TargetValue is not null||d.StopBeforeOperation is not null:s.Dialogue is not null)
            throw new InvalidDataException("Invalid final gravity narration.");
    }
}
