using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// Shared record/inventory ownership for Body Switch. The public battle adapter
// must supply and journal this state before admitting the skill.
internal sealed partial class OriginalBodySwitchExchangeState
{
    private readonly OriginalEffectData data;
    private readonly IReadOnlyList<BattleRecord> players, enemies;
    private BattleRecord? actor, target;
    private OriginalExchangeContext? context;
    private bool applied, completed, progressed;
    private bool forcedBodySwitchHandoff;
    private int? explosionGuest;
    private OriginalDivisionRegisters? kiDrainDivision;
    private bool ordinarySkillImpact;
    private bool defenseBoostPrepared;
    private bool copyPrepared;
    internal OriginalCopyAnimationSource? CopySource { get; private set; }
    internal byte DefenseBoostRecipient => (byte)Memory.ReadByte(0x14D5);
    internal bool DefenseBoostIsSelectedEnemy => Memory.ReadByte(0x14D6) != 0;
    internal EffectVmMemory Memory { get; }
    internal OriginalResolverContext ResolverContext(int slot) => new(Memory, slot) { PlayerRoster = players };
    internal OriginalOpposingHp ReadOpposingHp(int playerIndex)
    {
        if ((uint)playerIndex >= players.Count) throw new ArgumentOutOfRangeException(nameof(playerIndex));
        // 03:8C62 reads E00+Y even for a player refresh. Y is that
        // player's physical record offset, including offsets beyond E80.
        var address = 0xE00 + playerIndex * 32;
        return new(Memory.ReadWord(address + 3), Memory.ReadWord(address + 10));
    }
    internal byte AnimationState { get; private set; }
    internal byte AnimationPlayer { get; private set; }
    internal byte AnimationEnemy { get; private set; }
    internal int? ResultMessage { get; private set; }
    internal BattleResultState CurrentResult => ReadResult();
    internal OriginalCompletionCopyBack? CopyBack { get; private set; }

    internal OriginalBodySwitchExchangeState(OriginalEffectData data, EffectVmMemory memory,
        IReadOnlyList<BattleRecord> players, IReadOnlyList<BattleRecord> enemies)
    {
        if (memory.Bytes.Length != 0x20000 || players.Count > 9 || enemies.Count > 5)
            throw new ArgumentException("Body Switch requires original shared WRAM and roster lanes.");
        this.data = data; Memory = memory; this.players = players; this.enemies = enemies;
    }

    internal void Begin(BattleRecord actor, BattleRecord target, OriginalExchangeContext context, bool continuation,
        byte continuationEffect = 0x12)
    {
        if (continuation ? this.context is null || !applied || completed : this.context is not null && !(completed && progressed))
            throw new InvalidOperationException("Complete the bound exchange before starting another.");
        applied = completed = progressed = false; CopyBack = null; ResultMessage = null;
        if (!continuation) { kiDrainDivision = null; ordinarySkillImpact = false; defenseBoostPrepared = false; copyPrepared=false;CopySource=null; }
        else if (kiDrainDivision is not null || ordinarySkillImpact || defenseBoostPrepared) Memory.WriteByte(0xB7, continuationEffect);
        this.actor = actor; this.target = target; this.context = context;
        if (!continuation)
        {
            for (var i = 0; i < players.Count; i++) OriginalCampaignRecords.WriteRecord(Memory, 0xB00 + i * 32, BattleRecordSnapshot.FromRecord(players[i]));
            for (var i = 0; i < enemies.Count; i++) OriginalCampaignRecords.WriteRecord(Memory, 0xE00 + i * 32, BattleRecordSnapshot.FromRecord(enemies[i]));
        }
        var p = context.ActorIsSlot1400 ? actor : target; var e = context.ActorIsSlot1400 ? target : actor;
        var pi = Find(players, p); var ei = Find(enemies, e);
        if (!continuation)
            for (var i = 0; i < 32; i++)
            {
                Memory.WriteByte(0x1400 + i, Memory.ReadByte(0xB00 + pi * 32 + i));
                Memory.WriteByte(0x1440 + i, Memory.ReadByte(0xE00 + ei * 32 + i));
            }
        Memory.WriteWord(0x14C3, pi * 32); Memory.WriteWord(0x14C5, ei * 32);
        Memory.WriteByte(0x14C2, (context.ModeFlags & 0xFE) | (context.ActorIsSlot1400 ? 0 : 1));
        Memory.WriteByte(0x14C7, context.FlowFlags); Memory.WriteByte(0x2F, context.RandomLatch);
        Memory.WriteByte(0x14E8, context.StagedMode); Memory.WriteByte(0x1700, context.SideSkipState);
        UpdateWorking(); AnimationState = 0;
    }

    internal void UpdateWorking()
    {
        OriginalCampaignRecords.WriteRecord(Memory, context!.ActorIsSlot1400 ? 0x1400 : 0x1440, BattleRecordSnapshot.FromRecord(actor!));
        OriginalCampaignRecords.WriteRecord(Memory, context.ActorIsSlot1400 ? 0x1440 : 0x1400, BattleRecordSnapshot.FromRecord(target!));
    }

    internal BattleResultState Prepare(BattleResultState result)
    {
        Memory.WriteByte(0xB7, 0x4D); WriteResult(result);
        new OriginalBattleSkillSetup(data, Memory).PrepareBodySwitch();
        AnimationState = (byte)Memory.ReadByte(0x15F1);
        AnimationPlayer = (byte)Memory.ReadByte(0x1401); AnimationEnemy = (byte)Memory.ReadByte(0x1441);
        SyncLongBodies(); SyncWorkingBodies();
        return new(Memory.ReadByte(0x14CC), Memory.ReadByte(0x14CD), Memory.ReadLong(0x14CF), Memory.ReadByte(0x14CE));
    }

    internal void Apply(BattleResultState result)
    {
        if (context is null || applied) throw new InvalidOperationException("Prepare Body Switch once before applying its result.");
        WriteResult(result);
        // The source animation stages command47 before A435 applies its result.
        var presentation = new OriginalCounterattackPresentation(data, Memory);
        presentation.ResetScroll(); presentation.InitializeActors();
        if (AnimationState == 1)
        {
            var actors = new OriginalActorAnimation(data, Memory);
            actors.Actor(context.ActorIsSlot1400 ? 0x1400 : 0x1440).BodySwitchStaging!();
        }
        ResultMessage = new OriginalBattleResultApplication(data, Memory).Apply();
        SyncWorkingBodies(); applied = true;
    }

    internal void RetainCalculatedResult(BattleResultState result) => WriteResult(result);

    internal void PrepareFormPresentation(byte effect)
    {
        if (effect is not (0x3D or 0x3F) || context is null || applied) throw new InvalidOperationException("Prepare the original form presentation before impact.");
        Memory.WriteByte(0xB7, effect);
        var presentation = new OriginalCounterattackPresentation(data, Memory);
        presentation.ResetScroll(); presentation.InitializeActors();
    }

    internal byte GreatApePhysicalEffect()
    {
        // AED7 selects 6D/6E/6F for large forms before the ordinary physical table.
        // Select in a presentation projection, as the counterattack path does.
        var projection = new EffectVmMemory(Memory.Bytes.Span);
        new OriginalCounterattackPresentation(data, projection).SelectEffect();
        return (byte)projection.ReadByte(0xB7);
    }

    internal bool OrdinaryPhysicalSelectionAvailable => Memory.ReadByte(0x1D6) < 0x80 &&
        Memory.ReadByte(0x1401) != 0x53 && Memory.ReadWord(0x14E4) != 0x148;

    internal byte OrdinaryPhysicalEffect(byte randomLatch, byte flowFlags)
    {
        if (!OrdinaryPhysicalSelectionAvailable) throw new InvalidOperationException("Ordinary physical selection requires its ordinary battle phase.");
        var projection = new EffectVmMemory(Memory.Bytes.Span);
        projection.WriteByte(0x2F, randomLatch); projection.WriteByte(0x14C7, flowFlags);
        new OriginalCounterattackPresentation(data, projection).SelectEffect();
        return (byte)projection.ReadByte(0xB7);
    }

    internal void ApplyGreatApe(BattleResultState result)
    {
        if (context is null || applied) throw new InvalidOperationException("Apply Great Ape once before completion.");
        AnimationPlayer = (byte)Memory.ReadByte(0x1401); AnimationEnemy = (byte)Memory.ReadByte(0x1441);
        // The original effect3D stream executes command68 before A435.
        // Reuse the same ROM-backed pose/portrait owner as the actual clip.
        var state = new OriginalActorAnimation(data, Memory).Actor(context.ActorIsSlot1400 ? 0x1400 : 0x1440);
        EffectVmPoseCommandExecutor.Execute([0x68, 0, 0], 0, state);
        Memory.WriteByte(0xB7, 0x3D); WriteResult(result);
        ResultMessage = new OriginalBattleResultApplication(data, Memory).Apply();
        SyncWorkingBodies(); applied = true; ordinarySkillImpact = true;
    }

    internal void PrepareKaioken(byte effect)
    {
        if (effect is not (0x52 or 0x53)) throw new ArgumentOutOfRangeException(nameof(effect));
        if (context is null || applied) throw new InvalidOperationException("Prepare Kaioken before calculation.");
        Memory.WriteByte(0xB7, effect);
        // 05:AB60 runs at selection, before hit/damage calculation. It restores
        // the retained base before choosing a new multiplier and saving it.
        var message = new OriginalBattleSelectionMessage(data, Memory, (_, _) => { });
        if (effect == 0x52) message.StartPowerBoost();
        else message.FormatBoost();
        SyncWorkingBodies();
    }

    internal void ApplyKaioken(byte effect, BattleResultState result)
    {
        if (effect is not (0x52 or 0x53)) throw new ArgumentOutOfRangeException(nameof(effect));
        if (context is null || applied) throw new InvalidOperationException("Apply Kaioken once before completion.");
        AnimationPlayer = (byte)Memory.ReadByte(0x1401); AnimationEnemy = (byte)Memory.ReadByte(0x1441);
        Memory.WriteByte(0xB7, effect); WriteResult(result);
        ResultMessage = new OriginalBattleResultApplication(data, Memory).Apply();
        SyncWorkingBodies(); applied = true; ordinarySkillImpact = true;
    }

    internal void RetainProjectileCalculation(byte effect, byte modifier, byte repeatedTarget)
    {
        Memory.WriteByte(0xB7, effect); Memory.WriteByte(0x14D3, modifier);
        Memory.WriteByte(0x14DC, context!.ActorIsSlot1400 ? 0 : 1);
        Memory.WriteWord(0x14DD, Memory.ReadWord(context.ActorIsSlot1400 ? 0x14C5 : 0x14C3));
        Memory.WriteByte(0x14DF, repeatedTarget);
    }

    internal BattleResultState PrepareDefenseBoost()
    {
        if (context is null || applied || defenseBoostPrepared) throw new InvalidOperationException("Prepare Power Up KI once before impact.");
        Memory.WriteByte(0xB7, 0x44); Memory.WriteByte(0x14D3, context.AttackScaleModifier);
        Memory.WriteByte(0x14DF, context.RepeatCounter); Memory.WriteByte(0x14EA, context.Card9ScaleState);
        if (context.RandomState is { } random) Memory.WriteWord(0x2F, random.Attack);
        new OriginalBattleSkillSetup(data, Memory).CalculateImmediateResult();
        if (context.RandomState is { } owner)
            owner.RestoreSnapshot(new((ushort)Memory.ReadWord(0x2F), owner.Defense));
        defenseBoostPrepared = true;
        return ReadResult();
    }

    internal void ApplyDefenseBoost(BattleResultState result)
    {
        if (context is null || applied || !defenseBoostPrepared) throw new InvalidOperationException("Power Up KI requires its random-selection prepass.");
        WriteResult(result); ResultMessage = new OriginalBattleResultApplication(data, Memory).Apply();
        SyncWorkingBodies(); applied = true;
    }

    internal void ApplyPowerBoost(BattleResultState result)
    {
        if (context is null || applied) throw new InvalidOperationException("Prepare Power Up BP once before impact.");
        Memory.WriteByte(0xB7, 0x4B); WriteResult(result);
        _ = new OriginalBattleResultApplication(data, Memory).Apply();
        SyncWorkingBodies(); applied = true;
    }

    internal BattleResultState PrepareControlSkill(byte effect, byte modifier)
    {
        if (effect is not (0x40 or 0x41)) throw new ArgumentOutOfRangeException(nameof(effect));
        if (context is null || applied) throw new InvalidOperationException("Prepare the control skill before impact.");
        Memory.WriteByte(0xB7, effect); Memory.WriteByte(0x14D3, modifier);
        Memory.WriteByte(0x14DF, context.RepeatCounter); Memory.WriteByte(0x14EA, context.Card9ScaleState);
        new OriginalBattleSkillSetup(data, Memory).CalculateImmediateResult();
        return ReadResult();
    }

    internal BattleResultState PrepareCopy(byte modifier)
    {
        if(context is null || applied || copyPrepared)throw new InvalidOperationException("Prepare Copy once before impact.");
        Memory.WriteByte(0xB7,0x5F);Memory.WriteByte(0x14D3,modifier);
        Memory.WriteByte(0x14DF,context.RepeatCounter);Memory.WriteByte(0x14EA,context.Card9ScaleState);
        new OriginalBattleSkillSetup(data,Memory).CalculateImmediateResult();
        copyPrepared=true;return ReadResult();
    }

    internal void ApplyCopy(BattleResultState result)
    {
        if(context is null || applied || !copyPrepared)throw new InvalidOperationException("Copy requires its selected calculation before impact.");
        Memory.WriteByte(0xB7,0x5F);WriteResult(result);
        AnimationPlayer=(byte)Memory.ReadByte(0x1401);AnimationEnemy=(byte)Memory.ReadByte(0x1441);
        var presentation=new OriginalCounterattackPresentation(data,Memory);
        presentation.ResetScroll();presentation.InitializeActors();
        var copy=new OriginalBattleCopy(data,Memory);copy.Apply();CopySource=copy.Source;
        ResultMessage=new OriginalBattleResultApplication(data,Memory).Apply();
        SyncWorkingBodies();applied=true;
    }

    internal BattleResultState PrepareKiDrainArithmetic()
    {
        if (context is null || applied) throw new InvalidOperationException("Prepare Ki drain before impact.");
        // The selected calculation always programs the complete hardware
        // dividend. It is derived again during journal replay, before impact.
        kiDrainDivision = new(0);
        Memory.WriteByte(0xB7, 0x4C); Memory.WriteByte(0x14D3, context.AttackScaleModifier);
        Memory.WriteByte(0x14DF, context.RepeatCounter); Memory.WriteByte(0x14EA, context.Card9ScaleState);
        new OriginalBattleSkillSetup(data, Memory, (_, b) => kiDrainDivision.CompleteMultiplication(b), kiDrainDivision.Write).CalculateImmediateResult();
        return ReadResult();
    }

    internal void ApplyOrdinarySkill(byte effect, BattleResultState result)
    {
        if (effect is not (0x34 or 0x35 or 0x36 or 0x37 or 0x3B or 0x3F or 0x40 or 0x41 or 0x45 or 0x46 or 0x47 or 0x48 or 0x49 or 0x4A or 0x4F or 0x50 or 0x51 or 0x54 or 0x55 or 0x56 or 0x58 or 0x59 or 0x5E)) throw new ArgumentOutOfRangeException(nameof(effect));
        if (context is null || applied) throw new InvalidOperationException("Prepare the ordinary skill once before impact.");
        Memory.WriteByte(0xB7, effect); WriteResult(result);
        ResultMessage = new OriginalBattleResultApplication(data, Memory).Apply();
        // A776 marks every physical roster's +18 control field, including
        // inactive lanes. Keep other actors visible to turn selection now;
        // selected working lanes still own their eventual completion copyback.
        if (effect == 0x40) SyncLongBodies();
        SyncWorkingBodies();
        if (effect is 0x41 or 0x50)
        {
            var opposing = context.ActorIsSlot1400 ? 0x1440 : 0x1400;
            var index = context.ActorIsSlot1400 ? 9 + (Memory.ReadWord(0x14C5) >> 5) : Memory.ReadWord(0x14C3) >> 5;
            target!.StatusCounter = (byte)Memory.ReadByte(opposing + 0x19);
            target.OriginalStatusGate = (byte)Memory.ReadByte(0x152D + index);
        }
        applied = true; ordinarySkillImpact = true;
    }

    internal BattleResultState ApplyKiDrain(BattleResultState result)
    {
        if (context is null || applied || kiDrainDivision is null) throw new InvalidOperationException("Ki drain requires its selected-calculation arithmetic owner.");
        WriteResult(result);
        ResultMessage = new OriginalBattleResultApplication(data, Memory, kiDrainDivision).Apply();
        SyncWorkingBodies(); applied = true; return ReadResult();
    }

    private BattleResultState ReadResult() => new(Memory.ReadByte(0x14CC), Memory.ReadByte(0x14CD), Memory.ReadLong(0x14CF), Memory.ReadByte(0x14CE));

    internal void RecordOrdinaryImpact(BattleResultState result, bool targetKnockedOut)
    {
        if (context is null || applied) throw new InvalidOperationException("Prepare an ordinary bound exchange before impact.");
        UpdateWorking(); WriteResult(result);
        if (ordinarySkillImpact) { Memory.WriteWord(0x1527, 0); ordinarySkillImpact = false; }
        if (targetKnockedOut) new OriginalBattleResultApplication(data, Memory).KnockOut(context.ActorIsSlot1400 ? 0x1440 : 0x1400);
        applied = true;
    }

    internal OriginalCompletionCopyBack Complete(byte flowFlags, bool selfDestruct = false)
    {
        if (!applied || completed) throw new InvalidOperationException("Apply Body Switch once before completion.");
        Memory.WriteByte(0x14C7, flowFlags);
        if (selfDestruct) new OriginalBattleResultApplication(data, Memory).KnockOut(context!.ActorIsSlot1400 ? 0x1400 : 0x1440);
        CopyBack = new OriginalBattleCompletion(data, Memory).ApplyResourcesAndCopyBack();
        SyncLongBodies();
        // A34A changes the persistent enemy record, leaving the current working
        // record's Defense unchanged until the next selection. Copyback only
        // replaces its prefix, so a physical continuation must use the old value.
        if (defenseBoostPrepared)
            for (var i = 0; i < enemies.Count; i++)
                enemies[i].Defense = enemies[i].DefenseScale = Memory.ReadByte(0xE17 + i * 32);
        completed = true; return CopyBack;
    }

    internal OriginalCompletionProgress? PrepareProgress(byte randomLatch)
    {
        if (!completed || progressed) throw new InvalidOperationException("Complete Body Switch once before selecting progress.");
        Memory.WriteByte(0x2F, randomLatch); progressed = true;
        if (!CopyBack!.PlayerCopied) return null;
        var completion = new OriginalBattleCompletion(data, Memory);
        var result = completion.PreparePostCopyBackProgress();
        forcedBodySwitchHandoff = completion.ForcedBodySwitchHandoff;
        if (explosionGuest is { } guest) { SwapExplosionModels(guest); explosionGuest = null; }
        SyncLongBodies();
        if (forcedBodySwitchHandoff)
        {
            enemies[0].CardAttack = (byte)Memory.ReadByte(0xE14);
            enemies[0].Mode = (byte)Memory.ReadByte(0xE16);
        }
        return result;
    }

    internal bool TakeForcedBodySwitchHandoff()
    {
        if (!forcedBodySwitchHandoff) return false;
        forcedBodySwitchHandoff = false;
        return true;
    }

    // 05:84A4 moves the selected ally through the spare enemy record.
    // Completion restores that physical roster before exposing an event/save.
    internal int? BeginExplosionGuest()
    {
        if (Memory.ReadByte(0x14EE) == 0) return null;
        if (explosionGuest is not null || enemies.Count != 5) throw new InvalidOperationException("Finish the current explosion guest first.");
        var offset = Memory.ReadWord(0x14EF); var index = offset / 32;
        if (offset % 32 != 0 || index >= players.Count) throw new InvalidDataException("Explosion guest is outside the player roster.");
        for (var i = 0; i < 32; i++)
        {
            var value = Memory.ReadByte(0xB00 + offset + i); Memory.WriteByte(0xB00 + offset + i, Memory.ReadByte(0xE80 + i)); Memory.WriteByte(0xE80 + i, value);
        }
        SwapExplosionModels(index); explosionGuest = index;
        Memory.WriteByte(0x14C2, 0); Memory.WriteWord(0x14C5, 0x80); Memory.WriteByte(0x14C7, 0x54);
        return index;
    }

    private void SwapExplosionModels(int index)
    {
        var player = BattleRecordSnapshot.FromRecord(players[index]); var enemy = BattleRecordSnapshot.FromRecord(enemies[4]);
        enemy.ApplyTo(players[index]); player.ApplyTo(enemies[4]);
        players[index].OriginalStatusGate = (byte)Memory.ReadByte(0x152D + index);
        enemies[4].OriginalStatusGate = (byte)Memory.ReadByte(0x152D + 13);
    }

    internal void RecordAppliedProgress()
    {
        var address = context!.ActorIsSlot1400 ? 0xB00 + Find(players, actor!) * 32 : 0xE00 + Find(enemies, actor!) * 32;
        Memory.WriteByte(address + 0x18, actor!.Control);
    }

    internal OriginalBodySwitchExchangeState Rebind(IReadOnlyList<BattleRecord> nextPlayers, IReadOnlyList<BattleRecord> nextEnemies)
        => new(data, new EffectVmMemory(Memory.Bytes.Span), nextPlayers, nextEnemies);

    private void WriteResult(BattleResultState result)
    {
        Memory.WriteByte(0x14CC, result.HitCount); Memory.WriteByte(0x14CD, result.Rank); Memory.WriteByte(0x14CE, result.Companion);
        Memory.WriteWord(0x14CF, result.DamageLowWord); Memory.WriteByte(0x14D1, result.DamageHigh);
    }
    private static int Find(IReadOnlyList<BattleRecord> records, BattleRecord record)
    {
        for (var i = 0; i < records.Count; i++) if (ReferenceEquals(records[i], record)) return i;
        throw new ArgumentException("Selected Body Switch actor is outside its owned roster.");
    }
    private void SyncLongBodies()
    {
        for (var i = 0; i < players.Count; i++) CopyBody(0xB00 + i * 32, players[i]);
        for (var i = 0; i < enemies.Count; i++) CopyBody(0xE00 + i * 32, enemies[i]);
    }
    private void SyncWorkingBodies()
    {
        CopyBody(context!.ActorIsSlot1400 ? 0x1400 : 0x1440, actor!);
        CopyBody(context.ActorIsSlot1400 ? 0x1440 : 0x1400, target!);
    }
    private void CopyBody(int address, BattleRecord record)
    {
        // Prefix/style are native body fields. Other modeled metadata and
        // dictionaries remain attached to the same record, as in the ROM.
        record.SlotFlags = (byte)Memory.ReadByte(address); record.CardId = (byte)Memory.ReadByte(address + 1);
        record.Level = (byte)Memory.ReadByte(address + 2); record.CurrentHp = Memory.ReadWord(address + 3);
        record.CurrentKi = Memory.ReadWord(address + 5); record.BaseBattlePower = Memory.ReadLong(address + 7);
        record.EffectiveBattlePower = record.BaseBattlePower; record.MaxHp = Memory.ReadWord(address + 10); record.MaxKi = Memory.ReadWord(address + 12);
        record.Control = (byte)Memory.ReadByte(address + 0x18); record.ActionId = (byte)Memory.ReadByte(address + 0x12);
        record.FavoriteCardStyle = (byte)Memory.ReadByte(address + 0x1B);
    }
}
