using System.Text.Json.Serialization;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

public sealed record PcNativeResultPlayback(PcBattleGraphicsResidency Current, int Steps = 0)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public byte Confirm { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool SourceFrameCommit { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool PursuitIntro { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool CardRefusal { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool OrdinaryRefusalArena { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public byte Cancel { get; init; }
}

public sealed partial class PcSession
{
    internal sealed class BattleMessageResources(EffectGraphicsData messages, EffectGraphicsData graphics) : IEffectGraphicsData
    {
        public byte ReadByte(int address) => messages.TryReadByte(address, out var value) ? value : graphics.ReadByte(address);
        public int ReadWord(int address) => ReadByte(address) | ReadByte(address + 1) << 8;
        public int ImpactResourcePointer(byte tier) => graphics.ImpactResourcePointer(tier);
        public ReadOnlyMemory<byte>? PlanarReplacement(int address) => messages.PlanarReplacement(address) ?? graphics.PlanarReplacement(address);
    }

    private IEffectGraphicsData BattleResultMessageData() => new BattleMessageResources(
        new(Data.BattleUi!.Results!.Resources, [new EffectGraphicsReplacement(0x088000, Data.BattleUi.Font)]),
        Content.NativeBattleGraphics!.Data);

    // These source A581 effects have status, form, resource or other result-specific handling.
    // All remaining admitted ordinary effects fall through A435 to damage/knockout captions.
    private static bool UsesOrdinaryDamageResult(PcNativeSelectedSkillRequest request)
        => request.Action == 0 || request.Effect is >= 0x20 and < 0x70 &&
            request.Effect is not (0x23 or 0x2A or 0x2B or 0x39 or 0x3D or 0x3E or
                0x40 or 0x41 or 0x44 or 0x4B or 0x4C or 0x4D or 0x4E or 0x50 or 0x51 or 0x52 or
                0x54 or 0x55 or 0x56 or 0x59 or 0x5A or 0x5B or 0x5E or 0x5F);

    private static bool HasOrdinaryNativeResult(PcNativeSelectedSkillRequest request, PcBattleEvent value)
        => UsesOrdinaryDamageResult(request) &&
            (request.Header is not null && value.Kind == PcBattleEventKind.Damage ||
             request.PhysicalEntry is not null && value.Kind is PcBattleEventKind.FollowUp or PcBattleEventKind.Counterattack or PcBattleEventKind.Pursuit ||
             request.HelperSupport?.Actor.CardId == 83 && value.Kind == PcBattleEventKind.YajirobeSupport);

    // 05:A581/A602 use 0B/0C for effects23/3E and21/0C for39.
    // A6xx effect41 always selects30; A7xx effect50 forces rank2 on a hit.
    // A8E9 selects a packed high message for nonzero hits and rank>=2.
    // CommitRound already owns status/Ki/RNG; this is private message playback.
    private static bool ImmediateStatusAction(int action) => action is 4 or 26 or 31 or 34 or 49;

    private static bool HasImmediateStatusResult(PcNativeSelectedSkillRequest request, PcBattleEvent value)
        => request.Header is not null &&
            (request.Action == 4 && request.Effect == 0x23 && value.Kind == PcBattleEventKind.SolarFlare ||
             request.Action == 31 && request.Effect == 0x3E && value.Kind == PcBattleEventKind.Paralysis ||
             request.Action == 26 && request.Effect == 0x39 && value.Kind == PcBattleEventKind.Paralysis ||
             request.Action == 34 && request.Effect == 0x41 && value.Kind == PcBattleEventKind.TimeFreeze ||
             request.Action == 49 && request.Effect == 0x50 && value.Kind == PcBattleEventKind.PsychoBeam);

    private static (int Message, int Flags) ImmediateStatusResult(PcNativeSelectedSkillRequest request)
    {
        var strong = request.Result.Hits != 0 && request.Result.Rank >= 2;
        return request.Action switch
        {
            4 or 31 => (strong ? 0x0B : 0x0C, 0x80),
            26 => (strong ? 0x21 : 0x0C, 0x10),
            34 => (0x30, 4),
            49 => (request.Result.Hits != 0 ? 0x21 : 0x0C, 2),
            _ => throw new InvalidDataException("Unqualified native status result.")
        };
    }

    private static bool HasGiantTransformationResult(PcNativeSelectedSkillRequest request, PcBattleEvent value)
        => request.Header is not null && request.Action == 30 && request.Effect == 0x3D &&
            value.Kind == PcBattleEventKind.Transformation;

    private static bool HasNativeResult(PcNativeSelectedSkillRequest request, PcBattleEvent value)
        => HasOrdinaryNativeResult(request, value) || HasImmediateStatusResult(request, value) ||
            HasGiantTransformationResult(request, value);

    private bool TryBeginNativeResult(PcBattleState battle, PcBattlePresentation previous, bool certifiedFiniteResult = false)
    {
        if (Data.BattleUi?.Results is null ||
            battle.NativeSkills?.GetValueOrDefault(previous.Event) is not { } request ||
            !HasNativeResult(request, battle.Events[previous.Event]) ||
            !certifiedFiniteResult && previous.NativeSkill is null && !(HasImmediateStatusResult(request, battle.Events[previous.Event]) && previous.NativeGraphics is { Exit: not null }) && previous.NativeResult is not {PursuitIntro:true} && !(previous.NativeHeader is not null && request.PhysicalEntry?.Kind == EffectPhysicalContinuationKind.Counter) ||
            battle.NativeGraphicsResidency is not { } resident)
            return false;
        var memory = resident.Graphics().CreateMemory();
        if (request.PhysicalEntry?.Kind==EffectPhysicalContinuationKind.Pursuit &&
            previous.NativeResult is null && memory.ReadByte(0x71B)!=0)
        {
            if(memory.ReadWord(0x14E4)!=0xED)
                throw new InvalidDataException("Pursuit lost its source ED caption.");
            battle.Presentation=new()
            {
                Event=previous.Event,Frames=1,PlayerIdentity=previous.PlayerIdentity,
                EnemyIdentity=previous.EnemyIdentity,EnemyAttacks=previous.EnemyAttacks,
                NativeResult=new(resident.OwnedCopy())
                    {PursuitIntro=true,SourceFrameCommit=previous.NativeSkill!.SourceFrameCommit}
            };
            return true;
        }
        var side = request.EnemyAttacks ? 1 : 0;
        var target = side == 0 ? 0x1440 : 0x1400;
        var value = battle.Events[previous.Event];
        var status = HasImmediateStatusResult(request, value);
        var statusResult = status ? ImmediateStatusResult(request) : default;
        var transformedGiant = HasGiantTransformationResult(request, value);
        if (transformedGiant)
        {
            // 05:A61D accepts command68's displayed form, multiplies the
            // active BP by ten and addresses the active actor in caption26.
            var active = side == 0 ? 0x1400 : 0x1440;
            memory.WriteByte(active + 1, memory.ReadByte(active + 0x20));
            var power = memory.ReadLong(active + 7) * 10 & 0xFFFFFF;
            memory.WriteWord(active + 7, power);
            memory.WriteByte(active + 9, power >> 16);
        }
        var restoredGiant = request.HelperSupport is { Actor.CardId: 83 } helper &&
            PcGiantForms.IsGiant(request.Enemies.Single(row => row.Index == request.Enemy).Record.CardId) &&
            helper.TargetAfter.CardId == PcGiantForms.NormalIdentity(
                request.Enemies.Single(row => row.Index == request.Enemy).Record.CardId);
        // 05:A52E precedes the hit/rank test after command67 restores the
        // displayed identity. Use the source form-restoration caption40.
        if (restoredGiant)
        {
            var after = request.HelperSupport!.TargetAfter;
            memory.WriteByte(target, after.SlotFlags);
            memory.WriteByte(target + 1, after.CardId);
            memory.WriteByte(target + 0x20, after.CardId);
            memory.WriteWord(target + 7, (int)after.BaseBattlePower);
            memory.WriteByte(target + 9, (int)(after.BaseBattlePower >> 16));
        }
        var message = transformedGiant ? 0x26 : restoredGiant ? 0x40 : status ? statusResult.Message :
            request.Result.Hits == 0 ? 4 : request.Result.Rank == 0 ? 7 :
            request.Result.Rank == 1 || value.Damage == 0 ? 3 : 1;
        memory.WriteByte(0xB6, transformedGiant ? side + 3 : (side ^ 1) + 3);
        // 05:A8BD: effect32 keeps the ordinary hit/damage caption, then
        // marks its cutting result8020. It is not a status-only result.
        var cuttingResult = !status && !restoredGiant && !transformedGiant && request.Effect == 0x32;
        // 05:A5DD: both Sokidan sizes set flag20 and return to the ordinary
        // damage/miss/knockout path. They do not replace its result caption.
        var spiritBallResult = !status && !restoredGiant && !transformedGiant && request.Effect is 0x36 or 0x37;
        memory.WriteByte(0x1527, transformedGiant ? 8 : cuttingResult || spiritBallResult ? 0x20 : statusResult.Flags);
        memory.WriteByte(0x1528, cuttingResult ? 0x80 : 0);
        if (message == 1)
        {
            memory.WriteWord(target + 3, Math.Max(0, memory.ReadWord(target + 3) - value.Damage));
            if (value.Ko)
            {
                memory.WriteWord(target + 3, 0);
                memory.WriteByte(target, memory.ReadByte(target) & 0xBF);
                memory.WriteByte(target == 0x1400 ? 0x153B : 0x153C, 0x83);
                new EffectBattleSetup(memory).Start(0x1E);
                message = side != 0 ? 2 : battle.Encounter is 0x53 or 0x54 or 0x55 or 0x57 or 0x59 ? 1 : 0x67;
            }
        }
        var data = BattleResultMessageData();
        new EffectBattleVisualScript(data, memory).StartSelected(message);
        if (!status && !restoredGiant && !transformedGiant) new EffectBattleResultNumber(memory).FormatPendingDamage();
        memory.WriteByte(0xAC, 0); memory.WriteByte(0xAB, memory.ReadByte(0xAB) + 1);
        var graphics = resident.Graphics();
        var current = new EffectBattleGraphicsResidency(memory.Bytes.Span, graphics.CreateVideo(), graphics.CopyScreens(), graphics.CopyTiles());
        battle.Presentation = new()
        {
            Event = previous.Event, Frame = 0, Frames = 1,
            PlayerIdentity = previous.PlayerIdentity, EnemyIdentity = previous.EnemyIdentity,
            EnemyAttacks = previous.EnemyAttacks,
            NativeResult = new(PcBattleGraphicsResidency.Capture(resident.ModuleSha256, current))
            { SourceFrameCommit = previous.NativeSkill?.SourceFrameCommit ?? previous.NativeResult?.SourceFrameCommit ?? previous.NativeHeader is not null }
        };
        return true;
    }

    private (EffectBattleFramePlayer Player, EffectBattleMessages Messages) ResultPlayer(PcNativeResultPlayback state, Action<byte>? sound = null)
    {
        if (state.CardRefusal) return CardRefusalPlayer(state, sound);
        var graphics = state.Current.Graphics();
        var module = Content.ResolveNativeBattleGraphics(state.Current.ModuleSha256);
        var player = module.CreatePlayer(new EffectActorAnimationSeed(graphics.CreateMemory().Bytes.Span), graphics.CreateVideo(),
            NativeSelectionCallbacks(module, sound));
        player.ApplyWrites(graphics.SettingsWrites());
        player.CaptureFullRaster = true; player.FullRasterHeight = PcBattleUiRenderer.Height;
        player.SourceFrameCommit = state.SourceFrameCommit;
        player.UpdateBattleHud = true;
        if(CurrentCometResult())player.CaptionTileLayout=new PcPurpleCometCaptionLayout(BattleResultMessageData()).Arrange;
        var messages = new EffectBattleMessages(BattleResultMessageData(), player.Memory, sound: id => sound?.Invoke(id));
        messages.SetInput(state.Confirm, state.Cancel);
        return (player, messages);
    }

    private EffectCaptionGate? NativeResultGate(PcNativeResultPlayback state)
        => ResultPlayer(state).Messages.PendingGate;

    private PcBattleEvent? TickNativeResult(PcBattleState battle, PcBattlePresentation presentation)
    {
        var saved = presentation.NativeResult!;
        if (saved.CardRefusal) return TickNativeCardRefusal(battle, presentation);
        var sounds = new List<byte>();
        var (player, messages) = ResultPlayer(saved, sounds.Add);
        messages.ExecuteTick();
        var frame = player.Advance(render: false);
        if (frame.Completed && player.Memory.ReadWord(0x726) == 0xFFFF) player.Memory.WriteWord(0x726, 60);
        RegisterNativeSelectionSounds(sounds);
        if (frame.Completed && !messages.Active)
        {
            player.Memory.WriteByte(0xAC, 0); player.Memory.WriteByte(0xAB, player.Memory.ReadByte(0xAB) + 1);
            battle.NativeGraphicsResidency = PcBattleGraphicsResidency.Capture(saved.Current.ModuleSha256,CurrentCometResult()?new PcPurpleCometCaptionLayout(BattleResultMessageData()).ArrangeResidency(player.CaptureResidency()):player.CaptureResidency());
            if(saved.PursuitIntro && TryBeginNativeResult(battle,presentation))return null;
            nativeCompletedGraphicsEvent = presentation.Event;
            battle.Presentation = null;
            return AdvanceEvent();
        }
        if (frame.Completed)
        {
            player.Memory.WriteWord(0x4F, player.Memory.ReadWord(0x4F) + 1);
            player.Memory.WriteWord(0x51, player.Memory.ReadWord(0x51) + 1);
        }
        presentation.NativeResult = saved with { Current = PcBattleGraphicsResidency.Capture(saved.Current.ModuleSha256, player.CaptureResidency()), Steps = checked(saved.Steps + 1), Confirm = 0, Cancel = 0 };
        return null;
    }

    private EffectBattleRaster? RenderNativeResultFull()
    {
        var state = State.Battle?.Presentation?.NativeResult;
        if (state is null) return null;
        var (player, messages) = ResultPlayer(state);
        messages.ExecuteTick();
        return state.CardRefusal ? DrawNativeCardRefusal(player,render: true).FullRaster : player.Advance(render: true).FullRaster;
    }

    private byte[]? RenderNativeResultCaption()
    {
        var state = State.Battle?.Presentation?.NativeResult;
        if (state is null) return null;
        var (player, messages) = ResultPlayer(state);
        messages.ExecuteTick();
        return new EffectBattleCaptionLayer(BattleResultMessageData()).Render(CurrentCometResult()?new PcPurpleCometCaptionLayout(BattleResultMessageData()).DisplayMemory(player.Memory):player.Memory);
    }

    private bool CurrentCometResult()=>State.Battle is{Presentation:{} p} b&&b.NativeSkills?.GetValueOrDefault(p.Event)?.Action==41;

    private static void ValidateNativeResult(PcGameData data, PcSave state)
    {
        if(state.Battle!.Presentation!.NativeResult is{OrdinaryRefusalArena:true,CardRefusal:false})throw new InvalidDataException("Ordinary refusal arena requires its refusal owner.");
        if (state.Battle!.Presentation!.NativeResult!.CardRefusal) { ValidateNativeCardRefusal(data, state); return; }
        var battle = state.Battle!; var p = battle.Presentation!; var result = p.NativeResult!;
        if (p.Event != battle.EventCursor || (uint)p.Event >= battle.Events.Count || p.Frame != 0 || p.Frames != 1 ||
            p.NativeSkill is not null || p.NativeHeader is not null || p.NativeGraphics is not null || p.MotionClip is not null ||
            p.SkillClip is not null || p.PoseTimeline || p.SuperSaiyanTrack is not null || result.Steps < 0 ||
            battle.NativeSkills?.GetValueOrDefault(p.Event) is not { } request ||
            !HasNativeResult(request, battle.Events[p.Event]) || state.Dialogue is not null || battle.RewardReceipt is not null)
            throw new InvalidDataException("Invalid saved native result caption.");
        var graphics=result.Current.Graphics();
        if(result.PursuitIntro && (request.PhysicalEntry?.Kind!=EffectPhysicalContinuationKind.Pursuit ||
            graphics.CreateMemory().ReadWord(0x14E4)!=0xED))
            throw new InvalidDataException("Orphaned pursuit caption continuation.");
    }
}
