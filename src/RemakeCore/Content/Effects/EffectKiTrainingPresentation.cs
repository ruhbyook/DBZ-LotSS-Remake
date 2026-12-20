using DbzLotss.RemakeCore.Battle;

namespace DbzLotss.RemakeCore.Content.Effects;

public sealed record EffectKiTrainingFrame(EffectBattleFrame Drawing, ushort VisualBefore,
    ushort VisualAfter, EffectCaptionGate? GateBefore, EffectCaptionGate? GateAfter,
    int ChargeTicksBefore, int ChargeTicksAfter, byte Meter, byte[]? Caption);

// The selected-character graphics entry at05:C95B and its effect7C program.
// The caller retains the real actor, Ki cost, growth and session transaction.
public sealed class EffectKiTrainingPresentation
{
    private readonly EffectBattleFramePlayer player;
    private readonly EffectBattleMessages messages;
    private readonly EffectBattleCaptionLayer captions;

    public EffectKiTrainingPresentation(EffectGraphicsProgramProvider programs, IEffectGraphicsData data,
        EffectBattleGraphicsResidency graphics, Action<byte>? sound = null)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        var callbacks = new EffectActorPresentationServices(data, _ => { }, cue => sound?.Invoke(cue.Sound));
        player = new(new EffectActorAnimation(programs, data,
            new EffectActorAnimationSeed(graphics.CreateMemory().Bytes.Span), callbacks), data, graphics.CreateVideo());
        player.ApplyWrites(graphics.SettingsWrites());
        messages = new(data, player.Memory, sound: cue => callbacks.DispatchSound(player.Memory, cue));
        captions = new(data);
    }

    public EffectBattleRaster RenderScreen()
    {
        player.CaptureFullRaster = true;
        player.UseDrawingScreenForUpperRows = true;
        var frame = Advance();
        var screen = frame.Drawing.FullRaster ?? throw new InvalidOperationException("Missing Ki training raster.");
        // The isolated exercise has no battle header to supply the scanline masks.
        frame.Drawing.Pixels!.AsSpan(0, 127 * 1024).CopyTo(screen.Pixels.AsSpan(40 * 1024));
        for (int row = 0; row < 48; row++)
            frame.Caption!.AsSpan(row * 144 * 4, 144 * 4).CopyTo(screen.Pixels.AsSpan(((175 + row) * 256 + 56) * 4));
        return screen;
    }

    public EffectVmMemory Memory => player.Memory;
    public EffectCaptionGate? PendingGate => messages.PendingGate;
    public bool Completed => player.Completed;
    public EffectBattleGraphicsResidency Capture() => player.CaptureResidency();

    public EffectKiTrainingFrame Advance(byte newButtons47 = 0, byte newButtons48 = 0, bool render = true)
    {
        var visual = (ushort)Memory.ReadWord(0x14E4);
        var gate = messages.PendingGate;
        var ticks = Memory.ReadWord(0x14CD);
        messages.SetInput(newButtons47, newButtons48);
        messages.ExecuteTick();
        // The caption is observed after the message tick, before the actors
        // can launch the following instruction or result in this same frame.
        var caption = render ? captions.Render(Memory) : null;
        var drawing = player.Advance(render);
        if (drawing.Completed)
            for (var address = 0x1502; address <= 0x1505; address++) Memory.WriteByte(address, 0);
        return new(drawing, visual, (ushort)Memory.ReadWord(0x14E4), gate, messages.PendingGate,
            ticks, Memory.ReadWord(0x14CD), (byte)Memory.ReadByte(0x14CC), caption);
    }

    public static EffectBattleGraphicsResidency Initialize(IEffectGraphicsData data,
        BattleRecordSnapshot selected, byte map, byte flags, ushort clock4F, ushort clock51,
        byte textSpeed, ushort attackSeed, ushort defenseSeed)
    {
        ArgumentNullException.ThrowIfNull(selected);
        var input = new EffectOrdinarySkillInput([new(0, 0, selected)],
            [new(0, 0, BattleRecordSnapshot.FromRecord(new BattleRecord()))], 0, 0, false, 0, 0x7C,
            new(new(0, 0, 0), 0, (byte)attackSeed, 2, 0, 0,
                AttackSeed: attackSeed, DefenseSeed: defenseSeed),
            new(map, flags, 0, 0, 0, false, clock4F, clock51, false));
        var graphics = EffectBattleEntryInitializer.InitializeKiTraining(data, input);
        var memory = graphics.CreateMemory();
        memory.WriteByte(0x1D0, textSpeed);
        return new(memory.Bytes.Span, graphics.CreateVideo(), graphics.CopyScreens(), graphics.CopyTiles());
    }

    internal static void Setup(IEffectGraphicsData data, EffectVmMemory memory)
    {
        // 974A shared private battle reset followed by C4C0's display reset.
        foreach (var address in new[] { 0x153B, 0x153C, 0x1546, 0x1551, 0x14FD,
            0x1507, 0x1517, 0x1700, 0xAC }) memory.WriteByte(address, 0);
        memory.WriteByte(0x1480, 0x80);
        memory.WriteByte(0x29, 15);
        memory.WriteWord(0x33, 0);
        memory.WriteWord(0x35, 0);
        new EffectBattleBackground(data, memory).Initialize();
        memory.WriteByte(0x14C2, 0);
        memory.WriteByte(0x716, 0);
        new EffectBattleSetup(memory).Start(0x7C);
        // C525 is the common training effect entry, before C95B selects1C.
        memory.WriteByte(0xB0, 0);
        memory.WriteByte(0x14E8, 2);
        memory.WriteByte(0xAB, 0x1C);
        memory.WriteByte(0x1401, memory.ReadByte(0xB01));
        var actors = new EffectBattleActorSetup(data, memory);
        actors.InitializeActors();
        actors.ResetScroll();
        memory.WriteByte(0x1427, 2);
        memory.WriteByte(0x1467, 2);
        memory.WriteByte(0x14CC, 0);
        memory.WriteWord(0x14CD, 0);
    }
}
