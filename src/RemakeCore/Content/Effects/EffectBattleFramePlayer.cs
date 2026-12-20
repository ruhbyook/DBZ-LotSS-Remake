namespace DbzLotss.RemakeCore.Content.Effects;

public sealed record EffectBattleFrame(int Index, byte[]? Pixels, bool Completed,
    EffectMode0Frame Settings, EffectActorUpdateTick Player, EffectActorUpdateTick Enemy)
{
    public EffectBattleRaster? FullRaster { get; init; }
    public EffectBattleDrawingFrame? ImpactClearFrame { get; init; }
}

public sealed record EffectBattleDrawingFrame(int Index, byte[]? Pixels, EffectMode0Frame Settings,
    bool SkipRemainingUpdates = false)
{
    public EffectBattleRaster? FullRaster { get; init; }
    internal EffectVideoMemory? DisplayedVideo { get; init; }
}

public sealed class EffectBattleFramePlayer
{
    private readonly EffectActorAnimation actors;
    private readonly IEffectGraphicsData graphicsData;
    private readonly EffectActorDisplay display;
    private readonly EffectHitMarkerAnimation markers;
    private readonly EffectObjectAnimation objects;
    private readonly EffectTimedObjectAnimation timed;
    private readonly EffectActorPalettePulse pulses;
    private readonly EffectBackgroundAnimation backgrounds;
    private readonly EffectActorShadows shadows;
    private readonly EffectAuxiliaryActorAnimation auxiliary;
    private readonly EffectBattleCamera camera;
    private readonly EffectCameraRasterData? cameraRasters;
    private readonly EffectVideoTransfers uploads;
    private readonly EffectBattleHud hud;
    private readonly EffectBattleTransition transition;
    private readonly Dictionary<int, (byte[] Descriptor, byte[] Pixels)> pendingActorUploads = [];
    private readonly byte[] screens = [0x3C, 0x61, 0x69, 0x73];
    private readonly byte[] tiles = [2, 3, 4, 5];
    private bool HasBackgroundBody => ((graphicsData.ReadByte(0x0D8200 + (Memory.ReadByte(0x1420) & 127)) |
        graphicsData.ReadByte(0x0D8200 + (Memory.ReadByte(0x1460) & 127))) & 128) != 0;
    public EffectVmMemory Memory => actors.Memory;
    public EffectVideoMemory Video { get; }
    public int FrameIndex { get; private set; }
    public bool Completed { get; private set; }
    public bool CaptureFullRaster { get; set; }
    public int FullRasterHeight { get; set; } = 224;
    public IEffectGraphicsData? InterfaceData { get; set; }
    public bool UpdateBattleHud { get; set; }
    public bool SourceFrameCommit { get; set; }
    public bool UseDrawingScreenForUpperRows { get; set; }
    // Optional display-only BG1 arrangement. Both inputs are read-only; the
    // returned words affect this raster, never the saved writer or video queue.
    public Func<ReadOnlyMemory<byte>,ReadOnlyMemory<ushort>,ushort[]>? CaptionTileLayout { get; set; }
    // Optional PC sprite-art projection. Capture the displayed actor state
    // before drawing changes its pose; replace only the private raster view.
    // Script memory, queued transfers and saved video remain source-exact.
    public Func<ReadOnlyMemory<byte>,Func<EffectVideoMemory,EffectVideoMemory>?>? ObjectTileLayout { get; set; }



    public EffectBattleFramePlayer(EffectActorAnimation actors, IEffectGraphicsData data, EffectVideoMemory video)
    {
        this.actors = actors ?? throw new ArgumentNullException(nameof(actors));
        ArgumentNullException.ThrowIfNull(data);
        graphicsData = data;
        cameraRasters = (data as EffectGraphicsData)?.CameraRasters;
        Video = video ?? throw new ArgumentNullException(nameof(video));
        display = new(data, new EffectActorGraphics(data), Memory);
        markers = new(data, Memory);
        objects = new(data, Memory);
        timed = new(data, Memory);
        pulses = new(data, Memory);
        backgrounds = new(data, Memory);
        shadows = new(data, Memory);
        auxiliary = new(Memory);
        camera = new(Memory);
        uploads = new(data, Memory, video);
        hud = new(data, Memory);
        transition = new(data, Memory);
    }

    public EffectBattleGraphicsResidency CaptureResidency()
        => new(Memory.Bytes.Span, Video, screens, tiles);

    public void ApplyWrites(IEnumerable<EffectVideoWrite> writes)
    {
        foreach (var write in writes)
        {
            if (write.Register is >= 0x2107 and <= 0x210A)
                screens[write.Register - 0x2107] = write.Value;
            else if (write.Register is 0x210B or 0x210C)
            {
                var index = (write.Register - 0x210B) * 2;
                tiles[index] = (byte)(write.Value & 7);
                tiles[index + 1] = (byte)((write.Value >> 4) & 7);
            }
        }
    }

    public EffectBattleFrame Advance(bool render = true, Action? afterDrawing = null)
    {
        if (Completed) throw new InvalidOperationException("The battle graphics program has completed.");
        var drawing = DrawFrame(render);
        afterDrawing?.Invoke();
        if (SourceFrameCommit)
        {
            var gate = transition.ExecuteFrameGate();
            if (gate.Transition is { } update)
            {
                ApplyWrites(update.PpuWrites);
                if (update.State >= 0x8C) ApplyWrites(uploads.ExecuteBlankingUpload().RegisterWrites);
            }
            if (gate.SkipRemainingUpdates)
            {
                Memory.WriteWord(0x4F, Memory.ReadWord(0x4F) + 1);
                Memory.WriteWord(0x51, Memory.ReadWord(0x51) + 1);
                CommitFrame();
                var waiting = new EffectActorUpdateTick(new(null, 0, 0, true), null, null, null, []);
                return new(FrameIndex++, drawing.Pixels, false, drawing.Settings, waiting, waiting) { FullRaster = drawing.FullRaster };
            }
        }
        if (UpdateBattleHud) hud.ExecuteTick();
        drawing = ResolveCameraRaster(drawing, camera.ExecuteTick());
        var result = UpdateActorsAfterDrawing(drawing, FrameIndex++);
        CommitFrame();
        return result;
    }

    // A source state handler can complete its message gate after DrawOnly,
    // then execute both actors in that same already-rendered frame.
    internal EffectBattleFrame UpdateDrawnFrame(EffectBattleDrawingFrame drawing)
        => UpdateActorsAfterDrawing(drawing, FrameIndex - 1);

    private EffectBattleFrame UpdateActorsAfterDrawing(EffectBattleDrawingFrame drawing, int index)
    {
        var player = actors.ExecuteActorUpdate(0x1400);
        ApplyWrites(player.PpuWrites);
        var enemy = actors.ExecuteActorUpdate(0x1440);
        ApplyWrites(enemy.PpuWrites);
        // An actor command may replace both a drawing-phase descriptor and
        // its shared scratch bytes before the next NMI. Keep the prepared tiles.
        foreach (var (descriptor, queued) in pendingActorUploads)
            if (!Memory.Bytes.Span.Slice(descriptor, 8).SequenceEqual(queued.Descriptor))
                uploads.ExecuteReplacedDrawingUpload(queued.Descriptor, queued.Pixels);
        pendingActorUploads.Clear();
        Completed = (Memory.ReadByte(0xB8) & 0xC0) == 0xC0;
        if (!Completed)
        {
            Memory.WriteWord(0x4F, Memory.ReadWord(0x4F) + 1);
            Memory.WriteWord(0x51, Memory.ReadWord(0x51) + 1);
        }
        var raster = drawing.FullRaster;
        var pixels = drawing.Pixels;
        if (SourceFrameCommit && drawing.DisplayedVideo is { } displayed &&
            (Memory.ReadByte(0xB0) == 0x10 && Memory.ReadByte(0x153D) != 0 && HasBackgroundBody &&
                raster?.Settings is { MainScreen: 0x1C } ||
             Memory.ReadByte(0xB0) == 0x18 && raster?.Settings is { MainScreen: 0 }))
        {
            // BG-backed bodies retain their qualified early layer retirement.
            // Normal actors keep the completed drawing through command32; the
            // following palette upload supplies the white flash. Rebuilding
            // that drawing with the new mask exposes its old backdrop colour.
            raster = EffectBattleRaster.Capture(displayed, Memory, drawing.Settings, FullRasterHeight);
            pixels = raster.TryArena(drawing.Settings) ?? EffectMode0Renderer.RenderArena(displayed, drawing.Settings);
        }
        EffectBattleDrawingFrame? impactClearFrame = null;
        if (SourceFrameCommit && drawing.Settings.MainScreen == 0x1A && Memory.ReadByte(0xB0) == 0x18)
        {
            // DC7C retires BG2 while the preceding upload still supplies the
            // background scroll and palette for this final impact picture.
            var clearSettings = drawing.Settings with { MainScreen = 0x18 };
            var uploaded = drawing.DisplayedVideo;
            var clearRaster = uploaded is null ? null :
                EffectBattleRaster.Capture(uploaded, Memory, clearSettings, FullRasterHeight);
            var clearPixels = uploaded is null ? null : clearRaster!.TryArena(clearSettings)
                ?? EffectMode0Renderer.RenderArena(uploaded, clearSettings);
            impactClearFrame = new(index + 1, clearPixels, clearSettings) { FullRaster = clearRaster };
        }
        return new(index, pixels, Completed, drawing.Settings, player, enemy)
        { FullRaster = raster, ImpactClearFrame = impactClearFrame };
    }
    // Source header phases draw and update the camera, then run their state
    // handler. They do not execute CA10's actor graphics programs.
    public EffectBattleDrawingFrame DrawOnly(bool render = true, Func<bool>? beforeCamera = null)
    {
        var drawing = DrawFrame(render);
        var skip = beforeCamera?.Invoke() == true;
        if (!skip) drawing = ResolveCameraRaster(drawing, camera.ExecuteTick());
        FrameIndex++;
        return drawing with { SkipRemainingUpdates = skip };
    }

    private EffectBattleDrawingFrame ResolveCameraRaster(EffectBattleDrawingFrame drawing, EffectBattleCameraTick tick)
    {
        if (!SourceFrameCommit || cameraRasters is null || tick.Scroll is not { } target ||
            drawing.DisplayedVideo is not { } displayed || drawing.FullRaster?.Settings is not { } full)
            return drawing;
        var context = new EffectCameraRasterContext(Memory.ReadByte(0xB7),Memory.ReadByte(0x1420),Memory.ReadByte(0x1460),
            Memory.ReadByte(0x1A0),Memory.ReadByte(0x1E7),Memory.ReadByte(0x14C2),Memory.ReadByte(0x14E8),
            Memory.ReadWord(0x4F)&3,Memory.ReadWord(0x51)%12,Memory.ReadByte(0x14FF),Memory.ReadByte(0x1540),
            Memory.ReadByte(0x1D6),Memory.ReadByte(0x14FE),Memory.ReadByte(0x153B),Memory.ReadByte(0x153C));
        static ushort Offset(int value)=>(ushort)(value&1023);
        var near=drawing.Settings.Backgrounds[2];var far=drawing.Settings.Backgrounds[3];
        var before=new EffectCameraScrollState(Offset(near.ScrollX),Offset(near.ScrollY),Offset(far.ScrollX),Offset(far.ScrollY));
        var after=new EffectCameraScrollState(Offset(target.Bg3X),Offset(target.Bg3Y),Offset(target.Bg4X),Offset(target.Bg4Y));
        var profile=cameraRasters.Find(context,before,after);
        // Wrapped coordinates can share a canvas key while requiring different
        // intermediate offsets. Preserve the selected timing and current words.
        if(profile is null||near.ScrollX!=before.NearX||far.ScrollX!=before.FarX||
            target.Bg3X!=after.NearX||target.Bg4X!=after.FarX)
            profile=cameraRasters.TranslateCamera(context,
                new(near.ScrollX,near.ScrollY,far.ScrollX,far.ScrollY),
                new(unchecked((ushort)target.Bg3X),unchecked((ushort)target.Bg3Y),
                    unchecked((ushort)target.Bg4X),unchecked((ushort)target.Bg4Y)),profile)??profile;
        if(profile is null || profile.Scrolls.Any(scroll=>scroll.Pixel>=full.RenderHeight*EffectMode0Renderer.Width))return drawing;
        var settings=drawing.Settings with{Scrolls=profile.Scrolls};
        var complete=full with{Scrolls=profile.Scrolls};
        var raster=new EffectBattleRaster(EffectMode0Renderer.Render(displayed,complete),complete);
        var pixels=raster.TryArena(settings)??EffectMode0Renderer.RenderArena(displayed,settings);
        return drawing with{Settings=settings,FullRaster=raster,Pixels=pixels};
    }

    public void CommitFrame()
    {
        if (!SourceFrameCommit) return;
        // 05:830D latches the camera for the following object drawing pass.
        Memory.WriteByte(0xB3, Memory.ReadByte(0xAD) < 3 ? 0 : Memory.ReadByte(0xB0));
        Memory.WriteWord(0xB4, Memory.ReadWord(0xB1));
        Memory.WriteWord(0x37, Memory.ReadWord(0x17D7));
        Memory.WriteWord(0x39, Memory.ReadWord(0x17D9));
        Memory.WriteWord(0x33, Memory.ReadWord(0x17DB));
        Memory.WriteWord(0x35, Memory.ReadWord(0x17DD));
    }

    private EffectBattleDrawingFrame DrawFrame(bool render)
    {
        pendingActorUploads.Clear();
        if (InterfaceData is { } hudData && HasBackgroundBody &&
            new EffectBattleScreenResources(hudData, Memory, Video).RepairMissingPanels()) hud.ExecuteTick();
        // Actor updates can queue a map using the shared graphics buffer.
        // Consume it before this drawing pass can decompress another resource there.
        if (SourceFrameCommit) ApplyWrites(uploads.ExecuteBlankingUpload().RegisterWrites);
        // The displayed frame uses the preceding NMI's uploaded objects.
        // This drawing pass prepares the following frame's video buffers.
        var displayedObjects = render && CaptureFullRaster && SourceFrameCommit
            ? Video.Oam.ToArray() : null;
        var precedingScrolls = displayedObjects is null ? null : Enumerable.Range(0, 4).Select(index =>
            ((ushort)Memory.ReadWord(0x17D7 + index * 4), (ushort)Memory.ReadWord(0x17D9 + index * 4))).ToArray();
        var objectTiles = render && SourceFrameCommit ? ObjectTileLayout?.Invoke(Memory.Bytes) : null;
        var actorUploads = new Dictionary<int, (byte[] Descriptor, byte[] Pixels)>();
        if (SourceFrameCommit)
        {
            // 05:820D clears the projection scratch after uploading its scroll.
            Memory.WriteWord(0x33, 0);
            Memory.WriteWord(0x35, 0);
        }
        Memory.WriteWord(0x55, 0);
        if (InterfaceData is { } ui)
        {
            // Earlier native saves omitted the inherited game-dialogue byte.
            // Restore its battle value before selecting the portrait palettes.
            Memory.WriteByte(0x61, SourceFrameCommit ? 2 : 1);
            new EffectUiPortraits(ui, Memory).AppendObjects();
        }
        markers.ExecuteTick();
        objects.ExecuteTick(0);
        timed.ExecuteTick();
        var lanes = Memory.ReadByte(0x14E8) == 2 ? new[] { 0, 4, 2, 6 } : new[] { 0, 2, 4, 6 };
        foreach (var lane in lanes)
        {
            if (lane == 2 && Memory.ReadByte(0x1D6) >= 128) continue;
            var actor = display.ExecuteDisplayAndFade(lane).Display;
            ApplyWrites(actor.PpuWrites);
            if (SourceFrameCommit && actor.UploadedBytes is > 0)
            {
                var descriptor = 0x800 + Memory.ReadWord(0x15E9 + lane);
                var queued = Memory.Bytes.Slice(descriptor, 8).ToArray();
                actorUploads[descriptor] = (queued, uploads.CaptureDrawingPixels(queued));
            }
        }
        pulses.ExecuteTick();
        ApplyWrites(backgrounds.ExecuteTick(0).PpuWrites);
        ApplyWrites(backgrounds.ExecuteTick(16).PpuWrites);
        objects.ExecuteTick(8);
        objects.ExecuteTick(16);
        shadows.ExecuteTick();
        auxiliary.ExecuteTick();
        for (var cursor = Memory.ReadWord(0x55); cursor < 512; cursor += 4)
            Memory.WriteByte(0x401 + cursor, 240);
        if (SourceFrameCommit)
        {
            var deferred = new HashSet<int>();
            foreach (var (descriptor, queued) in actorUploads)
            {
                // Preserve the actor transfer when a background reuses its
                // descriptor. Then upload the replacement before scratch reuse.
                if (Memory.Bytes.Span.Slice(descriptor, 8).SequenceEqual(queued.Descriptor))
                {
                    deferred.Add(descriptor);
                    pendingActorUploads.Add(descriptor, queued);
                }
                else uploads.ExecuteReplacedDrawingUpload(queued.Descriptor, queued.Pixels);
            }
            uploads.ExecuteDrawingUpload(deferred);
        }
        else uploads.ExecuteBlankingUpload();
        var settings = new EffectMode0Frame(Enumerable.Range(0, 4).Select(index =>
            new EffectMode0Layer(screens[index], tiles[index],
                (ushort)Memory.ReadWord(0x17D7 + index * 4), (ushort)Memory.ReadWord(0x17D9 + index * 4))).ToArray(),
            MainScreen: (byte)((Memory.ReadByte(0xB0) & 14) | 16), OpaqueBackdrop: true);
        // Capture before camera/actor updates, using the same uploaded video.
        // Reuse that raster for the old crop only when every source row has
        // the identical layer/object settings. Other states retain the old
        // independent arena renderer and its exact transparency behavior.
        var displayed = Video;
        if (displayedObjects is not null)
        {
            var largeBody = HasBackgroundBody;
            // FD9F stages body backgrounds and their face objects together.
            // Display their preceding scroll alongside the preceding OAM.
            if (largeBody && precedingScrolls is not null)
            {
                var layers = settings.Backgrounds.ToArray();
                foreach (var offset in new[] { 0, 16 })
                {
                    var lane = Memory.ReadByte(0x150A + offset);
                    if (Memory.ReadByte(0x1507 + offset) == 0 || lane is < 2 or > 4) continue;
                    var (horizontal, vertical) = precedingScrolls[lane - 1];
                    layers[lane - 1] = layers[lane - 1] with { ScrollX = horizontal, ScrollY = vertical };
                }
                settings = settings with { Backgrounds = layers };
            }
            displayed = new(Video.Vram.Span, Video.Cgram.Span, displayedObjects);
        }
        if (render && !SourceFrameCommit) objectTiles = ObjectTileLayout?.Invoke(Memory.Bytes);
        if (objectTiles is not null) displayed = objectTiles(displayed);
        EffectBattleRaster? full = null;
        if (render && CaptureFullRaster)
        {
            var fullSettings = EffectBattleRaster.SettingsFor(Memory, settings, FullRasterHeight);
            if (UseDrawingScreenForUpperRows)
            {
                // Isolated legacy movies own the actor drawing but have no
                // preceding selection header to latch the upper screen mask.
                // Extend that same drawing above its original arena crop.
                for (var row = 0; row < EffectMode0Renderer.ArenaFirstRow; row++)
                    fullSettings.Rows![row] = new(settings.MainScreen, settings.ObjectSelection);
            }
            if(CaptionTileLayout is{} arrange)
            {
                var start=(fullSettings.Backgrounds[0].Screen&0x7C)<<9;
                var words=Enumerable.Range(0,1024).Select(i=>(ushort)(displayed.Vram.Span[(start+i*2)&65535]|displayed.Vram.Span[(start+i*2+1)&65535]<<8)).ToArray();
                var arranged=arrange(Memory.Bytes,words);
                if(arranged.Length!=1024)throw new InvalidDataException("Invalid display caption tilemap.");
                if(!arranged.AsSpan().SequenceEqual(words))
                {
                    var vram=displayed.Vram.ToArray();for(var i=0;i<1024;i++){vram[(start+i*2)&65535]=(byte)arranged[i];vram[(start+i*2+1)&65535]=(byte)(arranged[i]>>8);}
                    var remapped=new EffectVideoMemory(vram,displayed.Cgram.Span,displayed.Oam.Span);remapped.OamPorts.Restore(displayed.OamPorts.State);displayed=remapped;
                }
            }
            full = new(EffectMode0Renderer.Render(displayed, fullSettings), fullSettings);
        }
        var pixels = render ? full?.TryArena(settings)
            ?? EffectMode0Renderer.RenderArena(displayed, settings) : null;
        return new(FrameIndex, pixels, settings) { FullRaster = full, DisplayedVideo = full is null ? null : displayed };
    }

}
