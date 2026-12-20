namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private bool EarthReturnNeedsTicks => State.Story?.Stage==PcStoryStage.EarthReturn && State.Dialogue is null && State.Story.Scene?.Kind!=PcEarlySceneKind.Caption;
    private void BeginEarthReturn()
    {
        State.Story=new(){Stage=PcStoryStage.EarthReturn,Scene=new(){Kind=PcEarlySceneKind.Caption,Step=7}};
        StartMessage(Data.EarthReturn.PreludeCaption);
    }
    private void ContinueEarthReturnDialogue()
    {
        var scene=State.Story!.Scene!;
        if(scene.Kind==PcEarlySceneKind.Caption)
        {
            if(scene.Step==7)
            {
                if(Data.EarthReturn.DragonMovie is not null){State.Story.Scene=new(){Kind=PcEarlySceneKind.Revival,DragonFrame=0};return;}
                State.Story.Scene=new(){Kind=PcEarlySceneKind.Revival};
                State.Dialogue=new(){Script=0x56,StopBeforeOperation=1};PumpDialogue();
            }
            else if(scene.Step==9)InitializeSaiyanArrival();
            else throw new InvalidOperationException("Unexpected revival caption.");
        }
        else if(scene.Kind==PcEarlySceneKind.Revival){scene.Step++;scene.Timer=0;}
        else if(scene.Kind==PcEarlySceneKind.SaiyanArrival){scene.Step++;scene.Timer=0;}
        else if(scene.Kind==PcEarlySceneKind.EarthFieldEntry)
        {State.Story=null;if(QuestFlag(33)){State.PendingFieldScript=10;StartPendingStory();}}
    }
    private void TickEarthReturn()
    {
        if(!EarthReturnNeedsTicks)throw new InvalidOperationException("No Earth-return scene tick is ready.");
        State.Ticks++;var scene=State.Story!.Scene!;scene.Frames++;
        if(EarthDragonActive){TickEarthDragon();return;}
        if(SaiyanArrivalActive){TickSaiyanArrival();return;}
        scene.Timer++;
        switch(scene.Kind)
        {
            case PcEarlySceneKind.Revival:
                // Typed scene ownership is connected. Full source raster,
                // dragon choreography and exact frame/RNG timing remain open.
                if(scene.Step==1 && scene.Timer>=96)
                {scene.Step=2;scene.Timer=0;State.Dialogue=new(){Script=0x56,Operation=1};PumpDialogue();}
                else if(scene.Step==3 && scene.Timer>=128)
                {State.Story.Scene=new(){Kind=PcEarlySceneKind.Caption,Step=9};StartMessage(Data.EarthReturn.FollowingCaption);}
                break;
            case PcEarlySceneKind.SaiyanArrival:
                if(scene.Step==0)
                {
                    for(var i=0;i<scene.Actors.Count;i++){var a=scene.Actors[i];scene.Actors[i]=a with{X=Math.Max(i==0?112:144,a.X-4)};}
                    if(scene.Timer>=128)StartMessage(0x44);
                }
                else if(scene.Step==1 && scene.Timer>=64)StartMessage(0x7A);
                else if(scene.Step==2)
                {
                    for(var i=0;i<scene.Actors.Count;i++){var a=scene.Actors[i];scene.Actors[i]=a with{X=a.X-4,Y=a.Y-2};}
                    if(scene.Timer>=64)EnterSaiyanEarth();
                }
                break;
            case PcEarlySceneKind.EarthFieldEntry:
                if(scene.Timer>=Data.TrainingJourney.FieldEntryBrightness.Length && scene.Step==0)
                {scene.Step=1;StartMessage(Data.EarthReturn.EntryMessage);}
                break;
            default:throw new InvalidOperationException("Unknown Earth-return scene.");
        }
    }
    private void EnterSaiyanEarth()
    {
        foreach(var actor in State.Party)
        {State.StoredParty.RemoveAll(p=>p.Curve==actor.Curve);State.StoredParty.Add(CloneFighter(actor));}
        // 03:EB54 constructs the four Earth fighters at level9, stores them,
        // then restores earned Gohan/Piccolo and heals both.
        for(var i=0;i<4;i++)
        {
            var curve=i+3;State.StoredParty.RemoveAll(p=>p.Curve==curve);
            State.StoredParty.Add(PcFighter.Create(Data,Data.EarthReturn.HumanActors[i],curve,9));
        }
        State.Party=new[]{1,2}.Select(curve=>CloneFighter(State.StoredParty.Single(p=>p.Curve==curve))).ToList();
        foreach(var actor in State.Party)
        {actor.Hp=actor.MaxHp;actor.Ki=actor.MaxKi;}
        var piccolo=State.Party[1];GrantScriptedLevels(piccolo,(7-piccolo.Level)&255);
        State.StoryFlags.RemoveWhere(flag=>flag.StartsWith("quest:",StringComparison.Ordinal)&&int.TryParse(flag.AsSpan(6),out var id)&&id<128);
        var progress=State.KingKaiCardsUsed;
        QuestFlag(progress<16?33:progress<18?0:progress<20?1:progress<25?2:progress<36?3:progress<46?4:5,true);
        foreach(var id in new[]{9,10,25,26,27,28})QuestFlag(id,true);
        State.StoryFlags.Remove("chapter:king-kai");State.StoryFlags.Add("chapter:saiyan-earth");
        State.Map=5;SeedFieldTravel(5);State.WorldPlayerGroup=2;var map=Data.Map(5);State.X=map.SpawnX;State.Y=map.SpawnY;State.Facing=0;
        State.RoomDoor=null;State.Flying=false;State.Region=0; State.FieldEncounterInitialized=false;State.EncounterRate=0;State.EncounterDelay=59;State.LastMovedTick=-1;
        ClearFieldBattleState();
        State.Story!.Scene=new(){Kind=PcEarlySceneKind.EarthFieldEntry};
    }
    private static void ValidateEarthReturnSave(PcGameData data,PcSave state)
    {
        var story=state.Story!;var scene=story.Scene;
        if(scene is null||state.Phase!=PcPhase.Field||state.Battle is not null||state.RoomDoor is not null||story.RemainingTicks!=0||
            scene.Frames is <0 or >10000000||scene.Timer is <0 or >128||scene.Kind is not(PcEarlySceneKind.Caption or PcEarlySceneKind.Revival or PcEarlySceneKind.SaiyanArrival or PcEarlySceneKind.EarthFieldEntry))
            throw new InvalidDataException("Invalid Earth-return scene owner.");
        var earth=scene.Kind==PcEarlySceneKind.EarthFieldEntry;
        if(state.Map!=(earth?5:7)||!state.StoredParty.Any(p=>p.Curve==0)||!state.StoredParty.Any(p=>p.Curve==1)||!state.StoredParty.Any(p=>p.Curve==2)||
            (earth?!state.Party.Select(p=>p.Curve).SequenceEqual(new int?[]{1,2}):state.Party.Count!=1||state.Party[0].Id!=0x39||state.Party[0].Curve!=0))
            throw new InvalidDataException("Invalid revival roster/location.");
        if(scene.DragonFrame is{} frame)
        {
            if(data.EarthReturn.DragonMovie is not{} movie||scene.Kind!=PcEarlySceneKind.Revival||frame<0||frame>=movie.Frames.Length||scene.Step!=0||scene.Timer!=0||scene.Actors.Count!=0||state.Dialogue is not null)throw new InvalidDataException("Invalid saved Earth dragon playback.");
            return;
        }
        if(scene.SaiyanArrivalFrame is{} arrival){if(data.EarthReturn.ArrivalMovie is not{} movie||scene.Kind!=PcEarlySceneKind.SaiyanArrival||arrival<0||arrival>=movie.Frames.Length||scene.DragonFrame is not null||scene.Step!=0||scene.Timer!=0||scene.Actors.Count!=0||state.Dialogue is not null)throw new InvalidDataException("Invalid saved Saiyan arrival playback.");return;}
        var expected=scene.Kind switch
        {
            PcEarlySceneKind.Caption=>scene.Step==7?data.EarthReturn.PreludeCaption:scene.Step==9?data.EarthReturn.FollowingCaption:-2,
            PcEarlySceneKind.Revival=>scene.Step is 0 or 2?0x56:-1,
            PcEarlySceneKind.SaiyanArrival=>scene.Step==0&&scene.Timer>=128?0x44:scene.Step==1&&scene.Timer>=64?0x7A:-1,
            PcEarlySceneKind.EarthFieldEntry=>scene.Step==1?data.EarthReturn.EntryMessage:-1,_=>-2
        };
        if(expected==-2||(expected<0?state.Dialogue is not null:state.Dialogue?.Script!=expected))throw new InvalidDataException("Invalid Earth-return dialogue ownership.");
        if(scene.Kind==PcEarlySceneKind.Revival &&
            (scene.Step==0&&(state.Dialogue!.Operation!=0||state.Dialogue.StopBeforeOperation!=1)||
             scene.Step==2&&(state.Dialogue!.Operation!=1||state.Dialogue.StopBeforeOperation is not null)||
             scene.Step==1&&scene.Timer>=96||scene.Step==3&&scene.Timer>=128)||
            earth&&(scene.Step==0&&scene.Timer>=data.TrainingJourney.FieldEntryBrightness.Length||scene.Step==1&&scene.Timer!=data.TrainingJourney.FieldEntryBrightness.Length)||
            scene.Actors.Any(a=>a.X is < -2048 or >2048||a.Y is < -2048 or >2048))
            throw new InvalidDataException("Invalid Earth-return phase progress.");
        if(scene.Kind==PcEarlySceneKind.Caption&&(scene.Step is not(7 or 9)||scene.Actors.Count!=0)||
            scene.Kind==PcEarlySceneKind.Revival&&(scene.Step is <0 or >3||scene.Actors.Count!=0)||
            scene.Kind==PcEarlySceneKind.SaiyanArrival&&(scene.Step is <0 or >2||scene.Actors.Count!=2||!scene.Actors.Select(a=>a.Type).SequenceEqual(data.EarthReturn.ArrivalActors.Select(a=>a.Type)))||
            earth&&(scene.Step is <0 or >1||scene.Actors.Count!=0))throw new InvalidDataException("Invalid Earth-return scene cursor.");
    }
}
