using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

// Shared finite-scene message clock (the saved property name remains compatible).
// A source message clock only. The committed battle event remains immutable;
// restoring this owner never selects an attack or rolls damage again.
public sealed record PcSyougekihaResultCaption(int Steps, byte CaptionSpeed = 0)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public byte[]? Memory {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte Confirm {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte Cancel {get;init;}
}

public sealed partial class PcSession
{
    private PcBattlePresentation? syougekihaCaptionPresentation;
    private PcSyougekihaResultCaption? syougekihaCaptionResult;
    private byte[]? syougekihaCaptionPixels;

    private static bool FiniteHeldRaditzBeam(PcBattleState battle, PcBattlePresentation p)
        => battle.Encounter == 5 && (uint)p.Event < battle.Events.Count &&
           battle.Events[p.Event] is { Kind: PcBattleEventKind.Damage, EnemyActor: false, Action: 9 } &&
           battle.SkillVisuals?.GetValueOrDefault(p.Event) is
               { Scene: 2, PlayerIdentity: 1, EnemyIdentity: 2 };

    private static bool FiniteOrdinaryBeam(PcBattleState battle, PcBattlePresentation p)
        => (uint)p.Event < battle.Events.Count &&
           battle.Events[p.Event] is {Kind:PcBattleEventKind.Damage, Action:1 or 3 or 6 or 7 or 8 or 9} &&
           battle.SkillVisuals?.GetValueOrDefault(p.Event) is {Scene:0 or PcNormalMenuSkillContext.Scene};

    private static bool FiniteOrdinaryPhysical(PcBattleState battle,PcBattlePresentation p)
        => p.MotionClip is not null && p.NativeSkill is null && p.NativeGraphics is null &&
           (uint)p.Event < battle.Events.Count &&
           battle.Events[p.Event] is {Kind:PcBattleEventKind.Damage or PcBattleEventKind.Counterattack,Action:0} &&
           battle.PhysicalVisuals?.ContainsKey(p.Event) == true;

    internal bool FinitePhysicalAttackPlaying
        => State.Battle is {} battle && battle.Presentation is {} p &&
           p.SyougekihaResultCaption is null && FiniteOrdinaryPhysical(battle,p);

    private static bool RetainsFiniteResult(PcBattleState battle,PcBattlePresentation p)
        => FiniteHeldRaditzBeam(battle,p) || FiniteOrdinaryBeam(battle,p) || FiniteOrdinaryPhysical(battle,p);

    private static bool FiniteSyougekihaMovieOwner(PcContent content, PcBattleState battle, PcBattlePresentation p)
        => content.Data.BattleUi?.Results is not null && content.NativeBattleGraphics is not null &&
           p.NativeHeader is null && p.NativeResult is null &&
           (p.SkillClip is not null || FiniteOrdinaryPhysical(battle,p)) && (uint)p.Event < battle.Events.Count &&
           (RetainsFiniteResult(battle, p) ||
            battle.Events[p.Event] is {Kind: PcBattleEventKind.Damage, EnemyActor: false, Action: 1} &&
            battle.SkillVisuals?.GetValueOrDefault(p.Event) is {Scene: PcSyougekihaContext.Scene});

    private static bool FiniteSyougekihaCaptionOwner(PcContent content, PcBattleState battle, PcBattlePresentation p)
        => FiniteSyougekihaMovieOwner(content,battle,p) && (!battle.Events[p.Event].Ko || RetainsFiniteResult(battle,p));

    private static IEffectGraphicsData SyougekihaMessageData(PcContent content)
        => new BattleMessageResources(new(content.Data.BattleUi!.Results!.Resources,
            [new EffectGraphicsReplacement(0x088000, content.Data.BattleUi.Font)]),
            content.NativeBattleGraphics!.Data);

    private static int SyougekihaResultScript(PcBattleState battle, PcBattlePresentation p)
    {
        // 05:A435 consumes the staged effect28 result after the complete
        // held-beam movie; ordinary finite beams retain their hit/rank result.
        if (FiniteHeldRaditzBeam(battle,p)) return battle.Events[p.Event].Ko ? 0x67 : 1;
        var value = battle.Events[p.Event];
        if(FiniteOrdinaryPhysical(battle,p))
        {
            var result=battle.PhysicalVisuals![p.Event].Result;
            var physicalRank=Math.Max(0,result-1);
            var message=result==0?4:physicalRank==0?7:physicalRank==1||value.Damage==0?3:1;
            return message==1&&value.Ko
                ? p.EnemyAttacks?2:battle.Encounter is 0x53 or 0x54 or 0x55 or 0x57 or 0x59?1:0x67
                : message;
        }
        var visual = battle.SkillVisuals![p.Event];
        // Same source A435/A581 ordinary-result decision as TryBeginNativeResult.
        var hits = FiniteOrdinaryBeam(battle,p) ? visual.Result==0?0:1 : PcSyougekihaContext.Hits(visual.Context);
        var rank = FiniteOrdinaryBeam(battle,p) ? Math.Max(0,visual.Result-1) : PcSyougekihaContext.RawRank(visual.Context);
        var script = hits == 0 ? 4 : rank == 0 ? 7 : rank == 1 || value.Damage == 0 ? 3 : 1;
        return script == 1 && value.Ko && battle.Encounter is not (0x53 or 0x54 or 0x55 or 0x57 or 0x59)
            ? 0x67 : script;
    }

    private static EffectVmMemory StartSyougekihaMessage(PcContent content, PcBattleState battle,
        PcBattlePresentation p, bool result)
    {
        var memory = new EffectVmMemory(new byte[0x20000]);
        memory.WriteByte(0x1401, p.PlayerIdentity);
        memory.WriteByte(0x1441, p.EnemyIdentity);
        memory.WriteByte((p.EnemyAttacks?0x1440:0x1400)+0x12, battle.Events[p.Event].Action);
        memory.WriteByte(0x14C2,p.EnemyAttacks?1:0);
        if(FiniteOrdinaryPhysical(battle,p))memory.WriteByte(0xB6,p.EnemyAttacks?3:4);
        // Match EffectBattleEntryInitializer. ClearForNext redraws this window
        // inside the tilemap, even on the last few ticks of a damage message.
        memory.WriteByte(0xD66, 0x1D);
        memory.WriteByte(0x61, 1);
        memory.WriteByte(0x1D0, result ? p.SyougekihaResultCaption?.CaptionSpeed ?? 0 : 0);
        var damage = battle.Events[p.Event].Damage;
        memory.WriteWord(0x14CF, damage); memory.WriteByte(0x14D1, damage >> 16);
        var data = SyougekihaMessageData(content);
        var launcher = new EffectBattleVisualScript(data, memory);
        launcher.InitializeBattleTable();
        // 1D:8E3A names the actual selected action, including Piccolo's
        // ordinary and held beam variants. The basic Ki attack alone uses6.
        launcher.StartSelected(result ? SyougekihaResultScript(battle, p) : data.ReadByte(0x1D8E3A+battle.Events[p.Event].Action));
        if (result) new EffectBattleResultNumber(memory).FormatPendingDamage();
        return memory;
    }

    private static EffectVmMemory SyougekihaResultMemory(PcContent content, PcBattleState battle,
        PcBattlePresentation p, int steps)
    {
        if (RetainsFiniteResult(battle,p) && p.SyougekihaResultCaption?.Memory is{} retained)
        {
            var restored = new EffectVmMemory(retained);
            // Old in-progress results defaulted to field menu 0. Keep the
            // message clock and repair its window, including an already drawn edge.
            if (restored.ReadByte(0xD66) == 0)
            {
                restored.WriteByte(0xD66, 0x1D);
                if (restored.ReadWord(0x35D2) == 0x2836)
                    new EffectMessageWindows(SyougekihaMessageData(content), restored).Redraw();
            }
            return restored;
        }
        if (steps is < 0 or > 1024) throw new InvalidDataException("Invalid finite result caption clock.");
        var memory = StartSyougekihaMessage(content, battle, p, true);
        var messages = new EffectBattleMessages(SyougekihaMessageData(content), memory, sound: _ => { });
        for (var tick = 0; tick < steps; tick++)
        {
            if (!messages.Active || messages.PendingGate is not null)
                throw new InvalidDataException("Finite result caption passed its source completion boundary.");
            messages.ExecuteTick();
            memory.WriteWord(0x4F, tick + 1); memory.WriteWord(0x51, tick + 1);
        }
        return memory;
    }

    private byte[]? RenderSyougekihaCaption()
    {
        if (State.Battle is not {} battle || battle.Presentation is not {} p ||
            !FiniteSyougekihaMovieOwner(Content, battle, p)) return null;
        // Ordinary physical attacks have no action-name caption. Their committed
        // damage is displayed only after the finite motion reaches readiness.
        if(FiniteOrdinaryPhysical(battle,p) && p.SyougekihaResultCaption is null)return null;
        if (p.NativeSkill is null && !RetainsFiniteResult(battle,p) && p.NativeGraphics is {Exit:not null} && p.SyougekihaResultCaption is null)
        {
            _=RenderNativeBattleFull();
            return fullRasterMovie?.RenderCaption(p.Frame);
        }
        if (ReferenceEquals(p, syougekihaCaptionPresentation) &&
            ReferenceEquals(p.SyougekihaResultCaption, syougekihaCaptionResult)) return syougekihaCaptionPixels;
        var data = SyougekihaMessageData(Content);
        EffectVmMemory memory;
        if (p.SyougekihaResultCaption is {} result)
        {
            memory = SyougekihaResultMemory(Content, battle, p, result.Steps);
            // Like RenderNativeResultCaption, drawing observes the next shared
            // message tick before the private actor drawing pass.
            new EffectBattleMessages(data, memory, sound: _ => { }).ExecuteTick();
        }
        else
        {
            memory = StartSyougekihaMessage(Content, battle, p, false);
            var messages = new EffectBattleMessages(data, memory, sound: _ => { });
            var reachedEffect = false;
            for (var tick = 0; tick < 1024; tick++)
            {
                messages.ExecuteTick();
                // Exact05:894A boundary retained by EffectBattleSelectionLifecycle:
                // selected Ki holds the fully drawn action name at timer1.
                if (memory.ReadWord(0x726) == 1)
                {
                    memory.WriteWord(0x726, 0xFFFF);
                    reachedEffect = true;
                    break;
                }
                if (!messages.Active || messages.PendingGate is not null) break;
            }
            if (!reachedEffect) throw new InvalidDataException("Syougekiha lost its source action-name wait.");
        }
        syougekihaCaptionPresentation = p;
        syougekihaCaptionResult = p.SyougekihaResultCaption;
        return syougekihaCaptionPixels = new EffectBattleCaptionLayer(data).Render(memory);
    }

    private bool TryBeginSyougekihaResult(PcBattleState battle, PcBattlePresentation p)
    {
        if (!FiniteSyougekihaCaptionOwner(Content, battle, p)) return false;
        // The qualified movie ends at source actor readiness. The source A435
        // result starts here, rather than announcing damage over the attack.
        p.Frame = p.Frames - 1;
        p.SyougekihaResultCaption = new(0, checked((byte)TextSpeed));
        if (RetainsFiniteResult(battle,p))
            p.SyougekihaResultCaption = p.SyougekihaResultCaption with
                {Memory=StartSyougekihaMessage(Content,battle,p,true).Bytes.ToArray()};
        return true;
    }

    private PcBattleEvent? TickSyougekihaResult(PcBattleState battle, PcBattlePresentation p)
    {
        var saved = p.SyougekihaResultCaption!;
        var memory = SyougekihaResultMemory(Content, battle, p, saved.Steps);
        var sounds = new List<byte>();
        var messages = new EffectBattleMessages(SyougekihaMessageData(Content), memory, sound: sounds.Add);
        messages.SetInput(saved.Confirm,saved.Cancel);
        messages.ExecuteTick();
        RegisterNativeSelectionSounds(sounds);
        if (messages.PendingGate is not null && !RetainsFiniteResult(battle,p))
            throw new InvalidDataException("Ordinary Syougekiha result unexpectedly requires a choice.");
        if (messages.Active)
        {
            memory.WriteWord(0x4F,memory.ReadWord(0x4F)+1);
            memory.WriteWord(0x51,memory.ReadWord(0x51)+1);
            p.SyougekihaResultCaption = saved.Memory is null
                ? new(checked(saved.Steps + 1), saved.CaptionSpeed)
                : saved with {Memory=memory.Bytes.ToArray(),Confirm=0,Cancel=0};
            return null;
        }
        nativeCompletedGraphicsEvent = p.Event;
        battle.Presentation = null;
        return CompleteNativeEscapeExit(battle, p.Event);
    }

    private static void ValidateSyougekihaCaption(PcContent content, PcSave state)
    {
        if (state.Battle?.Presentation is not {SyougekihaResultCaption: {} result} p) return;
        var battle = state.Battle;
        if (!FiniteSyougekihaCaptionOwner(content, battle, p) || p.Frame != p.Frames - 1 ||
            (HasBattleCompletionClockResetOwner(battle,p) && !p.CompletionClockResetApplied) || result.Steps is < 0 or > 1024 || result.CaptionSpeed > 4)
            throw new InvalidDataException("Orphaned finite Syougekiha result caption.");
        var memory = SyougekihaResultMemory(content, battle, p, result.Steps);
        var messages = new EffectBattleMessages(SyougekihaMessageData(content), memory, sound: _ => { });
        if (!messages.Active || messages.PendingGate is not null && !RetainsFiniteResult(battle,p) ||
            (RetainsFiniteResult(battle,p) ? result.Memory?.Length != 0x20000 : result.Memory is not null || result.Confirm!=0 || result.Cancel!=0))
            throw new InvalidDataException("Finite result caption has completed or has invalid retained input.");
    }
}
