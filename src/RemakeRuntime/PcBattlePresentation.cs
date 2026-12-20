namespace DbzLotss.RemakeRuntime;

// Native PC presentation state, independent of battle resolution. These are
// initial PC staging timings; exact source move choreography is separate work.
public sealed partial class PcBattlePresentation
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? PalettePhase {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? EffectPalettePhase {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? MotionClip { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? SkillClip { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool PoseTimeline { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? SuperSaiyanTrack {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int ConfirmedGates {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool CompletionClockResetApplied { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeSelectedSkillPlayback? NativeSkill {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeHeaderPlayback? NativeHeader {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeGraphicsPlayback? NativeGraphics {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeResultPlayback? NativeResult { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcSyougekihaResultCaption? SyougekihaResultCaption { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcTrainingCaptionPlayback? TrainingCaption {get;set;}
    public int Event { get; set; }
    public int Frame { get; set; }
    public int Frames { get; set; }
    public int PlayerIdentity { get; set; }
    public int EnemyIdentity { get; set; }
    public bool EnemyAttacks { get; set; }
}
public sealed partial class PcSession
{
    public bool BattlePresentationActive=>State.Battle?.Presentation is not null;
    public void BeginBattlePresentation()
    {
        if(SaiyanAmbushActive)throw new InvalidOperationException("The scripted contact owns battle presentation.");
        if(BattleRecoveryActive)throw new InvalidOperationException("Finish battle recovery first.");
        var b=State.Battle??throw new InvalidOperationException("No battle is active.");
        if(Data.BattleArtwork is null||b.Presentation is not null||b.RewardReceipt is not null||State.Dialogue is not null||b.ScouterScan is not null||b.EventCursor>=b.Events.Count)
            throw new InvalidOperationException("No battle event is ready for presentation.");
        if(NativeGohanRagePrefix(b,b.EventCursor))AdvanceEvent();
        // New native groups enter source selection for each target. Older
        // grouped Ki requests retain their existing introductory caption.
        if(PcGroupedKiContext.HeaderHasQualifiedContacts(b,b.EventCursor) ||
            NativeGroupCaption(b,b.EventCursor) && b.NativeSkills!.GetValueOrDefault(b.EventCursor+1)?.Header is not null)AdvanceEvent();
        if (TryBeginNativeFirstTurn(b)) return;
        if (TryBeginNativeCardRefusal(b)) return;
        if (TryBeginNativeSelection(b)) return;
        BeginBattlePresentationEffect(null);
        if(b.Presentation is{} training)BeginTrainingCaption(b,training,result:false);
    }
    private void BeginBattlePresentationEffect(PcBattleGraphicsResidency? nativeEntry)
    {
        var b = State.Battle!;
        nativeEntry ??= PrepareNativeImmediateEntry(b);
        if(TryBeginNappaFinale(b,nativeEntry))return;
        var entryMemory = nativeEntry?.Graphics().CreateMemory();
        var entryClock4F = entryMemory?.ReadWord(0x4F) ?? unchecked((ushort)State.Ticks);
        var entryClock51 = entryMemory?.ReadWord(0x51) ?? FrameCounter;
        var e=b.Events[b.EventCursor];
        var player=e.EnemyActor?e.Target:e.Actor;var enemy=e.EnemyActor?e.Actor:e.Target;
        if (b.NativeSkills?.GetValueOrDefault(b.EventCursor) is { } copyRequest && (copyRequest.Copy is not null || copyRequest.BodySwitch is not null || copyRequest.DefenseBoost is not null || copyRequest.MoonSupport is not null))
        {
            player = copyRequest.Player;
            enemy = copyRequest.Enemy;
        }
        var hud=BattleHud;
        var pid=e.Kind==PcBattleEventKind.GohanSupport?9:e.Kind==PcBattleEventKind.YajirobeSupport?83:
            hud.Party[Math.Clamp(player,0,hud.Party.Length-1)].Id;
        var eid=hud.Enemies[Math.Clamp(enemy,0,hud.Enemies.Length-1)].Id;
        int? motion=null;
        if(Data.BattleArtwork.Motion is{} bank&&b.PhysicalVisuals?.TryGetValue(b.EventCursor,out var visual)==true)
        {motion=bank.Find(visual.Effect,visual.Air,e.EnemyActor,visual.Flags,visual.Strong,visual.Result);pid=visual.PlayerIdentity;eid=visual.EnemyIdentity;}
        if (b.SkillVisuals is { } skillVisuals &&
            skillVisuals.GetValueOrDefault(b.EventCursor) is { Scene: PcSyougekihaContext.Scene } pending)
        {
            var entryParity = entryClock4F & 1;
            skillVisuals[b.EventCursor] = pending with
            {
                Context = PcSyougekihaContext.WithEntryParity(pending.Context, entryParity)
            };
        }
        int? skill=null;
        if(Data.BattleArtwork.Skills is{} skills&&b.SkillVisuals?.TryGetValue(b.EventCursor,out var sv)==true)
        {skill=skills.Find(e.EnemyActor?sv.EnemyIdentity:sv.PlayerIdentity,sv.Action,e.EnemyActor,sv.Air,sv.Flags,sv.Result,sv.Context,sv.Scene,sv.Scene is 5 or 12 or 13 or 14 or 15 or 16 or 17 or 18 or 19 or 23&&e.EnemyActor?sv.PlayerIdentity:sv.EnemyIdentity);pid=sv.PlayerIdentity;eid=sv.EnemyIdentity;}
        if(Data.SuperSaiyan is{} scenes&&e.Kind==PcBattleEventKind.SuperSaiyan&&b.SuperSaiyanVisuals?.TryGetValue(b.EventCursor,out var request)==true)
        {
            var track=Array.FindIndex(scenes.Tracks,t=>t.Player==request.Player&&t.KnockoutMask==request.KnockoutMask);
            if(track<0)throw new InvalidDataException("No matching Super Saiyan scene.");
            b.Presentation=new(){Event=b.EventCursor,SuperSaiyanTrack=track,PlayerIdentity=request.Player,EnemyIdentity=eid,Frames=Data.BattleArtwork.Skills!.Clips[scenes.Tracks[track].Clip].Motion.Frames.Length};BeginNativeSuperSaiyanShadow(b,b.Presentation,nativeEntry);ObserveNativeEffectAudioControls(b.Presentation);return;
        }
        var poses=skill is null&&motion is null&&Data.BattleArtwork.Poses is not null&&PhysicalPoseEvent(e)&&(Data.BattleArtwork.LargeActors[pid]&128)==0&&(Data.BattleArtwork.LargeActors[eid]&128)==0;
        // Source palette pulses read elapsed $004F. Field menus reset $0051,
        // retained by FrameCounter, independently of this animation phase.
        var pulse=b.SkillVisuals?.GetValueOrDefault(b.EventCursor);
        var paletteAnimation=skill is{} paletteClip&&Data.BattleArtwork.Skills?.PaletteAnimations?.HasClip(paletteClip)==true&&
            pulse is not null&&PcSkillPaletteData.SupportsOwner(pulse.Scene,pulse.Action);
        b.Presentation=new(){Event=b.EventCursor,MotionClip=motion,SkillClip=skill,PoseTimeline=poses,Frames=skill is{} sc?Data.BattleArtwork.Skills!.Clips[sc].Motion.Frames.Length:motion is{} clip?Data.BattleArtwork.Motion!.Clips[clip].Frames.Length:PresentationFrames(Data,e,poses),
            PlayerIdentity=pid,EnemyIdentity=eid,EnemyAttacks=e.EnemyActor,
            EffectPalettePhase=paletteAnimation?entryClock51&255:null,
            PalettePhase=paletteAnimation||pulse is not null&&(pulse.PlayerPalettePulse|pulse.EnemyPalettePulse)!=0?entryClock4F&7:null};
        TryBeginNativeSelectedSkill(b,b.Presentation,nativeEntry);
        PrepareNativeGraphicsShadow(b,b.Presentation,nativeEntry);
        PrepareLegacySyougekihaHud(b,b.Presentation);
        ObserveNativeEffectAudioControls(b.Presentation);
    }
    public PcBattleEvent? TickBattlePresentation()
    {
        var b=State.Battle??throw new InvalidOperationException("No battle is active.");
        var p=b.Presentation??throw new InvalidOperationException("No presentation is active.");
        if(NappaFinaleActive)return TickNappaFinale(b,p);
        if (p.TrainingCaption is not null) return TickTrainingCaption(b,p);
        if (p.NativeResult is not null) return TickNativeResult(b, p);
        if (p.SyougekihaResultCaption is not null) return TickSyougekihaResult(b, p);
        if (p.NativeHeader is not null) { TickNativeSelection(b,p); return null; }
        if(p.SuperSaiyanScene is not null)return TickSuperSaiyanScene(b,p);
        PrepareLegacySyougekihaHud(b,p);
        TickNativeInteractiveGraphics(p);
        if(SuperSaiyanNeedsConfirmation)return null;
        p.Frame = NextAttackFrame(p);
        if(p.Frame<p.Frames)return null;
        if (p.NativeGraphics?.Interactive is not null)
            CompleteNativeInteractiveGraphics(p);
        ApplyBattleCompletionClockReset(b, p);
        BeginMotionAudioRelease(p);
        CommitNativeGraphicsPresentation(b,p);
        if (BeginTrainingCaption(b,p,result:true)) {p.Frame=p.Frames-1;return null;}
        if (TryBeginNativeResult(b, p)) return null;
        if (TryBeginFiniteSyougekihaNativeResult(b, p)) return null;
        if (TryBeginSyougekihaResult(b, p)) return null;
        nativeCompletedGraphicsEvent = p.Event;
        b.Presentation=null;return CompleteNativeEscapeExit(b,p.Event);
    }
    private static bool HasBattleCompletionClockResetOwner(PcBattleState battle, PcBattlePresentation presentation)
    {
        return presentation.NativeSkill is not null || presentation.SkillClip is not null &&
            battle.SkillVisuals?.GetValueOrDefault(presentation.Event) is { } visual &&
            (visual.Scene == PcOrdinaryBarrageContext.Scene && visual.Action is 3 or 7 ||
             visual.Scene == PcSyougekihaContext.Scene && visual.Action == 1 ||
             visual.Scene == PcGroupedExplosionContext.Scene && visual.Action == 28 ||
             visual.Scene == PcTimeFreezeContext.Scene && visual.Action is PcTimeFreezeContext.Action or PcPsychoBeamContext.Action);
    }

    private void ApplyBattleCompletionClockReset(PcBattleState battle, PcBattlePresentation presentation)
    {
        if (presentation.CompletionClockResetApplied || !HasBattleCompletionClockResetOwner(battle, presentation)) return;
        // 05:CA7D executes after the final picture and before the next NMI.
        // The same transition supports headless picture-only consumers.
        ResetFrameCounterLow((byte)((FrameCounter & 0xF9) | 2));
        presentation.CompletionClockResetApplied = true;
    }

    internal static bool PhysicalPoseEvent(PcBattleEvent e)=>e.Action==0&&e.Kind is PcBattleEventKind.Damage or PcBattleEventKind.FollowUp or PcBattleEventKind.Counterattack or PcBattleEventKind.Pursuit;
    private static int PresentationFrames(PcGameData d,PcBattleEvent e,bool poses)
    {
        if(poses&&d.BattleArtwork?.Poses is{} bank)return Math.Max(42,24+Math.Max(bank.Action(true,0).Poses.Length,e.Missed?0:bank.Action(false,0).Poses.Length));
        return e.Kind is PcBattleEventKind.Transformation or PcBattleEventKind.BodySwitch or PcBattleEventKind.SuperSaiyan or PcBattleEventKind.SpiritCharge or PcBattleEventKind.Copy?60:42;
    }
    private static void ValidateBattlePresentation(PcContent content,PcSave s)
    {
        if(s.Battle?.Presentation is not{} p)return;
        var data=content.Data;
        var b=s.Battle;
        if(p.SuperSaiyanScene is not null && (p.NativeHeader is not null || p.NativeSkill is not null ||
            p.NativeResult is not null || p.SyougekihaResultCaption is not null || p.TrainingCaption is not null ||
            p.CompletionClockResetApplied))throw new InvalidDataException("Transformation has conflicting presentation owners.");
        if(b.NativeSkills?.GetValueOrDefault(p.Event) is{} finale&&NappaFinaleRequest(finale)&&p.NativeGraphics?.Interactive is not null){ValidateNappaFinalePresentation(s);return;}
        ValidateSyougekihaCaption(content,s);
        ValidateTrainingCaption(content,s);
        if (p.NativeResult is not null) { ValidateNativeResult(data,s); return; }
        if (p.NativeHeader is not null) { ValidateNativeSelectionPresentation(data,s); return; }
        if (p.CompletionClockResetApplied && (p.Frame != p.Frames - 1 || !HasBattleCompletionClockResetOwner(b, p)))
            throw new InvalidDataException("Invalid completed battle clock transition.");
        ValidateSkillPalettePhase(data,b,p);
        ValidateSkillEffectPalettePhase(data,b,p);
        if(p.NativeSkill is not null){ValidateNativeSelectedPresentation(data,s);return;}
        if(p.SuperSaiyanScene is not null){ValidateSuperSaiyanScene(content,s,p);return;}
        if(p.SuperSaiyanTrack is{} super)
        {
            if(data.SuperSaiyan is not{} scenes||super<0||super>=scenes.Tracks.Length)throw new InvalidDataException("Invalid Super Saiyan scene index.");
            var track=scenes.Tracks[super];
            if(p.MotionClip is not null||p.SkillClip is not null||p.PoseTimeline||p.EnemyAttacks||p.Event!=b.EventCursor||p.Event<0||p.Event>=b.Events.Count||
                b.Events[p.Event].Kind!=PcBattleEventKind.SuperSaiyan||b.Events[p.Event].EnemyActor||b.SuperSaiyanVisuals?.TryGetValue(p.Event,out var request)!=true||request is null||
                request.Player!=track.Player||request.KnockoutMask!=track.KnockoutMask||p.PlayerIdentity!=track.Player||p.EnemyIdentity!=56||
                p.Frames!=data.BattleArtwork!.Skills!.Clips[track.Clip].Motion.Frames.Length||p.Frame<0||p.Frame>=p.Frames||p.ConfirmedGates<0||p.ConfirmedGates>track.Gates.Length||
                p.ConfirmedGates>0&&track.Gates[p.ConfirmedGates-1].Frame>p.Frame||p.ConfirmedGates<track.Gates.Length&&track.Gates[p.ConfirmedGates].Frame<p.Frame||
                s.Dialogue is not null||b.RewardReceipt is not null||b.ScouterScan is not null)throw new InvalidDataException("Invalid saved Super Saiyan playback.");
            return;
        }
        if(p.ConfirmedGates!=0)throw new InvalidDataException("Orphaned Super Saiyan confirmations.");
        if(p.SkillClip is{} sc)
        {
            if(data.BattleArtwork?.Skills is not{} skills||sc<0||sc>=skills.Clips.Length||p.MotionClip is not null||p.PoseTimeline||p.Event!=b.EventCursor||p.Event<0||p.Event>=b.Events.Count||
                b.SkillVisuals?.TryGetValue(p.Event,out var visual)!=true||visual is null||p.PlayerIdentity!=visual.PlayerIdentity||p.EnemyIdentity!=visual.EnemyIdentity||
                skills.Find(b.Events[p.Event].EnemyActor?visual.EnemyIdentity:visual.PlayerIdentity,visual.Action,b.Events[p.Event].EnemyActor,visual.Air,visual.Flags,visual.Result,visual.Context,visual.Scene,visual.Scene is 5 or 12 or 13 or 14 or 15 or 16 or 17 or 18 or 19 or 23&&b.Events[p.Event].EnemyActor?visual.PlayerIdentity:visual.EnemyIdentity)!=sc||
                p.Frames!=skills.Clips[sc].Motion.Frames.Length||p.Frame<0||p.Frame>=p.Frames||p.EnemyAttacks!=b.Events[p.Event].EnemyActor||s.Dialogue is not null||b.RewardReceipt is not null||b.ScouterScan is not null)
                throw new InvalidDataException("Invalid native skill motion clock.");
            return;
        }
        if(p.MotionClip is{} clip)
        {
            if(data.BattleArtwork?.Motion is not{} bank||clip<0||clip>=bank.Clips.Length||p.PoseTimeline||p.Event!=b.EventCursor||p.Event<0||p.Event>=b.Events.Count||
                b.PhysicalVisuals?.TryGetValue(p.Event,out var visual)!=true||visual is null||p.PlayerIdentity!=visual.PlayerIdentity||p.EnemyIdentity!=visual.EnemyIdentity||
                bank.Find(visual.Effect,visual.Air,b.Events[p.Event].EnemyActor,visual.Flags,visual.Strong,visual.Result)!=clip||p.Frames!=bank.Clips[clip].Frames.Length||
                p.Frame<0||p.Frame>=p.Frames||p.EnemyAttacks!=b.Events[p.Event].EnemyActor||s.Dialogue is not null||b.RewardReceipt is not null||b.ScouterScan is not null)
                throw new InvalidDataException("Invalid native physical motion clock.");
            return;
        }
        if(data.BattleArtwork is null||s.Dialogue is not null||b.RewardReceipt is not null||b.ScouterScan is not null||p.Event!=b.EventCursor||p.Event<0||p.Event>=b.Events.Count||
            p.Frame<0||p.Frame>=p.Frames||p.Frames!=PresentationFrames(data,b.Events[p.Event],p.PoseTimeline)||(p.PoseTimeline&&(data.BattleArtwork.Poses is null||!PhysicalPoseEvent(b.Events[p.Event])))||
            !data.Actors.Any(a=>a.Id==p.PlayerIdentity)||!data.Actors.Any(a=>a.Id==p.EnemyIdentity)||p.EnemyAttacks!=b.Events[p.Event].EnemyActor)
            throw new InvalidDataException("Invalid native battle presentation.");
    }
}
