using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

public sealed record PcNativeKiTraining(string ModuleSha256, BattleRecordSnapshot ActorBefore,
    PcBattleGraphicsResidency Current, int Frames, byte HeldButtons);

public sealed record PcNativeKiTrainingPicture(byte[] Arena, byte[] Caption);

public sealed partial class PcSession
{
    private bool applyingNativeKiMechanics;
    private static readonly ushort[] KiInstructionVisuals = [0xD1, 0xD3, 0xD4, 0xD5, 0xBE];

    public bool NativeKiTrainingActive => State.Story?.OptionalTraining?.KiExercise?.Native is not null;
    public EffectCaptionGate? NativeKiTrainingGate
    {
        get
        {
            if (State.Story?.OptionalTraining?.KiExercise?.Native is not { } saved) return null;
            return Content.ResolveNativeBattleGraphics(saved.ModuleSha256)
                .CreateKiTraining(saved.Current.Graphics()).PendingGate;
        }
    }

    public bool CanBeginNativeKiTraining => Content.NativeBattleGraphics is not null &&
        State.Story?.OptionalTraining?.KiExercise is { Native: null, Page: 0, Ticks: 0,
            Phase: PcKiExercisePhase.Instructions or PcKiExercisePhase.Refused };

    // Presentation is selected independently from the existing mechanics API.
    // Existing saves without this optional owner retain their prior controls.
    public void BeginNativeKiTraining()
    {
        if (!CanBeginNativeKiTraining) throw new InvalidOperationException("No new Ki exercise presentation is ready.");
        var k = State.Story!.OptionalTraining!.KiExercise!;
        var module = Content.NativeBattleGraphics!;
        var actor = BattleRecordSnapshot.FromRecord(State.Party[k.Actor].ToRecord(Data));
        var graphics = EffectKiTrainingPresentation.Initialize(module.Data, actor,
            checked((byte)State.Map), Data.BattleArtwork!.MapFlags[State.Map],
            unchecked((ushort)State.Ticks), FrameCounter, checked((byte)TextSpeed),
            State.AttackRandom, State.DefenseRandom);
        var memory = graphics.CreateMemory();
        memory.WriteByte(0x1E4, k.Allowance);
        graphics = new(memory.Bytes.Span, graphics.CreateVideo(), graphics.CopyScreens(), graphics.CopyTiles());
        var sha = Data.NativeBattleGraphics!.Sha256;
        k.Native = new(sha, actor, PcBattleGraphicsResidency.Capture(sha, graphics), 0, 0);
    }

    public void TickNativeKiTraining(bool heldA = false, bool heldB = false,
        bool heldX = false, bool heldY = false)
    {
        var k = State.Story?.OptionalTraining?.KiExercise
            ?? throw new InvalidOperationException("No Ki exercise presentation is active.");
        var saved = k.Native ?? throw new InvalidOperationException("No native Ki exercise is active.");
        var held = (byte)((heldA ? 1 : 0) | (heldB ? 2 : 0) | (heldX ? 4 : 0) | (heldY ? 8 : 0));
        var edges = held & ~saved.HeldButtons;
        var buttons47 = (byte)(((edges & 1) != 0 ? 0x80 : 0) | ((edges & 4) != 0 ? 0x40 : 0));
        var buttons48 = (byte)(((edges & 2) != 0 ? 0x80 : 0) | ((edges & 8) != 0 ? 0x40 : 0));
        var sounds = new List<byte>();
        var module = Content.ResolveNativeBattleGraphics(saved.ModuleSha256);
        var player = module.CreateKiTraining(saved.Current.Graphics(), sounds.Add);
        var ticksBefore = State.Ticks;
        var previousClock = saved.Current.Memory[0x4F] | saved.Current.Memory[0x50] << 8;
        var frame = player.Advance(buttons47, buttons48, render: false);
        var elapsed = unchecked((ushort)(player.Memory.ReadWord(0x4F) - previousClock));
        if (elapsed > 1) throw new InvalidDataException("Native Ki graphics advanced an invalid source clock.");
        applyingNativeKiMechanics = true;
        try
        {
            var instruction = Array.IndexOf(KiInstructionVisuals, frame.VisualAfter);
            while (k.Phase == PcKiExercisePhase.Instructions && instruction > k.Page)
                ConfirmKiTraining();
            if (frame.ChargeTicksAfter != frame.ChargeTicksBefore)
            {
                if (frame.ChargeTicksAfter != frame.ChargeTicksBefore + 1 || frame.ChargeTicksAfter > 300)
                    throw new InvalidDataException("Native Ki exercise advanced a different charge counter.");
                // BE has really completed before the first7A tick. Preserve
                // the previous held state when admitting this first edge.
                while (k.Phase == PcKiExercisePhase.Instructions)
                    ConfirmKiTraining((saved.HeldButtons & 1) != 0, (saved.HeldButtons & 2) != 0,
                        (saved.HeldButtons & 4) != 0, (saved.HeldButtons & 8) != 0);
                TickKiTraining(heldA, heldB, heldX, heldY);
                if (k.Ticks != frame.ChargeTicksAfter || k.Meter != frame.Meter)
                    throw new InvalidDataException("Native Ki meter differs from the existing gameplay counter.");
            }
            // D6 and the result animation remain graphics-owned. The real
            // cost is acknowledged only when BD advances into CA.
            if (k.Phase == PcKiExercisePhase.Reward && frame.VisualAfter == 0xCA)
                ConfirmKiTraining();
            // TickKiTraining has already counted a charging frame. Bind
            // the complete native scene to its observed source clocks once,
            // including instruction waits and the final actor's51 reset.
            State.Ticks = checked(ticksBefore + elapsed);
            State.FrameCounterOffset = unchecked((ushort)(player.Memory.ReadWord(0x51) - State.Ticks));
            if (frame.Drawing.Completed)
            {
                if (k.Phase == PcKiExercisePhase.Cost && frame.VisualAfter == 0xCA ||
                    k.Phase == PcKiExercisePhase.Refused && frame.VisualAfter == 0xC5)
                    ConfirmKiTraining();
                else throw new InvalidDataException("Native Ki exercise completed before its actual result receipt.");
            }
            else k.Native = saved with
            {
                Current = PcBattleGraphicsResidency.Capture(saved.ModuleSha256, player.Capture()),
                Frames = checked(saved.Frames + 1), HeldButtons = held
            };
        }
        finally { applyingNativeKiMechanics = false; }
        RegisterNativeSelectionSounds(sounds);
    }

    public byte[] RenderKiScreen()
    {
        var saved = State.Story?.OptionalTraining?.KiExercise?.Native
            ?? throw new InvalidOperationException("No native Ki exercise is active.");
        var module = Content.ResolveNativeBattleGraphics(saved.ModuleSha256);
        return module.CreateKiTraining(saved.Current.Graphics()).RenderScreen().Pixels;
    }

    public PcNativeKiTrainingPicture RenderNativeKiTraining()
    {
        var saved = State.Story?.OptionalTraining?.KiExercise?.Native
            ?? throw new InvalidOperationException("No native Ki exercise is active.");
        var module = Content.ResolveNativeBattleGraphics(saved.ModuleSha256);
        // Rendering gets its own private state and no live sound observer.
        var player = module.CreateKiTraining(saved.Current.Graphics());
        var frame = player.Advance(render: true);
        return new(frame.Drawing.Pixels!, frame.Caption!);
    }

    private static void ValidateNativeKiTraining(PcContent content, PcSave state)
    {
        if (state.Story?.OptionalTraining?.KiExercise is not { Native: { } saved } k) return;
        if (saved.ActorBefore is null || saved.Current is null || saved.Frames < 0 ||
            saved.HeldButtons > 15 || saved.Current.ModuleSha256 != saved.ModuleSha256 ||
            saved.ActorBefore.CardId != k.Identity || saved.ActorBefore.OriginalRosterIndex != k.Roster ||
            saved.ActorBefore.CurrentKi != k.InitialKi || saved.ActorBefore.MaxKi != k.InitialMaxKi)
            throw new InvalidDataException("Invalid native Ki training snapshot.");
        _ = content.ResolveNativeBattleGraphics(saved.ModuleSha256);
        var memory = saved.Current.Graphics().CreateMemory();
        if (memory.ReadByte(0x1D6) != 0x60 || memory.ReadByte(0xB7) != 0x7C ||
            memory.ReadByte(0xB01) != k.Identity || memory.ReadByte(0x1E4) != k.Allowance ||
            memory.ReadWord(0xB0C) != k.InitialMaxKi ||
            memory.ReadWord(0xB05) != state.Party[k.Actor].Ki || memory.ReadByte(0x14CC) != k.Meter ||
            memory.ReadWord(0x14CD) != k.Ticks)
            throw new InvalidDataException("Native Ki graphics differ from their gameplay boundary.");
    }
}
