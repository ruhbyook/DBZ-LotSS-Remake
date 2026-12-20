namespace DbzLotss.RemakeRuntime;

// Bounded actual captured-player Imite owner, qualified by source14354.
// Context includes the copied body and the initialized actual venue.
public static class PcCopyPresentationContext
{
    public const int Scene=19,Result=4,Frames=350,MorphFrame=229,Background=19,Flags=129;
    public static int Create(int copied,int background)=>copied|(background<<7);
    public static int Copied(int context)=>context&127;
    public static bool Valid(int actor,int? target,bool enemy,bool air,int flags,int action,int result,int context)
        =>actor==5&&!enemy&&!air&&flags==Flags&&action==64&&result==Result&&
            // Double BodyChange leaves physical chosenEnemy0 as Ginyu49; the
            // immutable source fixture label says chosen5 but its actual row is49.
            (target==49&&context==Create(1,Background)||target==28&&context==Create(5,Background));
    public static bool Owner(PcSave state)=>state is{Map:17,RoomDoor:null,Flying:false,Battle.Encounter:63};
    public static void Validate(PcGameData data)
    {
        if(data.BattleArtwork?.Skills is not{} bank)return;
        var tracks=bank.Tracks.Where(t=>t.Scene==Scene).ToArray();if(tracks.Length==0)return;
        if(data.BattleArtwork.MapFlags[17]!=Flags||tracks.Length!=2||tracks.Any(t=>!Valid(t.Actor,t.Target,t.Enemy,t.Air,t.Flags,t.Action,t.Result,t.Context))||
            !tracks.Select(t=>t.Context).Order().SequenceEqual(new[]{Create(1,Background),Create(5,Background)}))
            throw new InvalidDataException("Invalid bounded captured Copy content owner.");
        foreach(var track in tracks)
        {
            var clip=bank.Clips[track.Clip];
            if(clip.Motion.Frames.Length!=Frames||!clip.Motion.Cues.SequenceEqual(new[]{new PcMotionCue(108,11),new PcMotionCue(249,139)})||
                clip.Visuals.Frames.Any(f=>f.LeftColumns!=0||f.RightColumns!=0||f.TerrainMask!=0||f.Fills is not[{ }])||
                clip.Effects.Any(f=>f.Shadows is not{Enabled:false,Left:false,Right:false}))
                throw new InvalidDataException("Copy must own the qualified complete source arena and finite clock.");
        }
    }
}

public static class PcCopyPresentationAudio
{
    public static void ValidateBank(PcGameData data,PcAudioBank audio)
    {
        if(data.BattleArtwork?.Skills is not{} bank)return;
        foreach(var index in bank.Tracks.Where(t=>t.Scene==PcCopyPresentationContext.Scene).Select(t=>t.Clip).Distinct())
        {
            var motion=bank.Clips[index].Motion;var key=PcBattleAudioPlayback.Key(motion);
            if(!audio.Contains(key))throw new InvalidDataException("Copy requires its matching finite source sound phrase.");
            var clip=audio.Clip(key);var sceneSamples=checked(motion.Frames.Length*PcAudioBank.SampleRate/60);
            // Qualify the actual exported release. Do not trim or assume it is
            // quiet; an audible tail requires a separately owned saved clock.
            if(clip.LoopStart is not null||clip.Frames<sceneSamples||!clip.Samples.Any(s=>s!=0)||clip.Samples.Skip(sceneSamples*2).Any(s=>s!=0))
                throw new InvalidDataException("Copy sound has an invalid clock or an unowned audible release.");
        }
    }
}

public sealed partial class PcSession
{
    private void RecordCopyVisual(int original,int copied,int selectedEnemy,bool enemy)
    {
        if(original!=5||enemy||!PcCopyPresentationContext.Owner(State)||Data.BattleArtwork is not{Skills:{} bank} art||
            (uint)selectedEnemy>=State.Battle!.Enemies.Count)return;
        var target=State.Battle.Enemies[selectedEnemy].Id;var background=CombatBackgroundIndex(BattleTerrain);
        var context=PcCopyPresentationContext.Create(copied,background);var flags=BattleVisualFlags;
        if(!PcCopyPresentationContext.Valid(5,target,false,State.Flying,flags,64,PcCopyPresentationContext.Result,context)||
            bank.Find(5,64,false,State.Flying,flags,PcCopyPresentationContext.Result,context,PcCopyPresentationContext.Scene,target) is null)return;
        (State.Battle.SkillVisuals??=[]).Add(State.Battle.Events.Count-1,new(64,PcCopyPresentationContext.Result,flags,false,5,target){Scene=PcCopyPresentationContext.Scene,Context=context});
    }
    private static void RetireCompletedCopyVisuals(PcBattleState battle)
    {
        // The bounded Copy clip validates against this round's before/after
        // HUD frames. Retire its display record with that history, only once
        // every event has finished; the copied gameplay body remains intact.
        if (battle.SkillVisuals is not { } visuals) return;
        foreach (var index in visuals.Where(pair => pair.Value.Scene == PcCopyPresentationContext.Scene)
                     .Select(pair => pair.Key).ToArray()) visuals.Remove(index);
        if (visuals.Count == 0) battle.SkillVisuals = null;
    }
    private static void ValidateCopyVisual(PcSave state,PcBattleState battle,int index,PcBattleEvent e,PcSkillVisual v)
    {
        if(!PcCopyPresentationContext.Owner(state)||!PcCopyPresentationContext.Valid(v.PlayerIdentity,v.EnemyIdentity,e.EnemyActor,v.Air,v.Flags,v.Action,v.Result,v.Context)||
            e.Kind!=PcBattleEventKind.Copy||e.EnemyActor||e.Damage!=0||e.Missed||e.Ko||(uint)e.Actor>=state.Party.Count||(uint)e.Target>=battle.Enemies.Count||
            battle.Hud is not{} hud||hud.Frames is null||(uint)(index+1)>=hud.Frames.Count)
            throw new InvalidDataException("Invalid captured Copy saved owner.");
        var before=hud.Frames[index];var after=hud.Frames[index+1];
        if(before?.Party is null||after?.Party is null||before.Enemies is null||after.Enemies is null||(uint)e.Actor>=before.Party.Length||(uint)e.Actor>=after.Party.Length||
            (uint)e.Target>=before.Enemies.Length||before.Party[e.Actor].Id!=5||before.Party[e.Actor].Ki<10||after.Party[e.Actor].Id!=PcCopyPresentationContext.Copied(v.Context)||
            after.Party[e.Actor].Ki!=0||before.Enemies[e.Target].Id!=v.EnemyIdentity||!before.Enemies.SequenceEqual(after.Enemies)||
            !before.Party.Where((_,i)=>i!=e.Actor).SequenceEqual(after.Party.Where((_,i)=>i!=e.Actor)))
            throw new InvalidDataException("Copy display differs from its actual recorded physical source/contact.");
    }
    private PcBattleHudFrame CopyPresentationHud(PcBattleHudFrame before)
    {
        if(State.Battle is not{Presentation:{} p,Hud:{} hud} b||b.SkillVisuals?.TryGetValue(p.Event,out var v)!=true||v.Scene!=PcCopyPresentationContext.Scene||
            p.Frame<PcCopyPresentationContext.MorphFrame)return before;
        var e=b.Events[p.Event];var after=hud.Frames[p.Event+1].Party[e.Actor];var party=before.Party.ToArray();
        // Source3D changes these fields/portrait after228; Ki is zeroed by
        // the completed result at350, owned by the ordinary next HUD boundary.
        party[e.Actor]=party[e.Actor] with{Id=after.Id,Hp=after.Hp,MaxHp=after.MaxHp,Bp=after.Bp};
        return before with{Party=party};
    }
}
