using System.Text.Json.Serialization;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime;

public sealed class PcSuperSaiyanSceneState
{
    public int Version { get; set; } = 1;
    public byte Confirm { get; set; }
    public byte Cancel { get; set; }
}
public sealed partial class PcBattlePresentation
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcSuperSaiyanSceneState? SuperSaiyanScene { get; set; }
}
public sealed partial class PcSession
{
    private PcNativeInteractiveGraphics? superSaiyanDrawingOwner;
    private byte superSaiyanDrawingConfirm,superSaiyanDrawingCancel;
    private (EffectBattleRaster Drawing,PcBattleGraphicsResidency Next,bool Completed,byte[] Sounds)? superSaiyanDrawing;
    public bool NativeSuperSaiyanSceneActive=>State.Battle?.Presentation?.SuperSaiyanScene is not null;
    public EffectCaptionGate? SuperSaiyanSceneGate
    {
        get
        {
            if(State.Battle?.Presentation is not{SuperSaiyanScene:not null,NativeGraphics.Interactive:{} live})return null;
            var module=Content.ResolveNativeBattleGraphics(live.Current.ModuleSha256);
            return new EffectBattleMessages(module.Data,live.Current.Graphics().CreateMemory()).PendingGate;
        }
    }
    public void SetSuperSaiyanSceneInput(bool confirm,bool cancel)
    {
        var scene=State.Battle?.Presentation?.SuperSaiyanScene??throw new InvalidOperationException("No native transformation scene.");
        scene.Confirm=(byte)(confirm?128:0);scene.Cancel=(byte)(cancel?128:0);
    }
    private (EffectBattleRaster Drawing,PcBattleGraphicsResidency Next,bool Completed,byte[] Sounds) PrepareSuperSaiyanScene()
    {
        var p=State.Battle!.Presentation!;var scene=p.SuperSaiyanScene!;var live=p.NativeGraphics!.Interactive!;
        if(ReferenceEquals(live,superSaiyanDrawingOwner)&&scene.Confirm==superSaiyanDrawingConfirm&&scene.Cancel==superSaiyanDrawingCancel&&superSaiyanDrawing is{} cached)return cached;
        var module=Content.ResolveNativeBattleGraphics(live.Current.ModuleSha256);var current=live.Current.Graphics();var sounds=new List<byte>();
        var callbacks=NativeSelectionCallbacks(module,sounds.Add);
        var player=module.CreatePlayer(new EffectActorAnimationSeed(current.CreateMemory().Bytes.Span),current.CreateVideo(),callbacks);
        player.ApplyWrites(current.SettingsWrites());player.SourceFrameCommit=true;player.UpdateBattleHud=true;player.CaptureFullRaster=true;player.FullRasterHeight=PcBattleUiRenderer.Height;
        var messages=new EffectBattleMessages(module.Data,player.Memory,sound:id=>callbacks.DispatchSound(player.Memory,id));
        messages.SetInput(scene.Confirm,scene.Cancel);
        // The NMI consumes the previous drawing's uploads before the message
        // runner prepares new glyphs. One shared step owns body, text and HUD.
        var frame=player.Advance(render:true,afterDrawing:messages.ExecuteTick);
        var next=PcBattleGraphicsResidency.Capture(live.Current.ModuleSha256,player.CaptureResidency());
        var result=(frame.FullRaster??throw new InvalidDataException("Missing transformation drawing."),next,frame.Completed,sounds.ToArray());
        superSaiyanDrawingOwner=live;superSaiyanDrawingConfirm=scene.Confirm;superSaiyanDrawingCancel=scene.Cancel;superSaiyanDrawing=result;
        return result;
    }
    internal byte[]? RenderSuperSaiyanScene()=>NativeSuperSaiyanSceneActive?PrepareSuperSaiyanScene().Drawing.Pixels.ToArray():null;
    private PcBattleEvent? TickSuperSaiyanScene(PcBattleState battle,PcBattlePresentation p)
    {
        var scene=p.SuperSaiyanScene!;var graphics=p.NativeGraphics!;var live=graphics.Interactive!;var gate=SuperSaiyanSceneGate;
        var confirmations=live.Confirmations;
        var acknowledged=gate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation}&&
            (scene.Confirm>=128||scene.Cancel>=128&&gate.Kind==EffectCaptionGateKind.Confirmation);
        if(acknowledged)
        {
            var expected=ActiveSuperSaiyan!.Gates;
            if(p.ConfirmedGates>=expected.Length||expected[p.ConfirmedGates].Message!=gate!.VisualId)throw new InvalidDataException("Transformation caption sequence differs from its owned script.");
            confirmations=[..confirmations,new(gate.VisualId,scene.Confirm,scene.Cancel)];p.ConfirmedGates++;
        }
        var prepared=PrepareSuperSaiyanScene();var steps=checked(live.Steps+1);
        p.NativeGraphics=graphics with{Exit=prepared.Completed?prepared.Next:null,NativeFrames=steps,
            Interactive=new(prepared.Next,steps,prepared.Completed){Confirmations=confirmations,ConsumedConfirmations=confirmations.Length}};
        scene.Confirm=scene.Cancel=0;
        RegisterNativeSelectionSounds(prepared.Sounds);
        // Frame remains a bounded compatibility cursor for older consumers.
        // Native drawing, input and sound requests use the owned scene step.
        var track=ActiveSuperSaiyan!;var ceiling=p.ConfirmedGates<track.Gates.Length?track.Gates[p.ConfirmedGates].Frame:p.Frames-1;
        p.Frame=Math.Min(p.Frame+1,ceiling);
        var memory=prepared.Next.Graphics().CreateMemory();
        State.FrameCounterOffset=unchecked((ushort)(memory.ReadWord(0x51)-State.Ticks));
        State.FieldClockOffset=checked((int)(memory.ReadWord(0x4F)-2-State.Ticks));
        if(!prepared.Completed)return null;
        if(p.ConfirmedGates!=track.Gates.Length)throw new InvalidDataException("Transformation completed without its real caption acknowledgements.");
        CommitNativeGraphicsPresentation(battle,p);
        nativeCompletedGraphicsEvent=p.Event;battle.Presentation=null;return CompleteNativeEscapeExit(battle,p.Event);
    }
    private static void ValidateSuperSaiyanScene(PcContent content,PcSave save,PcBattlePresentation p)
    {
        var scene=p.SuperSaiyanScene!;var battle=save.Battle!;
        if(scene.Version!=1||content.Data.SuperSaiyan?.NativeSceneVersion!=1||p.NativeGraphics?.Interactive is not{} live||live.Completed||
            scene.Confirm is not(0 or 128)||scene.Cancel is not(0 or 128)||p.NativeHeader is not null||p.NativeSkill is not null||p.MotionClip is not null||p.SkillClip is not null||p.PoseTimeline||p.EnemyAttacks||
            p.Event!=battle.EventCursor||p.Event<0||p.Event>=battle.Events.Count||battle.Events[p.Event].Kind!=PcBattleEventKind.SuperSaiyan||p.PlayerIdentity is not(0 or 57 or 58)||p.EnemyIdentity!=56||
            p.SuperSaiyanTrack is not{} index||index<0||index>=content.Data.SuperSaiyan.Tracks.Length||p.Frame<0||p.Frame>=p.Frames||p.ConfirmedGates!=live.Confirmations.Length||save.Dialogue is not null||battle.RewardReceipt is not null||battle.ScouterScan is not null)
            throw new InvalidDataException("Invalid native transformation scene.");
        var track=content.Data.SuperSaiyan.Tracks[index];
        if(track.Player!=p.PlayerIdentity||battle.SuperSaiyanVisuals?.GetValueOrDefault(p.Event)!=new PcSuperSaiyanVisual(track.Player,track.KnockoutMask)||p.Frames!=track.Captions.Length||p.ConfirmedGates>track.Gates.Length||
            !live.Confirmations.Select(x=>(int)x.VisualId).SequenceEqual(track.Gates.Take(p.ConfirmedGates).Select(x=>x.Message)))throw new InvalidDataException("Invalid transformation scene script history.");
    }
}
