namespace DbzLotss.RemakeRuntime;

public sealed class PcGinyuFieldData
{
    public string FrozenAtlas { get; set; }="story/namek/ginyu-field/frozen";
    public string RestoredAtlas { get; set; }="story/namek/ginyu-field/restored";
    public string FixedActor { get; set; }="story/namek/ginyu-field/guldo-fixed";
}
public enum PcGinyuFieldPhase { Reconstruct, FadeIn, DragonBallDialogue, BeforeFreeze, Frozen, SkillsDialogue, BeforeRemoval, AfterRemoval, ChallengeDialogue, EarlyGokuRequest, Battle, ReturnRequest }
public sealed class PcGinyuFieldState
{
    public PcGinyuFieldPhase Phase { get; set; }
    public int Timer { get; set; }
    public long FreezeClock { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? GokuRestoreSkipped { get; set; }
}
public sealed partial class PcSession
{
    private bool GinyuFieldNeedsTicks=>State.Story?.GinyuField?.Phase is PcGinyuFieldPhase.Reconstruct or PcGinyuFieldPhase.FadeIn or PcGinyuFieldPhase.BeforeFreeze or PcGinyuFieldPhase.Frozen or PcGinyuFieldPhase.BeforeRemoval or PcGinyuFieldPhase.AfterRemoval or PcGinyuFieldPhase.ReturnRequest or PcGinyuFieldPhase.EarlyGokuRequest;
    private void BeginGinyuField()
    {
        if(State.Story?.GinyuArrival?.Phase!=PcGinyuArrivalPhase.FieldRequest)throw new InvalidOperationException("Ginyu field requires the completed introduction.");
        State.Story=new(){Stage=PcStoryStage.NamekGinyuField,GinyuField=new()};
        TickGinyuField();
    }
    private void TickGinyuField()
    {
        var n=State.Story!.GinyuField!;State.Ticks++;
        switch(n.Phase)
        {
            case PcGinyuFieldPhase.Reconstruct:
                CleanupNamekFieldRecords();State.X=896;State.Y=2048;State.Facing=0;State.LastMovedTick=-1;
                n.Phase=PcGinyuFieldPhase.FadeIn;break;
            case PcGinyuFieldPhase.FadeIn:
                if(++n.Timer==33){n.Timer=0;n.Phase=PcGinyuFieldPhase.DragonBallDialogue;StartMessage(355);}break;
            case PcGinyuFieldPhase.BeforeFreeze:
                if(++n.Timer==17){n.Timer=0;n.FreezeClock=State.Ticks;n.Phase=PcGinyuFieldPhase.Frozen;}break;
            case PcGinyuFieldPhase.Frozen:
                if(++n.Timer==33){n.Timer=0;n.Phase=PcGinyuFieldPhase.SkillsDialogue;StartMessage(356);}break;
            case PcGinyuFieldPhase.BeforeRemoval:
                if(++n.Timer==17){n.Timer=0;n.Phase=PcGinyuFieldPhase.AfterRemoval;}break;
            case PcGinyuFieldPhase.AfterRemoval:
                if(++n.Timer==17){n.Timer=0;foreach(var f in new[]{19,14,10})QuestFlag(f,true);n.Phase=PcGinyuFieldPhase.ChallengeDialogue;StartMessage(357);}break;
            case PcGinyuFieldPhase.EarlyGokuRequest:BeginGokuCapsule(47);break;
            case PcGinyuFieldPhase.ReturnRequest:
                CleanupNamekFieldRecords();State.EncounterDelay=59;State.Story=null;break;
            default:throw new InvalidOperationException("No timed Ginyu field phase.");
        }
    }
    private void ContinueGinyuFieldDialogue()
    {
        var n=State.Story!.GinyuField!;
        switch(n.Phase)
        {
            case PcGinyuFieldPhase.DragonBallDialogue:n.Phase=PcGinyuFieldPhase.BeforeFreeze;break;
            case PcGinyuFieldPhase.SkillsDialogue:n.Phase=PcGinyuFieldPhase.BeforeRemoval;break;
            case PcGinyuFieldPhase.ChallengeDialogue:
                // Script2F's low-Goku-level branch requests cinematic10 before
                // the encounter. Preserve that real boundary until its owner exists.
                if(QuestFlag(16)){State.WorldPlayerGroup=0;QuestFlag(33,true);n.Phase=PcGinyuFieldPhase.EarlyGokuRequest;return;}
                State.Facing=1;QuestFlag(31,false);QuestFlag(27,false);
                foreach(var f in new[]{20,21,22,23})QuestFlag(f,true);
                n.Phase=PcGinyuFieldPhase.Battle;BeginBattleCore(77);break;
            default:throw new InvalidOperationException("No Ginyu field conversation.");
        }
    }
    private void ReturnFromGinyuVictory()=>State.Story!.GinyuField!.Phase=PcGinyuFieldPhase.ReturnRequest;
    private static void ValidateGinyuField(PcSave s,PcGameData data)
    {
        var story=s.Story!;var n=story.GinyuField;
        if(n is null||!Enum.IsDefined(n.Phase)||s.Map!=16||s.RoomDoor is not null||s.WorldPlayerGroup!=(s.StoryFlags.Contains("quest:33")?0:1)||s.Flying||s.PendingFieldScript is not null||s.NamekField is not null||s.GokuShipField is not null||s.PiccoloField is not null||s.StoredGravityWins is null||story.Scene is not null||story.RemainingTicks!=0||story.GinyuArrival is not null||story.TrainingReturn is not null||story.Zarbon is not null||story.Guru is not null||story.Bobo is not null||story.Fairy is not null||story.CaveQuest is not null||story.FieldReturn is not null||story.Cutaway is not null||story.Piccolo is not null||story.Gravity is not null||story.GokuShip is not null||story.Dodoria is not null||story.Cui is not null||story.Child is not null||story.Village is not null||story.Survivors is not null||story.Namek is not null||story.Saiyan is not null||story.Recruitment is not null)throw new InvalidDataException("Invalid native Ginyu field owner.");
        if(n.Phase==PcGinyuFieldPhase.Reconstruct?(s.X!=904||s.Y!=2008):(s.X!=896||s.Y!=2048))throw new InvalidDataException("Invalid Ginyu field anchor.");
        var battle=n.Phase==PcGinyuFieldPhase.Battle;
        if(battle?(s.Phase is not(PcPhase.Battle or PcPhase.Victory or PcPhase.Defeat)||s.Battle is not{} b||b.Encounter!=77||!b.Enemies.Select(e=>(e.Id,e.FormationSlot)).SequenceEqual(new[]{(40,1),(37,2)})):s.Phase!=PcPhase.Field||s.Battle is not null)throw new InvalidDataException("Invalid Guldo/Recoome battle ownership.");
        var limit=n.Phase switch{PcGinyuFieldPhase.FadeIn or PcGinyuFieldPhase.Frozen=>33,PcGinyuFieldPhase.BeforeFreeze or PcGinyuFieldPhase.BeforeRemoval or PcGinyuFieldPhase.AfterRemoval=>17,_=>1};
        if(n.Timer<0||n.Timer>=limit||n.FreezeClock<0||n.FreezeClock>s.Ticks||(n.Phase<PcGinyuFieldPhase.Frozen)!=(n.FreezeClock==0))throw new InvalidDataException("Invalid Ginyu freeze clock.");
        var message=n.Phase switch{PcGinyuFieldPhase.DragonBallDialogue=>355,PcGinyuFieldPhase.SkillsDialogue=>356,PcGinyuFieldPhase.ChallengeDialogue=>357,_=>-1};
        if(message<0?s.Dialogue is not null:s.Dialogue is not{} d||d.Script!=message||d.SourceValue is not null||d.SourceKind is not null||d.TargetValue is not null||d.Npc is not null||d.WaitTicks!=0||d.Choice is not null||d.PendingGift is not null||d.UnportedEvent is not null||d.StopBeforeOperation is not null)throw new InvalidDataException("Invalid Ginyu field narration.");
        if(n.GokuRestoreSkipped==true&&(n.Phase is not(PcGinyuFieldPhase.Battle or PcGinyuFieldPhase.ReturnRequest)||!s.StoryFlags.Contains("quest:16")||!SkippedGokuRestoreValid(s,data)))throw new InvalidDataException("Invalid skipped field Goku copy.");
        var progress=s.StoredParty.Single(p=>p.Curve==0).Level is <34?16:s.StoredParty.Single(p=>p.Curve==0).Level<36?17:18;
        var flags=new HashSet<int>{progress,27,28,29,31};
        if(n.Phase>=PcGinyuFieldPhase.ChallengeDialogue)flags.UnionWith([19,14,10]);
        if(n.Phase==PcGinyuFieldPhase.EarlyGokuRequest||n.Phase>=PcGinyuFieldPhase.Battle&&(s.Party.Any(p=>p.Curve==0)||n.GokuRestoreSkipped==true))flags.Add(33);
        if(n.Phase>=PcGinyuFieldPhase.Battle){flags.ExceptWith([27,31]);flags.UnionWith([20,21,22,23]);}
        if(!s.StoryFlags.Where(f=>f.StartsWith("quest:")&&int.TryParse(f.AsSpan(6),out var id)&&id<128).Order().SequenceEqual(flags.Select(f=>"quest:"+f).Order())||n.Phase==PcGinyuFieldPhase.EarlyGokuRequest&&progress!=16||battle&&progress==16&&!s.Party.Any(p=>p.Curve==0)&&n.GokuRestoreSkipped!=true)throw new InvalidDataException("Invalid Ginyu chapter branch flags.");
    }
}
