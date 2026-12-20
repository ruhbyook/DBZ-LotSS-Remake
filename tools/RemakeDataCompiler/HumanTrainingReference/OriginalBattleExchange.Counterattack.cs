using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Battle.Power;

namespace DbzLotss.RemakeGame;

public sealed partial class OriginalBattleExchange
{
    private bool counterattackConsidered;
    internal byte CounterattackEffect { get; private set; }
    internal byte CounterattackSideState { get; private set; }

    // 05:8BED first checks the defending lane, then BBF1's weak/missed
    // physical-hit gate. The source's separate ordinary follow-up has ended.
    internal bool CanConsiderCounterattack(byte effect, byte flow) =>
        Phase == ExchangePhase.ImpactApplied && !IsCounterattack && !StatusTurn.SkippedAction &&
        actor.CurrentHp > 0 && target.CurrentHp > 0 && (target.SlotFlags & 0x40) != 0 &&
        (context.ModeFlags & 2) == 0 && (Result!.HitCount == 0 || Result.Rank < 2) &&
        (flow & 8) == 0 && target.StatusCounter < 0x80 && actor.ActionId == 0 && effect < 0x20 &&
        !CardBattlePower.IsSpecialCardAttribute(CardBattlePower.GetOriginalCardAttribute(target.CardId)) &&
        context.StagedMode != 2;

    public OriginalBattleExchange? TryPrepareCounterattack(byte currentEffect, byte randomLatch, byte flowFlags)
    {
        RequirePhase(ExchangePhase.ImpactApplied);
        if (counterattackConsidered) throw new InvalidOperationException("Counterattack was already considered.");
        counterattackConsidered = true;
        if (!CanConsiderCounterattack(currentEffect, flowFlags)) return null;
        var m = context.BodySwitch is { } owner ? new EffectVmMemory(owner.Memory.Bytes.Span) : new(new byte[0x20000]);
        OriginalCampaignRecords.WriteRecord(m, context.ActorIsSlot1400 ? 0x1400 : 0x1440, BattleRecordSnapshot.FromRecord(actor));
        OriginalCampaignRecords.WriteRecord(m, context.ActorIsSlot1400 ? 0x1440 : 0x1400, BattleRecordSnapshot.FromRecord(target));
        m.WriteByte(0x14C2, context.ModeFlags); m.WriteByte(0x14C7, flowFlags);
        m.WriteByte(0x14CC, Result!.HitCount); m.WriteByte(0x14CD, Result.Rank);
        m.WriteByte(0x14E8, context.StagedMode); m.WriteByte(0xB7, currentEffect); m.WriteByte(0x2F, randomLatch);
        var effects = data.CreateEffectData();
        if (!new OriginalBattleHitCalculation(effects, m).TryCounterattack()) return null;
        var nextContext = context with
        {
            ActorIsSlot1400 = !context.ActorIsSlot1400,
            ModeFlags = (byte)m.ReadByte(0x14C2), FlowFlags = (byte)m.ReadByte(0x14C7),
            RandomLatch = randomLatch, RepeatCounter = 1,
            AttackScaleModifier = InitialResultCount == 0 ? (byte)1 : context.AttackScaleModifier
        };
        // 8BED supplies one result, then runs the standard (not follow-up)
        // damage entry. Counter mode selects the defender's physical card data.
        var physical = data.ResolveActionChoice(target.CardId, 0, target.CardDefense);
        var next = new OriginalBattleExchange(data, target, actor, physical, nextContext,
            followUpCount: 1, completionKiCost: completionKiCost, counterattack: true,
            completionActor: completionActor ?? actor);
        // Select exactly the source's physical/ratio stream in a private
        // presentation projection; this must not rewrite the gameplay owner.
        m.WriteWord(0x14E4, 0x57); // The counter's startup replaces the prior selected message.
        new OriginalCounterattackPresentation(effects, m).SelectEffect();
        next.CounterattackEffect = (byte)m.ReadByte(0xB7);
        next.CounterattackSideState = (byte)m.ReadByte(0x17D2);
        Continuation = next; Phase = ExchangePhase.Complete;
        return next;
    }
}
