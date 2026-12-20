namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    public bool ContinuePendingStory()
    {
        if(State.PendingFieldScript is null||State.Story is not null||State.Dialogue is not null)return false;
        StartPendingStory();return State.PendingFieldScript is null;
    }
    private bool GokuArrivalNeedsTicks=>State.Story?.Stage==PcStoryStage.GokuArrival&&State.Dialogue is null;
    private void StartGokuArrival()
    {
        if(State.Map!=5||State.RoomDoor is not null||State.Party.Any(p=>p.Curve==0)||
            !State.StoredParty.Any(p=>p.Curve==0)||State.StoryFlags.Contains("goku:earth-arrival"))
            throw new InvalidOperationException("Goku arrival requires his stored Earth return.");
        State.PendingFieldScript=null;State.Flying=false;
        State.Story=new(){Stage=PcStoryStage.GokuArrival,Scene=new(){Kind=PcEarlySceneKind.GokuArrival}};
        StartMessage(0x8E);
    }
    private void ContinueGokuArrivalDialogue()
    {
        var scene=State.Story!.Scene!;
        switch(scene.Step)
        {
            case 0:scene.Step=1;scene.Frames=0;scene.Timer=0;break;
            case 3:scene.Step=4;scene.Timer=0;break;
            case 5:
                // 03:C8A7 restores roster identity0 into the first inactive
                // physical slot. It does not heal or reconstruct earned Goku.
                RestoreEarnedGoku();scene.Step=6;StartMessage(0x91);break;
            case 6:ClearFieldBattleState();scene.Step=7;scene.Timer=0;break;
            default:throw new InvalidOperationException("Unexpected Goku arrival dialogue.");
        }
    }
    private void TickGokuArrival()
    {
        if(!GokuArrivalNeedsTicks)throw new InvalidOperationException("No Goku arrival tick is ready.");
        State.Ticks++;var scene=State.Story!.Scene!;scene.Timer++;
        TickGokuApproach(scene);
        if(scene.Step==7&&scene.Timer>=Data.TrainingJourney.FieldEntryBrightness.Length)
        {State.StoryFlags.Add("goku:earth-arrival");State.Story=null;State.EncounterDelay=59;}
    }
    private void RestoreEarnedGoku()
    {
        if(State.Party.Count<9)State.Party.Add(CloneFighter(State.StoredParty.Single(p=>p.Curve==0)));
        State.WorldPlayerGroup=0;
    }
    private void TickGokuApproach(PcEarlySceneState scene)
    {
        if(scene.Step==1)
        {if(++scene.Frames>=Data.EarthParty.ApproachFrames.Length){scene.Step=2;scene.Timer=0;}}
        else if(scene.Step==2&&scene.Timer>=24){scene.Step=3;scene.Timer=0;StartMessage(0x8F);}
        else if(scene.Step==4&&scene.Timer>=4){scene.Step=5;scene.Timer=0;StartMessage(0x90);}
    }
    private void ClearFieldBattleState()
    {
        RestoreBattlePower();
        // 06:E837 clears battle status/action cursors. 03:EF29 stores and
        // removes KO records; it does not overwrite the living stored roster.
        foreach(var actor in State.Party)
        {actor.BattleDefense=null;actor.Status=0;actor.ActionCursor=0;if(actor.Id==0x3A)actor.Id=0x39;}
        foreach(var actor in State.Party.Where(p=>p.Hp==0||p.Unavailable))
        {State.StoredParty.RemoveAll(p=>p.Curve==actor.Curve);State.StoredParty.Add(CloneFighter(actor));}
        State.Party.RemoveAll(p=>p.Hp==0||p.Unavailable);
    }
    private void StartEarthRecruitment(int script)
    {
        var recruit=Data.EarthParty.Recruits.Single(r=>r.Script==script);
        if(State.Map!=5||State.RoomDoor is not null||!VisibleNpcs.Any(n=>n.Id==recruit.Npc)||
            State.Party.Count+recruit.Curves.Length>9)
            throw new InvalidOperationException("Earth recruitment requires its available NPC and party slots.");
        State.PendingFieldScript=null;
        State.Story=new(){Stage=PcStoryStage.EarthRecruitment,Recruitment=new(){Script=script}};
        StartRecruitmentMessage();
    }
    private void StartRecruitmentMessage()
    {
        var owner=State.Story!.Recruitment!;var recruit=Data.EarthParty.Recruits.Single(r=>r.Script==owner.Script);
        var item=recruit.Items[owner.Step];
        State.Dialogue=new(){Script=recruit.Messages[owner.Step],Npc=recruit.Npc,
            SourceValue=item<0?null:item,SourceKind=item<0?null:"item",GiftAttributes=item<0?null:Data.Items.Single(i=>i.Id==item).Attributes};
        PumpDialogue();
    }
    private void ContinueRecruitmentDialogue()
    {
        var owner=State.Story!.Recruitment!;var recruit=Data.EarthParty.Recruits.Single(r=>r.Script==owner.Script);
        if(++owner.Step<recruit.Messages.Length){StartRecruitmentMessage();return;}
        foreach(var flag in recruit.Flags)QuestFlag(flag,true);
        foreach(var curve in recruit.Curves)
            State.Party.Add(PcFighter.Create(Data,Data.EarthReturn.HumanActors[curve-3],curve,8));
        State.Story=null;
    }
    private static void NormalizeRecruitmentGiftAttributes(PcGameData data, PcSave state)
    {
        if(state.Story is not {Stage:PcStoryStage.EarthRecruitment,Recruitment:{} owner} ||
            state.Map!=5||state.RoomDoor is not null||state.Phase!=PcPhase.Field||state.Battle is not null||
            state.Dialogue is not {GiftAttributes:0x40} dialogue)return;
        var recruit=data.EarthParty.Recruits.SingleOrDefault(r=>r.Script==owner.Script);
        if(recruit is null||(uint)owner.Step>=recruit.Items.Length||(uint)owner.Step>=recruit.Messages.Length)return;
        var item=recruit.Items[owner.Step];
        if(item is not(4 or 7)||dialogue.Script!=recruit.Messages[owner.Step]||dialogue.Npc!=recruit.Npc||
            dialogue.SourceValue!=item||dialogue.SourceKind!="item"||dialogue.PendingGift is{} pending&&pending!=item)return;
        // Older producers assigned40 to every recruitment gift. Repair only
        // this still-unreceived verified gift, never existing inventory records.
        dialogue.GiftAttributes=data.Items.Single(i=>i.Id==item).Attributes;
    }
    private static void ValidateEarthPartyStorySave(PcGameData data,PcSave state)
    {
        var story=state.Story!;
        if(state.Map!=5||state.RoomDoor is not null||state.Phase!=PcPhase.Field||state.Battle is not null||story.RemainingTicks!=0)
            throw new InvalidDataException("Invalid Earth party story owner.");
        if(story.Stage==PcStoryStage.EarthRecruitment)
        {
            var owner=story.Recruitment;var recruit=data.EarthParty.Recruits.SingleOrDefault(r=>r.Script==owner?.Script);
            if(owner is null||recruit is null||story.Scene is not null||(uint)owner.Step>=recruit.Messages.Length||
                state.Party.Count+recruit.Curves.Length>9||state.Dialogue?.Script!=recruit.Messages[owner.Step]||
                state.Dialogue.Npc!=recruit.Npc||recruit.Flags.Any(id=>state.StoryFlags.Contains($"quest:{id}")))
                throw new InvalidDataException("Invalid Earth recruitment state.");
            var item=recruit.Items[owner.Step];
            if(state.Dialogue.SourceValue!=(item<0?null:item)||state.Dialogue.SourceKind!=(item<0?null:"item")||state.Dialogue.GiftAttributes!=(item<0?null:data.Items.Single(i=>i.Id==item).Attributes))
                throw new InvalidDataException("Invalid recruitment gift context.");
            return;
        }
        var scene=story.Scene;
        if(story.Recruitment is not null||scene?.Kind!=PcEarlySceneKind.GokuArrival||scene.Step is <0 or >7||scene.Actors.Count!=0||
            scene.Frames<0||scene.Frames>data.EarthParty.ApproachFrames.Length||scene.Timer<0||scene.Timer>data.EarthParty.ApproachFrames.Length+33||
            !state.StoredParty.Any(p=>p.Curve==0)||state.StoryFlags.Contains("goku:earth-arrival"))
            throw new InvalidDataException("Invalid Goku arrival state.");
        if(scene.Step==0&&(scene.Timer!=0||scene.Frames!=0)||scene.Step==1&&(scene.Frames>=data.EarthParty.ApproachFrames.Length||scene.Timer!=scene.Frames)||
            scene.Step>=2&&scene.Frames!=data.EarthParty.ApproachFrames.Length||scene.Step==2&&scene.Timer>=24||scene.Step==4&&scene.Timer>=4||
            scene.Step is 3 or 5 or 6&&scene.Timer!=0||scene.Step==7&&scene.Timer>=data.TrainingJourney.FieldEntryBrightness.Length)
            throw new InvalidDataException("Invalid Goku arrival phase clock.");
        var message=scene.Step switch{0=>0x8E,3=>0x8F,5=>0x90,6=>0x91,_=>-1};
        if(message<0?state.Dialogue is not null:state.Dialogue?.Script!=message)
            throw new InvalidDataException("Invalid Goku arrival dialogue.");
        if(scene.Step>=6&&(state.WorldPlayerGroup!=0||state.Party.Count<9&&!state.Party.Any(p=>p.Curve==0)))
            throw new InvalidDataException("Missing restored Goku.");
    }
}
