namespace DbzLotss.RemakeRuntime;

public sealed class PcNamekCaveProgress
{
    // Source01E8..01EA keeps recent distinct crank-room identities. Field
    // reconstruction clears them;the earned quest flags remain separate.
    public int Recent { get; set; }=255;
    public int Previous { get; set; }=255;
    public int Oldest { get; set; }=255;
}
public sealed class PcNamekCaveQuestState
{
    public int Script { get; set; }
}
public sealed partial class PcSession
{
    private bool TryRequestNamekFairy()
    {
        if(State.Map!=12||State.RoomDoor is not null)return false;
        var map=Data.Map(12);var probes=State.Facing switch{0=>new[]{(State.X+4,State.Y+4),(State.X-4,State.Y+4)},1=>new[]{(State.X+4,State.Y-4),(State.X-4,State.Y-4)},2=>new[]{(State.X-8,State.Y)},_=>new[]{(State.X+8,State.Y)}};
        if(!probes.Any(p=>(uint)p.Item1<map.Width&&(uint)p.Item2<map.Height&&map.TerrainAt(p.Item1,p.Item2)==0x40))return false;
        if((State.X>>8)==7&&QuestFlag(16)){StartMessage(95);return true;}
        // The exact spring request now starts its named independent scene.
        State.PendingFieldScript=(State.X>>8)==7?31:32;StartPendingStory();return true;
    }
    private static bool IsNamekCrankPromptMap(int map,bool completed) =>
        map is >=35 and <=41 || completed && (map is 32 or 33 or >=42 and <=46);

    private bool TrySearchNamekCrank()
    {
        if(State.Map is 13 or 27&&State.RoomDoor is null)
        {
            var point=InteractionPoint(State.Facing);var look=VisibleObjects.FirstOrDefault(o=>o.Id==174&&Overlaps(point.X,point.Y,o.X,o.Y,12,12));
            if(look is not null){QuestFlag(4,true);StartMessage(59);return true;}
        }
        if(!IsNamekCrankPromptMap(State.Map,QuestFlag(0))||State.RoomDoor is not null)return false;
        // Original Look targets the physical AF object,not an NPC.
        // Source scripts21..27 correspond to maps23..29 and set that flag.
        var (x,y)=InteractionPoint(State.Facing);
        if(!VisibleObjects.Any(o=>o.Id==175&&Overlaps(x,y,o.X,o.Y,12,12))){StartMessage(6);return true;}
        BeginCrankPrompt();return true;
    }
    private void BeginNamekCaveQuest()
    {
        var script=State.PendingFieldScript!.Value;
        if(script==29?(State.Map!=11||QuestFlag(6)):script is <33 or >39||State.Map!=script+2)throw new InvalidOperationException("No matching Namek cave objective.");
        State.PendingFieldScript=null;State.Story=new(){Stage=PcStoryStage.NamekCaveQuest,CaveQuest=new(){Script=script}};
        if(script==29){QuestFlag(6,true);State.Dialogue=new(){Script=217,SourceValue=36,SourceKind="item",GiftAttributes=Data.Items.Single(i=>i.Id==36).Attributes};PumpDialogue();}
        else StartMessage(script==37?226:script is 33 or 35 or 38?225:224);
    }
    private void ContinueNamekCaveQuestDialogue()
    {
        var script=State.Story!.CaveQuest!.Script;
        if(script==29)
        {
            State.NamekField??=new();foreach(var npc in Data.Map(11).Npcs.Where(n=>n.Type==4))State.NamekField.RemovedNpcs.Add(npc.Id);
        }
        else
        {
            var h=State.CaveProgress??=new();
            // Native20 clears only35..41,then sets each retained room flag.
            for(var flag=35;flag<=41;flag++)QuestFlag(flag,false);
            h.Oldest=h.Previous;h.Previous=h.Recent;h.Recent=State.Map;
            foreach(var room in new[]{h.Recent,h.Previous,h.Oldest})if(room!=0)QuestFlag(room,true);
            if(h.Recent==h.Oldest)h.Oldest=0;
            else if(h.Recent==h.Previous)h.Previous=0;
            else if(h.Previous==h.Oldest)h.Oldest=0;
            if(new[]{h.Recent,h.Previous,h.Oldest}.All(room=>room is 36 or 38 or 41))
            {QuestFlag(0,true);QuestFlag(158,true);}
            // Script's final set-flag follows the native history operation.
            QuestFlag(State.Map,true);
        }
        State.Story=null;
    }
    private static void ValidateNamekCaveQuest(PcSave s,PcGameData data)
    {
        var story=s.Story!;var n=story.CaveQuest;
        if(n is null||s.Phase!=PcPhase.Field||s.Battle is not null||s.Flying||s.RoomDoor is not null||s.PendingFieldScript is not null||story.Scene is not null||story.RemainingTicks!=0||story.FieldReturn is not null||story.Cutaway is not null||story.Piccolo is not null||story.Gravity is not null||story.GokuShip is not null||story.Dodoria is not null||story.Cui is not null||story.Child is not null||story.Village is not null||story.Namek is not null||story.Survivors is not null||story.Saiyan is not null||story.Recruitment is not null)throw new InvalidDataException("Invalid Namek cave quest owner.");
        var message=n.Script==29?217:n.Script==37?226:n.Script is 33 or 35 or 38?225:224;
        if(n.Script==29?(s.Map!=11||!s.StoryFlags.Contains("quest:6")||s.Dialogue is not{SourceValue:36,SourceKind:"item"}):n.Script is <33 or >39||s.Map!=n.Script+2)throw new InvalidDataException("Invalid Namek cave quest context.");
        if(s.Dialogue is not{} dialogue||dialogue.Script!=message)throw new InvalidDataException("Invalid Namek cave quest narration.");
        if(dialogue.Choice is not null||dialogue.WaitTicks!=0||dialogue.UnportedEvent is not null||dialogue.StopBeforeOperation is not null||dialogue.Npc is not null||dialogue.TargetValue is not null||dialogue.Money!=0||dialogue.LastConditionFlag!=0)throw new InvalidDataException("Invalid cave dialogue service.");
        var operations=data.Messages.Single(m=>m.Id==message).Operations;
        if(dialogue.Operation>=operations.Length)throw new InvalidDataException("Invalid cave dialogue cursor.");
        if(dialogue.PendingGift is {} gift?(n.Script!=29||gift!=36||operations[dialogue.Operation].Kind!="event"||operations[dialogue.Operation].Value!=12):operations[dialogue.Operation].Kind!="text")throw new InvalidDataException("Invalid cave dialogue operation.");
        if(n.Script==29?dialogue.GiftAttributes!=data.Items.Single(i=>i.Id==36).Attributes:dialogue.SourceValue is not null||dialogue.SourceKind is not null||dialogue.GiftAttributes is not null)throw new InvalidDataException("Invalid cave gift context.");
    }
    private static void ValidateNamekCaveProgress(PcSave s)
    {
        if(s.CaveProgress is not{} h)return;
        if(new[]{h.Recent,h.Previous,h.Oldest}.Any(v=>v!=0&&v!=255&&v is <35 or >41)||s.Map is not(8 or 11 or 12 or 13 or 15 or 19 or 26 or 27 or 32 or 33 or >=35 and <=46)&&s.RoomDoor is null)throw new InvalidDataException("Invalid Namek crank history.");
    }
}
