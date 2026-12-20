using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcFilmPreview : StudioPage
{
    private readonly string root, file;
    private readonly PcModLibrary library;
    private readonly PcContent content;
    private readonly PcSession session;
    private PcModStory story;
    private PcModStoryBook book;
    private readonly Button play, pause, editTracks, addShot, editShot, remove, effects, timeline;
    private readonly StudioPicker films = Pick(173);
    private readonly StudioPreview image = new() { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom };
    private readonly TrackBar slider = new() { Dock = DockStyle.Bottom, TickStyle = TickStyle.None };
    private readonly ListBox cuts = Choices();
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 16 };
    private readonly System.Diagnostics.Stopwatch clock = new();
    private bool syncing, restoring;
    private readonly EditHistory<PcModStory> history;
    private readonly System.Media.SoundPlayer audio=new();
    private int heard=-1;
    private void Audition(int frame)
    {
        int origin=0;
        foreach(var cut in Film.Shots)
        {
            if(cut.Stage is {Effect:{} id} stage && origin+stage.SoundFrame>heard && origin+stage.SoundFrame<=frame &&
                story.Samples?.FirstOrDefault(s=>s.Id==id) is {} sample)
            {
                audio.Stop();
                audio.Stream?.Dispose();
                audio.Stream=new MemoryStream(File.ReadAllBytes(PcModFiles.FileIn(root,sample.File)),false);
                audio.Play();
            }
            origin+=cut.Frames;
            if(origin>frame)break;
        }
        heard=frame;
    }
    private int start, playFrom = -1;
    private PcModFilm Film => story.Films[films.SelectedIndex];
    internal override bool Dirty => history.Dirty;
    internal override bool CanUndo => history.CanUndo;
    internal override bool CanRedo => history.CanRedo;
    internal PcFilmPreview(string root, PcModLibrary library, PcModPackage plan, PcContent content)
    {
        animationFile=plan.Manifest.Animations;
        this.root = root; this.library = library; this.content = content; file = plan.Manifest.Story!;
        session = PcSession.New(content, skipOpening: true);
        story = PcModFiles.Read<PcModStory>(root, file); book = plan.Story!;
        history = new(story, (a, b) => ReferenceEquals(a, b));
        StyleList(cuts);
        var side = new Panel { Dock = DockStyle.Left, Width = 243, BackColor = StudioUi.Panel };
        var tools = Bar(addShot = Tool("Add shot", () => Edit(true)), editShot = Tool("Edit shot", () => Edit(false), Blue), remove = Tool("Remove", Remove));
        tools.Dock = DockStyle.Bottom;
        side.Controls.AddRange([cuts, Heading("Shot list"), tools]);
        var newFilm = Tool("New film", NewFilm);
        newFilm.Enabled = story.Maps.Length > 0;
        Controls.AddRange([image, slider, side, Bar([films, newFilm, play = Tool("Play", Play, Green, "\uE768"), pause = Tool("Pause", ()=>{timer.Stop();audio.Stop();}), editTracks = Tool("Actor tracks", EditTracks), effects = Tool("Shot effects", StageEffects), timeline = Tool("Timeline", Timeline, Blue), HistoryTools()])]);
        timer.Tick += (_, _) =>
        {
            slider.Value = Math.Min(slider.Maximum, start + (int)(clock.Elapsed.TotalSeconds * 60));
            Guard(()=>Audition(slider.Value));
            if (slider.Value == slider.Maximum) timer.Stop();
        };
        slider.MouseDown += (_, _) => timer.Stop();
        slider.ValueChanged += (_, _) => { if (!syncing) { playFrom = -1; Guard(DrawFrame); } };
        cuts.SelectedIndexChanged += (_, _) => { if (!syncing && cuts.SelectedIndex >= 0) { timer.Stop(); CueShot(cuts.SelectedIndex); } };
        cuts.DoubleClick += (_, _) => Guard(() => Edit(false));
        films.SelectedIndexChanged += (_, _) => { if (!restoring) Guard(() => ListShots(0)); };
        films.Items.AddRange(story.Films.Select(f => f.Id).ToArray());
        if (films.Items.Count > 0) films.SelectedIndex = 0;
        else NoFilms();
    }
    private void NoFilms()
    {
        SetFilmTools(false);
        remove.Enabled = false;
        Status.Text = story.Maps.Length == 0 ? "Create and save a map under Maps > Add map before starting a film."
            : "Choose New film to start, then select the film in an event step.";
    }
    internal override void Undo(bool redo)
    {
        if (history.Step(redo) is not { } target) return;
        timer.Stop(); audio.Stop();
        var before = story;
        try { book = PcModFiles.Prepare(content.CampaignData, root, PcModTools.ReadPng, editedStory: target).Story!; }
        catch { history.Step(!redo); throw; }
        story = target;
        // Show the film and shot this step changed.
        static int Changed<T>(T[] a, T[] b) where T : class
        {
            int n = 0;
            while (n < a.Length && n < b.Length && ReferenceEquals(a[n], b[n])) n++;
            return n;
        }
        int film = Math.Min(Changed(before.Films, story.Films), story.Films.Length - 1), shot = 0;
        if (film >= 0 && film < before.Films.Length)
            shot = Math.Min(Changed(before.Films[film].Shots, story.Films[film].Shots), story.Films[film].Shots.Length - 1);
        restoring = true;
        try
        {
            var ids = story.Films.Select(f => f.Id).ToArray();
            if (!films.Items.Cast<object>().Select(x => x.ToString()).SequenceEqual(ids))
            {
                films.Items.Clear(); films.Items.AddRange(ids);
            }
            if (film >= 0) films.SelectedIndex = film;
        }
        finally { restoring = false; }
        if (film >= 0) ListShots(shot);
        else
        {
            cuts.Items.Clear();
            image.Image?.Dispose(); image.Image = null;
            NoFilms();
        }
        Notify();
    }
    private void SetFilmTools(bool enabled)
    {
        films.Enabled = slider.Enabled = play.Enabled = pause.Enabled = editTracks.Enabled =
            addShot.Enabled = editShot.Enabled = effects.Enabled = timeline.Enabled = enabled;
    }
    internal override void Navigate(string id) => films.SelectedItem = id;
    private void ListShots(int at)
    {
        SetFilmTools(true);
        remove.Enabled = Film.Shots.Length > 1;
        syncing = true; timer.Stop(); cuts.Items.Clear();
        foreach (var cut in Film.Shots) cuts.Items.Add($"{cuts.Items.Count + 1:00}    {cut.Map}    /    {cut.Frames} frames");
        slider.Maximum = Film.Shots.Sum(c => c.Frames) - 1;
        CueShot(at);
    }
    private void CueShot(int at)
    {
        // Show a visible frame on selection, but include the fade when playing.
        syncing = true;
        var cut = Film.Shots[at];
        playFrom = Film.Shots.Take(at).Sum(c => c.Frames);
        slider.Value = playFrom + Math.Min(cut.Frames - 1, cut.FadeIn);
        syncing = false; DrawFrame();
    }
    private void DrawFrame()
    {
        if (films.SelectedIndex < 0) return;
        var previous = image.Image;
        image.Image = BitmapOf(session.PreviewFilm(book, Film.Id, slider.Value), 256, 239);
        previous?.Dispose();
        int i = 0, tick = slider.Value;
        while (tick >= Film.Shots[i].Frames) tick -= Film.Shots[i++].Frames;
        syncing = true; cuts.SelectedIndex = i; syncing = false;
        var shot = Film.Shots[i];
        Status.Text = $"Shot {i + 1} of {Film.Shots.Length}    /    {shot.Map}    /    Frame {tick + 1} of {shot.Frames}    /    {shot.Actors.Length} actor tracks    /    Imported effects on playback";
    }
    private void Play()
    {
        if (films.SelectedIndex < 0) return;
        if (playFrom >= 0) slider.Value = playFrom;
        else if (slider.Value == slider.Maximum) slider.Value = 0;
        playFrom = -1;
        start = slider.Value; heard=start-1; clock.Restart(); timer.Start();
    }
    private void UpdateFilm(PcModFilm film, int at, bool create = false)
    {
        var items = story.Films.ToList();
        if (create) items.Add(film); else items[films.SelectedIndex] = film;
        var updated = story with { Films = items.ToArray() };
        book = PcModFiles.Prepare(content.CampaignData, root, PcModTools.ReadPng, editedStory: updated).Story!;
        story = updated; history.Record(story); Notify();
        if (create) { films.Items.Add(film.Id); films.SelectedItem = film.Id; }
        else ListShots(at);
        if (Workshop != null) Notify();
    }
    private void NewFilm()
    {
        timer.Stop();
        if (story.Maps.Length == 0) throw new InvalidOperationException("Create a map first.");
        int number = films.Items.Count + 1;
        while (story.Films.Any(f => f.Id.Equals("scene-" + number, StringComparison.OrdinalIgnoreCase))) number++;
        var id = Box(200, "scene-" + number);
        var map = Pick(190, story.Maps.Select(m => m.Id).ToArray());
        using var prompt = Prompt("New film", ("Film ID", id), ("First map", map));
        BeforeApply(prompt, id, () =>
        {
            if (!PcModFiles.ValidId(id.Text.Trim()))
                throw new InvalidDataException("Use letters, numbers, dashes or underscores for the film ID.");
            if (story.Films.Any(f => f.Id.Equals(id.Text.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("That film ID is already in use.");
        });
        if (ShowTool(prompt) == DialogResult.OK) UpdateFilm(new(id.Text.Trim(), [new(map.Text, 120, [])]), 0, true);
    }
    private void EditTracks()
    {
        if (cuts.SelectedIndex < 0) return;
        timer.Stop();
        int at = cuts.SelectedIndex;
        var cut = Film.Shots[at];
        var tracks = cut.Actors.ToList();
        using var edit = new StudioForm
        {
            Text = "Shot " + (at + 1) + "   /   Actor tracks",
            StartPosition = FormStartPosition.CenterParent,
            Font = Body,
            BackColor = Ink,
            ForeColor = TextColor,
            ClientSize = new(674, 390),
            MinimumSize = new(650, 375),
            ShowInTaskbar = false
        };
        var list = Choices(); StyleList(list);
        void RefreshTracks(int n)
        {
            list.Items.Clear();
            foreach (var t in tracks)
                list.Items.Add($"{list.Items.Count + 1:00}     {t.Poses[0]}    |    ({t.X}, {t.Y}) to ({t.ToX ?? t.X}, {t.ToY ?? t.Y})    |    Frame {t.Start}");
            if (tracks.Count > 0) list.SelectedIndex = Math.Clamp(n, 0, tracks.Count - 1);
        }
        void Change(bool add)
        {
            int n = add ? tracks.Count : list.SelectedIndex;
            if (n < 0) return;
            var t = add ? new PcModTrack(["story/departure/pod"], cut.X + 128, cut.Y + 116) : tracks[n];
            var poses = Box(240, string.Join(", ", t.Poses), 55);
            var choices = book.FighterSprites.Concat(content.Data.Images.Where(i => i.Id.StartsWith("field/npc/") && i.Width <= 64 && i.Height <= 64)
                .Select(i => i.Id)).Prepend("story/departure/pod").ToArray();
            var pick = Pick(240, choices); pick.SelectedItem = t.Poses[0];
            var append = Tool("Append pose", () => poses.Text = string.IsNullOrWhiteSpace(poses.Text) ? pick.Text : poses.Text + ", " + pick.Text);
            var replace = Tool("Use only this", () => poses.Text = pick.Text);
            var buttons = Bar(replace, append); buttons.Dock = DockStyle.None; buttons.Width = 275;
            NumericUpDown Pos(int value) => Number(-512, 16384, value);
            var x = Pos(t.X); var y = Pos(t.Y); var toX = Pos(t.ToX ?? t.X); var toY = Pos(t.ToY ?? t.Y);
            var startFrame = Number(0, cut.Frames - 1, t.Start);
            var length = Number(1, cut.Frames - t.Start, t.Duration ?? cut.Frames - t.Start);
            startFrame.ValueChanged += (_, _) => length.Maximum = cut.Frames - startFrame.Value;
            var path=Box(255,string.Join(Environment.NewLine,(t.Path??[]).Select(p=>$"{p.X}, {p.Y}")),66);
            var every = Number(1, 3600, t.Every); var flip = Toggle(t.Beam ? "Reverse artwork" : "Face left", t.Flip);
            var beam = Toggle("Stretch from start to tip", t.Beam);
            beam.CheckedChanged += (_, _) => flip.Text = beam.Checked ? "Reverse artwork" : "Face left";
            using var prompt = Prompt("Actor movement    /    " + cut.Frames + " frames", ("Sprite", pick), ("Sequence", buttons), ("Poses", poses),
                ("From X", x), ("From Y", y), ("To X", toX), ("To Y", toY), ("First frame", startFrame), ("Duration", length), ("Frames per pose", every), ("Flip", flip), ("Beam", beam),("Via X,Y per line",path));
            if (ShowTool(prompt,edit) != DialogResult.OK) return;
            var row = new PcModTrack(poses.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                (int)x.Value, (int)y.Value, (int)toX.Value, (int)toY.Value, (int)startFrame.Value, (int)length.Value, (int)every.Value, flip.Checked) { Beam = beam.Checked };
            var points=new List<PcWaypoint>();
            foreach(string item in path.Lines.Where(s=>!string.IsNullOrWhiteSpace(s)))
            {
                var parts=item.Split(',');
                if(parts.Length!=2 || !int.TryParse(parts[0],out int px) || !int.TryParse(parts[1],out int py))
                    throw new InvalidDataException("Use one X,Y waypoint per line.");
                points.Add(new(px,py));
            }
            if(points.Count>0)row=row with {Path=[..points]};
            if (row.Poses.Length is < 1 or > 64) throw new InvalidDataException("Choose between 1 and 64 poses for this actor.");
            if (add) tracks.Add(row); else tracks[n] = row;
            RefreshTracks(n);
        }
        void RemoveTrack()
        {
            int n = list.SelectedIndex;
            if (n < 0) return;
            tracks.RemoveAt(n); RefreshTracks(n);
        }
        void Apply()
        {
            var shots = Film.Shots.ToArray();
            shots[at] = cut with { Actors = tracks.ToArray() };
            UpdateFilm(Film with { Shots = shots }, at);
            edit.DialogResult = DialogResult.OK;
        }
        list.DoubleClick += (_, _) => StudioUi.Guard(edit, () => Change(false));
        RefreshTracks(0);
        edit.Controls.AddRange([list,Bar(Tool("Add actor",()=>Change(true)),Tool("Edit",()=>Change(false)),Tool("Remove",RemoveTrack),
            Tool("Apply tracks",Apply,Blue)),Heading("Actor tracks    /    Last track draws on top")]);
        ShowTool(edit);
    }

    internal void Remove()
    {
        if (cuts.SelectedIndex < 0 || Film.Shots.Length < 2) return;
        var list = Film.Shots.ToList(); list.RemoveAt(cuts.SelectedIndex);
        UpdateFilm(Film with { Shots = list.ToArray() }, Math.Min(cuts.SelectedIndex, list.Count - 1));
    }
    private void StageEffects()
    {
        if(cuts.SelectedIndex<0)throw new InvalidDataException("Select a shot first.");
        timer.Stop();
        int n=cuts.SelectedIndex;
        var cut=Film.Shots[n];
        var stage=cut.Stage;
        var bg=stage?.Background;
        var face=stage?.Closeup;
        var arena = new StudioCheck
        {
            AutoSize = true, Text = "Use this map's battle background",
            Checked = stage?.UseArena == true,
            Enabled = story.Saga?.Arenas.Any(a => a.Map == cut.Map) == true
        };
        FlowLayoutPanel Art(int w,int h,byte[]? current,Action<byte[]?> set)
        {
            var bar=new FlowLayoutPanel{Height=36};
            var label=Note(current==null?"None":"Loaded");
            bar.Controls.AddRange([Tool($"PNG {w} x {h}",()=>{
                using var pick=new OpenFileDialog{Filter="PNG image|*.png"};
                if(pick.ShowDialog(bar.FindForm())==DialogResult.OK){set(PcModTools.ReadPng(pick.FileName,w,h));label.Text="Loaded";}
            },Blue),Tool("Clear",()=>{set(null);label.Text="None";}),label]);
            return bar;
        }
        var shake=Number(0,8,stage?.Shake??0);
        var flash=Number(0,cut.Frames,(cut.Flash??-1)+1);
        var at=Number(1,cut.Frames,(stage?.SoundFrame??0)+1);
        var sounds=(story.Samples??[]).Where(s=>!s.Music).ToArray();
        var sound=Pick(290,["None",..sounds.Select(s=>s.Name)]);
        sound.SelectedIndex=Array.FindIndex(sounds,s=>s.Id==stage?.Effect)+1;
        PcAudioImport? pending=null;
        var import=Tool("Import sound",()=>{
            using var pick=new OpenFileDialog{Filter="Audio files|*.wav;*.mp3;*.ogg"};
            if(pick.ShowDialog(sound.FindForm())!=DialogResult.OK)return;
            var clip=PcAudioImport.Decode(pick.FileName,false);
            if(pending!=null){sound.Items.RemoveAt(sound.Items.Count-1);pending=null;}
            int found=Array.FindIndex(sounds,s=>s.Id==clip.Sample.Id);
            if(found>=0)sound.SelectedIndex=found+1;
            else {pending=clip;sound.SelectedIndex=sound.Items.Add(clip.Sample.Name);}
        });
        var direction=cut.Direction;
        var camera=Tool("Camera and effects",()=>{
            var zoom=Number(100,400,direction?.Zoom??100);
            var follow=Pick(255,["Manual",..cut.Actors.Select((a,i)=>$"{i+1}   {a.Poses[0]}")]);
            follow.SelectedIndex=Math.Min(direction?.Follow??0,cut.Actors.Length);
            var effect=Pick(255,"None","Beam clash","Explosion","Pulse","Impact");effect.SelectedItem=direction?.Effect??"None";
            var start=Number(1,cut.Frames,1+(direction?.Start??0));
            var length=Number(1,cut.Frames,direction?.Length??cut.Frames);
            start.ValueChanged+=(_,_)=>length.Maximum=cut.Frames-start.Value+1;
            var x=Number(0,255,direction?.X??128);var y=Number(0,238,direction?.Y??119);
            using var edit=Prompt("Camera and effects",("Zoom %",zoom),("Follow track",follow),("Effect preset",effect),
                ("First frame",start),("Duration",length),("Screen X",x),("Screen Y",y));
            if(edit.ShowDialog(sound.FindForm())==DialogResult.OK)
                direction=new((int)zoom.Value,follow.SelectedIndex,effect.Text,(int)start.Value-1,(int)length.Value,(int)x.Value,(int)y.Value);
        },Blue);
        var background = Art(256,239,bg,b => bg=b);
        background.Enabled = !arena.Checked;
        arena.CheckedChanged += (_,_) => background.Enabled = !arena.Checked;
        using var form=Prompt("Shot effects",("Direction",camera),("Map art",arena),("Background",background),("Close-up",Art(128,128,face,b=>face=b)),
            ("Shake (0-8 px)",shake),("Flash frame",flash),("Extra effect",sound),("",import),("Sound frame",at),
            ("Timing",Note("Frame 1 starts the shot. Flash 0 is off.")));
        if(form.ShowDialog(this)!=DialogResult.OK)return;
        var saved=story;
        try
        {
            string? cue=null;
            if(sound.SelectedIndex>sounds.Length && pending!=null)
            {
                pending.Store(root);
                story=story with {Samples=[..story.Samples??[],pending.Sample]};
                cue=pending.Sample.Id;
            }
            else if(sound.SelectedIndex>0)cue=sounds[sound.SelectedIndex-1].Id;
            var shots=Film.Shots.ToArray();
            shots[n]=cut with {Direction=direction,Flash=flash.Value==0 ? null : (int)flash.Value-1,
                Stage=new(arena.Checked ? null : bg,face,(int)shake.Value,cue==null?0:(int)at.Value-1,cue) { UseArena=arena.Checked }};
            UpdateFilm(Film with {Shots=shots},n);
        }
        catch {story=saved;throw;}
    }

    private void Edit(bool add)
    {
        if (cuts.SelectedIndex < 0) return;
        timer.Stop();
        int n = cuts.SelectedIndex;
        var cut = add ? new PcModCut(Film.Shots[n].Map, 120, []) : Film.Shots[n];
        var map = Pick(220, story.Maps.Select(m => m.Id).ToArray()); map.SelectedItem = cut.Map;
        var text = Box(240, cut.Text ?? "", 62);
        var frames = Number(1, 3600, cut.Frames);
        var x = Number(0, 4096, cut.X); var y = Number(0, 4096, cut.Y);
        var toX = Number(0, 4096, cut.ToX ?? cut.X); var toY = Number(0, 4096, cut.ToY ?? cut.Y);
        var fadeIn = Number(0, 3600, cut.FadeIn); var fadeOut = Number(0, 3600, cut.FadeOut);
        var sound = Pick(170, "None", "pulse", "click", "hit"); sound.SelectedItem = cut.Sound ?? "None";
        using var prompt = Prompt("Shot    /    60 frames per second", ("Map", map), ("Duration", frames), ("Caption", text),
            ("Camera X", x), ("Camera Y", y), ("End X", toX), ("End Y", toY), ("Fade in", fadeIn), ("Fade out", fadeOut), ("Sound", sound));
        if (ShowTool(prompt) != DialogResult.OK) return;
        cut = cut with
        {
            Map = map.Text,
            Text = string.IsNullOrWhiteSpace(text.Text) ? null : text.Text,
            Frames = (int)frames.Value,
            X = (int)x.Value,
            Y = (int)y.Value,
            ToX = (int)toX.Value,
            ToY = (int)toY.Value,
            FadeIn = (int)fadeIn.Value,
            FadeOut = (int)fadeOut.Value,
            Sound = sound.SelectedIndex == 0 ? null : sound.Text
        };
        var list = Film.Shots.ToList();
        if (add) list.Insert(++n, cut); else list[n] = cut;
        UpdateFilm(Film with { Shots = list.ToArray() }, n);
    }
    internal override void SaveChanges(bool validateOnly = false)
    {
        library.SaveStory(root, file, story, validateOnly);
        if (!validateOnly) { history.Saved(); Notify(); }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { audio.Stop();audio.Stream?.Dispose();audio.Dispose();timer.Dispose(); image.Image?.Dispose(); }
        base.Dispose(disposing);
    }
}
