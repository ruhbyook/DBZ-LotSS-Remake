using System.Text.Json.Serialization;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

public sealed record PcNativeKaiokenActivation(byte Factor, long BasePower,
    BattleRecordSnapshot ActivatedActor)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ActiveBefore { get; init; }

    internal EffectKaiokenGraphicsState Input()
    {
        if (ActivatedActor is null) throw new InvalidDataException("Missing observed Kaio-ken actor.");
        return new(Factor, unchecked((uint)BasePower), unchecked((uint)ActivatedActor.BaseBattlePower), ActiveBefore);
    }

    internal PcNativeKaiokenActivation OwnedCopy() => this with
    {
        ActivatedActor = BattleRecordSnapshot.FromRecord(ActivatedActor.ToRecord())
    };
}

public sealed partial class PcSession
{
    private PcNativeSelectedSkillRequest BindNativeSelectionHeader(PcNativeSelectedSkillRequest request,
        NativeSelectionBefore before)
    {
        request=BindNativeGohanRage(request);
        var header = CompleteNativeSelectionHeader(request, before);
        if (request.Action != 51) return request with { Header = header };
        var actorIndex = request.EnemyAttacks ? request.Enemy : request.Player;
        var actor = (request.EnemyAttacks ? request.Enemies : request.Party)
            .Single(row => row.Index == actorIndex).Record;
        var owner = (request.EnemyAttacks ? State.Battle!.Enemies : State.Party)[actorIndex];
        var boost = owner.Kaioken ?? throw new InvalidDataException("Observed Kaio-ken lost its gameplay owner.");
        header = header with
        {
            Kaioken = new(boost.Factor, boost.BasePower,
                BattleRecordSnapshot.FromRecord(actor.ToRecord())) { ActiveBefore = before.KaiokenActiveBefore }
        };
        // The source applies its58 identity after the film. Its actual earlier
        // selected57 row and the observed activated58 row are both retained.
        return request with { Party = before.Party, Enemies = before.Enemies, Header = header };
    }

    private PcBattlePresentation? nativeKaiokenCaptionOwner;
    private PcNativeSelectedSkillMovie? nativeKaiokenCaptionMovie;

    private byte[]? NativeKaiokenStaticCaption()
    {
        if (State.Battle is not { Presentation.SkillClip: not null } battle ||
            battle.Presentation.NativeGraphics is not { Exit: not null } shadow ||
            battle.NativeSkills?.GetValueOrDefault(battle.Presentation.Event) is not { Action: 51, Header.Kaioken: not null } request)
            return null;
        var presentation = battle.Presentation;
        if (!ReferenceEquals(presentation,nativeKaiokenCaptionOwner))
        {
            var module = Content.ResolveNativeBattleGraphics(shadow.Entry.ModuleSha256);
            var build = PcNativeSelectedSkillMovie.PrepareInitialized(module,request,
                shadow.Entry.Graphics(),NativeSelectedPreparationFrames);
            nativeKaiokenCaptionMovie = build.Movie;
            nativeKaiokenCaptionOwner = presentation;
        }
        var movie = nativeKaiokenCaptionMovie;
        return movie?.RenderCaption(Math.Min(presentation.Frame,movie.Frames-1));
    }

    private static int NativeSelectedEventTarget(PcNativeSelectedSkillRequest request)
        => request.EscapeAttempt is not null ? request.Enemy
            : request.HelperSupport?.Actor.CardId == 9 ? 0
            : request.DefenseBoost is { } boost ? boost.RecipientIndex
            : request.Action == 44 ? request.Enemy
            : request.Action == 51 || request.SpiritBombCharge is not null && request.Effect == 0x59 || request.MoonSupport is not null || request.BodySwitch is { Outcome: 128 }
            ? request.EnemyAttacks ? request.Enemy : request.Player
            : request.EnemyAttacks ? request.Copy?.SourceIndex ?? request.Player : request.Enemy;

    private void ApplyNativeKaiokenGraphics(PcBattleState battle, PcBattlePresentation presentation)
    {
        if (battle.NativeGraphicsResidency is not { } resident ||
            battle.NativeSkills?.GetValueOrDefault(presentation.Event) is not { Action: 51, Header.Kaioken: not null } request)
            return;
        battle.NativeGraphicsResidency = PcBattleGraphicsResidency.Capture(resident.ModuleSha256,
            EffectKaiokenGraphicsState.ApplyObservedActivation(resident.Graphics(), request.EnemyAttacks));
    }

    private static void ValidateNativeKaioken(PcBattleState battle, int index,
        PcNativeSelectedSkillRequest request)
    {
        if (request.Header?.Kaioken is not { } boost)
        {
            if (request.Action == 51 && request.OwnsGraphicsEntry)
                throw new InvalidDataException("Captured Kaio-ken lost its observed activation.");
            return;
        }
        var before = (request.EnemyAttacks ? request.Enemies : request.Party)
            .Single(row => row.Index == (request.EnemyAttacks ? request.Enemy : request.Player)).Record;
        var activated = boost.ActivatedActor;
        if (request.Action != 51 || request.Effect != 0x52 || request.Header.SuperSaiyan ||
            request.Group is not null || request.PhysicalEntry is not null ||
            battle.Events[index].Kind != PcBattleEventKind.PowerBoost ||
            activated is null || activated.CardId != 58 ||
            boost.BasePower is < 0 or > 0xFFFFFF || activated.BaseBattlePower is < 0 or > 0xFFFFFF ||
            activated.Level != before.Level || activated.CurrentHp != before.CurrentHp ||
            activated.CurrentKi != before.CurrentKi || activated.MaxHp != before.MaxHp ||
            activated.MaxKi != before.MaxKi || activated.ActionId != 51)
            throw new InvalidDataException("Captured Kaio-ken differs from its observed before/activated rows.");
        _ = boost.Input();
    }
}
