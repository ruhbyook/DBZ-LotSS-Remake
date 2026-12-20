using System.Text.Json.Serialization;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeRuntime;

// Interactive graphics advance from their owned checkpoint with actual input.
// The static owner continues to own its qualified pictures and PCM.
public sealed record PcNativeGraphicsConfirmation(ushort VisualId, byte Confirm, byte Cancel);

public sealed record PcNativeInteractiveGraphics(PcBattleGraphicsResidency Current,
    int Steps = 0, bool Completed = false)
{
    public PcNativeGraphicsConfirmation[] Confirmations { get; init; } = [];
    public int ConsumedConfirmations { get; init; }
}

public sealed partial class PcSession
{
    private PcNativeSelectedSkillRequest? CaptureNativeSuperSaiyan(BattleRecord[] players,
        BattleRecord[] enemies, int actor, int target, byte mask, OriginalRandomState random, byte latch)
    {
        if (Content.NativeBattleGraphics is null || Data.BattleArtwork is not { } artwork) return null;
        var terrain = BattleTerrain;
        var modifier = AttackScaleSetup.Evaluate(players[actor].ActionId,
            (CardBattlePowerAttribute(enemies[target].CardId) & 128) != 0,
            (byte)State.Battle!.RaditzStage, latch, 0).Modifier;
        var environment = new EffectOrdinarySkillEnvironment(checked((byte)State.Map),
            BattleVisualFlags, checked((byte)State.Battle.Encounter),
            CombatBackgroundIndex(terrain), checked((byte)terrain),
            State.Flying, unchecked((ushort)State.Ticks), FrameCounter,
            State.Party.Any(fighter => fighter.Kaioken is { PreviousActive: true })) { BountyCourse = InBountyCourse };
        var party = players.Select((record, index) => new PcNativeSelectedSkillRow(index, index,
            BattleRecordSnapshot.FromRecord(record))).ToArray();
        var opponents = enemies.Select((record, index) => new PcNativeSelectedSkillRow(index,
            State.Battle.Enemies[index].FormationSlot, BattleRecordSnapshot.FromRecord(record))).ToArray();
        return new(party, opponents, actor, target, false, 0, 0x68,
            new(0, 0, 0, 0, checked((byte)modifier), latch, 0, 0, 0)
            { AttackSeed = random.Attack, DefenseSeed = random.Defense }, environment)
        {
            CaptionSpeed = checked((byte)TextSpeed), OwnsGraphicsEntry = true,
            Header = new(random.Attack, random.Defense, checked((byte)modifier), 0xB6, [])
            { SuperSaiyan = true, KnockoutMask = mask, Party = party, Enemies = opponents }
        };
    }

    private void BeginNativeSuperSaiyanShadow(PcBattleState battle, PcBattlePresentation presentation,
        PcBattleGraphicsResidency? entry)
    {
        if (entry is null || battle.NativeSkills?.GetValueOrDefault(presentation.Event) is not
            { Header.SuperSaiyan: true }) return;
        presentation.NativeGraphics = new(entry.OwnedCopy(), null, 0, null)
        {
            Interactive = new(entry.OwnedCopy())
        };
        if(Data.SuperSaiyan?.NativeSceneVersion==1)
            presentation.SuperSaiyanScene=new();
    }

    private void ConfirmNativeInteractiveMessage(int visualId, byte confirm, byte cancel)
    {
        if (State.Battle?.Presentation is not { NativeGraphics.Interactive: { } live } presentation)
            return;
        presentation.NativeGraphics = presentation.NativeGraphics! with
        {
            Interactive = live with
            {
                Confirmations = [.. live.Confirmations, new(checked((ushort)visualId), confirm, cancel)]
            }
        };
    }

    private void TickNativeInteractiveGraphics(PcBattlePresentation presentation)
    {
        if (presentation.NativeGraphics is not { Interactive: { Completed: false } live } shadow) return;
        var module = Content.ResolveNativeBattleGraphics(live.Current.ModuleSha256);
        var current = live.Current.Graphics();
        var callbacks = NativeSelectionCallbacks(module);
        var player = module.CreatePlayer(new EffectActorAnimationSeed(current.CreateMemory().Bytes.Span),
            current.CreateVideo(), callbacks);
        player.ApplyWrites(current.SettingsWrites());
        var messages = new EffectBattleMessages(module.Data, player.Memory,
            sound: id => callbacks.DispatchSound(player.Memory, id));
        var consumed = live.ConsumedConfirmations;
        byte confirm = 0, cancel = 0;
        if (messages.PendingGate is { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation } gate &&
            consumed < live.Confirmations.Length && live.Confirmations[consumed].VisualId == gate.VisualId)
        {
            var observed = live.Confirmations[consumed++];
            confirm = observed.Confirm;
            cancel = observed.Cancel;
        }
        messages.SetInput(confirm, cancel);
        messages.ExecuteTick();
        var frame = player.Advance(render: false);
        var next = PcBattleGraphicsResidency.Capture(live.Current.ModuleSha256, player.CaptureResidency());
        presentation.NativeGraphics = shadow with
        {
            Exit = frame.Completed ? next : null,
            NativeFrames = checked(live.Steps + 1),
            Interactive = new(next, checked(live.Steps + 1), frame.Completed)
            {
                Confirmations = live.Confirmations,
                ConsumedConfirmations = consumed
            }
        };
    }

    // The full static film has now naturally completed and every real user
    // confirmation has been journaled. Finish only private graphics, supplying
    // each observed confirmation at its corresponding original message gate.
    private void CompleteNativeInteractiveGraphics(PcBattlePresentation presentation)
    {
        for (var step = 0; step < NativeSelectedPreparationFrames &&
            presentation.NativeGraphics?.Interactive is { Completed: false }; step++)
        {
            var live = presentation.NativeGraphics!.Interactive!;
            var module = Content.ResolveNativeBattleGraphics(live.Current.ModuleSha256);
            var gate = new EffectBattleMessages(module.Data, live.Current.Graphics().CreateMemory()).PendingGate;
            if (gate is { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation } &&
                (live.ConsumedConfirmations == live.Confirmations.Length ||
                 live.Confirmations[live.ConsumedConfirmations].VisualId != gate.VisualId))
                break;
            TickNativeInteractiveGraphics(presentation);
        }
        if (presentation.NativeGraphics is not { Interactive: { } final } shadow) return;
        if (!final.Completed || final.ConsumedConfirmations != final.Confirmations.Length)
            presentation.NativeGraphics = shadow with
            {
                Exit = null,
                UnavailableReason = "The transformation graphics did not complete from its observed caption inputs."
            };
    }

    // Only the battle-owned private clock changes here. Entry/header/movie
    // snapshots own separate arrays, so later idle ticks cannot alter a save.
    private void TickIdleNativeGraphicsClock()
    {
        if (State.Battle is not { Presentation: null, NativeGraphicsResidency: { } resident }) return;
        static void Increment(byte[] memory, int address)
        {
            var value = (memory[address] | memory[address + 1] << 8) + 1;
            memory[address] = unchecked((byte)value);
            memory[address + 1] = unchecked((byte)(value >> 8));
        }
        Increment(resident.Memory, 0x4F);
        Increment(resident.Memory, 0x51);
    }

    private static void ValidateNativeInteractiveGraphics(PcBattleState battle,
        PcBattlePresentation presentation, PcNativeGraphicsPlayback graphics)
    {
        var live = graphics.Interactive!;
        if (presentation.SuperSaiyanTrack is null || presentation.NativeSkill is not null ||
            battle.NativeSkills?.GetValueOrDefault(presentation.Event) is not { Header.SuperSaiyan: true } ||
            live.Steps < 0 || live.Steps != graphics.NativeFrames ||
            live.Current.ModuleSha256 != graphics.Entry.ModuleSha256 ||
            graphics.UnavailableReason is not null || live.Confirmations is null || live.ConsumedConfirmations < 0 ||
            live.ConsumedConfirmations > live.Confirmations.Length ||
            live.Confirmations.Any(value => value is null || value.VisualId is < 285 or > 289) ||
            live.Completed != (graphics.Exit is not null) ||
            graphics.Exit is not null && graphics.Exit.Identity() != live.Current.Identity())
            throw new InvalidDataException("Invalid interactive transformation graphics checkpoint.");
        var memory = live.Current.Graphics().CreateMemory();
        if (live.Completed != ((memory.ReadByte(0xB8) & 0xC0) == 0xC0))
            throw new InvalidDataException("Transformation graphics completion differs from its saved interpreter.");
    }
}
