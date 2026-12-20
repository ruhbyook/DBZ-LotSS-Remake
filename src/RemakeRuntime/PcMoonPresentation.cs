namespace DbzLotss.RemakeRuntime;

// Only the actual Guru-Gohan Moon against first-contact Frieza is qualified.
// The clip owns the complete arena; the party HUD and words remain native.
public static class PcMoonPresentationContext
{
    public const int Scene=15,Frames=436,FormFrame=204,ResultFrame=347;
    public static bool Valid(int actor,int? target,bool enemy,bool air,int flags,int action,int result,int context)
        =>actor==66&&target==53&&!enemy&&!air&&flags==1&&action==0&&result==4&&context==0;
    public static void Validate(PcGameData data)
    {
        if(data.BattleArtwork?.Skills is not{} bank)return;
        var tracks=bank.Tracks.Where(t=>t.Scene==Scene).ToArray();if(tracks.Length==0)return;
        if(tracks.Length!=1||!Valid(tracks[0].Actor,tracks[0].Target,tracks[0].Enemy,tracks[0].Air,tracks[0].Flags,tracks[0].Action,tracks[0].Result,tracks[0].Context))throw new InvalidDataException("Invalid bounded Moon transformation content owner.");
        var clip=bank.Clips[tracks[0].Clip];
        if(clip.Motion.Frames.Length!=Frames||clip.Visuals.Frames.Any(f=>f.LeftColumns!=0||f.RightColumns!=0||f.TerrainMask!=0)||
            !clip.Motion.Cues.SequenceEqual(new[]{new PcMotionCue(208,27),new PcMotionCue(346,155)})||
            new[]{328,38}.Any(id=>data.Messages.Count(m=>m.Id==65536+id)!=1||data.Messages.Single(m=>m.Id==65536+id).Operations is not[{Kind:"text",Pages:{Length:>0}}])||
            new[]{66,77,53}.Any(id=>!data.ActorTextNames.TryGetValue(id,out var name)||string.IsNullOrWhiteSpace(name)))
            throw new InvalidDataException("Incomplete Moon transformation frames, sound or native battle text.");
    }
}

public static class PcMoonPresentationAudio
{
    public static void ValidateBank(PcGameData data,PcAudioBank audio)
    {
        if(data.BattleArtwork?.Skills is not{} bank)return;
        foreach(var index in bank.Tracks.Where(t=>t.Scene==PcMoonPresentationContext.Scene).Select(t=>t.Clip).Distinct())
        {
            var motion=bank.Clips[index].Motion;
            if(motion.Frames.Length!=PcMoonPresentationContext.Frames||!motion.Cues.SequenceEqual(new[]{new PcMotionCue(208,27),new PcMotionCue(346,155)}))throw new InvalidDataException("Invalid Moon transformation source sound clock.");
            var id=PcBattleAudioPlayback.Key(motion);
            if(!audio.Contains(id))throw new InvalidDataException("Moon transformation content requires its finite sound phrase.");
            var clip=audio.Clip(id);
            var sceneSamples=checked(motion.Frames.Length*PcAudioBank.SampleRate/60);
            // The finite exporter retains its quiet release padding. Audible
            // samples must all fit the actual saved436-frame owner.
            if(clip.LoopStart is not null||clip.Frames<sceneSamples||!clip.Samples.Any(s=>s!=0)||clip.Samples.Skip(sceneSamples*2).Any(s=>s!=0))throw new InvalidDataException("Invalid finite Moon transformation sound phrase.");
        }
    }
}

public sealed partial class PcSession
{
    private static bool MoonStoryOwner(PcSave save)=>save.Map==22&&!save.Flying&&save.Battle is{Encounter:83}&&
        save.Story is{Stage:PcStoryStage.NamekFirstFrieza,Frieza:{} frieza}&&
        (frieza.Phase==PcFirstFriezaPhase.Battle||frieza is{Phase:PcFirstFriezaPhase.PostFusionBattle,Combat.Phase:PcFriezaCombatPhase.FirstBattle})&&
        save.FirstFriezaField is{TimedEncounter:false};

    private void RecordMoonVisual(int from,int index)
    {
        if(from!=66||(uint)index>=State.Party.Count||!MoonStoryOwner(State)||Data.BattleArtwork is not{Skills:{} bank} art||art.MapFlags[22]!=1||
            State.Battle!.Enemies.Count!=1||State.Battle.Enemies[0].Id!=53||
            bank.Find(66,0,false,false,1,4,0,PcMoonPresentationContext.Scene,53) is null)return;
        (State.Battle.SkillVisuals??=[]).Add(State.Battle.Events.Count-1,new(0,4,1,false,66,53){Scene=PcMoonPresentationContext.Scene});
    }

    private static void ValidateMoonVisual(PcSave save,PcBattleState battle,int index,PcBattleEvent e,PcSkillVisual v)
    {
        if(!MoonStoryOwner(save)||!PcMoonPresentationContext.Valid(v.PlayerIdentity,v.EnemyIdentity,e.EnemyActor,v.Air,v.Flags,v.Action,v.Result,v.Context)||
            e.Kind!=PcBattleEventKind.Transformation||e.Actor!=e.Target||e.Missed||e.Ko||e.Damage!=0||(uint)e.Actor>=save.Party.Count||battle.Enemies.Count!=1)
            throw new InvalidDataException("Invalid Moon transformation event owner.");
        if(battle.Hud is{} hud)
        {
            // These are the actual event fighter boundaries, not party0 or
            // the current body after a later field-reentry form restoration.
            if(hud.Frames is null||(uint)(index+1)>=hud.Frames.Count||hud.Frames[index] is not{} before||hud.Frames[index+1] is not{} after||
                before.Party is null||after.Party is null||(uint)e.Actor>=before.Party.Length||(uint)e.Actor>=after.Party.Length||
                before.Party[e.Actor] is not{Id:66}||after.Party[e.Actor] is not{Id:77}||before.Enemies is not[{Id:53}])
                throw new InvalidDataException("Moon display differs from its recorded event fighter.");
        }
        else if(save.Party[e.Actor].Curve!=1||save.Party[e.Actor].Id is not(66 or 77)||battle.Enemies[0].Id!=53)
            throw new InvalidDataException("Moon display has no historical Gohan event fighter.");
    }

    private bool MoonPresentation(out PcBattlePresentation presentation,out PcBattleEvent contact)
    {
        presentation=null!;contact=null!;
        if(State.Battle is not{Presentation:{} p} b||b.SkillVisuals?.TryGetValue(p.Event,out var v)!=true||v.Scene!=PcMoonPresentationContext.Scene)return false;
        presentation=p;contact=b.Events[p.Event];return true;
    }

    public int? MoonPresentationMessage=>MoonPresentation(out var p,out _)?p.Frame<PcMoonPresentationContext.ResultFrame?328:38:null;
    public string? MoonPresentationCaption
    {
        get
        {
            if(MoonPresentationMessage is not{} id)return null;
            // Battle-family text has its own namespace, separate from field
            // script38/328. Names are inserted as text, never baked pixels.
            var text=Data.Messages.Single(m=>m.Id==65536+id);
            return string.Join(" ",text.Operations.SelectMany(o=>o.Pages??[]).Select(page=>page.Text))
                .Replace("{source}",Data.ActorTextNames[id==328?66:77],StringComparison.Ordinal)
                .Replace("{target}",Data.ActorTextNames[53],StringComparison.Ordinal)
                .Replace('\n',' ');
        }
    }

    private PcBattleHudFrame MoonPresentationHud(PcBattleHudFrame before)
    {
        if(!MoonPresentation(out var p,out var e)||p.Frame<PcMoonPresentationContext.FormFrame)return before;
        var party=before.Party.ToArray();var player=party[e.Actor];
        // D3D6 refreshes the visible body at204; A60C applies BP at347.
        // Resource completion remains owned by the already-resolved round.
        party[e.Actor]=player with{Id=77,Bp=p.Frame<PcMoonPresentationContext.ResultFrame?player.Bp:player.Bp*10&0xFFFFFF};
        return before with{Party=party};
    }
}
