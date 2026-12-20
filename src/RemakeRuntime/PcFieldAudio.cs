namespace DbzLotss.RemakeRuntime;

public sealed record PcMusicCue(int Bank,int Command)
{
    public string Id=>Bank==0?Command switch{1=>"battle",2=>"victory",6=>"defeat",_=>$"music-0-{Command:X2}"}:$"music-{Bank}-{Command:X2}";
}
public static class PcFieldMusicRules
{
    // Resolved ordinary map flags, source02:E41B. Interiors retain their exterior.
    private static readonly byte[] flags=[0,2,128,128,128,0,128,2,129,1,129,1,129,129,129,129,
        1,129,1,129,2,128,1,1,1,1,129,129,129,129,129,129,
        129,129,128,129,129,129,129,129,129,129,129,129,129,129,129,0];
    public static byte Flags(int map)=>(uint)map<flags.Length?flags[map]:throw new ArgumentOutOfRangeException(nameof(map));
    public static PcMusicCue Select(byte flags,bool interior)=>new((flags&8)==0?0:2,
        interior?(flags&1)==0?4:10:(flags&128)!=0?7:(flags&16)!=0?5:(flags&8)!=0?6:(flags&2)!=0?9:(flags&1)!=0?12:3);
}
public static partial class PcAudioCues
{
    public static IReadOnlyList<string> RequiredMusic{get;}=Array.AsReadOnly(new[]{"battle","victory","defeat","music-0-03","music-0-04","music-0-05","music-0-07","music-0-09","music-0-0A","music-0-0B","music-0-0C","music-2-01","music-2-02","music-2-03","music-2-04","music-2-05","music-2-06","music-2-07"});
    public static void ValidateGameBank(PcAudioBank bank)
    {
        if(!bank.Contains(PcFinalFriezaIntro.AudioCue)||!bank.Ids.Contains("menu-open")||!bank.Ids.Contains("menu-open-2")||
            RequiredMusic.Any(id=>!bank.Ids.Contains(id)||(id is "music-2-02" or "music-2-03"?bank.Clip(id).LoopStart is not null:bank.Clip(id).LoopStart is null)))
            throw new InvalidDataException("This PC build needs the matching field, battle and training PCM assets.");
    }
    public static string MenuEffect(PcPhase phase)=>phase==PcPhase.Battle?"menu-open-2":"menu-open";
    public static string? ForSession(PcSession session)
    {
        if (session.ModuleInteraction?.Battle is not null) return "music-2-01";
        var state=session.State;var story=state.Story;
        if (state.Phase == PcPhase.Field && story?.NamekFusion is
            { Cadence: 1, Phase: PcNamekFusionPhase.SpecialFusionMovie } fusion)
        {
            if (fusion.Timer is >= 61 and < 164 or >= 462 and < 542) return null;
            if (fusion.Timer is >= 164 and < 462) return "music-2-01";
        }
        if(session.IslandOwnsMusic)return session.IslandMusic;
        if (session.VictoryPresentationActive) return session.VictoryMusic;
        // Marked ending packs use one counter-owned PCM phrase, including
        // source83's release during END reveal. The optional fight keeps its
        // ordinary battle music after the ending phrase relinquishes control.
        if(session.EndingAudio is not null)return null;
        if(story?.Opening is{} opening)return opening.Phase==PcOpeningPhase.FieldEntry?"music-0-03":opening.Phase==PcOpeningPhase.FadeOut?null:"victory";
        // Scene15 uploads program2 and requests5; its minigame has no ordinary victory cue.
        if(story?.Stage==PcStoryStage.KingKaiTraining||story?.Gravity is{Phase:PcGravityPhase.Training}||
            story?.Piccolo is{Phase:PcNamekPiccoloPhase.TrainingIntroduction or PcNamekPiccoloPhase.Training})return "music-2-05";
        if(story?.Gravity is{Phase:PcGravityPhase.Entry,Timer:>=34}||
            story?.Piccolo is{Phase:PcNamekPiccoloPhase.TrainingEntry,Timer:>=34})return "music-2-05";
        if(story?.Village is not null)return PcVillageAudio.Music(session);
        if(story?.Dodoria is{Phase:PcNamekDodoriaPhase.Beam} beam)return beam.Timer>=194?null:"music-2-01";
        if(story?.Dodoria is{Phase:not PcNamekDodoriaPhase.Battle} dodoria)
            return dodoria.Phase==PcNamekDodoriaPhase.EntryFade?null:"music-0-0C";
        if(story?.GokuShip is{Phase:<=PcGokuShipPhase.PlayerExit})return "music-0-0C";
        if(session.HumanTrainingActive)return "music-2-07";
        // Retained scene03/message276 still carries program2/score1. The
        // scene1A initializer replaces it with program0/score0B afterwards.
        if(story?.Guards is{Phase:PcNamekGuardPhase.Transformation} && session.Data.NamekGuardCinematic is not null)return "music-2-01";
        if(story?.Guards is{RunnerEntryFrame:{} entry})return entry<session.Data.NamekGuardCinematic!.FullFilm!.Runner!.MusicStartFrame?null:"music-2-01";
        if(story?.Guards is{FullMovie:true,CinematicFrame:<127})return "music-2-01";
        // 03:D9B1 restores the planning screen without replacing its program2
        // score. Native12 relinquishes it when the field initializer starts.
        if(story?.Guards is ({EscapeEntryFrame:not null} or {Phase:PcNamekGuardPhase.RunnerEscape} or {EscapeReturnFrame:<43}) &&
            session.Data.NamekGuardCinematic?.Escape is not null)return "music-2-01";
        if(story?.Chase is{RepeatMovie:true,Phase:PcNamekChasePhase.EscapeEntry or PcNamekChasePhase.Escape} or{RepeatMovie:true,Phase:PcNamekChasePhase.EscapeReturn,EscapeFrame:<43})return "music-2-01";
        if(session.GuardCinematicAudio is{} guard)return guard.MusicStopped?null:PcNamekGuardAudio.MusicCue;
        // Encounter55's scene03 introduction (message280) already uploaded
        // program2/score1. Suspending planning for that page keeps its score.
        if(story?.ThirdFrieza is{Phase:PcThirdFriezaPhase.Introduction,SuspendedBattle.Encounter:85})return "music-2-01";
        // Original scene04 retains program2 through third-form rewards,
        // threats, transformation and the optional attack on Dende.
        if(story?.ThirdFrieza?.Phase is (
            PcThirdFriezaPhase.DropReceipt or PcThirdFriezaPhase.TransformThreat or PcThirdFriezaPhase.TransformAnnouncement or
            PcThirdFriezaPhase.TransformPlayback or PcThirdFriezaPhase.DendeDeathPlayback) &&
            session.Data.Transformations?.FinalFormFilm is not null)return "music-2-01";
        if(RestoredFriezaScore(state))return "music-2-01";
        // Retained625/626 keep program2/score1 until the final returned
        // frame requests source84. That frame is NextCaptionRequest.
        if(PcNamekCutawayAudio.MusicOwned(session))return PcNamekCutawayAudio.MusicActive(session)?"music-2-01":null;
        if(session.FinalFriezaIntroActive||state.Story?.FinalFrieza?.Approach is{Stage:0,Frame:<102})return PcFieldMusicRules.Select(PcFieldMusicRules.Flags(state.Map),false).Id;
        if(story?.FinalFrieza is{Phase:PcFinalFriezaPhase.IntroDelay or PcFinalFriezaPhase.Introduction})return "music-2-06";
        // Resolution commits the outcome before its remaining attacks play.
        // Keep the encounter score until the final event has been presented.
        var pendingBattle = state.Battle is { RewardReceipt: null } battle &&
            (battle.Presentation is not null || battle.EventCursor < battle.Events.Count);
        if(state.Phase==PcPhase.Battle || pendingBattle)
        {
            // Source00:9037 always uploads program2, including normal encounters.
            if(story?.FinalFrieza is{Ending:null})return "music-2-06"; // Active script40, not optional ending Vegeta.
            if(story?.Stage==PcStoryStage.PiccoloBattle)return "music-2-07"; // Scene04 explicit request.
            var battleFlags=FieldFlags(session);return battleFlags is{} f&&(f&2)!=0?"music-2-07":"music-2-01";
        }
        if(state.Phase==PcPhase.Defeat&&story?.Stage==PcStoryStage.PiccoloBattle)return "music-2-07";
        if(state.Phase!=PcPhase.Field)return ForPhase(state.Phase);
        if(state.Dialogue?.Script==0x2F&&story is null)return null;
        // Ship interiors carry source1E7=16 and1A1=128, regardless of their saved exterior map.
        if(state.GokuShipField is not null)return "music-0-04";
        if(state.PiccoloField is not null&&story?.Piccolo is not{Phase:PcNamekPiccoloPhase.Entry,Timer:<49})
            return PcFieldMusicRules.Select(2,state.RoomDoor is not null).Id;
        if(story?.GinyuDuo is{Chase:not null} chase&&chase.Phase is PcGinyuDuoPhase.ChaseLanding or PcGinyuDuoPhase.ChaseArrival or PcGinyuDuoPhase.ChaseDialogue or PcGinyuDuoPhase.EarlyGokuRequest)return "music-0-0C";
        // Guru lift, flash and dialogue retain the current field/house score.
        // Namek fusion keeps the field score through dialogue and the movie, including on Continue.
        if(story is not null && story.NamekFusion is null && story.Stage is not(PcStoryStage.FieldEscape or PcStoryStage.FieldSearch or PcStoryStage.NamekCardExchange or PcStoryStage.NamekCaveQuest or PcStoryStage.OptionalTraining or PcStoryStage.NamekGuru or PcStoryStage.NamekHealingTank)&&story.Recovery is null)return null;
        var flags=FieldFlags(session);
        return flags is{} value?PcFieldMusicRules.Select(value,state.RoomDoor is not null).Id:null;
    }
    private static byte? FieldFlags(PcSession session)
    {
        var state=session.State;
        if(state.GokuShipField is not null)return 16;
        if(state.PiccoloField is not null)return 2;
        var map=state.RoomDoor is{} door?session.Data.Rooms.Single(r=>r.Door==door).ExteriorMap:state.Map;
        return map is >=0 and <48?PcFieldMusicRules.Flags(map):null;
    }
}
