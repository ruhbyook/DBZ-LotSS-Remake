using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeRuntime;

public sealed record PcNativeMoonSupport(int ItemSlot, PcInventoryItem[] InventoryBefore,
    PcInventoryItem[] InventoryAfter, BattleRecordSnapshot AppliedActor)
{
    internal EffectMoonSupport Input(int player)
    {
        if (InventoryBefore is null || InventoryAfter is null || AppliedActor is null ||
            InventoryBefore.Length is < 1 or > 24 || (uint)ItemSlot >= InventoryBefore.Length ||
            InventoryBefore.Any(item => item is null || (uint)item.Id > 255) ||
            InventoryAfter.Any(item => item is null || (uint)item.Id > 255) ||
            InventoryBefore[ItemSlot].Id != 20 || InventoryAfter.Length != InventoryBefore.Length - 1 ||
            !InventoryBefore.Where((_, index) => index != ItemSlot).SequenceEqual(InventoryAfter))
            throw new InvalidDataException("Invalid observed Moon support transaction.");
        var records = InventoryAfter.SelectMany(item => new[] { checked((byte)item.Id), item.Attributes }).ToArray();
        return new(ItemSlot, records, new(player, player, AppliedActor));
    }

    internal PcNativeMoonSupport OwnedCopy() => this with
    {
        InventoryBefore = (PcInventoryItem[])InventoryBefore.Clone(),
        InventoryAfter = (PcInventoryItem[])InventoryAfter.Clone(),
        AppliedActor = BattleRecordSnapshot.FromRecord(AppliedActor.ToRecord())
    };

    internal void Validate(PcNativeSelectedSkillRequest request)
    {
        if (request.Action != 0 || request.Effect != 0x5A || request.EnemyAttacks ||
            request.Header is not { VisualId: EffectMoonSupport.SelectionVisual, SuperSaiyan: false, Kaioken: null } ||
            request.Group is not null || request.PhysicalEntry is not null || request.ProjectileReturn is not null ||
            request.Copy is not null || request.BodySwitch is not null || request.DefenseBoost is not null ||
            request.Result.Flow != 0 || request.Result.Hits != 0 || request.Result.Rank != 0 || request.Result.Damage != 0)
            throw new InvalidDataException("Invalid captured Moon support entry.");
        var before = request.Party.Single(row => row.Index == request.Player).Record;
        if (CardBattlePower.GetOriginalCardClass(before.CardId) != 9 || (before.SlotFlags & 64) == 0 ||
            AppliedActor.CurrentHp != before.CurrentHp || AppliedActor.CurrentKi != before.CurrentKi ||
            AppliedActor.Level != before.Level || AppliedActor.MaxHp != before.MaxHp || AppliedActor.MaxKi != before.MaxKi ||
            AppliedActor.ActionId != before.ActionId || AppliedActor.SlotFlags != (before.SlotFlags | 2) ||
            AppliedActor.BaseBattlePower is < 0 or > 0xFFFFFF || AppliedActor.EffectiveBattlePower != AppliedActor.BaseBattlePower)
            throw new InvalidDataException("Moon support differs from its actual selected/applied actor.");
        _ = Input(request.Player);
    }
}

internal sealed record PcNativeMoonDisplay(PcBattleHudFighter Player, PcBattleHudFighter Enemy)
{
    internal static PcNativeMoonDisplay Capture(EffectVmMemory memory)
    {
        static PcBattleHudFighter Row(EffectVmMemory memory, int at)
        {
            var display = memory.ReadByte(at + 0x20);
            var identity = display < 128 ? display : memory.ReadByte(at + 1);
            return new(identity, memory.ReadWord(at + 3), memory.ReadWord(at + 10),
                memory.ReadWord(at + 5), memory.ReadWord(at + 12), memory.ReadLong(at + 7), false, false);
        }
        return new(Row(memory, 0x1400), Row(memory, 0x1440));
    }
}

public sealed partial class PcSession
{
    private PcNativeSelectedSkillRequest? CaptureNativeMoonBefore(BattleRecord[] players,
        BattleRecord[] enemies, int player, byte retainedAction, OriginalRandomState random)
    {
        if (Content.NativeBattleGraphics is null) return null;
        var battle = State.Battle!;
        // Source PrepareSupport copies E00. Preserve the actual roster's
        // physical indices separately from that literal private working copy.
        var enemy = battle.Enemies.FindIndex(actor => actor.FormationSlot == 0);
        if (enemy < 0) enemy = 0;
        var terrain = BattleTerrain;
        var environment = new EffectOrdinarySkillEnvironment(checked((byte)State.Map),
            BattleVisualFlags, checked((byte)battle.Encounter),
            CombatBackgroundIndex(terrain),
            checked((byte)terrain), State.Flying, unchecked((ushort)State.Ticks), FrameCounter,
            State.Party.Any(actor => actor.Kaioken is { PreviousActive: true })) { BountyCourse = InBountyCourse };
        var party = players.Select(actor => BattleRecordSnapshot.FromRecord(actor).ToRecord()).ToArray();
        party[player].ActionId = retainedAction;
        // This event is support, with no attack result. The retained5A
        // streams AB41/AB91 contain no hit/rank/damage branch consumers.
        var request = PcNativeSelectedSkillRequest.Capture(party, enemies,
            battle.Enemies.Select(actor => actor.FormationSlot).ToArray(), player, false, enemy,
            new(0, 0, 0), 0, random.AttackByte, checked((byte)battle.RaditzStage),
            0, battle.RepeatedCount, environment, random.Attack, random.Defense, 0x5A);
        return request with
        {
            Action = 0, Effect = 0x5A, OwnsGraphicsEntry = true, CaptionSpeed = checked((byte)TextSpeed),
            Result = request.Result with { Flow = 0 },
            Header = new(random.Attack, random.Defense, 0, EffectMoonSupport.SelectionVisual, [])
            {
                Party = request.Party, Enemies = request.Enemies
            }
        };
    }

    private void RecordNativeMoonSupport(PcNativeSelectedSkillRequest? before,
        PcInventoryItem[] inventoryBefore, int removedSlot, BattleRecordSnapshot appliedActor,
        int eventIndex, BattleRecord[] players, BattleRecord[] enemies, OriginalRandomState random)
    {
        if (before is null) return;
        var support = new PcNativeMoonSupport(removedSlot, inventoryBefore,
            State.Inventory.ToArray(), appliedActor);
        var request = before with { MoonSupport = support };
        support.Validate(request);
        (State.Battle!.NativeSkills ??= []).Add(eventIndex, request);
        // This support action has its own real resource/progress boundary.
        // Any refreshed automatic ordinary actions get separate journals.
        CaptureNativeActionCompletion(players, enemies, eventIndex, before.Player,
            false, before.Enemy, random);
    }

    private static void ValidateNativeMoonSupport(PcBattleState battle, int index,
        PcNativeSelectedSkillRequest request)
    {
        if (request.MoonSupport is not { } support) return;
        support.Validate(request);
        var value = battle.Events[index];
        if (value.Kind != PcBattleEventKind.Transformation || value.EnemyActor ||
            value.Actor != request.Player || value.Target != request.Player || value.Action != 0 ||
            value.Missed || value.Ko || value.Damage != 0 || request.ActionStartEvent != index ||
            battle.NativeActionCompletions?.GetValueOrDefault(index) is not { } completion ||
            completion.FirstEvent != index || completion.Actor != request.Player || completion.EnemyActor)
            throw new InvalidDataException("Moon support differs from its actual transformation event.");
    }

    private PcBattleHudFrame NativeMoonSupportHud(PcBattleHudFrame before)
    {
        if (State.Battle is not { Presentation: { } presentation } battle ||
            battle.NativeSkills?.GetValueOrDefault(battle.EventCursor) is not { MoonSupport: not null } request)
            return before;
        var display = presentation.NativeHeader is { } header
            ? PcNativeMoonDisplay.Capture(new EffectVmMemory(header.Current.Memory))
            : presentation.NativeSkill is not null ? ActiveNativeSelectedSkill()?.MoonDisplay(presentation.Frame) : null;
        if (display is null) return before;
        var party = before.Party.ToArray();
        var enemies = before.Enemies.ToArray();
        party[request.Player] = display.Player with { Unavailable = before.Party[request.Player].Unavailable };
        enemies[request.Enemy] = display.Enemy with { Unavailable = before.Enemies[request.Enemy].Unavailable };
        return before with { Party = party, Enemies = enemies };
    }
}
