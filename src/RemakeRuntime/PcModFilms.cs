namespace DbzLotss.RemakeRuntime;

// All coordinates are pixels in the chosen map. Each shot starts a fresh
// clock. Tracks paint back to front and may overlap or hand off a pose.
public sealed record PcModFilm(string Id, PcModCut[] Shots, PcModPageHook? BeforePage = null,
    PcModSceneHook? ReplaceScene = null);
public sealed record PcModSceneHook(string Kind, int FromFrame = 0);
public sealed record PcModPageHook(int Script, int Operation = 0, int Page = 0);
public sealed record PcModCut(string Map, int Frames, PcModTrack[] Actors,
    int X = 0, int Y = 0, int? ToX = null, int? ToY = null, string? Text = null,
    int FadeIn = 0, int FadeOut = 0, int? Flash = null, string? Sound = null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcStage? Stage {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcDirection? Direction {get;init;}
}
public sealed record PcStage(byte[]? Background,byte[]? Closeup,int Shake,int SoundFrame,string? Effect)
{
    // Link a shot to the map's 256 x 168 battle artwork. The original, full-size
    // PNG override remains available for individually composed shots.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool UseArena { get; init; }
}
public sealed record PcModTrack(string[] Poses, int X, int Y, int? ToX = null, int? ToY = null,
    int Start = 0, int? Duration = null, int Every = 6, bool Flip = false)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcWaypoint[]? Path {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Beam {get;init;}
}
public sealed record PcDirection(int Zoom,int Follow,string Effect,int Start,int Length,int X,int Y);
public sealed record PcFilmCursor(string Id, int Shot, int Frame);

public sealed partial class PcModStoryBook
{
    internal Dictionary<string, PcModFilm> Films { get; } = new();
    public IEnumerable<string> FighterSprites => Cells.Keys;
    public IEnumerable<PcModFilm> Cinematics => Films.Values;
    internal Dictionary<PcEarlySceneKind, PcModFilm> Scenes { get; } = new();
    internal Dictionary<PcModPageHook, PcModFilm> Hooks { get; } = new();
    internal Dictionary<string, (PcImage Image, Lazy<byte[]> Pixels)> Cells { get; } = new();
    private readonly HashSet<string> requiredCells = new();

    private void IndexFilms(PcGameData data, PcModFilm[] films)
    {
        if (films is not { Length: <= 512 }) throw new InvalidDataException("Use up to 512 films.");
        foreach (var film in films)
        {
            if (film == null || !PcModFiles.ValidId(film.Id) || !Films.TryAdd(film.Id, film) ||
                film.Shots is not { Length: >= 1 and <= 128 })
                throw new InvalidDataException("Give each film a unique ID and 1..128 shots.");
            if (film.ReplaceScene is {} scene &&
                (scene.FromFrame < 0 || !Enum.TryParse<PcEarlySceneKind>(scene.Kind, out var kind) ||
                !Enum.IsDefined(kind) || kind.ToString() != scene.Kind || !Scenes.TryAdd(kind, film)))
                throw new InvalidDataException("Unknown or duplicate campaign scene in " + film.Id);
            if (film.BeforePage is {} hook)
            {
                var operations = data.Messages.FirstOrDefault(m => m.Id == hook.Script)?.Operations;
                if (operations == null || (uint)hook.Operation >= operations.Length ||
                    operations[hook.Operation].Pages is not {} pages || (uint)hook.Page >= pages.Length ||
                    !Hooks.TryAdd(hook, film))
                    throw new InvalidDataException("Missing or duplicate campaign page for " + film.Id);
            }
            foreach (var cut in film.Shots)
            {
                var error = $"Check map, camera, timing, tracks and sound in film {film.Id}.";
                if (cut == null || cut.Map == null || !Maps.TryGetValue(cut.Map, out var map) ||
                    cut.Frames is < 1 or > 3600 || cut.Actors is not { Length: <= 32 } ||
                    cut.FadeIn < 0 || cut.FadeOut < 0 || cut.FadeIn > cut.Frames - cut.FadeOut ||
                    cut.Flash < 0 || cut.Flash >= cut.Frames || cut.Sound is not (null or "click" or "pulse" or "hit") ||
                    !Inside(cut.X, cut.Y) || !Inside(cut.ToX ?? cut.X, cut.ToY ?? cut.Y))
                    throw new InvalidDataException(error);
                bool Inside(int x, int y) => x >= 0 && y >= 0 && x <= map.Width * 16 - 256 && y <= map.Height * 16 - 239;
                if (cut.Stage is {} stage && (stage.Background is {Length:not 244736} || stage.Closeup is {Length:not 65536} ||
                    stage.Shake is <0 or >8 || stage.SoundFrame<0 || stage.SoundFrame>=cut.Frames))throw new InvalidDataException(error);
                if(cut.Direction is {} d && (d.Zoom is <100 or >400 || d.Follow<0 || d.Follow>cut.Actors.Length ||
                    d.Start<0 || d.Start>=cut.Frames || d.Length<1 || d.Length>cut.Frames-d.Start ||
                    d.X is <0 or >255 || d.Y is <0 or >238 || d.Effect is not ("None" or "Beam clash" or "Explosion" or "Pulse" or "Impact")))
                    throw new InvalidDataException(error);
                if (cut.Text != null) PcModFiles.FitPage(cut.Text);
                foreach (var actor in cut.Actors)
                {
                    if (actor == null || actor.Path is {Length:>32} || actor.Path?.Any(p=>p==null || p.X is <-512 or >16384 || p.Y is <-512 or >16384)==true ||
                        actor.Poses is not { Length: >= 1 and <= 64 } ||
                        actor.Start < 0 || actor.Start >= cut.Frames || actor.Duration < 1 ||
                        actor.Duration > cut.Frames - actor.Start || actor.Every is < 1 or > 3600 ||
                        new[] { actor.X, actor.Y, actor.ToX, actor.ToY }.Any(n => n is < -512 or > 16384))
                        throw new InvalidDataException(error);
                    foreach (var pose in actor.Poses)
                        if (pose?.StartsWith("fighter/", StringComparison.Ordinal) == true) requiredCells.Add(pose);
                        else if (!data.Images.Any(i => i.Id == pose && i.Width <= 256 && i.Height <= 256))
                            throw new InvalidDataException($"Unknown sprite '{pose}' in film {film.Id}.");
                }
            }
        }
    }

    private void ValidateFilmSprites()
    {
        foreach (var npc in Field.Values)
        {
            if (npc.Image.StartsWith("fighter/", StringComparison.Ordinal)) requiredCells.Add(npc.Image);
            foreach (var step in npc.Steps)
                if (step.EventSprite is {} sprite && sprite.StartsWith("fighter/", StringComparison.Ordinal))
                    requiredCells.Add(sprite);
        }
        foreach (var (fighter, ranks) in Cast)
            foreach (var image in ranks.Values.First().Sheet.Images)
                requiredCells.Add($"fighter/{fighter}/{image.Id}");
        foreach (var id in requiredCells)
        {
            var path = id.Split('/');
            if (path.Length != 3 || !Cast.TryGetValue(path[1], out var ranks))
                throw new InvalidDataException("Unknown fighter sprite " + id);
            var sheet = ranks.Values.First().Sheet;
            // Older projects can put a battle-only fighter on a map. Its
            // standing pose doubles as field art until a field frame is added.
            string pose = path[2] == "field" && !sheet.Images.Any(i => i.Id == "field") &&
                sheet.Images.Any(i => i.Id == "idle") ? "idle" : path[2];
            if (!sheet.Images.Any(i => i.Id == pose))
                throw new InvalidDataException($"Missing pose '{pose}' for {path[1]}. Choose a sprite in Characters or update the event.");
            int cell = sheet.Index(pose);
            Cells.Add(id, (sheet.Images[cell], sheet.Pixels[cell]));
        }
    }
}

public sealed partial class PcSession
{
    // Attach timing to the page, never to a wall clock or a draw call.
    // Leaving the last shot marks this page complete without consuming it.
    private PcModFilm? CurrentFilm
    {
        get
        {
            if(State.Battle?.Interlude is {} interlude)return Content.ModStory!.Films[interlude.Id];
            if (Content.ModStory is not {} book || book.Films.Count == 0 ||
                State.Dialogue is not { WaitTicks: 0 } d) return null;
            if (CurrentModStep?.Film is {} id)
                return d.Operation == 0 && d.Page == 0 ? book.Films[id] : null;
            return book.Hooks.GetValueOrDefault(new(d.Script, d.Operation, d.Page));
        }
    }

    private PcFilmCursor? ActiveFilmCursor
    {
        get=>State.Battle?.Interlude ?? State.Dialogue?.Film;
        set
        {
            if(State.Battle is {} battle)battle.Interlude=value;
            else State.Dialogue!.Film=value;
        }
    }

    public bool ModFilmActive => CurrentFilm is {} film &&
        (ActiveFilmCursor is not {} cursor || cursor.Id != film.Id || cursor.Shot < film.Shots.Length);

    internal void ValidateFilmCursor()
    {
        if (ActiveFilmCursor is not {} c) return;
        if (c.Id == null || Content.ModStory is not {} book || !book.Films.TryGetValue(c.Id, out var film) ||
            (uint)c.Shot > film.Shots.Length || (c.Shot == film.Shots.Length ? c.Frame != 0 :
                CurrentFilm != film || (uint)c.Frame >= film.Shots[c.Shot].Frames))
            throw new InvalidDataException("Invalid saved film position.");
    }

    private PcFilmCursor Position(PcModFilm film) =>
        ActiveFilmCursor is {} c && c.Id == film.Id ? c : new(film.Id, 0, 0);

    private readonly Queue<string> timedSounds=new();
    public bool NextFilmSound(out string? id)=>timedSounds.TryDequeue(out id);
    public void TickModFilm()
    {
        if (!ModFilmActive) return;
        var film = CurrentFilm!;
        var c = Position(film);
        var cut = film.Shots[c.Shot];
        if(cut.Stage is {Effect:{} effect} stage && c.Frame==stage.SoundFrame) timedSounds.Enqueue(effect);
        if (c.Frame == 0 && cut.Sound is {} sound)
            RegisterNativeSelectionSounds([sound switch { "pulse" => 28, "hit" => 29, _ => 2 }]);
        ActiveFilmCursor = c.Frame + 1 == cut.Frames
            ? new(film.Id, c.Shot + 1, 0) : c with { Frame = c.Frame + 1 };
    }

    private (PcModMap? Map, PcMap? Tiles) filmView;
    public byte[] RenderModFilm()
    {
        if (!ModFilmActive) throw new InvalidOperationException("No film playing.");
        var film = CurrentFilm!;
        return DrawShot(Content.ModStory!, film, Position(film));
    }

    // Visual replacements run on the original scene clock, preserving the
    // campaign's input, sound, branching and story flags.
    internal byte[]? SceneReplacement()
    {
        if (Content.ModStory is not {} book || State.Story?.Scene is not {} scene ||
            !book.Scenes.TryGetValue(scene.Kind, out var film)) return null;
        long at = scene.Frames - film.ReplaceScene!.FromFrame;
        if (at < 0 || at >= film.Shots.Sum(s => s.Frames)) return null;
        return PreviewFilm(book, film.Id, (int)at);
    }

    public byte[] PreviewFilm(PcModStoryBook book, string id, int frame)
    {
        var film = book.Films[id];
        if (frame < 0) throw new ArgumentOutOfRangeException(nameof(frame));
        for (int i = 0; i < film.Shots.Length; i++)
        {
            if (frame < film.Shots[i].Frames) return DrawShot(book, film, new(id, i, frame));
            frame -= film.Shots[i].Frames;
        }
        throw new ArgumentOutOfRangeException(nameof(frame));
    }

    public byte[] PreviewCut(PcModStoryBook book,PcModFilm film,int index,PcModCut cut,int frame)
    {
        var rows=film.Shots.ToArray();
        rows[index]=cut;
        return DrawShot(book,film with {Shots=rows},new(film.Id,index,frame));
    }

    private static byte[] ArenaShot(byte[] arena, bool caption)
    {
        const int stride = 256 * 4;
        var pixels = new byte[239 * stride];
        arena.CopyTo(pixels, 0);
        // Keep the entire arena at native scale. Fill the space reserved for
        // text with the dialogue surround or fade the ground to black.
        for (int y = 168; y < 239; y++)
        {
            var line = pixels.AsSpan(y * stride, stride);
            if (caption)
            {
                for (int x = 0; x < stride; x += 4)
                {
                    line[x] = 0x24; line[x+1] = 0x34; line[x+2] = 0x50; line[x+3] = 255;
                }
            }
            else
            {
                // Continue the foreground below the frame. Mirroring the
                // ground once avoids stretching its last few pixels into bars.
                var ground = arena.AsSpan((335 - y) * stride, stride);
                for (int x = 0; x < stride; x++)
                    line[x] = x % 4 == 3 ? (byte)255 : (byte)(ground[x] * (238 - y) / 70);
            }
        }
        return pixels;
    }

    private byte[] DrawShot(PcModStoryBook book, PcModFilm film, PcFilmCursor c)
    {
        var cut = film.Shots[c.Shot];
        var map = book.Maps[cut.Map];
        if (filmView.Map != map && cut.Stage?.UseArena != true && cut.Stage?.Background == null)
            filmView = (map, map.Expand(Content));
        static int Slide(int a, int? b, int t, int length) =>
            a + ((b ?? a) - a) * t / Math.Max(1, length - 1);
        int x = Slide(cut.X, cut.ToX, c.Frame, cut.Frames), y = Slide(cut.Y, cut.ToY, c.Frame, cut.Frames);
        if(cut.Direction is {Follow:>0} camera && camera.Follow<=cut.Actors.Length)
        {
            var point=TrackAt(cut.Actors[camera.Follow-1],cut,c.Frame);
            x=Math.Clamp(point.X-128,0,map.Width*16-256);
            y=Math.Clamp(point.Y-119,0,map.Height*16-239);
        }
        var pixels = cut.Stage?.UseArena == true
            ? ArenaShot(book.Arenas[cut.Map], cut.Text != null)
            : cut.Stage?.Background?.ToArray() ?? map.RenderArea(Content, filmView.Tiles!, 256, 239, c.Frame, x, y);
        foreach (var actor in cut.Actors)
        {
            int t = c.Frame - actor.Start, duration = actor.Duration ?? cut.Frames - actor.Start;
            if (t < 0 || t >= duration) continue;
            var pos=TrackAt(actor,cut,c.Frame);
            PcModMap.Sprite(Content, pixels, 256, 239, actor.Poses[t / actor.Every % actor.Poses.Length],
                pos.X - x, pos.Y - y, actor.Flip, book,
                actor.Beam ? new PcWaypoint(actor.X - x, actor.Y - y) : null);
        }
        if(cut.Direction is {} direction)Direct(pixels,direction,c.Frame);
        if(cut.Stage?.Closeup is {} face)
            for(int i=0;i<128*128;i++)
                if(face[i*4+3]!=0)face.AsSpan(i*4,4).CopyTo(pixels.AsSpan(((20+i/128)*256+64+i%128)*4));
        if(cut.Stage is {Shake:>0} stage)
        {
            int offset=stage.Shake*4;
            for(int row=0;row<239;row++)
            {
                var line=pixels.AsSpan(row*1024,1024);
                if(c.Frame%4<2)line[..^offset].CopyTo(line[offset..]);
                else line[offset..].CopyTo(line);
            }
        }
        if (cut.Text != null)
            pixels = PcDialogueRenderer.ComposePage(this, pixels, new(null, PcModFiles.FitPage(cut.Text), Family: 3),
                displayFrame: c.Frame, continuation: false);
        int left = cut.Frames - 1 - c.Frame;
        int brightness = c.Frame < cut.FadeIn ? 255 * c.Frame / cut.FadeIn :
            left < cut.FadeOut ? 255 * left / cut.FadeOut : 255;
        if (cut.Flash == c.Frame) Array.Fill(pixels, (byte)255);
        else if (brightness < 255)
            for (int i = 0; i < pixels.Length; i++)
                if (i % 4 != 3) pixels[i] = (byte)(pixels[i] * brightness / 255);
        return pixels;
    }
}
