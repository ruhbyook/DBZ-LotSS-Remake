using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

public sealed record PcNativeHelperSupport(BattleRecordSnapshot Actor, BattleRecordSnapshot TargetAfter)
{
    internal EffectHelperSupport Input()
    {
        if (Actor is null || TargetAfter is null || Actor.CardId is not (9 or 83) ||
            Actor.Level != (Actor.CardId == 9 ? 1 : 5) || TargetAfter.CurrentHp is < 0 or > 65535 ||
            TargetAfter.MaxHp is < 0 or > 65535 || TargetAfter.CurrentKi is < 0 or > 65535 ||
            TargetAfter.MaxKi is < 0 or > 65535 || TargetAfter.BaseBattlePower is < 0 or > 0xFFFFFF ||
            Actor.SlotFlags != 192 || Actor.ActionId != (Actor.CardId == 9 ? 61 : 0) ||
            Actor.CurrentHp != (Actor.CardId == 9 ? 1 : 0) ||
            Actor.BaseBattlePower != (Actor.CardId == 9 ? 1 : 750) ||
            Actor.CurrentKi != (Actor.CardId == 9 ? 1 : 0) ||
            Actor.MaxHp != (Actor.CardId == 9 ? 1 : 0) || Actor.MaxKi != (Actor.CardId == 9 ? 1 : 0) ||
            Actor.PriorityValue != (Actor.CardId == 9 ? 1 : 4) ||
            Actor.CardAttack is < 1 or > 8 || Actor.CardDefense is < 1 or > 8)
            throw new InvalidDataException("Invalid captured helper actor.");
        return new(new(0, -1, Actor));
    }
}

public sealed partial class PcSession
{
    private static int NativeSelectedPlayerIdentity(PcNativeSelectedSkillRequest request)
        => request.HelperSupport?.Actor.CardId ?? request.Party.Single(row => row.Index == request.Player).Record.CardId;

    private void CaptureNativeHelper(BattleRecord[] players, BattleRecord[] enemies, int target,
        BattleRecord helper, BattleResultState result, byte latch, byte repeated, BattleRecord? targetAfter = null,
        ushort attackSeed = 0, ushort defenseSeed = 0)
    {
        if (Content.NativeBattleGraphics is null) return;
        var battle = State.Battle!;
        var player = Array.FindIndex(players, row => row.CurrentHp > 0 && (row.SlotFlags & 64) != 0);
        if (player < 0) return;
        var terrain = BattleTerrain;
        var environment = new EffectOrdinarySkillEnvironment(checked((byte)State.Map),
            BattleVisualFlags, checked((byte)battle.Encounter),
            CombatBackgroundIndex(terrain),
            checked((byte)terrain), State.Flying, unchecked((ushort)State.Ticks), FrameCounter,
            State.Party.Any(row => row.Kaioken is { PreviousActive: true })) { BountyCourse = InBountyCourse };
        var support = new PcNativeHelperSupport(BattleRecordSnapshot.FromRecord(helper),
            BattleRecordSnapshot.FromRecord(targetAfter ?? enemies[target]));
        var request = new PcNativeSelectedSkillRequest(
            players.Select((row,index) => new PcNativeSelectedSkillRow(index,index,BattleRecordSnapshot.FromRecord(row))).ToArray(),
            enemies.Select((row,index) => new PcNativeSelectedSkillRow(index,battle.Enemies[index].FormationSlot,BattleRecordSnapshot.FromRecord(row))).ToArray(),
            player,target,false,helper.ActionId,(byte)(helper.CardId == 9 ? 0x5C : 0x6B),
            new(result.HitCount,result.Rank,result.Damage24,result.Companion,0,latch,
                helper.CardId == 83 ? (byte)(battle.RaditzStage == PcRaditzStage.Held ? 2 : 0) : (byte)0,
                helper.CardId == 83 && repeated > 1 ? (byte)0x80 : (byte)0,repeated)
                {AttackSeed=attackSeed,DefenseSeed=defenseSeed},environment)
        {
            HelperSupport = support, OwnsGraphicsEntry = true,
            CaptionSpeed = checked((byte)TextSpeed), IncludeZoomSetupFrame = true, IncludeImpactClearFrame = true
        };
        var visual = helper.CardId == 9 ? (ushort)0x42 :
            EffectBattleSelectionName.Resolve(Content.NativeBattleGraphics!.Data,
                request.Input(environment.Clock4F,environment.Clock51));
        request = request with { Header = new(attackSeed,defenseSeed,0,visual,[])
            { Party=request.Party,Enemies=request.Enemies } };
        (battle.NativeSkills ??= []).Add(battle.Events.Count - 1, request);
    }

    private void CompleteNativeHelperGraphics(int eventIndex)
    {
        var battle = State.Battle!;
        if (battle.NativeSkills?.GetValueOrDefault(eventIndex) is not { HelperSupport: { } helper } request ||
            battle.NativeGraphicsResidency is not { } resident) return;
        var enemy = request.Enemies.Single(row => row.Index == request.Enemy);
        battle.NativeGraphicsResidency = PcBattleGraphicsResidency.Capture(resident.ModuleSha256,
            EffectBattleVisualCompletion.Helper(resident.Graphics(),
                new(enemy.Index,enemy.Formation,helper.TargetAfter),helper.Actor.CardId == 9));
    }

    private static void ValidateNativeHelper(PcContent content, PcBattleState battle, int index, PcNativeSelectedSkillRequest request)
    {
        if (request.HelperSupport is not { } helper) return;
        var input = request.Input(request.Environment.Clock4F, request.Environment.Clock51);
        var value = battle.Events[index];
        var gohan = helper.Actor.CardId == 9;
        var before = request.Enemies.Single(row => row.Index == request.Enemy).Record;
        if (battle.Hud is { } hud)
        {
            var after = hud.Frames[index+1].Enemies[request.Enemy];
            if (helper.TargetAfter.CardId != after.Id || helper.TargetAfter.CurrentHp != after.Hp ||
                helper.TargetAfter.CurrentKi != after.Ki || helper.TargetAfter.MaxHp != after.MaxHp ||
                helper.TargetAfter.MaxKi != after.MaxKi || helper.TargetAfter.BaseBattlePower != after.Bp)
                throw new InvalidDataException("Captured helper result differs from its historical HUD.");
        }
        if (!helper.Input().Supports(input) || value.Actor != -1 || value.EnemyActor ||
            value.Kind != (gohan ? PcBattleEventKind.GohanSupport : PcBattleEventKind.YajirobeSupport) ||
            (gohan ? request.Header is not { VisualId: 0x42, SuperSaiyan: false, Kaioken: null } :
                request.Header is { } header && (header.SuperSaiyan || header.Kaioken is not null ||
                    header.VisualId != EffectBattleSelectionName.Resolve(content.NativeBattleGraphics!.Data,input))) ||
            request.Group is not null || request.PhysicalEntry is not null ||
            request.SpiritBombCharge is not null || request.MoonSupport is not null ||
            request.Copy is not null || request.BodySwitch is not null || request.DefenseBoost is not null ||
            request.ProjectileReturn is not null || !request.OwnsGraphicsEntry || request.Result.Flow is not (0 or 0x80) ||
            request.Result.Modifier != 0 || request.ActionStartEvent is not null ||
            helper.TargetAfter.CurrentHp != before.CurrentHp - value.Damage ||
            !gohan && (value.Missed != (request.Result.Hits == 0) || value.Ko != (helper.TargetAfter.CurrentHp == 0)) ||
            gohan && (battle.Encounter != 5 || value.Damage != 0 || value.Missed || value.Ko))
            throw new InvalidDataException("Captured helper differs from its historical event.");
    }
}
