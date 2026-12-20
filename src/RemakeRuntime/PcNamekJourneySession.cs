namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    public bool AnimatesDialogueStory=>GokuShipAnimatesDialogue||VillageAnimatesDialogue||State.Story?.Stage==PcStoryStage.NamekJourney&&State.Story.Scene?.Kind is PcEarlySceneKind.NamekShipDeparture or PcEarlySceneKind.NamekShipArrival&&State.Story.Scene.Step is 1 or 3;
    private bool NamekJourneyNeedsTicks=>State.Story?.Stage==PcStoryStage.NamekJourney&&State.Story.Scene?.Kind!=PcEarlySceneKind.Caption&&(State.Dialogue is null||AnimatesDialogueStory);
    private void BeginNamekJourney()
    {
        var order=State.Story!.Saiyan!.OriginalOrder.ToArray();
        State.Story=new(){Stage=PcStoryStage.NamekJourney,Namek=new(){PartyOrder=order,Motion=new()},Scene=new(){Kind=PcEarlySceneKind.NamekShipDeparture}};
    }
    private bool TrySuspendNamekDialogue(PcDialogueState dialogue,bool lastPage)
    {
        if(State.Story?.Stage!=PcStoryStage.NamekJourney||State.Story.Scene is not{Step:1} scene)return false;
        if(scene.Kind==PcEarlySceneKind.NamekShipDeparture&&lastPage&&dialogue.Script==89||scene.Kind==PcEarlySceneKind.NamekShipArrival&&dialogue.Script==140)
        {State.Story.Namek!.HiddenDialogue=dialogue;State.Dialogue=null;scene.Step=2;scene.Timer=0;return true;}
        return false;
    }
    private void ContinueNamekJourneyDialogue()
    {
        var scene=State.Story!.Scene!;
        if(scene.Kind==PcEarlySceneKind.Caption)
        {State.Story.Namek!.Motion=new(){Window=0};State.Story.Scene=new(){Kind=PcEarlySceneKind.NamekShipArrival};return;}
        if(scene.Kind is PcEarlySceneKind.NamekShipDeparture or PcEarlySceneKind.NamekShipArrival)
        {if(scene.Step!=3)throw new InvalidOperationException("Unexpected ship dialogue completion.");scene.Step=4;scene.Timer=0;return;}
        if(scene.Step==0){scene.Step=1;scene.Timer=0;scene.Actors=[new(22,288,736,0)];}
        else if(scene.Step==3){scene.Step=4;scene.Timer=0;}
        else if(scene.Step==5)
        {FinishNamekEntry();}
        else throw new InvalidOperationException("Unexpected Namek arrival dialogue.");
    }
    private void TickNamekJourney()
    {
        State.Ticks++;var scene=State.Story!.Scene!;scene.Frames++;
        if(scene.Kind==PcEarlySceneKind.NamekFieldEntry){TickNamekFieldEntry(scene);return;}
        var owner=State.Story.Namek!;var motion=owner.Motion!;var arrival=scene.Kind==PcEarlySceneKind.NamekShipArrival;
        var clock=(int)(State.Ticks-1);
        switch(scene.Step)
        {
            case 0:
                if(arrival){motion.Scroll();if(scene.Timer++>=32){scene.Step=1;StartMessage(140);}}
                else{scene.Step=1;StartMessage(89);}
                break;
            case 1:if(arrival)motion.Scroll();break;
            case 2:
                if(motion.Advance(arrival,clock))
                {scene.Step=3;State.Dialogue=owner.HiddenDialogue;owner.HiddenDialogue=null;PumpDialogue();}
                break;
            case 3:
                if(arrival)
                {motion.Lower();if(unchecked((short)motion.FarY)>=16&&motion.Window<64){motion.Window++;if(motion.Window>=53)motion.FarY=(motion.FarY+((clock&2)==0?1:-1))&65535;}}
                else motion.Scroll();
                break;
            case 4:
                if(!arrival)motion.Scroll();
                if(scene.Timer<64){scene.Timer++;break;}
                if(++scene.ExitFadeTicks<Data.VegetaDeparture.FadeOut.Length)break;
                if(arrival)EnterNamekField();
                else{owner.Motion=null;State.Story.Scene=new(){Kind=PcEarlySceneKind.Caption,Step=13};StartMessage(Data.NamekJourney.FollowingCaption);}
                break;
        }
    }
    private void EnterNamekField()
    {
        // 03:EC63 removes Goku from the saved order, then E4F4 restores the
        // ordered stored records. This is not a fresh party or a full heal.
        var owner=State.Story!.Namek!;StoreActiveParty();
        var order=owner.PartyOrder.Where(c=>c!=0).ToArray();
        if(order.Length==0)throw new InvalidOperationException("No saved fighters can travel to Namek.");
        State.Party=order.Select(c=>CloneFighter(State.StoredParty.Single(p=>p.Curve==c))).ToList();owner.PartyOrder=order;owner.Motion=null;
        State.StoryFlags.RemoveWhere(f=>f.StartsWith("quest:",StringComparison.Ordinal)&&int.TryParse(f.AsSpan(6),out var id)&&id<128);
        QuestFlag(0,State.Inventory.Any(i=>i.Id==23));foreach(var p in State.Party.Take(5))QuestFlag(p.Curve!.Value,true);
        State.Map=9;SeedFieldTravel(9);var map=Data.Map(9);State.X=map.SpawnX;State.Y=map.SpawnY;State.WorldPlayerGroup=1;State.Facing=1;
        State.Flying=false;State.RoomDoor=null;State.Region=0; State.FieldEncounterInitialized=false;State.EncounterRate=0;State.EncounterDelay=59;State.LastMovedTick=-1;
        State.TrainingOpponent=null;State.StoryFlags.Add("chapter:namek");State.StoryFlags.Add("namek:arrival-flags-v2");
        State.Story.Scene=new(){Kind=PcEarlySceneKind.NamekFieldEntry};
        StartMessage(QuestFlag(3)?QuestFlag(5)?0xB8:0xB7:QuestFlag(5)?0xB9:0xB6);
    }
    private void TickNamekFieldEntry(PcEarlySceneState scene)
    {
        if(scene.Step is 1 or 2)
        {
            var actor=scene.Actors[0];scene.Actors[0]=actor with{X=actor.X+4,Y=actor.Y+4};
            if(++scene.Timer<67)return;
            if(scene.Step==1){scene.Step=2;scene.Timer=0;scene.Actors=[new(22,256,768,0)];}
            else{scene.Step=3;scene.Timer=0;scene.Actors=[];State.Facing=3;StartMessage(QuestFlag(4)?QuestFlag(6)?0x12F:0xBA:QuestFlag(6)?0xBB:0x12E);}
        }
        else if(scene.Step==4)
        {
            if(++scene.Timer<48)return;
            // Native6A rechecks the actual Scouter before the optional gift.
            QuestFlag(0,State.Inventory.Any(i=>i.Id==23));
            if(QuestFlag(0)){FinishNamekEntry();return;}
            scene.Step=5;scene.Timer=0;State.Dialogue=new(){Script=0x5E,SourceValue=23,SourceKind="item",GiftAttributes=0x50};PumpDialogue();
        }
        else throw new InvalidOperationException("Unexpected Namek entry clock.");
    }
    private void FinishNamekEntry()
    {
        // The original arrival handoff retires Bulma before returning control.
        // NPC59 uses flag31 for both visibility and field collision.
        // Script12 D4F1..D4FA is shared by held and gifted Scouter paths.
        for(var i=0;i<8;i++)QuestFlag(i,false);QuestFlag(6,true);
        QuestFlag(31,true);State.Story=null;State.PendingFieldScript=null;State.EncounterDelay=59;
    }
    private static void ValidateNamekJourney(PcGameData data,PcSave state)
    {
        var story=state.Story!;var n=story.Namek;var scene=story.Scene;
        if(n is null||story.Saiyan is not null||story.Recruitment is not null||story.RemainingTicks!=0||state.PendingFieldScript is not null||state.Phase!=PcPhase.Field||state.Battle is not null||state.RoomDoor is not null||state.Flying||scene is null||scene.Departure is not null||
            n.PartyOrder.Length>9||n.PartyOrder.Distinct().Count()!=n.PartyOrder.Length||n.PartyOrder.Any(c=>!state.StoredParty.Any(p=>p.Curve==c))||scene.Frames<0||scene.Frames>state.Ticks||scene.Timer is <0 or >67||scene.ExitFadeTicks<0||scene.ExitFadeTicks>=data.VegetaDeparture.FadeOut.Length)
            throw new InvalidDataException("Invalid Namek journey context.");
        if(scene.Kind==PcEarlySceneKind.NamekFieldEntry)
        {
            ValidateNamekFieldEntry(data,state);return;
        }
        if(state.Map!=5||state.WorldPlayerGroup!=0||scene.Actors.Count!=0||scene.Kind!=PcEarlySceneKind.Caption&&scene.Step is <0 or >4||scene.Kind is not(PcEarlySceneKind.NamekShipDeparture or PcEarlySceneKind.NamekShipArrival or PcEarlySceneKind.Caption))
            throw new InvalidDataException("Invalid ship scene context.");
        if(scene.Kind==PcEarlySceneKind.Caption)
        {if(n.Motion is not null||n.HiddenDialogue is not null||scene.Step!=13||state.Dialogue?.Script!=data.NamekJourney.FollowingCaption)throw new InvalidDataException("Invalid Namek journey caption.");return;}
        var d=n.Motion??throw new InvalidDataException("Missing ship motion.");var arrival=scene.Kind==PcEarlySceneKind.NamekShipArrival;
        if(scene.Step==2&&d.Stage>=(arrival?14:15)||d.Stage<0||d.Stage>(arrival?14:15)||new[]{d.NearX,d.NearY,d.FarX,d.FarY}.Any(x=>x<0||x>65535)||d.Window<0||d.Window>(arrival?64:48)||d.Landed!=(arrival&&d.Stage>=11)||(scene.Step==2)!=(n.HiddenDialogue is not null))throw new InvalidDataException("Invalid saved ship motion.");
        var script=arrival?140:89;
        if(scene.Step is 1 or 3?state.Dialogue?.Script!=script:state.Dialogue is not null)throw new InvalidDataException("Invalid ship dialogue.");
        if(n.HiddenDialogue is {} hidden&&(hidden.Script!=script||hidden.Operation!=(arrival?0:1)||hidden.Page!=(arrival?1:0)||hidden.WaitTicks!=0||hidden.Choice is not null||hidden.PendingGift is not null||hidden.UnportedEvent is not null||hidden.StopBeforeOperation is not null||hidden.SourceValue is not null||hidden.SourceKind is not null||hidden.Npc is not null||hidden.GiftAttributes is not null||hidden.Money!=0||hidden.LastConditionFlag!=0))throw new InvalidDataException("Invalid retained ship narration.");
    }
    private static void ValidateNamekFieldEntry(PcGameData data,PcSave state)
    {
        var scene=state.Story!.Scene!;var n=state.Story.Namek!;bool Flag(int id)=>state.StoryFlags.Contains($"quest:{id}");
        if(state.Map!=9||state.WorldPlayerGroup!=1||n.PartyOrder.Contains(0)||n.PartyOrder.Length==0||n.Motion is not null||n.HiddenDialogue is not null||scene.Step is <0 or >5||state.X!=data.Map(9).SpawnX||state.Y!=data.Map(9).SpawnY||!n.PartyOrder.SequenceEqual(state.Party.Select(p=>p.Curve!.Value)))throw new InvalidDataException("Invalid Namek field roster/location.");
        var message=scene.Step switch{0=>Flag(3)?Flag(5)?0xB8:0xB7:Flag(5)?0xB9:0xB6,3=>Flag(4)?Flag(6)?0x12F:0xBA:Flag(6)?0xBB:0x12E,5=>0x5E,_=>-1};
        if(message<0?state.Dialogue is not null:state.Dialogue?.Script!=message)throw new InvalidDataException("Invalid Namek field dialogue.");
        if(scene.Step is 1 or 2)
        {var x=scene.Step==1?288:256;var y=scene.Step==1?736:768;if(scene.Timer>=67||scene.Actors.Count!=1||scene.Actors[0]!=new PcStoryActor(22,x+scene.Timer*4,y+scene.Timer*4,0))throw new InvalidDataException("Invalid capsule flyby.");}
        else if(scene.Actors.Count!=0)throw new InvalidDataException("Orphaned capsule actor.");
        if(scene.Step==4&&scene.Timer>=48||scene.Step==5&&(Flag(0)||state.Dialogue?.SourceValue!=23||state.Dialogue.GiftAttributes!=0x50||state.Dialogue.SourceKind!="item"))throw new InvalidDataException("Invalid Namek Scouter gift.");
    }
}
