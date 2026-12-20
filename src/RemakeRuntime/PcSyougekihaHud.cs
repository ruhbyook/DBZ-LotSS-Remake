using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private PcBattlePresentation? legacySyougekihaHudAttempt;
    private PcBattleGraphicsResidency? legacySyougekihaOpeningEntry;
    private EffectBattleRaster? legacySyougekihaOpening;
    private int legacySyougekihaHeaderSteps;

    internal bool LegacySyougekihaOpeningActive =>
        State.Battle is { Presentation: { Frame: 0, NativeGraphics: { } graphics } p } battle &&
        FiniteSyougekihaMovieOwner(Content, battle, p) && ReferenceEquals(legacySyougekihaOpeningEntry, graphics.Entry) && legacySyougekihaOpening is not null;

    private EffectBattleSelectionLifecycle CreateLegacySyougekihaSelection(PcBattlePresentation p,
        PcNativeSelectedSkillRequest request, int scouterCounter)
    {
        var module = Content.NativeBattleGraphics!;
        var clock4F = checked((ushort)(p.PalettePhase ?? 0));
        var clock51 = checked((ushort)(p.EffectPalettePhase ?? 0));
        var input = request.SelectionInput(clock4F, clock51);
        var resident = EffectBattleEntryInitializer.Initialize(module.Data, input);
        var seed = resident.CreateMemory();
        seed.WriteByte(0x1D0, request.CaptionSpeed); seed.WriteByte(0x1AE, scouterCounter);
        resident = new(seed.Bytes.Span, resident.CreateVideo(), resident.CopyScreens(), resident.CopyTiles());
        return module.CreateSelection(input, resident, request.Header!.Input(clock4F, clock51), NativeSelectionCallbacks(module));
    }

    // 05:894A initializes the effect after drawing the preceding selection.
    // A legacy finite film starts before its first body upload. Keep that
    // preceding source picture for its setup frame, without advancing the film.
    private EffectBattleRaster? RenderLegacySyougekihaOpening(PcBattleState battle,
        PcBattlePresentation p, PcNativeSelectedSkillRequest request, PcBattleGraphicsResidency entry)
    {
        if (p.Frame != 0 || !FiniteSyougekihaMovieOwner(Content, battle, p) || request.Header is null) return null;
        if (ReferenceEquals(legacySyougekihaOpeningEntry, entry) && legacySyougekihaOpening is { } cached)
            return cached with { Pixels = cached.Pixels.ToArray() };
        var scouterCounter = entry.Graphics().CreateMemory().ReadByte(0x1AE);
        if (!ReferenceEquals(legacySyougekihaOpeningEntry, entry))
        {
            legacySyougekihaOpeningEntry = entry; legacySyougekihaOpening = null; legacySyougekihaHeaderSteps = 0;
            var probe = CreateLegacySyougekihaSelection(p, request, scouterCounter);
            while (!probe.EffectReady && legacySyougekihaHeaderSteps < NativeSelectedPreparationFrames)
            { probe.Advance(render: false); legacySyougekihaHeaderSteps++; }
            if (!probe.EffectReady) { legacySyougekihaHeaderSteps = 0; return null; }
        }
        if (legacySyougekihaOpening is null && legacySyougekihaHeaderSteps > 0)
        {
            var replay = CreateLegacySyougekihaSelection(p, request, scouterCounter);
            replay.CaptureFullRaster = true; replay.FullRasterHeight = PcBattleUiRenderer.Height;
            for (var frame = 0; frame < legacySyougekihaHeaderSteps; frame++)
            {
                var last = frame == legacySyougekihaHeaderSteps - 1;
                var drawing = replay.Advance(render: last);
                if (last && drawing.EffectReady) legacySyougekihaOpening = drawing.Drawing.FullRaster;
            }
        }
        return legacySyougekihaOpening is { } opening ? opening with { Pixels = opening.Pixels.ToArray() } : null;
    }

    // Rebuild only the source interface that older finite saves did not keep.
    // The original finite body/plane film, its clock and audio remain owned.
    private void PrepareLegacySyougekihaHud(PcBattleState battle,PcBattlePresentation p)
    {
        if(p.NativeGraphics is not null || p.SyougekihaResultCaption is not null ||
            !FiniteSyougekihaMovieOwner(Content,battle,p) || ReferenceEquals(legacySyougekihaHudAttempt,p) ||
            battle.NativeSkills?.GetValueOrDefault(p.Event) is not{Action:1,Effect:0x20,Header:{SuperSaiyan:false},Group:null} request)return;
        legacySyougekihaHudAttempt=p;
        var module=Content.NativeBattleGraphics!;
        var clock4F=checked((ushort)(p.PalettePhase??0));var clock51=checked((ushort)(p.EffectPalettePhase??0));
        var selection=CreateLegacySyougekihaSelection(p,request,State.Scouter?.Counter??0);
        var headerSteps=0;
        while(headerSteps<NativeSelectedPreparationFrames&&!selection.EffectReady)
        {selection.Advance(render:false);headerSteps++;}
        if(!selection.EffectReady)return;
        var entry=selection.CaptureEffectEntry();var memory=entry.CreateMemory();
        // This film is already in progress. Preserve its saved entry phases,
        // rather than spending the privately reconstructed header clock twice.
        memory.WriteWord(0x4F,clock4F);memory.WriteWord(0x51,clock51);
        entry=new(memory.Bytes.Span,entry.CreateVideo(),entry.CopyScreens(),entry.CopyTiles());
        var build=PcNativeSelectedSkillMovie.PrepareInitialized(module,request,entry,NativeSelectedPreparationFrames);
        if(build.Movie is not{} movie || movie.Frames!=p.Frames)return;
        var currentFrame=p.Frame;p.Frame=p.Frames-1;bool matches;
        try
        {
            var old=PcBattleRenderer.Render(this);var actual=movie.Render(movie.Frames-1);
            matches=old.Length==actual.Length;
            for(var i=0;matches&&i<old.Length;i++)if((i&3)!=3&&(old[i]>>3)!=(actual[i]>>3))matches=false;
        }
        finally{p.Frame=currentFrame;}
        if(!matches)return;
        var saved=PcBattleGraphicsResidency.Capture(Data.NativeBattleGraphics!.Sha256,entry);
        p.NativeGraphics=new(saved,PcBattleGraphicsResidency.Capture(saved.ModuleSha256,movie.FinalGraphicsResidency),movie.Frames,null);
        fullRasterEntry=saved;fullRasterRequest=request;fullRasterMovie=movie;
        legacySyougekihaOpeningEntry=saved;legacySyougekihaOpening=null;legacySyougekihaHeaderSteps=headerSteps;
    }
}
